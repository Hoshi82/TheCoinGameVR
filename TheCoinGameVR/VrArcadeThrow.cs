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
        private Fsm arcadeHeldFsm, arcadeReleasedFsm, arcadePrefabFsm;
        private Fsm downABotCheckedFsm;
        private bool downABotMatched;
        private readonly System.Collections.Generic.List<FsmStateAction> arcadeStockBallActions =
            new System.Collections.Generic.List<FsmStateAction>();
        private Fsm readySkeeFsm;
        private int readySkeeFrame = -2;
        private Fsm skeeGripFsm;
        private float skeeGripHeight;
        private bool skeeGripIsUfo;
        private Vector3 arcadeReleasePosition, arcadeGazeTarget;
        private Transform stockTossBall;
        private float arcadeHeldAt, arcadeReleasedAt, arcadeReleasePower, arcadeReleasePitch;
        private bool arcadeReleaseHasSwing;
        private float lastTrackedPaddleAt = float.NegativeInfinity;
        private GameObject arcadeBallVisual;
        private MeshRenderer arcadeBallRenderer;

        private int GetArcadeCalibrationCabinet(Fsm fsm)
        {
            if (fsm == null)
                return -1;
            if (IsSkeeMachine(fsm))
                return skeeGripFsm == fsm && skeeGripIsUfo ? 1 : 0;
            if (IsIcebergBounce(fsm)) return 3;
            if (IsJustTossIt(fsm)) return 4;
            if (IsBalloonTime(fsm)) return BalloonTimeCalibration;
            if (IsBasketballShot(fsm)) return BasketballShotCalibration;

            return IsDownABot(fsm) ? 2 : -1;
        }

        private bool CanPreviewArcadeCalibration =>
            vrSettingsOpen && arcadeCalibrationPage && CanReadMotionInput &&
            motionTrackingCamera == playerCamera && playerCamera != null &&
            arcadeBallRenderer != null && arcadePrefabFsm?.GameObject?.activeInHierarchy == true &&
            GetArcadeCalibrationCabinet(arcadePrefabFsm) == arcadeCalibrationCabinet;

        private static bool IsJustTossIt(Fsm fsm) =>
            fsm?.Variables?.FindFsmInt("GAME SCORE_JustTossIt") != null;
        private static bool IsIcebergBounce(Fsm fsm) =>
            fsm?.Variables?.FindFsmInt("GAME SCORE_IcebergBounce") != null;

        private bool IsDownABot(Fsm fsm)
        {
            if (fsm == null)
                return false;
            if (downABotCheckedFsm == fsm)
                return downABotMatched;
            downABotCheckedFsm = fsm;
            downABotMatched = false;
            foreach (var state in fsm.States)
            {
                foreach (var action in state.Actions)
                {
                    if (action is SetStringValue text &&
                        text.stringValue?.Value?.StartsWith("Down a Bot Tickets Won All Time ",
                            StringComparison.Ordinal) == true)
                        return downABotMatched = true;
                }
            }
            return false;
        }

        private void InstallArcadeThrow()
        {
            if (motionOwner != this)
                return;
            try
            {
                PatchSkeeAction(typeof(RewiredPlayerGetButton), "DoUpdate", nameof(PollButtonDrivenThrow), true);
                var target = AccessTools.Method(typeof(AddForce), "DoAddForce");
                motionPatches.Patch(target, prefix: new HarmonyMethod(typeof(TheCoinGameVRMod),
                    nameof(LaunchTrackedArcadeBall)) { priority = HarmonyLib.Priority.Last });
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Arcade throw hook: " + ex.Message);
            }
        }

        // PlayMaker polls Interact in Idle before any charge samples exist.
        // Keep this display-only state separate from the release and swing data.
        private bool HasReadySkeeBall => readySkeeFsm != null && skeeSwingEnabled &&
            Time.frameCount - readySkeeFrame <= 1 && readySkeeFsm.ActiveStateName == "Idle" &&
            readySkeeFsm.GameObject != null && readySkeeFsm.GameObject.activeInHierarchy;

        private bool IsTrackedArcadePoseActive()
        {
            if (HasReadySkeeBall || (arcadeHeldFsm != null && Time.unscaledTime - arcadeHeldAt < 0.2f) ||
                (arcadeReleasedAt > 0f && Time.unscaledTime - arcadeReleasedAt < 0.3f) ||
                Time.unscaledTime - lastTrackedPaddleAt < 0.2f || IsArcadeToolActive)
                return true;
            var camera = playerCamera.transform;
            return HasActiveArcadeAnchor(camera.Find("PHASER Position CAMERA")) ||
                HasActiveArcadeAnchor(camera.Find("Gun Position CAMERA")) ||
                HasActiveArcadeAnchor(camera.Find("Gun Position HAND"));
        }

        private static bool HasActiveArcadeAnchor(Transform anchor) =>
            anchor != null && anchor.childCount > 0 && anchor.gameObject.activeInHierarchy;

        private static bool IsArcadeGalleryRay(Raycast action)
        {
            Transform source = action.fromGameObject != null ? action.Fsm?.GetOwnerDefaultTarget(action.fromGameObject)?.transform : null;
            for (; source != null; source = source.parent)
            {
                if (source.name == "Hunting Rifle" || source.name == "Gun Position CAMERA")
                    return true;
            }
            return false;
        }

        private bool TryGetArcadeBallPose(Fsm fsm, out Vector3 position, out Quaternion rotation)
        {
            position = default(Vector3);
            rotation = Quaternion.identity;
            if (motionTrackingCamera != playerCamera ||
                TCGVR_GetMotionSample(DominantHandIndex, out MotionSample hand) != 1 || hand.gripValid != 1)
                return false;
            rotation = motionTrackingRotation * new Quaternion(-hand.grx, -hand.gry, hand.grz, hand.grw);
            position = motionTrackingOrigin + motionTrackingRotation *
                new Vector3(hand.gx, hand.gy, -hand.gz) + rotation * new Vector3(0f, 0.035f, 0.065f);
            if (IsSkeeMachine(fsm))
            {
                if (skeeGripFsm != fsm)
                {
                    skeeGripFsm = fsm;
                    skeeGripHeight = 0f;
                    skeeGripIsUfo = false;
                    foreach (FsmState state in fsm.States)
                    {
                        foreach (FsmStateAction action in state.Actions)
                        {
                            if (!(action is SetStringValue text))
                                continue;
                            string key = text.stringValue?.Value;
                            if (key?.StartsWith("SkeeBall Tickets Won All Time ", StringComparison.Ordinal) == true)
                                skeeGripHeight = -0.060f;
                            else if (key?.StartsWith("SkeeBowl UFO Tickets Won All Time ", StringComparison.Ordinal) == true)
                            {
                                skeeGripIsUfo = true;
                                skeeGripHeight = -0.070f;
                            }
                        }
                    }
                }
                position += Vector3.up * skeeGripHeight;
            }
            int cabinet = GetArcadeCalibrationCabinet(fsm);
            if (cabinet >= 0 && arcadeTuning[cabinet, 0] != null)
                position += rotation * new Vector3(VrArcadeMath.ForHand(arcadeTuning[cabinet, 0].Value, DominantHandIndex),
                    arcadeTuning[cabinet, 1].Value, arcadeTuning[cabinet, 2].Value);
            return true;
        }

        private void TrackArcadeThrow(Fsm fsm)
        {
            arcadeHeldFsm = fsm;
            arcadeHeldAt = Time.unscaledTime;
        }

        private void TrackArcadeRelease(Fsm fsm)
        {
            if (!TryGetArcadeBallPose(fsm, out arcadeReleasePosition, out _))
                return;
            Transform view = playerCamera.transform;
            const float gazeAimDistance = 3f;
            Vector3 gazeHeading = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (gazeHeading.sqrMagnitude < 0.0001f)
                gazeHeading = Vector3.Cross(view.right, Vector3.up);
            arcadeGazeTarget = view.position + gazeHeading.normalized * gazeAimDistance;
            arcadeReleasedFsm = fsm;
            arcadeReleasedAt = Time.unscaledTime;
            arcadeReleasePower = skeeMeterPower;
            arcadeReleaseHasSwing = skeePeakSpeed >= 0.30f;
            float flatSwing = Vector3.ProjectOnPlane(skeePeakMovement, Vector3.up).magnitude;
            arcadeReleasePitch = Mathf.Atan2(skeePeakMovement.y, flatSwing) * Mathf.Rad2Deg;
            int cabinet = GetArcadeCalibrationCabinet(fsm);
            if (cabinet >= 0 && arcadeAim[cabinet] != null)
            {
                Vector3 aimDirection = view.forward;
                if (arcadeAim[cabinet].Value == ArcadeAimMode.Controller &&
                    TryGetTrackedActionAim(out Ray handAim))
                {
                    aimDirection = handAim.direction;
                    Vector3 handHeading = Vector3.ProjectOnPlane(aimDirection, Vector3.up);
                    if (handHeading.sqrMagnitude >= 0.0001f)
                        arcadeGazeTarget = arcadeReleasePosition + handHeading.normalized * gazeAimDistance;
                }
                if (arcadeAim[cabinet].Value != ArcadeAimMode.HorizontalGaze && !IsSkeeMachine(fsm))
                {
                    arcadeReleaseHasSwing = true;
                    arcadeReleasePitch = Mathf.Asin(Mathf.Clamp(aimDirection.y, -1f, 1f)) * Mathf.Rad2Deg;
                }
            }
            arcadeHeldFsm = null;
        }

        private static bool PollButtonDrivenThrow(RewiredPlayerGetButton __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.CanUseMotionInput || __instance.State?.Name != "Idle" ||
                __instance.actionName?.Value != "Interact" || __instance.isTrueEvent?.Name != "Button Down")
                return true;

            if (IsSkeeMachine(__instance.Fsm))
            {
                // Leave the actual button check and Idle -> charge transition to the game.
                if (owner.readySkeeFsm != __instance.Fsm && owner.skeeSwingEnabled)
                    MelonLogger.Msg("Arcade Test C: Skee-Ball ready pose, action hand " +
                        (owner.DominantHandIndex == 0 ? "Left" : "Right"));
                owner.readySkeeFsm = __instance.Fsm;
                owner.readySkeeFrame = Time.frameCount;
                return true;
            }

            if (!(IsIcebergBounce(__instance.Fsm) || owner.IsDownABot(__instance.Fsm)) || !ReInput.isReady ||
                !owner.HasActiveMap(ReInput.players.GetPlayer(0), "Interact"))
                return true;

            owner.SampleMotionInput();
            if (!owner.rightMotionArmed || ((owner.motionHeld | owner.motionReleased) & ArcadeInteract) == 0 ||
                !owner.TrySampleArcadeSwing(__instance.Fsm))
                return true;

            owner.TrackArcadeThrow(__instance.Fsm);
            if ((owner.motionReleased & ArcadeInteract) != 0)
            {
                owner.TrackArcadeRelease(__instance.Fsm);
                __instance.Fsm.Event(__instance.isTrueEvent);
            }
            return false;
        }

        private static bool LaunchTrackedArcadeBall(AddForce __instance)
        {
            var owner = motionOwner;
            if (owner == null || owner.arcadeReleasedFsm == null || !owner.CanUseMotionInput || owner.arcadeReleasedFsm != __instance.Fsm ||
                __instance.State?.Name != "Throw IT" || Time.unscaledTime - owner.arcadeReleasedAt > 1f)
                return true;
            bool dart = IsBalloonTime(__instance.Fsm);
            var spawned = __instance.Fsm.Variables.FindFsmGameObject(GetArcadeProjectileVariable(__instance.Fsm))?.Value;
            if (spawned == null || __instance.Fsm.GetOwnerDefaultTarget(__instance.gameObject) != spawned ||
                !spawned.TryGetComponent(out Rigidbody ball) || ball.isKinematic ||
                (__instance.space == Space.World && !__instance.atPosition.IsNone))
                return true;

            Vector3 force = __instance.vector.IsNone ? Vector3.zero : __instance.vector.Value;
            if (!__instance.x.IsNone) force.x = __instance.x.Value;
            if (!__instance.y.IsNone) force.y = __instance.y.Value;
            if (!__instance.z.IsNone) force.z = __instance.z.Value;
            if (__instance.space == Space.Self) force = ball.transform.TransformDirection(force);
            if (force.sqrMagnitude < 0.0001f)
                return true;

            bool skee = IsSkeeMachine(__instance.Fsm);
            float pitch = owner.arcadeReleaseHasSwing ? owner.arcadeReleasePitch :
                (skee ? 0f : Mathf.Asin(force.normalized.y) * Mathf.Rad2Deg);
            // Put Skee-Ball onto the lane, with a shallow downward release.
            pitch = VrArcadeMath.ReleasePitch(pitch, skee);
            float radians = pitch * Mathf.Deg2Rad;
            float strength = force.magnitude;
            if (IsIcebergBounce(__instance.Fsm) || owner.IsDownABot(__instance.Fsm))
                strength *= Mathf.Lerp(0.45f, 1f, owner.arcadeReleasePower);
            int cabinet = owner.GetArcadeCalibrationCabinet(__instance.Fsm);
            if (cabinet >= 0 && cabinet != SuperHoopsCalibration && owner.arcadeTuning[cabinet, 3] != null)
                strength *= Mathf.Clamp(owner.arcadeTuning[cabinet, 3].Value, 0.5f, 1.5f);
            Vector3 origin = skee ? GetSkeeRollOrigin(__instance.Fsm, ball, owner.arcadeGazeTarget) :
                owner.arcadeReleasePosition;
            Vector3 heading = Vector3.ProjectOnPlane(owner.arcadeGazeTarget - origin, Vector3.up).normalized;
            force = (heading * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians)) * strength;

            ball.position = origin;
            if (dart && force.sqrMagnitude > 0.0001f)
                ball.rotation = Quaternion.LookRotation(force);
            ball.AddForce(force, __instance.forceMode);
            owner.arcadeReleasedFsm = null;
            owner.ResetSkeeBallMotion();
            MelonLogger.Msg($"Arcade throw: {spawned.name}, pitch={pitch:F1}, force={strength:F2}");
            return false;
        }

        private static Vector3 GetSkeeRollOrigin(Fsm fsm, Rigidbody ball, Vector3 gazeTarget)
        {
            Transform release = fsm.GameObject.transform.Find("Ball Release POS");
            Vector3 stockOrigin = release != null ? release.position : ball.position;
            var sphere = ball.GetComponentInChildren<SphereCollider>();
            if (sphere == null)
                return stockOrigin;

            Vector3 heading = Vector3.ProjectOnPlane(gazeTarget - stockOrigin, Vector3.up).normalized;
            Vector3 probe = stockOrigin + heading * 0.20f;
            float radius = Mathf.Max(sphere.bounds.extents.x, sphere.bounds.extents.y, sphere.bounds.extents.z);
            if (radius <= 0f)
                return stockOrigin;

            float closestLane = float.PositiveInfinity;
            Vector3 origin = stockOrigin;
            foreach (RaycastHit hit in Physics.RaycastAll(probe + Vector3.up * 0.35f, Vector3.down,
                0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                string surface = hit.collider.name;
                bool isLane = surface == "SkeeBall_Cabinet" || surface == "COLLIDERS_Skeeball Base" ||
                    surface == "_ALL 4  Combined Mesh [COLLIDERS]";
                if (!isLane || hit.normal.y < 0.9f || hit.distance >= closestLane)
                    continue;
                closestLane = hit.distance;
                origin = hit.point + Vector3.up * (radius + 0.012f);
            }
            return origin;
        }

        private void BeginArcadeBallVisual()
        {
            if (CanPreviewArcadeCalibration &&
                TryGetArcadeBallPose(arcadePrefabFsm, out Vector3 previewPosition, out Quaternion previewRotation))
            {
                HideStockArcadeBall();
                arcadeBallVisual.transform.SetPositionAndRotation(previewPosition, previewRotation);
                arcadeBallRenderer.enabled = true;
                return;
            }
            if (!CanUseMotionInput)
                return;
            if (readyDartFsm != null && readyDartRenderer != null && readyDartRenderer.enabled &&
                readyDartRenderer.gameObject.activeInHierarchy &&
                Time.unscaledTime - readyDartSeenAt < 0.25f)
                TrackArcadeThrow(readyDartFsm);
            Fsm displayFsm = HasReadySkeeBall ? readySkeeFsm :
                (Time.unscaledTime - arcadeHeldAt < 0.2f ? arcadeHeldFsm : null);
            if (displayFsm == null)
            {
                if (arcadeBallRenderer != null && arcadePrefabFsm?.GameObject?.activeInHierarchy == true &&
                    (Time.unscaledTime - arcadeReleasedAt < 0.3f && arcadeReleasedAt > 0f ||
                     HasStockTossBallOnDisplay(arcadePrefabFsm)))
                    HideStockArcadeBall();
                return;
            }
            if (!TryGetArcadeBallPose(displayFsm, out Vector3 position, out Quaternion rotation))
                return;
            if (arcadePrefabFsm != displayFsm)
            {
                arcadePrefabFsm = displayFsm;
                if (arcadeBallVisual != null)
                    UnityEngine.Object.Destroy(arcadeBallVisual);
                arcadeBallVisual = null;
                arcadeBallRenderer = null;
                arcadeStockBallActions.Clear();
                stockTossBall = FindStockTossBall(displayFsm);
                foreach (var state in displayFsm.States)
                {
                    foreach (var action in state.Actions)
                    {
                        if ((action is SetProperty &&
                             (action.Name == "Set Property Hand BALL" || action.Name == "Set Property Hand Throwing BALL" ||
                              (IsBalloonTime(displayFsm) && action.Name == "Set Property DART MESH") ||
                              action.Name == "Set Property FAKE BALL HAND POS" || action.Name == "Set Property FAKE BALL POS" ||
                              action.Name == "Set Property FAKE BALL ROT")) ||
                            (action is ActivateGameObject &&
                             (action.Name == "Activate Game DISPLAY BALL" ||
                              action.Name == "Activate Game SKEE BALL DISPLAY BALL" ||
                              action.Name == "Activate Game SKEE BALL DISPLAY BALL!" ||
                              action.Name == "Activate Game Object ANIM BALL")))
                            arcadeStockBallActions.Add(action);
                        if (arcadeBallRenderer != null || state.Name != "Throw IT" ||
                            !(action is CreateObject create) || create.storeObject?.Name !=
                            GetArcadeProjectileVariable(displayFsm))
                            continue;
                        var prefab = create.gameObject?.Value;
                        var mesh = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
                        var renderer = mesh != null ? mesh.GetComponent<MeshRenderer>() : null;
                        if (renderer == null)
                            continue;
                        arcadeBallVisual = new GameObject("VR Arcade Held Ball", typeof(MeshFilter), typeof(MeshRenderer));
                        arcadeBallVisual.layer = bodyRenderer != null ? bodyRenderer.gameObject.layer : 0;
                        arcadeBallVisual.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                        arcadeBallRenderer = arcadeBallVisual.GetComponent<MeshRenderer>();
                        arcadeBallRenderer.sharedMaterials = renderer.sharedMaterials;
                        arcadeBallVisual.transform.localScale = mesh.transform.lossyScale;
                    }
                }
            }
            if (arcadeBallRenderer == null)
                return;
            HideStockArcadeBall();
            arcadeBallVisual.transform.SetPositionAndRotation(position, rotation);
            arcadeBallRenderer.enabled = true;
        }

        private bool HasStockTossBallOnDisplay(Fsm fsm)
        {
            string state = fsm.ActiveStateName;
            return (state == "Idle" || state == "Move HAND UP" || state == "FOLLOW THROUGH" ||
                    state == "Build Force and AIM") &&
                (IsIcebergBounce(fsm) || IsJustTossIt(fsm) || IsDownABot(fsm));
        }

        private Transform FindStockTossBall(Fsm fsm)
        {
            string path;
            if (IsBalloonTime(fsm))
                path = "THROW OBJECT CNTRL Starts OFF/DART START POS/Dart";
            else if (IsBasketballShot(fsm))
                path = "THROW OBJECT CNTRL/OBJECT START POS/BALL";
            else if (IsIcebergBounce(fsm))
                path = "THROW OBJECT CNTRL/OBJECT START POS/PING PONG BALL SPOT";
            else if (IsDownABot(fsm))
                path = "THROW OBJECT CNTRL/OBJECT START POS/BALL SPOT HOLDER MESH";
            else if (IsJustTossIt(fsm))
                path = "THROW OBJECT CNTRL/OBJECT START POS/JUST TOSS IT Ball FAKE";
            else
                return null;

            for (Transform parent = fsm.GameObject.transform; parent != null; parent = parent.parent)
            {
                Transform ball = parent.Find(path);
                if (ball != null)
                    return ball;
            }
            return null;
        }

        private static string GetArcadeProjectileVariable(Fsm fsm) =>
            IsBalloonTime(fsm) || IsBasketballShot(fsm) ? "Spawned Throwing Object" : "Spawned Ball";

        private void HideStockArcadeBall()
        {
            if (stockTossBall != null)
            {
                HideVrAccessoryRenderer(stockTossBall.GetComponent<Renderer>());
                HideVrAccessoryRenderer(stockTossBall.Find("Hand_Right/BALL Pick UP")?.GetComponent<Renderer>());
            }
            foreach (FsmStateAction action in arcadeStockBallActions)
            {
                if (action is SetProperty property)
                {
                    var propertyTarget = property.targetProperty?.TargetObject?.Value;
                    if (propertyTarget is Renderer stockRenderer)
                        HideVrAccessoryRenderer(stockRenderer);
                    else if (property.Name.StartsWith("Set Property FAKE BALL ", StringComparison.Ordinal))
                        HideArcadeBallObject(propertyTarget as GameObject ?? (propertyTarget as Transform)?.gameObject);
                    continue;
                }
                var activation = (ActivateGameObject)action;
                HideArcadeBallObject(arcadePrefabFsm.GetOwnerDefaultTarget(activation.gameObject));
            }
        }

        private void HideArcadeBallObject(GameObject target)
        {
            if (target == null || target == arcadePrefabFsm.GameObject ||
                target == arcadePrefabFsm.Variables.FindFsmGameObject(GetArcadeProjectileVariable(arcadePrefabFsm))?.Value)
                return;
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
                HideVrAccessoryRenderer(renderer);
        }

        private void ResetArcadeThrow()
        {
            RestoreArcadeTool();
            readyDartFsm = null;
            readyDartRenderer = null;
            activeDuckPoolControls = null;
            arcadeHeldFsm = arcadeReleasedFsm = arcadePrefabFsm = downABotCheckedFsm = null;
            arcadeReleasedAt = 0f;
            lastTrackedPaddleAt = float.NegativeInfinity;
            arcadeStockBallActions.Clear();
            stockTossBall = null;
            readySkeeFsm = null;
            readySkeeFrame = -2;
            skeeGripFsm = null;
            if (arcadeBallVisual != null)
                UnityEngine.Object.Destroy(arcadeBallVisual);
            arcadeBallVisual = null;
            arcadeBallRenderer = null;
        }

        private void EndArcadeBallVisual()
        {
            if (arcadeBallRenderer != null)
                arcadeBallRenderer.enabled = false;
        }
    }
}
