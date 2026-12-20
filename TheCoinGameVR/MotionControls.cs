using System;
using System.Collections.Generic;
using System.Reflection.Emit;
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
        private const int OpenXrFocused = 5;
        private const int WorldInteract = 1;
        private const int ArcadeInteract = 2;
        private const int Pickup = 4;
        private const int Card = 8;
        private const int RightStickClick = 16;
        private const int UiSubmit = 32;
        private const int UiCancel = 64;
        private const int ExitMachine = 128;
        private const int MenuMode = 256;
        private const int LeftStickClick = 512;
        private const int WatchToggle = 1024;
        private const int WatchNext = 2048;
        private const int WatchPrevious = 4096;
        private const int Run = 8192;
        private const int Brake = 16384;
        private const int Throttle = 32768;
        private const int MachineLeft = 65536;
        private const int MachineRight = 131072;
        private const int MachineNudge = 262144;
        private const int ConsumeItem = 524288;
        private readonly MotionStickGesture motionStickGesture = new MotionStickGesture();
        private readonly MotionControlGate motionControlGate = new MotionControlGate();
        private float leftTriggerValue, rightTriggerValue;
        private const int TriggerButtons = WorldInteract | ArcadeInteract;

        private static TheCoinGameVRMod motionOwner;
        private HarmonyLib.Harmony motionPatches;
        private readonly List<ActionElementMap> activeMotionMaps = new List<ActionElementMap>();
        private int motionFrame = -1;
        private int cardRayLogFrame = -1;
        private int ticketPickupRayFrame = -1;
        private int pickupRayLogFrame = -1;
        private int motionHeld, motionPressed, motionReleased;
        private bool rightMotionArmed;
        private bool rightTriggerHeld, physicalTriggerClaimed;
        private bool physicalGrabEnabled = true;
        private Fsm prizeCursorFsm;
        private int worldButtonLogFrame = -1;
        private int grabCandidateFrame = -1;
        private Collider grabCandidate;
        private readonly RaycastHit[] propGrabHits = new RaycastHit[32];
        private Rigidbody heldProp;
        private Vector3 heldPropLocalPoint;
        private float heldGrabDistance;
        private Vector2 moveStick, lookStick;
        private Vector2Int menuDirection, previousMenuDirection;
        private bool seatedAimEnabled;
        private bool handAimEnabled = true;
        private bool cursorRayPatched;
        private Quaternion motionTrackingRotation;
        private Vector3 motionTrackingOrigin;
        private Camera motionTrackingCamera;
        private FsmBool gamePaused;
        private float seatedPitch;

        private bool CanSampleControllers =>
            !motionInteropFailed && vrMasterWanted && sessionStarted && trackingEnabled &&
            !pendingSceneRebuild && lastSessionState == OpenXrFocused;

        private bool CanReadMotionInput => MotionInputSelected && CanSampleControllers;
        private bool CanReadSettingsOrMotion => CanSampleControllers &&
            MotionSettingsChord.AllowInput(MotionInputSelected, vrSettingsOpen);

        private bool CanUseMotionInput =>
            CanReadMotionInput && currentPoseValid && referencePoseValid &&
            !useMenuCamera && playerCamera != null && playerCamera.isActiveAndEnabled &&
            playerRoot != null && playerRoot.gameObject.activeInHierarchy &&
            !IsGamePaused && !IsVrWatchOpen && !vrSettingsOpen;

        private bool IsGamePaused => Time.timeScale == 0f ||
            (gamePaused ?? (gamePaused = FsmVariables.GlobalVariables?.FindFsmBool("GAME IsPaused")))?.Value == true;

        private bool IsMenuNavigationContext =>
            useMenuCamera || IsGamePaused || IsVrWatchOpen ||
            (Cursor.visible && Cursor.lockState != CursorLockMode.Locked);

        private Quaternion SeatedPitchRotation =>
            CanReadMotionInput && seatedAimEnabled && !useMenuCamera
                ? Quaternion.AngleAxis(seatedPitch, Vector3.right)
                : Quaternion.identity;

        private void InstallMotionInput()
        {
            motionPatches = new HarmonyLib.Harmony("TheCoinGameVR.MotionTest02");
            try
            {
                PatchMotionQuery(nameof(Player.GetAxis), nameof(MotionAxis));
                PatchMotionQuery(nameof(Player.GetAxisRaw), nameof(MotionAxis));
                PatchMotionQuery(nameof(Player.GetButton), nameof(MotionButtonHeld));
                PatchMotionQuery(nameof(Player.GetButtonDown), nameof(MotionButtonDown));
                PatchMotionQuery(nameof(Player.GetButtonUp), nameof(MotionButtonUp));
                PatchMotionQuery(nameof(Player.GetAxis), nameof(MotionAxisById), typeof(int));
                PatchMotionQuery(nameof(Player.GetAxisRaw), nameof(MotionAxisById), typeof(int));
                PatchMotionQuery(nameof(Player.GetButtonUp), nameof(MotionUpById), typeof(int));
                PatchMotionQuery(nameof(Player.GetButton), nameof(MotionHeldById), typeof(int));
                PatchMotionQuery(nameof(Player.GetButtonDown), nameof(MotionDownById), typeof(int));
                PatchMotionQuery(nameof(Player.GetNegativeButtonDown), nameof(MotionUiNegativeDownById), typeof(int));
                var uiModule = AccessTools.TypeByName("Rewired.Integration.UnityUI.RewiredStandaloneInputModule");
                var moveVector = AccessTools.Method(uiModule, "GetRawMoveVector");
                if (moveVector != null)
                    motionPatches.Patch(moveVector, postfix: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(MotionMenuMove)));
                motionOwner = this;
                MelonLogger.Msg("MOTION 0.4.3: Hand-directed prop grabbing enabled. F7 toggles it.");
            }
            catch (Exception ex)
            {
                RemoveMotionInput();
                MelonLogger.Warning("MOTION 0.2: Rewired hooks unavailable: " + ex);
            }

            try
            {
                if (motionOwner == this)
                {
                    motionPatches.Patch(AccessTools.Method(typeof(Raycast), "DoRaycast"),
                        transpiler: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(PatchWorldCursorRay)));
                    cursorRayPatched = true;
                    MelonLogger.Msg("Dominant-hand world aim enabled. F8 explicitly switches hand/head aim.");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("MOTION 0.3: World cursor hook unavailable: " + ex.Message);
            }
            InstallSkeeBallMotion();
            InstallSuperHoopsMotion();
            InstallArcadeThrow();
            InstallCoinPusherButton();
            InstallAirHockeyAim();
            InstallStockHandDrag();
            InstallArcadeToolTracking();
            InstallVrLeaderboardGate();
        }

        private void InstallVrLeaderboardGate()
        {
            if (motionOwner != this)
                return;
            try
            {
                PatchSkeeAction(typeof(BoolAnyTrue), nameof(BoolAnyTrue.OnEnter),
                    nameof(RequireKeyboardForLeaderboard), true);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("VR leaderboard opening hook unavailable: " + ex.Message);
            }
        }

        private static bool RequireKeyboardForLeaderboard(BoolAnyTrue __instance)
        {
            var owner = motionOwner;
            if (owner == null || !owner.CanReadMotionInput || owner.useMenuCamera ||
                __instance.Fsm?.Name != "Leaderboard CNTRLR FSM" ||
                __instance.State?.Name != "CheckInMenu" ||
                __instance.sendEvent?.Name != "DontShowLeaderboard")
                return true;

            if (owner.WasLeaderboardKeyReleased())
                return true;

            __instance.Fsm.Event(__instance.sendEvent);
            __instance.Finish();
            return false;
        }

        private bool WasLeaderboardKeyReleased()
        {
            const string action = "ToggleLeaderboards";
            if (!ReInput.isReady)
                return false;
            Player player = ReInput.players.GetPlayer(0);
            if (player == null)
                return false;

            try
            {
                player.controllers.maps.GetElementMapsWithAction(action, true, activeMotionMaps);
                foreach (ActionElementMap map in activeMotionMaps)
                {
                    if (map.controllerMap is KeyboardMap && map.keyCode != KeyCode.None &&
                        Input.GetKeyUp(map.keyCode))
                        return true;
                }
                return false;
            }
            finally
            {
                activeMotionMaps.Clear();
            }
        }

        private void PatchMotionQuery(string query, string postfix, Type argumentType = null)
        {
            var target = AccessTools.Method(typeof(Player), query, new[] { argumentType ?? typeof(string) });
            if (target == null)
                throw new MissingMethodException(typeof(Player).FullName, query);
            motionPatches.Patch(target, postfix: new HarmonyMethod(typeof(TheCoinGameVRMod), postfix));
        }

        private void RemoveMotionInput()
        {
            motionOwner = null;
            ReleasePhysicalGrab();
            cursorRayPatched = false;
            motionPatches?.UnpatchSelf();
            motionPatches = null;
        }

        private static Vector2 ApplyStickDeadZone(MotionSample sample)
        {
            const float deadZone = 0.20f;
            var stick = new Vector2(sample.sx, sample.sy);
            float magnitude = stick.magnitude;
            return magnitude > deadZone
                ? stick * (Mathf.InverseLerp(deadZone, 1f, magnitude) / magnitude)
                : Vector2.zero;
        }

        private void SampleMotionInput()
        {
            if (motionFrame == Time.frameCount)
                return;
            motionFrame = Time.frameCount;
            int nextHeld = 0;
            bool triggerSampled = false;
            moveStick = lookStick = Vector2.zero;
            leftTriggerValue = rightTriggerValue = 0f;
            try
            {
                if (CanReadSettingsOrMotion && TryReadArmedMotionSamples(out MotionSample left, out MotionSample right))
                {
                    if (vrSettingsOpen)
                    {
                        // Only the menu may consume these samples, including in Classic.
                        moveStick = ApplyStickDeadZone(left);
                        if ((right.buttons & 1) != 0) nextHeld |= UiSubmit;
                        if ((right.buttons & 2) != 0) nextHeld |= UiCancel;
                        if (right.trigger >= ((motionHeld & TriggerButtons) != 0 ? 0.28f : 0.50f))
                            nextHeld |= TriggerButtons;
                        triggerSampled = true;
                    }
                    else if (left.gripValid == 1)
                    {
                        moveStick = ApplyStickDeadZone(left);
                        leftTriggerValue = Mathf.Clamp01(left.trigger);
                        if (leftTriggerValue >= ((motionHeld & Brake) != 0 ? 0.28f : 0.50f))
                            nextHeld |= Brake | Run;
                        if ((left.buttons & 1) != 0)
                            nextHeld |= Card | MachineNudge;
                        if ((left.buttons & 2) != 0)
                            nextHeld |= MenuMode;
                        if ((left.buttons & 4) != 0)
                            nextHeld |= LeftStickClick;
                        if (left.squeeze >= ((motionHeld & WatchToggle) != 0 ? 0.36f : 0.65f))
                            nextHeld |= WatchToggle | MachineLeft;
                    }

                    if (!vrSettingsOpen && right.gripValid == 1)
                    {
                        lookStick = ApplyStickDeadZone(right);
                        if (IsVrWatchOpen)
                        {
                            if (lookStick.x >= ((motionHeld & WatchNext) != 0 ? 0.30f : 0.58f))
                                nextHeld |= WatchNext;
                            if (lookStick.x <= ((motionHeld & WatchPrevious) != 0 ? -0.30f : -0.58f))
                                nextHeld |= WatchPrevious;
                        }
                        bool trigger = right.trigger >= (rightTriggerHeld ? 0.28f : 0.50f);
                        bool grip = right.squeeze >= ((motionHeld & Pickup) != 0 ? 0.40f : 0.65f);
                        rightMotionArmed |= !trigger && !grip && right.buttons == 0;
                        if (rightMotionArmed)
                        {
                            rightTriggerValue = Mathf.Clamp01(right.trigger);
                            if (trigger)
                                nextHeld |= Throttle;
                            triggerSampled = true;
                            if (UpdatePhysicalGrabTrigger(trigger))
                                nextHeld |= TriggerButtons;
                            if (grip) nextHeld |= Pickup | MachineRight;
                            if ((right.buttons & 4) != 0) nextHeld |= RightStickClick;
                            if ((right.buttons & 1) != 0) nextHeld |= UiSubmit;
                            if ((right.buttons & 2) != 0) nextHeld |= UiCancel | ExitMachine;
                        }
                    }
                    else
                    {
                        rightMotionArmed = false;
                    }
                }
                else
                {
                    if (!vrSettingsOpen) QueueMotionHandoffRelease(motionHeld);
                    motionControlGate.Reset();
                    rightMotionArmed = false;
                }
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                if (!vrSettingsOpen) QueueMotionHandoffRelease(motionHeld);
                motionControlGate.Reset();
                rightMotionArmed = false;
                motionInteropFailed = true;
                MelonLogger.Warning("MOTION 0.2: OpenXR controller export unavailable: " + ex.Message);
            }

            if (!triggerSampled && !vrSettingsOpen)
            {
                // Tracking loss can look like a button-up event. Cancel pending throws
                // before the release reaches game actions, including a lost support hand.
                if (rightTriggerHeld || arcadeHeldFsm != null || arcadeReleasedFsm != null)
                {
                    ResetSkeeBallMotion();
                    ResetArcadeThrow();
                    hoopsReleaseFsm = null;
                }
                ReleasePhysicalGrab();
                rightTriggerHeld = physicalTriggerClaimed = false;
            }

            previousMenuDirection = menuDirection;
            menuDirection = new Vector2Int(MenuDirection(moveStick.x), MenuDirection(moveStick.y));
            // A single dominant-stick release uses an inventory item. Waiting
            // for release lets the two-stick settings chord suppress this action.
            if (motionStickGesture.UseItem((nextHeld & LeftStickClick) != 0, (nextHeld & RightStickClick) != 0,
                CanUseMotionInput && rightMotionArmed))
                nextHeld |= ConsumeItem;
            motionPressed = nextHeld & ~motionHeld;
            motionReleased = motionHeld & ~nextHeld;
            motionHeld = nextHeld;
        }

        private static bool IsNeutralMotionSample(MotionSample sample)
        {
            return sample.sx * sample.sx + sample.sy * sample.sy <= 0.04f &&
                sample.trigger < 0.28f && sample.squeeze < 0.36f && sample.buttons == 0;
        }

        private bool TryReadArmedMotionSamples(out MotionSample support, out MotionSample dominant)
        {
            bool gotSupport = TCGVR_GetMotionSample(BindingSupportHandIndex, out support) == 1;
            bool gotDominant = TCGVR_GetMotionSample(BindingActionHandIndex, out dominant) == 1;
            bool tracked = gotSupport && gotDominant && support.gripValid == 1 && support.aimValid == 1 &&
                dominant.gripValid == 1 && dominant.aimValid == 1;
            bool neutral = IsNeutralMotionSample(support) && IsNeutralMotionSample(dominant);
            return motionControlGate.Allow(tracked, neutral);
        }

        private bool UpdatePhysicalGrabTrigger(bool trigger)
        {
            if (trigger && !rightTriggerHeld)
                physicalTriggerClaimed = TryStartPhysicalGrab();
            rightTriggerHeld = trigger;
            if (!trigger)
            {
                ReleasePhysicalGrab();
                physicalTriggerClaimed = false;
            }
            return trigger && !physicalTriggerClaimed;
        }

        private bool TryStartPhysicalGrab()
        {
            const float handReach = 1.65f;
            if (!physicalGrabEnabled || !TryGetActionHandAim(out Ray ray))
                return false;

            Collider candidate = Time.frameCount - grabCandidateFrame <= 2 ? grabCandidate : null;
            RaycastHit hit;
            if (TryFindTestProp(ray, handReach, out RaycastHit visible, out hit))
            {
                candidate = hit.collider;
            }
            else if (candidate == null || visible.collider != candidate ||
                !candidate.Raycast(ray, out hit, handReach))
            {
                MelonLogger.Msg("MOTION 0.4.3: No hand grab, aim hit " +
                    (visible.collider != null ? visible.collider.name : "<none>"));
                return false;
            }

            Rigidbody body = candidate.attachedRigidbody;
            if (body == null || body.isKinematic || body == playerRigidbody ||
                body.mass > 8f || body.GetComponent<Joint>() != null ||
                body.transform.IsChildOf(playerRoot) || IsTicket(hit.transform))
            {
                MelonLogger.Msg("MOTION 0.4.3: Stock interaction kept for " + candidate.name +
                    ", rigidbody=" + (body != null ? body.name : "<none>") +
                    ", kinematic=" + (body != null && body.isKinematic));
                return false;
            }

            heldProp = body;
            heldPropLocalPoint = body.transform.InverseTransformPoint(hit.point);
            heldGrabDistance = 0.12f;
            MelonLogger.Msg("MOTION 0.4.3: Grabbed " + body.name + " at " + heldGrabDistance.ToString("F2") + "m");
            return true;
        }

        private bool TryFindTestProp(Ray ray, float reach, out RaycastHit visible, out RaycastHit selected)
        {
            Physics.Raycast(ray, out visible, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            selected = visible;
            if (IsTestProp(visible.collider))
                return true;

            int hits = Physics.SphereCastNonAlloc(ray, 0.11f, propGrabHits, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = visible.collider != null ? visible.distance + 0.11f : reach;
            selected = default(RaycastHit);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = propGrabHits[i];
                if (hit.distance >= nearest || !IsTestProp(hit.collider))
                    continue;

                Vector3 toContact = hit.point - ray.origin;
                if (Physics.Raycast(ray.origin, toContact.normalized, out RaycastHit obstruction,
                    toContact.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    obstruction.rigidbody != hit.rigidbody)
                    continue;
                nearest = hit.distance;
                selected = hit;
            }
            return selected.collider != null;
        }

        private static bool IsTestProp(Collider target)
        {
            return target != null && target.attachedRigidbody != null &&
                (IsTestPropName(target.name) || IsTestPropName(target.attachedRigidbody.name));
        }

        private static bool IsTestPropName(string name)
        {
            return name.StartsWith("GLOWSTICK_", StringComparison.OrdinalIgnoreCase) ||
                name.IndexOf("BEACH BALL", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("BEACHBALL", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public override void OnFixedUpdate()
        {
            if (heldProp == null)
                return;
            SampleMotionInput();
            if (heldProp == null)
                return;
            if (heldProp.isKinematic || !TryGetActionHandAim(out Ray ray))
            {
                ReleasePhysicalGrab();
                return;
            }

            Vector3 point = heldProp.transform.TransformPoint(heldPropLocalPoint);
            Vector3 target = ray.GetPoint(heldGrabDistance);
            Vector3 error = target - point;
            if (error.sqrMagnitude > 4f)
            {
                ReleasePhysicalGrab();
                return;
            }

            Vector3 velocity = Vector3.ClampMagnitude(error * 16f, 8f);
            Vector3 correction = (velocity - heldProp.GetPointVelocity(point)) * 25f;
            if (heldProp.useGravity)
                correction -= Physics.gravity;
            // A force at the contact point preserves physics and lets the prop retain
            // its own momentum on release without assigning a throw velocity.
            heldProp.AddForceAtPosition(Vector3.ClampMagnitude(correction, 70f) * heldProp.mass,
                point, ForceMode.Force);
        }

        private void ReleasePhysicalGrab()
        {
            if (heldProp != null)
                MelonLogger.Msg("MOTION 0.4: Released " + heldProp.name);
            heldProp = null;
        }

        private static int MenuDirection(float axis)
        {
            return Mathf.Abs(axis) < 0.5f ? 0 : axis > 0f ? 1 : -1;
        }

        private static bool IsTicket(Transform target)
        {
            return target != null && (LayerMask.LayerToName(target.gameObject.layer) == "TICKET" ||
                target.name.StartsWith("Ticket Pile", StringComparison.OrdinalIgnoreCase) ||
                target.name.StartsWith("TICKET_PILE_", StringComparison.OrdinalIgnoreCase) ||
                target.name.StartsWith("TicketRoll", StringComparison.OrdinalIgnoreCase));
        }

        private Quaternion GetMotionTrackingToWorld()
        {
            return playerCamera.transform.rotation * Quaternion.Inverse(currentHeadRotation);
        }

        private void CaptureMotionTrackingOrigin()
        {
            motionTrackingRotation = GetMotionTrackingToWorld();
            motionTrackingOrigin = playerCamera.transform.position - motionTrackingRotation * currentHeadPosition;
            motionTrackingCamera = playerCamera;
        }

        private bool TryGetActionHandAim(out Ray ray)
        {
            if (!cursorRayPatched || !handAimEnabled || !CanUseMotionInput)
            {
                ray = default(Ray);
                return false;
            }
            return TryGetTrackedActionAim(out ray);
        }

        private bool TryGetTrackedActionAim(out Ray ray)
        {
            return TryGetTrackedAim(DominantHandIndex, out ray);
        }

        private bool TryGetTrackedAim(int hand, out Ray ray)
        {
            ray = default(Ray);
            if (!CanReadSettingsOrMotion || motionTrackingCamera != playerCamera || playerCamera == null ||
                TCGVR_GetMotionSample(hand, out MotionSample sample) != 1 || sample.aimValid != 1)
                return false;

            Vector3 position = new Vector3(sample.ax, sample.ay, -sample.az);
            Quaternion aim = new Quaternion(-sample.arx, -sample.ary, sample.arz, sample.arw);
            ray = new Ray(motionTrackingOrigin + motionTrackingRotation * position,
                motionTrackingRotation * aim * Vector3.forward);
            return true;
        }

        private Ray GetWorldCursorAim()
        {
            return TryGetActionHandAim(out Ray ray)
                ? ray : new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        }

        private static IEnumerable<CodeInstruction> PatchWorldCursorRay(IEnumerable<CodeInstruction> instructions)
        {
            var raycast = AccessTools.Method(typeof(Physics), nameof(Physics.Raycast), new[]
            {
                typeof(Vector3), typeof(Vector3), typeof(RaycastHit).MakeByRefType(),
                typeof(float), typeof(int)
            });
            var replacement = AccessTools.Method(typeof(TheCoinGameVRMod), nameof(WorldCursorRay));
            bool replaced = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(raycast))
                {
                    var action = new CodeInstruction(OpCodes.Ldarg_0);
                    action.labels.AddRange(instruction.labels);
                    action.blocks.AddRange(instruction.blocks);
                    yield return action;
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                    replaced = true;
                }
                else
                {
                    yield return instruction;
                }
            }
            if (!replaced)
                throw new MissingMethodException("PlayMaker cursor Physics.Raycast overload");
        }

        private static bool WorldCursorRay(Vector3 origin, Vector3 direction, out RaycastHit hit,
            float distance, int layerMask, Raycast action)
        {
            var owner = motionOwner;
            if (owner != null && owner.CanUseMotionInput && owner.TryGetWaterRaceRay(action, out Ray waterRay))
                return Physics.Raycast(waterRay.origin, waterRay.direction, out hit, distance, layerMask);
            if (owner != null && owner.CanUseMotionInput && (IsPlayerPhaserRay(action) || IsArcadeGalleryRay(action)) &&
                owner.TryGetTrackedActionAim(out Ray phaserRay))
                return Physics.Raycast(phaserRay.GetPoint(0.06f), phaserRay.direction, out hit, distance, layerMask);

            if (owner == null || !owner.CanUseMotionInput ||
                action.Fsm?.Name != "Cursor Controller FSM")
                return Physics.Raycast(origin, direction, out hit, distance, layerMask);

            bool hover = action.storeHitObject?.Name == "GO Currently Hovered";
            string state = action.State?.Name;
            bool hitCheck = action.storeDidHit?.Name == "Did Raycast Hit";
            bool buttonCheck = hitCheck && state == "Button Pushed";
            bool cardCheck = hitCheck && (state == "Card IN" || state == "Card OUT");
            bool prizeCheck = hitCheck && (state == "Show Prize Menu" || state == "World UI Bonus");
            bool pickupCheck = hitCheck && (state == "Show Grab Hand" || state == "Show USE hand") &&
                action.Name?.TrimEnd() != "Raycast Cart Handle BREAKS ALL";
            if (!hover && !buttonCheck && !cardCheck && !pickupCheck && !prizeCheck)
                return Physics.Raycast(origin, direction, out hit, distance, layerMask);

            bool handAim = owner.TryGetActionHandAim(out Ray ray);
            Vector3 aimOrigin = handAim ? ray.origin : origin;
            Vector3 aimDirection = handAim ? ray.direction : direction;
            // The extra cast length accounts for the controller's offset from the stock
            // origin. The accepted hit still has to be inside the stock reach.
            float castDistance = handAim ? distance + Vector3.Distance(origin, aimOrigin) : distance;
            bool found = Physics.Raycast(aimOrigin, aimDirection, out hit, castDistance, layerMask);
            if (handAim && found && Vector3.Distance(origin, hit.point) > distance)
            {
                hit = default(RaycastHit);
                found = false;
            }
            if (cardCheck)
            {
                owner.LogCardReaderRelease(state, handAim, found ? hit.collider : null);
                if (found)
                    owner.RememberCoinPusherReader(hit);
            }
            if (prizeCheck)
                owner.prizeCursorFsm = action.Fsm;
            if (buttonCheck || prizeCheck)
                owner.LogWorldButton(state, handAim, found ? hit.collider : null);
            // The cursor FSM uses the hit collider's object and its layer directly.
            // Accept a ticket at the front of the visible aim ray within normal reach.
            if ((hover || pickupCheck) && !IsTicket(hit.transform) &&
                owner.TryGetVrCursorSurfaceHit(out RaycastHit candidate) &&
                IsTicket(candidate.collider.transform) &&
                Vector3.Distance(origin, candidate.point) <= distance &&
                (!found || hit.distance + 0.12f >= Vector3.Distance(aimOrigin, candidate.point)))
            {
                hit = candidate;
                found = true;
            }
            if (pickupCheck)
            {
                owner.grabCandidate = handAim && found && !IsTicket(hit.transform) ? hit.collider : null;
                owner.grabCandidateFrame = Time.frameCount;
                owner.RecordPickupRay(handAim, found ? hit.collider : null);
            }
            return found;
        }

        private void LogWorldButton(string state, bool handAim, Collider target)
        {
            SampleMotionInput();
            if ((motionPressed & TriggerButtons) == 0 || worldButtonLogFrame == Time.frameCount)
                return;
            worldButtonLogFrame = Time.frameCount;
            MelonLogger.Msg("MOTION 0.4.1: " + state + ", aim=" + (handAim ? "hand" : "head") +
                ", hit=" + (target != null ? target.name : "<none>"));
        }

        private void RecordPickupRay(bool handAim, Collider target)
        {
            ticketPickupRayFrame = target != null && IsTicket(target.transform) ? Time.frameCount : -1;
            SampleMotionInput();
            if ((motionPressed & Pickup) == 0 || pickupRayLogFrame == Time.frameCount)
                return;

            pickupRayLogFrame = Time.frameCount;
            var player = ReInput.isReady ? ReInput.players.GetPlayer(0) : null;
            MelonLogger.Msg("MOTION 0.3.3: Pickup grip, aim=" + (handAim ? "hand" : "head") +
                ", hit=" + (target != null ? target.name : "<none>") +
                ", pickup map=" + HasActiveMap(player, "PickUpItem"));
        }

        private void LogCardReaderRelease(string state, bool handAim, Collider target)
        {
            SampleMotionInput();
            if ((motionReleased & TriggerButtons) == 0 || cardRayLogFrame == Time.frameCount)
                return;

            cardRayLogFrame = Time.frameCount;
            var player = ReInput.isReady ? ReInput.players.GetPlayer(0) : null;
            MelonLogger.Msg("MOTION 0.3.2: Card reader release, state=" + state +
                ", aim=" + (handAim ? "hand" : "head") +
                ", hit=" + (target != null ? target.name : "<none>") +
                ", world map=" + HasActiveMap(player, "InteractWorld") +
                ", machine map=" + HasActiveMap(player, "Interact"));
        }

        private void UpdateSeatedAim()
        {
            SampleMotionInput();
            UpdateVrComfortControls();
            UpdateVrTurnSettings();
            UpdateSkeeBallMotionToggle();
            UpdateSuperHoopsToggle();
            if (Input.GetKeyDown(KeyCode.F7))
            {
                physicalGrabEnabled = !physicalGrabEnabled;
                ReleasePhysicalGrab();
                MelonLogger.Msg("MOTION 0.4.2: Hand-directed prop grab " + (physicalGrabEnabled ? "enabled" : "disabled"));
            }
            if (!CanUseMotionInput)
            {
                ReleasePhysicalGrab();
                if (!vrMasterWanted || !referencePoseValid || useMenuCamera || pendingSceneRebuild)
                    seatedPitch = 0f;
                return;
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                ReleasePhysicalGrab();
                handAimEnabled = !handAimEnabled;
                MelonLogger.Msg("MOTION 0.3: World aim set to " + (handAimEnabled ? "dominant hand" : "head"));
            }

            if (Input.GetKeyDown(KeyCode.F10))
            {
                seatedAimEnabled = !seatedAimEnabled;
                MelonLogger.Msg("MOTION 0.2: Seated aim " + (seatedAimEnabled ? "enabled" : "disabled"));
            }

            if (seatedAimEnabled && lookStick.y != 0f && ReInput.isReady &&
                (HasActiveMap(ReInput.players.GetPlayer(0), "LookX") ||
                 HasActiveMap(ReInput.players.GetPlayer(0), "CamLookX")))
            {
                seatedPitch = Mathf.Clamp(seatedPitch - lookStick.y * 70f * Time.deltaTime, -55f, 75f);
            }
        }

        private bool HasActiveMap(Player player, string actionName)
        {
            // Honor the game's map switching when a menu or machine takes over.
            bool mapped = player != null &&
                player.controllers.maps.GetElementMapsWithAction(actionName, true, activeMotionMaps) > 0;
            activeMotionMaps.Clear();
            return mapped;
        }

        private static void MotionAxis(Player __instance, string __0, ref float __result)
        {
            var owner = motionOwner;
            bool ui = __0 == "UIHorizontal" || __0 == "UIVertical";
            if (owner == null || owner.vrSettingsOpen || (ui ? !owner.CanReadMotionInput :
                __instance.id != 0 || !owner.CanUseMotionInput))
                return;

            float axis;
            switch (__0)
            {
                case "Steering":
                case "LeanX":
                case "MoveX":
                case "JoystickX":
                case "UIHorizontal":
                    owner.SampleMotionInput();
                    axis = owner.moveStick.x;
                    break;
                case "MoveY":
                case "JoystickY":
                case "UIVertical":
                    owner.SampleMotionInput();
                    axis = owner.moveStick.y;
                    break;
                case "Throttle":
                    owner.SampleMotionInput();
                    axis = owner.rightTriggerValue;
                    break;
                case "Brake":
                    owner.SampleMotionInput();
                    axis = owner.leftTriggerValue;
                    break;
                case "LookX":
                case "CamLookX":
                    if (owner.CanDriveVrTurn)
                        return;
                    owner.SampleMotionInput();
                    axis = owner.lookStick.x;
                    break;
                default:
                    return;
            }

            if (Mathf.Abs(axis) > Mathf.Abs(__result) &&
                ((ui && owner.IsMenuNavigationContext) || owner.HasActiveMap(__instance, __0)))
                __result = __0 == "MoveX" || __0 == "MoveY" ? owner.GetVrWalkAxis(axis) : axis;
        }

        private static string GetMotionAction(int actionId)
        {
            return motionOwner != null && (motionOwner.CanReadMotionInput ||
                motionOwner.motionHandoff.Pending(Time.frameCount)) && ReInput.isReady
                ? ReInput.mapping.GetAction(actionId)?.name : null;
        }

        private static void MotionAxisById(Player __instance, int __0, ref float __result)
        {
            string action = GetMotionAction(__0);
            MotionAxis(__instance, action, ref __result);
        }

        private static void MotionHeldById(Player __instance, int __0, ref bool __result)
        {
            string action = GetMotionAction(__0);
            MotionButtonHeld(__instance, action, ref __result);
        }

        private static void MotionDownById(Player __instance, int __0, ref bool __result)
        {
            string action = GetMotionAction(__0);
            if (MotionButtonMask(action) != 0)
                MotionButtonDown(__instance, action, ref __result);
            else
                AddMenuDirectionDown(__instance, action, 1, ref __result);
        }

        private static void MotionUpById(Player __instance, int __0, ref bool __result)
        {
            MotionButtonUp(__instance, GetMotionAction(__0), ref __result);
        }

        private static void MotionUiNegativeDownById(Player __instance, int __0, ref bool __result)
        {
            AddMenuDirectionDown(__instance, GetMotionAction(__0), -1, ref __result);
        }

        private static void AddMenuDirectionDown(Player player, string action, int sign, ref bool result)
        {
            var owner = motionOwner;
            bool horizontal = action == "UIHorizontal";
            if (result || owner == null || owner.vrSettingsOpen || !owner.CanReadMotionInput ||
                (!horizontal && action != "UIVertical"))
                return;
            owner.SampleMotionInput();
            int current = horizontal ? owner.menuDirection.x : owner.menuDirection.y;
            int previous = horizontal ? owner.previousMenuDirection.x : owner.previousMenuDirection.y;
            if (current == sign && previous != sign &&
                (owner.IsMenuNavigationContext || owner.HasActiveMap(player, action)))
                result = true;
        }

        private static void MotionMenuMove(ref Vector2 __result)
        {
            var owner = motionOwner;
            if (owner == null || owner.vrSettingsOpen || !owner.CanReadMotionInput || !owner.IsMenuNavigationContext ||
                __result.sqrMagnitude > 0.01f)
                return;
            owner.SampleMotionInput();
            Vector2Int direction = owner.menuDirection;
            if (direction == Vector2Int.zero || direction == owner.previousMenuDirection)
                return;
            __result = Mathf.Abs(owner.moveStick.x) > Mathf.Abs(owner.moveStick.y)
                ? new Vector2(direction.x, 0f) : new Vector2(0f, direction.y);
            MelonLogger.Msg("MOTION 0.2.3: Menu navigation " + __result);
        }

        private static int MotionButtonMask(string action)
        {
            switch (action)
            {
                case "InteractWorld": return WorldInteract;
                case "Interact": return ArcadeInteract;
                case "PickUpItem": return Pickup;
                case "ConsumeItem": return ConsumeItem;
                case "Card": return Card;
                case "UISubmit": return UiSubmit;
                case "UICancel": return UiCancel;
                case "ExitMachine":
                case "ExitVehicle": return ExitMachine;
                case "Run": return Run;
                case "Jump":
                case "HandBrake": return UiSubmit;
                case "Throttle": return Throttle;
                case "Brake": return Brake;
                case "MachineButtonLeft": return MachineLeft;
                case "MachineButtonRight": return MachineRight;
                case "MachineKnudge": return MachineNudge;
                case "MenuMode": return MenuMode;
                case "StatsMenu": return WatchToggle;
                case "WatchMenuNext": return WatchNext;
                case "WatchMenuPrev": return WatchPrevious;
                default: return 0;
            }
        }

        private static TheCoinGameVRMod GetMotionButtonOwner(Player player, string action, int mask)
        {
            var owner = motionOwner;
            if (owner?.vrSettingsOpen == true)
                return null;
            bool ui = action == "UISubmit" || mask == UiCancel || mask == MenuMode ||
                mask == WatchToggle || mask == WatchNext || mask == WatchPrevious;
            if (mask == 0 || owner == null || (ui ? !owner.CanReadMotionInput :
                player.id != 0 || !owner.CanUseMotionInput))
                return null;
            owner.SampleMotionInput();
            return owner;
        }

        private static void MotionButtonHeld(Player __instance, string __0, ref bool __result)
        {
            if (__0 == "Interact" && motionOwner?.CoinButtonQueryActive == true)
                __result = true;

            int mask = MotionButtonMask(__0);
            var owner = GetMotionButtonOwner(__instance, __0, mask);
            if (owner != null && (owner.motionHeld & mask) != 0 &&
                owner.CanSendMotionButton(__instance, __0, mask))
                __result = true;
        }

        private static void MotionButtonDown(Player __instance, string __0, ref bool __result)
        {
            int mask = MotionButtonMask(__0);
            var owner = GetMotionButtonOwner(__instance, __0, mask);
            if (owner != null && (owner.motionPressed & mask) != 0 &&
                (owner.motionHeld & ~owner.motionPressed & mask) == 0 &&
                owner.CanSendMotionButton(__instance, __0, mask))
                __result = true;
        }

        private static void MotionButtonUp(Player __instance, string __0, ref bool __result)
        {
            int mask = MotionButtonMask(__0);
            var handoffOwner = motionOwner;
            if (handoffOwner != null && __instance.id == 0 && mask != 0 &&
                handoffOwner.motionHandoff.Pending(Time.frameCount) &&
                handoffOwner.motionHandoff.Released(mask, Time.frameCount, __instance.GetButton(__0)))
                __result = true;
            var owner = GetMotionButtonOwner(__instance, __0, mask);
            if (owner == null || ((owner.motionHeld | owner.motionReleased) & mask) == 0 ||
                !owner.CanSendMotionButton(__instance, __0, mask))
                return;

            // The merged button remains held if either input source is still held.
            __result = (owner.motionHeld & mask) == 0 && !__instance.GetButton(__0);
        }

        private bool CanSendMotionButton(Player player, string action, int mask)
        {
            if (mask == WatchToggle)
                return player.id == 0 && (IsVrWatchOpen ||
                    (!useMenuCamera && !IsGamePaused && HasActiveMap(player, action)));
            if (mask == WatchNext || mask == WatchPrevious)
                return player.id == 0 && IsVrWatchOpen;

            string prizeState = mask == ArcadeInteract ? prizeCursorFsm?.ActiveStateName : null;
            return ((action == "UISubmit" || mask == UiCancel) && IsMenuNavigationContext) ||
                (mask == Pickup && ticketPickupRayFrame == Time.frameCount) ||
                (prizeState == "Show Prize Menu" || prizeState == "World UI Bonus" ||
                 prizeState == "1 Sec Hold" || prizeState == "Purchased") ||
                HasActiveMap(player, action);
        }
    }
}
