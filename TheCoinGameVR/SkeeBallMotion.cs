using System;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MelonLoader;
using Rewired;
using Rewired.Integration.PlayMaker;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private const string SkeeChargeState = "Build Force and AIM";
        private const string SkeeForce = "Amount of Z Force";
        private const string SkeeMeter = "HitMeterMenu";
        private bool skeeSwingEnabled = true;
        private Fsm skeeSwingFsm, skeeReleaseFsm;
        private Vector3 skeePreviousPosition;
        private float skeePreviousTime = -1f, skeePeakTime, skeePeakSpeed;
        private float skeeMeterPower, skeeLaunchForce, skeeReleaseTime;
        private int skeeSampleFrame = -1;

        private void InstallSkeeBallMotion()
        {
            if (motionOwner != this)
                return;
            try
            {
                PatchSkeeAction(typeof(FloatClamp), "DoClamp", nameof(ApplySkeePower), false);
                PatchSkeeAction(typeof(FloatOperator), "DoFloatOperator", nameof(ApplySkeeMeter), false);
                PatchSkeeAction(typeof(RewiredPlayerGetButtonUp), "DoUpdate", nameof(ObserveSkeeRelease), true);
                PatchSkeeAction(typeof(AddForce), "DoAddForce", nameof(ApplySkeeLaunch), true);
                MelonLogger.Msg("MOTION 0.5: Skee-Ball swing power enabled. End toggles the stock meter.");
            }
            catch (Exception ex)
            {
                skeeSwingEnabled = false;
                MelonLogger.Warning("MOTION 0.5: Skee-Ball hooks unavailable: " + ex.Message);
            }

            try
            {
                PatchSkeeAction(typeof(SetFsmFloat), "DoSetFsmFloat", nameof(KeepSkeeCameraHeading), true);
                MelonLogger.Msg("MOTION 0.5.1: Skee-Ball camera heading protection enabled.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("MOTION 0.5.1: Skee-Ball camera hook unavailable: " + ex.Message);
            }
        }

        private void PatchSkeeAction(Type type, string method, string hook, bool prefix)
        {
            var target = AccessTools.Method(type, method);
            if (target == null)
                throw new MissingMethodException(type.FullName, method);
            var patch = new HarmonyMethod(typeof(TheCoinGameVRMod), hook);
            if (prefix)
                motionPatches.Patch(target, prefix: patch);
            else
                motionPatches.Patch(target, postfix: patch);
        }

        private void UpdateSkeeBallMotionToggle()
        {
            if (!Input.GetKeyDown(KeyCode.End))
                return;
            skeeSwingEnabled = !skeeSwingEnabled;
            ResetSkeeBallMotion();
            MelonLogger.Msg("MOTION 0.5: Skee-Ball power set to " + (skeeSwingEnabled ? "swing" : "stock meter"));
        }

        private void ResetSkeeBallMotion()
        {
            skeeSwingFsm = skeeReleaseFsm = null;
            skeePreviousTime = -1f;
            skeePeakSpeed = 0f;
            skeeSampleFrame = -1;
        }

        private static bool IsSkeeChargeAction(FsmStateAction action)
        {
            return action.State?.Name == SkeeChargeState && IsSkeeMachine(action.Fsm);
        }

        private static bool IsSkeeMachine(Fsm fsm)
        {
            return fsm?.Variables?.FindFsmInt("GAME SCORE_SkeeBall") != null &&
                fsm.Variables.FindFsmFloat(SkeeMeter) != null;
        }

        private static bool KeepSkeeCameraHeading(SetFsmFloat __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.CanUseMotionInput ||
                __instance.State?.Name != "Reaim Start Over" ||
                __instance.fsmName?.Value != "Camera Cntroller")
                return true;

            string variable = __instance.variableName?.Value;
            // Keep the cabinet's takeover and return events so the camera FSM
            // resumes normal arcade look after the scripted arm animation.
            return (variable != "EulerX" && variable != "Current EulerX") ||
                !IsSkeeMachine(__instance.Fsm);
        }

        private bool TrySampleArcadeSwing(Fsm fsm, bool upwardOnly = false)
        {
            float now = Time.realtimeSinceStartup;
            if (skeeSwingFsm != fsm || now - skeePreviousTime > 0.24f)
            {
                skeeSwingFsm = fsm;
                skeePreviousTime = -1f;
                skeePeakSpeed = 0f;
                skeeSampleFrame = -1;
            }
            if (skeeSampleFrame == Time.frameCount)
                return true;

            if (TCGVR_GetMotionSample(DominantHandIndex, out MotionSample hand) != 1 || hand.gripValid != 1)
                return false;

            skeeSampleFrame = Time.frameCount;
            // Use tracking-space grip motion so stick turns and seated camera tilt
            // cannot charge the meter.
            Vector3 position = new Vector3(hand.gx, hand.gy, -hand.gz);
            if (now - skeePeakTime > 0.18f)
                skeePeakSpeed = 0f;
            if (skeePreviousTime >= 0f)
            {
                float dt = now - skeePreviousTime;
                if (dt >= 0.012f && dt <= 0.12f)
                {
                    Vector3 movement = position - skeePreviousPosition;
                    float speed = (upwardOnly ? Mathf.Max(0f, movement.y) : movement.magnitude) / dt;
                    if (speed > skeePeakSpeed && speed < 9f)
                    {
                        skeePeakSpeed = speed;
                        skeePeakTime = now;
                    }
                }
            }
            skeePreviousPosition = position;
            skeePreviousTime = now;
            skeeMeterPower = Mathf.InverseLerp(0.30f, 2.6f, skeePeakSpeed);
            return true;
        }

        private static void ApplySkeePower(FloatClamp __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.skeeSwingEnabled || !owner.CanUseMotionInput ||
                __instance.floatVariable?.Name != SkeeForce || !IsSkeeChargeAction(__instance))
                return;

            owner.SampleMotionInput();
            if (((owner.motionHeld | owner.motionReleased) & ArcadeInteract) == 0 ||
                !owner.TrySampleArcadeSwing(__instance.Fsm))
                return;

            owner.skeeLaunchForce = Mathf.Lerp(__instance.minValue.Value, __instance.maxValue.Value,
                owner.skeeMeterPower);
            __instance.floatVariable.Value = owner.skeeLaunchForce;
        }

        private static void ApplySkeeMeter(FloatOperator __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.skeeSwingEnabled || __instance.storeResult?.Name != SkeeMeter ||
                owner.skeeSwingFsm != __instance.Fsm || owner.skeeSampleFrame != Time.frameCount ||
                __instance.State?.Name != SkeeChargeState)
                return;
            __instance.storeResult.Value = owner.skeeMeterPower;
        }

        private static void ObserveSkeeRelease(RewiredPlayerGetButtonUp __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.skeeSwingEnabled || !owner.CanUseMotionInput ||
                __instance.actionName?.Value != "Interact" || !IsSkeeChargeAction(__instance))
                return;

            owner.SampleMotionInput();
            var player = ReInput.isReady ? ReInput.players.GetPlayer(__instance.playerId.Value) : null;
            if ((owner.motionReleased & ArcadeInteract) == 0 || owner.skeeSwingFsm != __instance.Fsm ||
                !owner.HasActiveMap(player, "Interact") || player.GetButton("Interact") ||
                Time.realtimeSinceStartup - owner.skeePreviousTime > 0.12f)
                return;

            owner.skeeReleaseFsm = __instance.Fsm;
            owner.skeeReleaseTime = Time.realtimeSinceStartup;
        }

        private static void ApplySkeeLaunch(AddForce __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.skeeSwingEnabled || owner.skeeReleaseFsm != __instance.Fsm ||
                __instance.State?.Name != "Throw IT" || __instance.z?.Name != SkeeForce ||
                Time.realtimeSinceStartup - owner.skeeReleaseTime > 2f)
                return;

            __instance.z.Value = owner.skeeLaunchForce;
            MelonLogger.Msg(string.Format("MOTION 0.5: Skee-Ball launch speed={0:F2} m/s, meter={1:P0}, force={2:F2}",
                owner.skeePeakSpeed, owner.skeeMeterPower, owner.skeeLaunchForce));
            owner.ResetSkeeBallMotion();
        }
    }
}
