using HarmonyLib;
using HutongGames.PlayMaker;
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
        private Transform arcadeTool, arcadeToolGrip, arcadeToolMuzzle;
        private Vector3 arcadeToolOriginalPosition;
        private Quaternion arcadeToolOriginalRotation;
        private float arcadeToolSeenAt = float.NegativeInfinity;
        private int activeArcadeToolCabinet;
        private Fsm readyDartFsm;
        private Renderer readyDartRenderer;
        private float readyDartSeenAt = float.NegativeInfinity;
        private GameObject activeDuckPoolControls;
        private float duckPoolSeenAt = float.NegativeInfinity;
        private Vector3 arcadeToolAimDirection;

        private bool IsDuckPoolCameraActive => activeDuckPoolControls != null &&
            activeDuckPoolControls.activeInHierarchy && Time.unscaledTime - duckPoolSeenAt < 0.25f;

        private bool IsArcadeToolActive => arcadeTool != null && arcadeTool.gameObject.activeInHierarchy &&
            Time.unscaledTime - arcadeToolSeenAt < 0.25f;

        private bool CanPreviewArcadeTool => IsArcadeToolActive && vrSettingsOpen && arcadeCalibrationPage &&
            arcadeCalibrationCabinet == activeArcadeToolCabinet && CanReadMotionInput;

        private void InstallArcadeToolTracking()
        {
            if (motionOwner != this)
                return;
            try
            {
                PatchSkeeAction(typeof(SetPosition), "DoSetPosition", nameof(ObserveArcadeTool), false);
                motionPatches.Patch(AccessTools.Method(typeof(CreateObject), nameof(CreateObject.OnEnter)),
                    prefix: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(PoseGalleryBeforeShot)),
                    finalizer: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(RestoreGalleryShotFields)));
            }
            catch (System.Exception ex)
            {
                MelonLogger.Warning("Arcade tool tracking unavailable: " + ex.Message);
            }
        }

        private static void ObserveArcadeTool(SetPosition __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.CanReadMotionInput || owner.useMenuCamera)
                return;
            Fsm fsm = __instance.Fsm;
            Transform root = fsm?.GameObject?.transform;
            if (root == null)
                return;

            string booth = root.parent?.parent?.name;
            if (false && root.name == "THROW OBJECT CNTRL" && (booth == "GAME_DUCK POOL" || booth == "041_DUCK POOL"))
            {
                owner.activeDuckPoolControls = root.gameObject;
                owner.duckPoolSeenAt = Time.unscaledTime;
                return;
            }
            if (false && root.name == "THROW OBJECT CNTRL Starts OFF" &&
                (booth == "GAME_BALLOON POP" || booth == "038_BALLOON POP"))
            {
                if (owner.readyDartFsm?.GameObject != root.parent.gameObject || owner.readyDartRenderer == null)
                {
                    owner.readyDartRenderer = root.Find("DART START POS/Dart")?.GetComponentInChildren<Renderer>(true);
                    foreach (var component in root.parent.GetComponents<PlayMakerFSM>())
                    {
                        if (IsBalloonTime(component.Fsm))
                        {
                            owner.readyDartFsm = component.Fsm;
                            break;
                        }
                    }
                }
                owner.readyDartSeenAt = Time.unscaledTime;
                return;
            }

            int cabinet;
            Transform tool;
            if (root.name == "THROW OBJECT CNTRL" && fsm.Name == "GET SET POSITION FSM" &&
                root.parent?.parent?.name == "Machine_WhacABot")
            {
                cabinet = WhacABotCalibration;
                tool = root.Find("WHACKER PIVOT/WACKER");
            }
            else if (root.name == "GUN CAMERA CNTRL Starts OFF" &&
                (fsm.Name == "GET SET POSITION FSM" || fsm.Name == "GET SET POSITION FSM!"))
            {
                bool waterRace = false;
                cabinet = waterRace ? WaterRaceCalibration : ShootingGalleryCalibration;
                tool = root.Find(waterRace ? "WATER GUN" : "BB GUN DISPLAY");
            }
            else
                return;

            if (tool == null)
                return;
            if (owner.arcadeTool != tool)
            {
                owner.RestoreArcadeTool();
                owner.arcadeTool = tool;
                owner.arcadeToolGrip = tool.Find("Hand_Right");
                owner.arcadeToolMuzzle = tool.Find(cabinet == WaterRaceCalibration ? "Water Particle GUN" : "BB Spawn Spot");
                owner.arcadeToolOriginalPosition = tool.localPosition;
                owner.arcadeToolOriginalRotation = tool.localRotation;
                owner.activeArcadeToolCabinet = cabinet;
                MelonLogger.Msg("Arcade tool tracking: " + tool.name);
            }
            owner.arcadeToolSeenAt = Time.unscaledTime;
        }

        private static void PoseGalleryBeforeShot(CreateObject __instance,
            out (FsmGameObject Spawn, FsmVector3 Position, FsmVector3 Rotation) __state)
        {
            __state = default;
            var owner = motionOwner;
            if (owner == null || !owner.CanUseMotionInput || !owner.IsArcadeToolActive ||
                owner.activeArcadeToolCabinet != ShootingGalleryCalibration ||
                owner.arcadeToolMuzzle == null ||
                __instance.State?.Name != "Shoot One RAYCAST" ||
                __instance.storeObject?.Name != "Spawned Throwing Object" ||
                __instance.Fsm?.GameObject?.transform != owner.arcadeTool.parent.parent ||
                !owner.UpdateArcadeToolPose())
                return;
            __state = (__instance.spawnPoint, __instance.position, __instance.rotation);
            __instance.spawnPoint = new FsmGameObject { Value = owner.arcadeToolMuzzle.gameObject };
            __instance.position = new FsmVector3 { Value = Vector3.zero };
            __instance.rotation = new FsmVector3 { Value = owner.arcadeToolMuzzle.eulerAngles };
        }

        private static void RestoreGalleryShotFields(CreateObject __instance,
            (FsmGameObject Spawn, FsmVector3 Position, FsmVector3 Rotation) __state)
        {
            if (__state.Spawn == null)
                return;
            __instance.spawnPoint = __state.Spawn;
            __instance.position = __state.Position;
            __instance.rotation = __state.Rotation;
        }

        private bool UpdateArcadeToolPose()
        {
            if (!IsArcadeToolActive)
            {
                RestoreArcadeTool();
                return false;
            }
            if ((!CanUseMotionInput && !CanPreviewArcadeTool) || motionTrackingCamera != playerCamera ||
                TCGVR_GetMotionSample(DominantHandIndex, out MotionSample sample) != 1 || sample.gripValid != 1)
            {
                RestoreArcadeToolPose();
                return false;
            }

            int cabinet = activeArcadeToolCabinet;
            Quaternion grip = motionTrackingRotation * new Quaternion(-sample.grx, -sample.gry, sample.grz, sample.grw);
            Vector3 gripPosition = motionTrackingOrigin + motionTrackingRotation * new Vector3(sample.gx, sample.gy, -sample.gz);
            var offset = new Vector3(VrArcadeMath.ForHand(arcadeTuning[cabinet, 0].Value, DominantHandIndex), arcadeTuning[cabinet, 1].Value,
                arcadeTuning[cabinet, 2].Value);
            Quaternion adjustment = Quaternion.Euler(arcadeTuning[cabinet, 3].Value, VrArcadeMath.ForHand(arcadeToolYaw[cabinet].Value, DominantHandIndex), 0f);
            Vector3 gripLocal = arcadeToolGrip != null ? arcadeToolGrip.localPosition : Vector3.zero;
            Quaternion rotation = grip * adjustment;
            if ((cabinet == ShootingGalleryCalibration || cabinet == WaterRaceCalibration) &&
                arcadeToolMuzzle != null && sample.aimValid == 1)
            {
                Quaternion aim = motionTrackingRotation * new Quaternion(-sample.arx, -sample.ary, sample.arz, sample.arw);
                Quaternion roll = Quaternion.AngleAxis(VrArcadeMath.ForHand(cabinet == ShootingGalleryCalibration ?
                    shootTheStarRoll.Value : waterRaceRoll.Value, DominantHandIndex), Vector3.forward);
                Quaternion muzzleRotation = aim * adjustment * roll;
                arcadeToolAimDirection = muzzleRotation * Vector3.forward;
                rotation = muzzleRotation * Quaternion.Inverse(arcadeToolMuzzle.localRotation);
            }
            else if (arcadeToolGrip != null)
            {
                rotation *= Quaternion.Inverse(arcadeToolGrip.localRotation);
            }
            Vector3 gripToTool = rotation * Vector3.Scale(gripLocal, arcadeTool.lossyScale);
            arcadeTool.SetPositionAndRotation(gripPosition + grip * offset - gripToTool, rotation);
            return true;
        }

        private bool TryGetWaterRaceRay(Raycast action, out Ray ray)
        {
            ray = default;
            if (!IsArcadeToolActive || activeArcadeToolCabinet != WaterRaceCalibration ||
                arcadeToolMuzzle == null || action.Fsm?.GameObject != arcadeToolMuzzle.gameObject ||
                action.storeHitObject?.Name != "Hit Target" || !TryGetTrackedActionAim(out _) ||
                !UpdateArcadeToolPose())
                return false;

            ray = new Ray(arcadeToolMuzzle.position, arcadeToolAimDirection);
            return true;
        }

        private void RestoreArcadeToolPose()
        {
            if (arcadeTool != null)
            {
                arcadeTool.localPosition = arcadeToolOriginalPosition;
                arcadeTool.localRotation = arcadeToolOriginalRotation;
            }
        }

        private void RestoreArcadeTool()
        {
            RestoreArcadeToolPose();
            arcadeTool = arcadeToolGrip = arcadeToolMuzzle = null;
        }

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
                anchor = cameraTransform.Find("Gun Position CAMERA");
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
            if (owner == null || !owner.CanUseMotionInput || owner.powerPuckControllerAim?.Value == false ||
                __instance.Fsm?.Name != "AIMER FSM" ||
                __instance.Fsm.GameObject?.name != "PLAYER PADDLE CNTRL" ||
                __instance.State?.Name != "LEFT RIGHT AIM" ||
                !owner.TryGetTrackedActionAim(out Ray aim))
                return;

            GameObject source = __instance.Fsm.GetOwnerDefaultTarget(__instance.gameObject);
            if (source == null)
                return;

            owner.lastTrackedPaddleAt = Time.unscaledTime;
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
            float sensitivity = owner.arcadeTuning[PowerPuckCalibration, 3]?.Value ?? 1f;
            float center = owner.powerPuckCenter?.Value ?? 0f;
            float sideGain = owner.arcadeTuning[PowerPuckCalibration, 0]?.Value ?? 1f;
            float turnGain = owner.arcadeTuning[PowerPuckCalibration, 2]?.Value ?? 1f;
            float angle = Mathf.Clamp((yaw * turnGain + lateral * 55f * sideGain) * Mathf.Clamp(sensitivity, 0.5f, 1.5f) +
                Mathf.Clamp(center, -20f, 20f), -35f, 35f);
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
