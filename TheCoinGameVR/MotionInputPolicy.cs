using System;
using MelonLoader;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private enum VrInputMode { Auto, Classic, Motion }
        private MelonPreferences_Entry<VrInputMode> inputMode;
        private MelonPreferences_Entry<bool> leftHanded;
        private enum ControllerBindingLayout { Left, Right }
        private MelonPreferences_Entry<ControllerBindingLayout> controllerBindings;
        private int lastBindingActionHandIndex;
        private bool autoMotionSelected;
        private bool controllersNeutral;
        private readonly MotionSettingsChord settingsChord = new MotionSettingsChord();
        private bool lastMotionInputSelected;
        private int lastDominantHandIndex;
        private float lastInputSwitch;
        private readonly MotionReleaseState motionHandoff = new MotionReleaseState();
        private int DominantHandIndex => leftHanded == null || leftHanded.Value ? 0 : 1;
        private int SupportHandIndex => 1 - DominantHandIndex;
        private int BindingActionHandIndex => controllerBindings == null || controllerBindings.Value == ControllerBindingLayout.Left ? 0 : 1;
        private int BindingSupportHandIndex => 1 - BindingActionHandIndex;
        private bool MotionInputSelected => inputMode != null &&
            (inputMode.Value == VrInputMode.Motion ||
            (inputMode.Value == VrInputMode.Auto && autoMotionSelected));

        private void InitializeMotionInputPolicy()
        {
            inputMode = vrTurnSettings.CreateEntry("InputMode", VrInputMode.Auto, "Input mode: Auto, Classic, Motion");
            leftHanded = vrTurnSettings.CreateEntry("LeftHanded", true, "Use the left hand for motion interaction");
            controllerBindings = vrTurnSettings.CreateEntry("ControllerBindings",
                leftHanded.Value ? ControllerBindingLayout.Left : ControllerBindingLayout.Right,
                "Motion controller button layout (Left or Right), independent of action hand");
            MelonLogger.Msg("Experimental motion controls: left-handed by default. F6: Auto / Classic / Motion. In Auto, release controller controls before activating motion input.");
        }

        private static bool HasMotionActivity(MotionSample s)
        {
            return (s.aimValid == 1 || s.gripValid == 1) &&
                (s.sx * s.sx + s.sy * s.sy > 0.25f || s.trigger > 0.55f || s.squeeze > 0.7f || s.buttons != 0);
        }

        private void UpdateMotionInputPolicy()
        {
            if (inputMode == null) return;
            bool previous = lastMotionInputSelected;
            bool notify = false;
            if (Input.GetKeyDown(KeyCode.F6))
            {
                SetVrSettingsOpen(false);
                inputMode.Value = inputMode.Value == VrInputMode.Auto ? VrInputMode.Classic :
                    inputMode.Value == VrInputMode.Classic ? VrInputMode.Motion : VrInputMode.Auto;
                vrTurnSettings.SaveToFile(false);
                MelonLogger.Msg("VR input mode: " + inputMode.Value);
                notify = true;
            }
            if (!CanSampleControllers)
                settingsChord.Reset();
            else
            {
                try
                {
                    bool gotLeft = TCGVR_GetMotionSample(0, out MotionSample left) == 1;
                    bool gotRight = TCGVR_GetMotionSample(1, out MotionSample right) == 1;
                    bool tracked = gotLeft && gotRight && left.gripValid == 1 && left.aimValid == 1 &&
                        right.gripValid == 1 && right.aimValid == 1;
                    bool available = tracked && !pendingSceneRebuild && playerCamera != null &&
                        !useMenuCamera && !IsVrWatchOpen && !IsGamePaused;
                    bool toggle = settingsChord.Toggle(available, left.buttons, right.buttons);
                    if (toggle)
                    {
                        if (!vrSettingsOpen && !MotionInputSelected)
                            settingsSelection = InputModeRow;
                        if (inputMode.Value == VrInputMode.Auto) autoMotionSelected = true;
                        SetVrSettingsOpen(!vrSettingsOpen);
                    }
                    else if (!vrSettingsOpen && inputMode.Value == VrInputMode.Auto)
                    {
                        bool activity = (gotLeft && HasMotionActivity(left)) || (gotRight && HasMotionActivity(right));
                        UpdateAutoSelection(tracked, left, right, activity);
                    }
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
                {
                    motionInteropFailed = true;
                    autoMotionSelected = false;
                    MelonLogger.Warning("Motion controller API unavailable; classic input remains active: " + ex.Message);
                }
            }
            if (previous != MotionInputSelected || lastDominantHandIndex != DominantHandIndex ||
                lastBindingActionHandIndex != BindingActionHandIndex)
            {
                if (!vrSettingsOpen) QueueMotionHandoffRelease(motionHeld);
                lastInputSwitch = Time.unscaledTime;
                ReleasePhysicalGrab();
                motionControlGate.Reset();
                motionStickGesture.Reset();
                rightMotionArmed = rightTriggerHeld = physicalTriggerClaimed = false;
                motionHeld = motionPressed = motionReleased = 0;
                motionFrame = -1;
                seatedPitch = 0f;
                ResetVrTurnInput();
                ResetSkeeBallMotion();
                ResetArcadeThrow();
                hoopsReleaseFsm = null;
                ResetCoinPusherButton();
                if (vrSettingsOpen) RefreshVrSettingsPanel();
                EndVrHeldItemVisuals();
                MelonLogger.Msg("Active VR input: " + (MotionInputSelected ? "Motion" : "Classic") +
                    " | pointer=" + (DominantHandIndex == 0 ? "Left" : "Right") +
                    " | bindings=" + controllerBindings.Value);
                notify = true;
            }
            if (notify) ShowVrInputToast();
            UpdateVrInputToast();
            lastMotionInputSelected = MotionInputSelected;
            lastDominantHandIndex = DominantHandIndex;
            lastBindingActionHandIndex = BindingActionHandIndex;
        }

        private void UpdateAutoSelection(bool tracked, MotionSample left, MotionSample right, bool activity)
        {
            if (!tracked) controllersNeutral = false;
            else if (IsNeutralMotionSample(left) && IsNeutralMotionSample(right)) controllersNeutral = true;
            bool classic = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) ||
                Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) ||
                Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) ||
                Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) ||
                Input.GetKeyDown(KeyCode.Escape);
            // XInput is independent of the Rewired hooks used by motion input.
            if (xInputAvailable)
            {
                try
                {
                    for (uint i = 0; i < 4; i++)
                        if (XInputGetState(i, out XInputState state) == 0)
                        {
                            var g = state.Gamepad;
                            classic |= g.Buttons != 0 || g.LeftTrigger > 40 || g.RightTrigger > 40 ||
                                Math.Abs((int)g.LeftX) > 10000 || Math.Abs((int)g.LeftY) > 10000 ||
                                Math.Abs((int)g.RightX) > 10000 || Math.Abs((int)g.RightY) > 10000;
                        }
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
                { xInputAvailable = false; }
            }
            // Avoid switching away while a physics object is held. Explicit F6 remains available.
            if (heldProp == null && Time.unscaledTime - lastInputSwitch > 0.5f)
            {
                if (classic)
                {
                    autoMotionSelected = false;
                    // A held motion control must not immediately take input back.
                    controllersNeutral = false;
                }
                else if (activity && controllersNeutral) autoMotionSelected = true;
            }
        }

        private void QueueMotionHandoffRelease(int buttons)
        {
            motionHandoff.Queue(buttons, Time.frameCount);
        }
    }
}
