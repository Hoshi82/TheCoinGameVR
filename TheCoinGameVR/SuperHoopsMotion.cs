using System;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MelonLoader;
using Rewired;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private const string HoopsChargeState = "Move HAND DOWN";
        private bool hoopsMotionEnabled = true;
        private Fsm lastHoopsMachineChecked, hoopsReleaseFsm;
        private bool lastHoopsMachineMatched;
        private float hoopsReleaseTime, hoopsEffectiveHold;

        private void InstallSuperHoopsMotion()
        {
            if (motionOwner != this)
                return;
            try
            {
                PatchSkeeAction(typeof(FloatCompare), "DoCompare", nameof(WaitForHoopsRelease), true);
                PatchSkeeAction(typeof(FloatOperator), "DoFloatOperator", nameof(ApplyHoopsShotPower), false);
                MelonLogger.Msg("MOTION 0.6: Super Hoops shooting enabled. F4 toggles the stock shot.");
            }
            catch (Exception ex)
            {
                hoopsMotionEnabled = false;
                MelonLogger.Warning("MOTION 0.6: Super Hoops hooks unavailable: " + ex.Message);
            }
        }

        private void UpdateSuperHoopsToggle()
        {
            if (!Input.GetKeyDown(KeyCode.F4))
                return;
            hoopsMotionEnabled = !hoopsMotionEnabled;
            hoopsReleaseFsm = null;
            ResetSkeeBallMotion();
            MelonLogger.Msg("MOTION 0.6: Super Hoops set to " + (hoopsMotionEnabled ? "motion shot" : "stock shot"));
        }

        private bool IsSuperHoopsMachine(Fsm fsm)
        {
            if (fsm != lastHoopsMachineChecked)
            {
                lastHoopsMachineChecked = fsm;
                lastHoopsMachineMatched = false;
                foreach (FsmState state in fsm.States)
                {
                    foreach (FsmStateAction action in state.Actions)
                    {
                        if (action is SetStringValue text &&
                            text.stringValue?.Value?.StartsWith("Super Hoops Tickets Won All Time ",
                                StringComparison.Ordinal) == true)
                        {
                            lastHoopsMachineMatched = true;
                            return true;
                        }
                    }
                }
            }
            return lastHoopsMachineMatched;
        }

        private static bool WaitForHoopsRelease(FloatCompare __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.hoopsMotionEnabled || !owner.CanUseMotionInput ||
                __instance.State?.Name != HoopsChargeState ||
                __instance.float1?.Name != "TimeHeldDown" || __instance.float2 == null)
                return true;

            float stockLimit = __instance.float2.Value;
            if (stockLimit <= 0f || !owner.IsSuperHoopsMachine(__instance.Fsm))
                return true;

            owner.SampleMotionInput();
            var player = ReInput.isReady ? ReInput.players.GetPlayer(0) : null;
            if (!owner.rightMotionArmed || ((owner.motionHeld | owner.motionReleased) & ArcadeInteract) == 0 ||
                !owner.HasActiveMap(player, "Interact"))
                return true;

            if (!owner.TrySampleArcadeSwing(__instance.Fsm, upwardOnly: true))
                return true;

            // The cabinet also watches Interact release in this state. Only skip
            // its elapsed-time auto-shot while a tracked motion shot is in progress.

            if ((owner.motionReleased & ArcadeInteract) != 0)
            {

                float power = Mathf.InverseLerp(0.25f, 2.3f, owner.skeePeakSpeed);
                owner.hoopsEffectiveHold = stockLimit * Mathf.Lerp(0.35f, 1.18f, power);
                owner.hoopsReleaseFsm = __instance.Fsm;
                owner.hoopsReleaseTime = Time.realtimeSinceStartup;
            }
            return false;
        }

        private static void ApplyHoopsShotPower(FloatOperator __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.hoopsMotionEnabled ||
                owner.hoopsReleaseFsm != __instance.Fsm ||
                __instance.State?.Name != "Throw IT" ||
                __instance.storeResult?.Name != SkeeForce ||
                __instance.float1?.Name != "TimeHeldDown" ||
                __instance.operation != FloatOperator.Operation.Multiply ||
                Time.realtimeSinceStartup - owner.hoopsReleaseTime > 2f)
                return;

            float strength = owner.arcadeTuning[SuperHoopsCalibration, 3]?.Value ?? 1f;
            __instance.storeResult.Value = owner.hoopsEffectiveHold * __instance.float2.Value *
                Mathf.Clamp(strength, 0.5f, 1.5f);
            owner.hoopsReleaseFsm = null;
            MelonLogger.Msg(string.Format("MOTION 0.6: Super Hoops shot upward speed={0:F2} m/s, force={1:F2}",
                owner.skeePeakSpeed, __instance.storeResult.Value));
            owner.ResetSkeeBallMotion();
        }
    }
}
