using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using MelonLoader;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private bool loggedPhaserPose, loggedAirHockeyAim;
        private Transform posedPhaserAnchor;
        private Vector3 phaserAnchorPosition;
        private Quaternion phaserAnchorRotation;

        private static bool IsPlayerPhaserRay(Raycast action)
        {
            return action.Fsm?.GameObject?.name == "PHASER" &&
                action.storeHitObject?.Name == "Hit Object" && action.storeDidHit?.Name == "Did Hit";
        }

        private void BeginVrPhaserPose()
        {
            if (!CanUseMotionInput || motionTrackingCamera != playerCamera ||
                TCGVR_GetMotionSample(DominantHandIndex, out MotionSample sample) != 1 || sample.aimValid != 1)
                return;

            Transform cameraTransform = playerCamera.transform;
            Transform anchor = cameraTransform.Find("PHASER Position CAMERA");
            if (anchor == null || anchor.childCount == 0)
                return;

            // The player phaser is moved to this dedicated camera anchor by the game's FSM.
            phaserAnchorPosition = anchor.localPosition;
            phaserAnchorRotation = anchor.localRotation;
            posedPhaserAnchor = anchor;
            Quaternion handAim = motionTrackingRotation *
                new Quaternion(-sample.arx, -sample.ary, sample.arz, sample.arw);
            Vector3 handPosition = motionTrackingOrigin + motionTrackingRotation *
                new Vector3(sample.ax, sample.ay, -sample.az);
            float side = DominantHandIndex == 0 ? -1f : 1f;
            anchor.SetPositionAndRotation(handPosition - handAim * Vector3.right * (side * 0.035f),
                handAim * phaserAnchorRotation);
            if (!loggedPhaserPose)
            {
                loggedPhaserPose = true;
                MelonLogger.Msg("Motion phaser follows the " + (DominantHandIndex == 0 ? "left" : "right") + " controller.");
            }
        }

        private void EndVrPhaserPose()
        {
            if (posedPhaserAnchor != null)
            {
                posedPhaserAnchor.localPosition = phaserAnchorPosition;
                posedPhaserAnchor.localRotation = phaserAnchorRotation;
            }
            posedPhaserAnchor = null;
        }

        private void InstallAirHockeyAim()
        {
            if (motionOwner != this)
                return;

            var method = AccessTools.Method(typeof(GetRotation), "DoGetRotation");
            if (method == null)
            {
                MelonLogger.Warning("MOTION 1.2: Air hockey rotation action unavailable.");
                return;
            }
            motionPatches.Patch(method,
                postfix: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(ApplyAirHockeyHandAim)));
        }

        private static void ApplyAirHockeyHandAim(GetRotation __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.CanUseMotionInput ||
                __instance.Fsm?.Name != "AIMER FSM" ||
                __instance.Fsm.GameObject?.name != "PLAYER PADDLE CNTRL" ||
                __instance.State?.Name != "LEFT RIGHT AIM" ||
                !owner.TryGetTrackedRightAim(out Ray aim))
                return;

            GameObject source = __instance.Fsm.GetOwnerDefaultTarget(__instance.gameObject);
            if (source == null)
                return;

            if (!owner.loggedAirHockeyAim)
            {
                owner.loggedAirHockeyAim = true;
                MelonLogger.Msg("Motion Power Puck uses dominant-controller aim from " + source.name);
            }

            Transform camera = source.transform;
            Quaternion neutral = owner.GetGameYawRotation();
            Transform viewParent = owner.playerCamera.transform.parent;
            if (viewParent != null)
                neutral = viewParent.rotation * neutral;
            Vector3 forward = neutral * Vector3.forward;
            Vector3 right = neutral * Vector3.right;
            float lateral = Vector3.Dot(aim.origin - owner.playerCamera.transform.position, right);
            float yaw = Vector3.SignedAngle(forward, Vector3.ProjectOnPlane(aim.direction, neutral * Vector3.up),
                neutral * Vector3.up);
            float angle = Mathf.Clamp(yaw + lateral * 55f, -35f, 35f);
            Quaternion rotation = neutral * Quaternion.AngleAxis(angle, Vector3.up);
            if (__instance.space == Space.Self && camera.parent != null)
                rotation = Quaternion.Inverse(camera.parent.rotation) * rotation;
            Vector3 euler = rotation.eulerAngles;

            if (__instance.quaternion != null && !__instance.quaternion.IsNone)
                __instance.quaternion.Value = rotation;
            if (__instance.vector != null && !__instance.vector.IsNone)
                __instance.vector.Value = euler;
            if (__instance.yAngle != null && !__instance.yAngle.IsNone)
                __instance.yAngle.Value = euler.y;
        }
    }
}
