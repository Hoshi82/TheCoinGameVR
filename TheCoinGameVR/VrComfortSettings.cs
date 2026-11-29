using System.Collections.Generic;
using MelonLoader;
using Rewired;
using UnityEngine;
using UnityEngine.UI;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private enum VrLocomotion { Walk, Teleport }

        private const int SettingRows = 13;
        private const float SettingsWidth = 760f;
        private const float SettingsHeight = 820f;
        private const float SettingsTop = 305f;
        private const float RowHeight = 49f;
        private MelonPreferences_Entry<VrLocomotion> vrLocomotion;
        private MelonPreferences_Entry<float> vrWalkSpeed, vrHeight;
        private MelonPreferences_Entry<float> handTiltDown;
        private MelonPreferences_Entry<bool> vrTunnel, vrSeated;
        private bool vrSettingsOpen, stickChordConsumed, settingsDirty;
        private int settingsSelection, settingsVertical, settingsHorizontal;
        private Canvas vrSettingsCanvas, vrTunnelCanvas;
        private Text settingsHelp;
        private RectTransform settingsPointer;
        private readonly Image[] settingsRows = new Image[SettingRows];
        private readonly Text[] settingsValues = new Text[SettingRows];
        private readonly List<Transform> settingsForegroundObjects = new List<Transform>();
        private RawImage tunnelImage;
        private Texture2D tunnelTexture;
        private float tunnelOpacity;
        private bool teleportAiming, teleportValid;
        private Vector3 markedTeleportFloor;
        private Rigidbody teleportBody;
        private CapsuleCollider teleportCapsule;
        private GameObject teleportMarker;
        private Material teleportMarkerMaterial;
        private readonly Collider[] teleportOverlaps = new Collider[24];
        private readonly RaycastHit[] teleportPathHits = new RaycastHit[24];

        private void InitializeVrComfortSettings()
        {
            vrLocomotion = vrTurnSettings.CreateEntry("Locomotion", VrLocomotion.Walk, "Locomotion");
            vrWalkSpeed = vrTurnSettings.CreateEntry("WalkSpeed", 1f, "Walking speed");
            vrHeight = vrTurnSettings.CreateEntry("HeightOffset", 0f, "Height offset in meters");
            handTiltDown = vrTurnSettings.CreateEntry("HandTiltDownDegrees", 30f,
                "Hand model tilt down (degrees, positive = down)");
            vrSeated = vrTurnSettings.CreateEntry("Seated", false, "Seated height assist");
            vrTunnel = vrTurnSettings.CreateEntry("TunnelVision", false, "Movement tunnel vision");
            MelonLogger.Msg("MOTION 1.0: Click both thumbsticks to open VR settings.");
        }

        private bool UpdateVrComfortControls()
        {
            const int sticks = LeftStickClick | RightStickClick;
            int held = motionHeld & sticks;
            bool consumed = stickChordConsumed;
            if (held == sticks && !stickChordConsumed)
            {
                stickChordConsumed = true;
                consumed = true;
                if (!IsVrWatchOpen && !IsGamePaused && playerCamera != null && !useMenuCamera)
                    SetVrSettingsOpen(!vrSettingsOpen);
            }
            if (held == 0)
                stickChordConsumed = false;

            if (!vrSettingsOpen)
                return !consumed;
            if (!CanReadMotionInput || IsGamePaused || IsVrWatchOpen || (motionPressed & UiCancel) != 0)
            {
                SetVrSettingsOpen(false);
                return false;
            }

            int vertical = MenuDirection(moveStick.y);
            int horizontal = MenuDirection(moveStick.x);
            bool refresh = vertical != settingsVertical || horizontal != settingsHorizontal;
            if (vertical != 0 && vertical != settingsVertical)
                settingsSelection = (settingsSelection - vertical + SettingRows) % SettingRows;
            if (horizontal != 0 && horizontal != settingsHorizontal)
                ChangeVrSetting(settingsSelection, horizontal);
            if ((motionPressed & (UiSubmit | TriggerButtons)) != 0)
            {
                refresh = true;
                if ((motionPressed & TriggerButtons) != 0 && TryGetSettingsPointer(out Vector2 point))
                {
                    int row = Mathf.FloorToInt((SettingsTop - point.y) / RowHeight);
                    if (row >= 0 && row < SettingRows)
                    {
                        settingsSelection = row;
                        ChangeVrSetting(row, point.x > 45f && point.x < 135f ? -1 : 1);
                    }
                }
                else
                {
                    ChangeVrSetting(settingsSelection, 1);
                }
            }
            settingsHorizontal = horizontal;
            settingsVertical = vertical;
            if (refresh)
                RefreshVrSettingsPanel();
            return false;
        }

        private void SetVrSettingsOpen(bool open)
        {
            if (open == vrSettingsOpen)
                return;
            vrSettingsOpen = open;
            settingsHorizontal = settingsVertical = 0;
            ClearTeleportAim();
            ResetVrTurnInput();
            if (open)
            {
                EnsureVrSettingsPanel();
                RefreshVrSettingsPanel();
            }
            else if (settingsDirty)
            {
                settingsDirty = false;
                vrTurnSettings.SaveToFile(false);
            }
            if (vrSettingsCanvas != null)
                vrSettingsCanvas.gameObject.SetActive(open);
        }

        private void ChangeVrSetting(int row, int direction)
        {
            switch (row)
            {
                case 0:
                    vrTurnMode.Value = (VrTurnMode)(((int)vrTurnMode.Value + direction + 3) % 3);
                    ResetVrTurnInput();
                    break;
                case 1: smoothTurnSpeed.Value = Mathf.Clamp(smoothTurnSpeed.Value + direction * 15f, 30f, 240f); break;
                case 2: snapTurnAngle.Value = Mathf.Clamp(snapTurnAngle.Value + direction * 5f, 15f, 90f); break;
                case 3: vrLocomotion.Value = vrLocomotion.Value == VrLocomotion.Walk ? VrLocomotion.Teleport : VrLocomotion.Walk; break;
                case 4: vrWalkSpeed.Value = Mathf.Clamp(vrWalkSpeed.Value + direction * 0.1f, 0.4f, 1.5f); break;
                case 5: vrTunnel.Value = !vrTunnel.Value; break;
                case 6: vrSeated.Value = !vrSeated.Value; break;
                case 7: vrHeight.Value = Mathf.Clamp(vrHeight.Value + direction * 0.05f, -0.45f, 0.45f); break;
                case 8: inputMode.Value = (VrInputMode)(((int)inputMode.Value + direction + 3) % 3); break;
                case 9: leftHanded.Value = !leftHanded.Value; break;
                case 10: handTiltDown.Value = Mathf.Clamp(handTiltDown.Value + direction * 5f, -60f, 60f); break;
                case 11: controllerBindings.Value = controllerBindings.Value == ControllerBindingLayout.Left
                    ? ControllerBindingLayout.Right : ControllerBindingLayout.Left; break;
                case 12: SetVrSettingsOpen(false); return;
            }
            settingsDirty = true;
        }

        private void EnsureVrSettingsPanel()
        {
            if (vrSettingsCanvas != null)
                return;
            vrSettingsCanvas = CreateComfortCanvas("TCGVR Settings", new Vector2(SettingsWidth, SettingsHeight), 32000);
            RectTransform panel = (RectTransform)vrSettingsCanvas.transform;
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.035f, 0.055f, 0.08f, 0.99f);
            background.raycastTarget = false;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ComfortText(panel, font, "VR Settings", 39, TextAnchor.MiddleLeft, 0, 356, 684, 66);
            for (int i = 0; i < SettingRows; i++)
            {
                float y = SettingsTop - (i + 0.5f) * RowHeight;
                RectTransform row = ComfortRect(panel, "Setting", 0, y, 686, 45);
                settingsRows[i] = row.gameObject.AddComponent<Image>();
                settingsRows[i].raycastTarget = false;
                ComfortText(row, font, new[] { "Turning", "Smooth speed", "Snap angle", "Locomotion", "Walk speed",
                    "Tunnel vision", "Play posture", "Height offset", "Input mode", "Action hand", "Hand tilt down", "Controller bindings", "Close" }[i],
                    24, TextAnchor.MiddleLeft, -168, 0, 310, 43);
                settingsValues[i] = ComfortText(row, font, "", 24, TextAnchor.MiddleCenter, 149, 0, 338, 43);
            }
            settingsHelp = ComfortText(panel, font, "",
                18, TextAnchor.MiddleCenter, 0, -372, 716, 46);
            settingsPointer = ComfortRect(panel, "Pointer", 0, 0, 12, 12);
            var pointerImage = settingsPointer.gameObject.AddComponent<Image>();
            pointerImage.color = new Color(0.25f, 1f, 0.88f);
            pointerImage.raycastTarget = false;
        }

        private void RefreshVrSettingsPanel()
        {
            if (!vrSettingsOpen || vrSettingsCanvas == null)
                return;
            for (int i = 0; i < SettingRows; i++)
                settingsRows[i].color = i == settingsSelection
                    ? new Color(0.12f, 0.31f, 0.37f) : new Color(0.07f, 0.11f, 0.16f);
            settingsValues[0].text = "<    " + vrTurnMode.Value + "    >";
            settingsValues[1].text = "<    " + smoothTurnSpeed.Value.ToString("0") + "°/s    >";
            settingsValues[2].text = "<    " + snapTurnAngle.Value.ToString("0") + "°    >";
            settingsValues[3].text = "<    " + vrLocomotion.Value + "    >";
            settingsValues[4].text = "<    " + vrWalkSpeed.Value.ToString("P0") + "    >";
            settingsValues[5].text = "<    " + (vrTunnel.Value ? "On" : "Off") + "    >";
            settingsValues[6].text = "<    " + (vrSeated.Value ? "Seated" : "Standing") + "    >";
            settingsValues[7].text = "<    " + (vrHeight.Value * 100f).ToString("+0;-0;0") + " cm    >";
            settingsValues[8].text = "<    " + inputMode.Value + "    >";
            settingsValues[9].text = "<    " + (leftHanded.Value ? "Left" : "Right") + "    >";
            settingsValues[10].text = "<    " + handTiltDown.Value.ToString("+0;-0;0") + " deg    >";
            settingsValues[11].text = "<    " + controllerBindings.Value + "    >";
            settingsValues[12].text = "Done";
            settingsHelp.text = "Point + trigger | " + (BindingSupportHandIndex == 0 ? "Left" : "Right") +
                " stick adjusts | " + (BindingActionHandIndex == 0 ? "Left" : "Right") + " B closes";
        }

        private static Canvas CreateComfortCanvas(string name, Vector2 size, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = order;
            ((RectTransform)go.transform).sizeDelta = size;
            return canvas;
        }

        private static RectTransform ComfortRect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static Text ComfortText(Transform parent, Font font, string text, int size,
            TextAnchor align, float x, float y, float w, float h)
        {
            var label = ComfortRect(parent, "Label", x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = align;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private bool TryGetSettingsPointer(out Vector2 point)
        {
            point = Vector2.zero;
            if (vrSettingsCanvas == null || !TryGetTrackedRightAim(out Ray ray))
                return false;
            var rect = (RectTransform)vrSettingsCanvas.transform;
            if (!new Plane(rect.forward, rect.position).Raycast(ray, out float distance))
                return false;
            Vector3 local = rect.InverseTransformPoint(ray.GetPoint(distance));
            point = new Vector2(local.x, local.y);
            return rect.rect.Contains(point);
        }

        private Vector3 GetVrHeightOffset()
        {
            if (!CanReadMotionInput || useMenuCamera || playerRoot == null)
                return Vector3.zero;

            if (!CanApplyOnFootBodyFollow())
            {
                bool inVehicle = ReInput.isReady &&
                    HasActiveMap(ReInput.players.GetPlayer(0), "ExitVehicle");
                // A passenger can be parented to a vehicle seat without owning its controls.
                for (Transform parent = playerRoot.parent; !inVehicle && parent != null; parent = parent.parent)
                    inVehicle = parent.name == "VEHICLE ENTRY SPOTS";
                const float vehicleSeatDrop = 0.127f;
                return inVehicle ? Vector3.down * vehicleSeatDrop : Vector3.zero;
            }

            if (vrHeight == null)
                return Vector3.zero;
            return Vector3.up * (Mathf.Clamp(vrHeight.Value, -0.45f, 0.45f) +
                (vrSeated.Value ? 0.25f : 0f));
        }

        private bool VrTeleportSelected => vrLocomotion != null && vrLocomotion.Value == VrLocomotion.Teleport;

        private float GetVrWalkAxis(float value)
        {
            if (VrTeleportSelected)
                return 0f;
            return value * (vrWalkSpeed == null ? 1f : Mathf.Clamp(vrWalkSpeed.Value, 0.4f, 1.5f));
        }

        private void UpdateVrComfortVisuals()
        {
            if (vrSettingsOpen && vrSettingsCanvas != null)
            {
                Transform view = playerCamera.transform;
                float distance = Mathf.Max(1.16f, playerCamera.nearClipPlane + 0.22f);
                Transform panel = vrSettingsCanvas.transform;
                panel.SetPositionAndRotation(view.position + view.forward * distance, view.rotation);
                panel.localScale = Vector3.one * (1.26f / SettingsWidth);
                bool hit = TryGetSettingsPointer(out Vector2 point);
                settingsPointer.gameObject.SetActive(hit);
                if (hit)
                    settingsPointer.anchoredPosition = point;
            }
            UpdateVrTunnel();
        }

        private void UpdateVrTeleport()
        {
            if (!VrTeleportSelected || !CanUseMotionInput || stickChordConsumed || !CanApplyOnFootBodyFollow() ||
                heldProp != null || !ReInput.isReady)
            {
                ClearTeleportAim();
                return;
            }
            if ((motionHeld & LeftStickClick) != 0)
            {
                if (!HasActiveMap(ReInput.players.GetPlayer(0), "MoveY") ||
                    HasActiveMap(ReInput.players.GetPlayer(0), "Interact"))
                {
                    ClearTeleportAim();
                    return;
                }
                teleportAiming = true;
                teleportValid = TryGetTrackedAim(SupportHandIndex, out Ray ray) &&
                    TryFindTeleportTarget(ray, out _, out markedTeleportFloor);
                if (teleportValid)
                    ShowTeleportMarker(markedTeleportFloor + Vector3.up * 0.02f);
                else if (teleportMarker != null)
                    teleportMarker.SetActive(false);
            }
            else if (teleportAiming)
            {
                // Recheck the marked floor and capsule path, not the controller
                // angle after the stick springs back on release.
                var floorProbe = new Ray(markedTeleportFloor + Vector3.up * 0.16f, Vector3.down);
                if (teleportValid && (motionReleased & LeftStickClick) != 0 &&
                    TryFindTeleportTarget(floorProbe, out Vector3 destination, out Vector3 floor, 0.24f) &&
                    (floor - markedTeleportFloor).sqrMagnitude < 0.01f)
                {
                    Vector3 move = destination - playerRigidbody.position;
                    Vector3 rootTarget = playerRoot.position + move;
                    playerRigidbody.position = destination;
                    playerRoot.position = rootTarget;
                    playerRigidbody.velocity = Vector3.zero;
                    MelonLogger.Msg("MOTION 1.0.1: Teleport landed " + move.magnitude.ToString("F2") + "m away.");
                }
                ClearTeleportAim();
            }
        }

        private bool TryFindTeleportTarget(Ray ray, out Vector3 destination, out Vector3 floor, float reach = 6f)
        {
            destination = floor = Vector3.zero;
            if (teleportBody != playerRigidbody)
            {
                teleportBody = playerRigidbody;
                teleportCapsule = teleportBody.GetComponentInChildren<CapsuleCollider>();
            }
            if (teleportCapsule == null || !teleportCapsule.enabled || teleportCapsule.direction != 1 ||
                teleportCapsule.attachedRigidbody != playerRigidbody ||
                Vector3.Dot(teleportCapsule.transform.up, Vector3.up) < 0.98f)
                return false;
            int mask = 0;
            for (int layer = 0; layer < 32; layer++)
                if (!Physics.GetIgnoreLayerCollision(teleportCapsule.gameObject.layer, layer))
                    mask |= 1 << layer;
            if (!Physics.Raycast(ray, out RaycastHit target, reach, mask, QueryTriggerInteraction.Ignore) ||
                target.rigidbody == playerRigidbody || Vector3.Dot(target.normal, Vector3.up) < 0.85f)
                return false;

            Transform capsule = teleportCapsule.transform;
            Vector3 scale = capsule.lossyScale;
            float radius = teleportCapsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float half = Mathf.Max(radius, teleportCapsule.height * Mathf.Abs(scale.y) * 0.5f);
            Vector3 center = capsule.TransformPoint(teleportCapsule.center);
            Vector3 bottom = center - Vector3.up * half;
            float step = target.point.y - bottom.y;
            if (step < -0.8f || step > 0.5f || radius <= 0.04f)
                return false;

            Vector3 move = target.point + Vector3.up * 0.065f - bottom;
            float segment = half - radius;
            Vector3 low = center - Vector3.up * segment + Vector3.up * 0.05f;
            Vector3 high = center + Vector3.up * segment;
            float clearance = radius - 0.035f;
            int occupied = Physics.OverlapCapsuleNonAlloc(low + move, high + move, clearance,
                teleportOverlaps, mask, QueryTriggerInteraction.Ignore);
            if (occupied >= teleportOverlaps.Length)
                return false;
            for (int i = 0; i < occupied; i++)
                if (teleportOverlaps[i].attachedRigidbody != playerRigidbody)
                    return false;

            Vector3 horizontal = Vector3.ProjectOnPlane(move, Vector3.up);
            if (horizontal.sqrMagnitude < 0.16f)
                return false;
            int hits = Physics.CapsuleCastNonAlloc(low, high, clearance, horizontal.normalized,
                teleportPathHits, horizontal.magnitude, mask, QueryTriggerInteraction.Ignore);
            if (hits >= teleportPathHits.Length)
                return false;
            for (int i = 0; i < hits; i++)
                if (teleportPathHits[i].rigidbody != playerRigidbody)
                    return false;
            destination = playerRigidbody.position + move;
            floor = target.point;
            return true;
        }

        private void ShowTeleportMarker(Vector3 point)
        {
            if (teleportMarker == null)
            {
                teleportMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                teleportMarker.name = "TCGVR Teleport Target";
                teleportMarker.transform.localScale = new Vector3(0.30f, 0.025f, 0.30f);
                var collider = teleportMarker.GetComponent<Collider>();
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
                Shader shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    if (teleportMarkerMaterial == null)
                        teleportMarkerMaterial = new Material(shader) { color = new Color(0.1f, 1f, 0.72f) };
                    teleportMarker.GetComponent<Renderer>().sharedMaterial = teleportMarkerMaterial;
                }
            }
            teleportMarker.transform.position = point;
            teleportMarker.SetActive(true);
        }

        private void ClearTeleportAim()
        {
            teleportAiming = teleportValid = false;
            if (teleportMarker != null && teleportMarker.activeSelf)
                teleportMarker.SetActive(false);
        }

        private void UpdateVrTunnel()
        {
            bool show = vrTunnel != null && vrTunnel.Value && CanUseMotionInput && !VrTeleportSelected &&
                moveStick.sqrMagnitude > 0.09f;
            tunnelOpacity = Mathf.MoveTowards(tunnelOpacity, show ? 0.72f : 0f, Time.unscaledDeltaTime * 4f);
            if (tunnelOpacity > 0.001f && vrTunnelCanvas == null)
                CreateVrTunnel();
            if (vrTunnelCanvas != null)
            {
                vrTunnelCanvas.gameObject.SetActive(tunnelOpacity > 0.001f && !vrSettingsOpen && !IsVrWatchOpen);
                tunnelImage.color = new Color(0f, 0f, 0f, tunnelOpacity);
            }
        }

        private void CreateVrTunnel()
        {
            const int size = 64;
            vrTunnelCanvas = CreateComfortCanvas("TCGVR Tunnel Vision", Vector2.one, 31900);
            tunnelImage = vrTunnelCanvas.gameObject.AddComponent<RawImage>();
            tunnelImage.raycastTarget = false;
            tunnelTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tunnelTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var uv = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.54f, 0.99f, uv.magnitude));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            tunnelTexture.SetPixels32(pixels);
            tunnelTexture.Apply(false, true);
            tunnelImage.texture = tunnelTexture;
        }

        private void PositionVrTunnelForEye(Camera eye)
        {
            if (vrTunnelCanvas == null || !vrTunnelCanvas.isActiveAndEnabled)
                return;
            float depth = Mathf.Max(0.25f, eye.nearClipPlane + 0.06f);
            Vector3 lower = eye.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            Vector3 upper = eye.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            Vector3 diagonal = upper - lower;
            var rect = (RectTransform)vrTunnelCanvas.transform;
            rect.SetPositionAndRotation((lower + upper) * 0.5f, eye.transform.rotation);
            rect.sizeDelta = new Vector2(Vector3.Dot(diagonal, eye.transform.right),
                Vector3.Dot(diagonal, eye.transform.up));
        }

        private void AddVrComfortForeground(bool settings, bool tunnel, List<Transform> objects)
        {
            if (settings)
            {
                vrSettingsCanvas.GetComponentsInChildren(true, settingsForegroundObjects);
                objects.AddRange(settingsForegroundObjects);
            }
            if (tunnel)
                objects.Add(vrTunnelCanvas.transform);
        }

        private void ResetVrComfortScene()
        {
            SetVrSettingsOpen(false);
            ClearTeleportAim();
            teleportBody = null;
            teleportCapsule = null;
            tunnelOpacity = 0f;
            if (vrTunnelCanvas != null)
                vrTunnelCanvas.gameObject.SetActive(false);
        }

        private void DestroyVrComfortVisuals()
        {
            ResetVrComfortScene();
            if (vrSettingsCanvas != null) UnityEngine.Object.Destroy(vrSettingsCanvas.gameObject);
            if (vrTunnelCanvas != null) UnityEngine.Object.Destroy(vrTunnelCanvas.gameObject);
            if (tunnelTexture != null) UnityEngine.Object.Destroy(tunnelTexture);
            if (teleportMarker != null) UnityEngine.Object.Destroy(teleportMarker);
            if (teleportMarkerMaterial != null) UnityEngine.Object.Destroy(teleportMarkerMaterial);
        }
    }
}
