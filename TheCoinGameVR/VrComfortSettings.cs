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
        private enum ArcadeAimMode { HorizontalGaze, FullGaze, Controller }
        private const int SuperHoopsCalibration = 5;
        private const int PowerPuckCalibration = 6;
        private const int WhacABotCalibration = 7;
        private const int ShootingGalleryCalibration = 8;
        private const int BalloonTimeCalibration = 9;
        private const int BigBassCalibration = 10;
        private const int BasketballShotCalibration = 11;
        private const int WaterRaceCalibration = 12;

        private static readonly int[] ReleasedCabinets = { 0, 1, 2, 3, 4, WhacABotCalibration, ShootingGalleryCalibration, BigBassCalibration };
        private static readonly string[] ArcadeCabinets =
            { "Larry's Skee-Ball", "UFO SkeeBowl", "Down a Bot", "Iceberg Bounce", "Just Toss It",
              "Super Hoops", "Power Puck", "Whac-a-Bot", "Shoot the Star", "Balloon Time", "Big Bass Wheelin'",
              "Basketball Shot", "Islandtime Raceway" };
        private static readonly float[,] ArcadeDefaults =
        {
            { -0.055f, -0.060f, -0.025f, 0.60f },
            { -0.055f, -0.060f, -0.025f, 0.60f },
            { -0.055f, -0.015f, -0.080f, 1f },
            { -0.030f, -0.015f, -0.070f, 1f },
            { -0.060f, -0.020f, -0.085f, 0.60f },
            { 0f, 0f, 0f, 1f },
            { 0f, 0f, 0f, 1f },
            { -0.110f, -0.020f, -0.100f, -14f },
            { -0.035f, -0.025f, -0.060f, -10f },
            { 0f, 0f, 0f, 1f },
            { 0f, 0f, 0f, 1f },
            { 0f, 0f, 0f, 1f },
            { 0f, 0f, 0f, 0f }
        };
        private static readonly string[] ComfortLabels =
            { "Turning", "Smooth speed", "Snap angle", "Locomotion", "Walk speed",
              "Tunnel vision", "Play posture", "Height offset", "Input mode", "Action hand & pointer",
              "Hand tilt down", "Controller bindings", "Arcade calibration", "Close" };
        private static readonly string[] CalibrationLabels =
            { "Cabinet", "Grip sideways", "Grip up", "Grip forward", "Aim", "Strength", "Roll", "Reset cabinet", "Back", "Close" };
        private readonly MelonPreferences_Entry<float>[,] arcadeTuning =
            new MelonPreferences_Entry<float>[ArcadeCabinets.Length, 4];
        private readonly MelonPreferences_Entry<ArcadeAimMode>[] arcadeAim =
            new MelonPreferences_Entry<ArcadeAimMode>[ArcadeCabinets.Length];
        private MelonPreferences_Entry<float> powerPuckCenter;
        private MelonPreferences_Entry<bool> powerPuckControllerAim;
        private MelonPreferences_Entry<float> shootTheStarRoll;
        private MelonPreferences_Entry<float> waterRaceRoll;
        private readonly MelonPreferences_Entry<float>[] arcadeToolYaw =
            new MelonPreferences_Entry<float>[ArcadeCabinets.Length];
        private bool arcadeCalibrationPage;
        private int arcadeCalibrationCabinet;

        private const int InputModeRow = 8;
        private const int ArcadeMenuRow = 12;
        private static readonly int SettingRows = ComfortLabels.Length;
        private int VisibleSettingRows => arcadeCalibrationPage ? CalibrationLabels.Length : SettingRows;
        private const float SettingsWidth = 760f;
        private const float SettingsHeight = 820f;
        private const float SettingsTop = 310f;
        private const float RowHeight = 46f;
        private MelonPreferences_Entry<VrLocomotion> vrLocomotion;
        private MelonPreferences_Entry<float> vrWalkSpeed, vrHeight;
        private MelonPreferences_Entry<float> handTiltDown;
        private MelonPreferences_Entry<bool> vrTunnel, vrSeated;
        private bool vrSettingsOpen, settingsDirty;
        private int settingsSelection, settingsVertical, settingsHorizontal;
        private Canvas vrSettingsCanvas, vrTunnelCanvas;
        private RectTransform settingsPointer;
        private readonly Image[] settingsRows = new Image[SettingRows];
        private readonly Text[] settingsValues = new Text[SettingRows];
        private readonly Text[] settingsLabels = new Text[SettingRows];
        private Text settingsTitle, settingsHelp;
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
            string[] ids = { "LarrySkee", "UfoSkee", "DownABot", "IcebergBounce", "JustTossIt" };
            string[] settings = { "GripRight", "GripUp", "GripForward", "Strength" };
            for (int i = 0; i < ids.Length; i++)
            {
                for (int setting = 0; setting < settings.Length; setting++)
                    arcadeTuning[i, setting] = vrTurnSettings.CreateEntry(ids[i] + settings[setting], ArcadeDefaults[i, setting]);
                arcadeAim[i] = vrTurnSettings.CreateEntry(ids[i] + "Aim", ArcadeAimMode.HorizontalGaze);
            }
            arcadeTuning[SuperHoopsCalibration, 3] = vrTurnSettings.CreateEntry("SuperHoopsStrength", 1f);
            foreach (int cabinet in new[] { SuperHoopsCalibration, BalloonTimeCalibration, BasketballShotCalibration })
            {
                string prefix = cabinet == SuperHoopsCalibration ? "SuperHoops" :
                    cabinet == BalloonTimeCalibration ? "BalloonTime" : "BasketballShot";
                for (int axis = 0; axis < 3; axis++)
                    arcadeTuning[cabinet, axis] = vrTurnSettings.CreateEntry(prefix + settings[axis], 0f);
                if (cabinet != SuperHoopsCalibration)
                    arcadeTuning[cabinet, 3] = vrTurnSettings.CreateEntry(prefix + "Strength", 1f);
                arcadeAim[cabinet] = vrTurnSettings.CreateEntry(prefix + "Aim", ArcadeAimMode.Controller);
            }
            arcadeTuning[BigBassCalibration, 3] = vrTurnSettings.CreateEntry("BigBassStrength", 1f);
            arcadeTuning[PowerPuckCalibration, 3] = vrTurnSettings.CreateEntry("PowerPuckSensitivity", 1f);
            arcadeTuning[PowerPuckCalibration, 0] = vrTurnSettings.CreateEntry("PowerPuckSideMotion", 1f);
            arcadeTuning[PowerPuckCalibration, 2] = vrTurnSettings.CreateEntry("PowerPuckWristTurn", 1f);
            powerPuckCenter = vrTurnSettings.CreateEntry("PowerPuckCenterDegrees", 0f);
            powerPuckControllerAim = vrTurnSettings.CreateEntry("PowerPuckControllerAim", true);
            shootTheStarRoll = vrTurnSettings.CreateEntry("ShootTheStarRoll", 88f);
            waterRaceRoll = vrTurnSettings.CreateEntry("IslandtimeRacewayRoll", 0f);
            foreach (int cabinet in new[] { WhacABotCalibration, ShootingGalleryCalibration, WaterRaceCalibration })
            {
                string prefix = cabinet == WhacABotCalibration ? "WhacABot" :
                    cabinet == ShootingGalleryCalibration ? "ShootTheStar" : "IslandtimeRaceway";
                for (int axis = 0; axis < 3; axis++)
                    arcadeTuning[cabinet, axis] = vrTurnSettings.CreateEntry(prefix + settings[axis], ArcadeDefaults[cabinet, axis]);
                arcadeTuning[cabinet, 3] = vrTurnSettings.CreateEntry(prefix + "Pitch", ArcadeDefaults[cabinet, 3]);
                arcadeToolYaw[cabinet] = vrTurnSettings.CreateEntry(prefix + "Yaw",
                    cabinet == WhacABotCalibration ? 70f : cabinet == ShootingGalleryCalibration ? -16f : 0f);
            }
            MelonLogger.Msg("MOTION 1.0: Click both thumbsticks to open VR settings.");
        }

        private void UpdateVrComfortControls()
        {
            if (!vrSettingsOpen) return;
            if (!CanSampleControllers || useMenuCamera || playerCamera == null || IsGamePaused ||
                IsVrWatchOpen || (motionPressed & UiCancel) != 0)
            {
                SetVrSettingsOpen(false);
                return;
            }

            int vertical = MenuDirection(moveStick.y);
            int horizontal = MenuDirection(moveStick.x);
            bool refresh = vertical != settingsVertical || horizontal != settingsHorizontal;
            if (vertical != 0 && vertical != settingsVertical)
                settingsSelection = (settingsSelection - vertical + VisibleSettingRows) % VisibleSettingRows;
            if (horizontal != 0 && horizontal != settingsHorizontal)
                ChangeVrSetting(settingsSelection, horizontal);
            if ((motionPressed & (UiSubmit | TriggerButtons)) != 0)
            {
                refresh = true;
                if ((motionPressed & TriggerButtons) != 0 && TryGetSettingsPointer(out Vector2 point))
                {
                    int row = Mathf.FloorToInt((SettingsTop - point.y) / RowHeight);
                    if (row >= 0 && row < VisibleSettingRows)
                    {
                        settingsSelection = row;
                        ChangeVrSetting(row, point.x > 45f && point.x < 135f ? -1 : 1);
                    }
                }
                else if ((motionPressed & UiSubmit) != 0)
                {
                    // A missed pointer click must not change the highlighted input mode.
                    ChangeVrSetting(settingsSelection, 1);
                }
            }
            settingsHorizontal = horizontal;
            settingsVertical = vertical;
            if (refresh)
                RefreshVrSettingsPanel();
        }

        private void SetVrSettingsOpen(bool open)
        {
            if (open == vrSettingsOpen)
                return;
            // A menu click must never become a grab, use or teleport after closing.
            if (open) QueueMotionHandoffRelease(motionHeld);
            ReleasePhysicalGrab();
            motionControlGate.Reset();
            motionStickGesture.Reset();
            motionHeld = motionPressed = motionReleased = 0;
            moveStick = lookStick = Vector2.zero;
            leftTriggerValue = rightTriggerValue = 0f;
            rightMotionArmed = rightTriggerHeld = physicalTriggerClaimed = false;
            motionFrame = -1;
            controllersNeutral = false;
            vrSettingsOpen = open;
            settingsHorizontal = settingsVertical = 0;
            ClearTeleportAim();
            ResetVrTurnInput();
            if (open)
            {
                EnsureVrSettingsPanel();
                RefreshVrSettingsPanel();
            }
            else
            {
                arcadeCalibrationPage = false;
            }
            if (!open && settingsDirty)
            {
                settingsDirty = false;
                vrTurnSettings.SaveToFile(false);
            }
            if (vrSettingsCanvas != null)
                vrSettingsCanvas.gameObject.SetActive(open);
        }

        private void ChangeVrSetting(int row, int direction)
        {
            if (arcadeCalibrationPage)
            {
                ChangeArcadeCalibration(row, direction);
                return;
            }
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
                case InputModeRow:
                    inputMode.Value = (VrInputMode)(((int)inputMode.Value + direction + 3) % 3);
                    // Choosing Auto with a VR controller is deliberate motion input.
                    autoMotionSelected = inputMode.Value == VrInputMode.Auto;
                    break;
                case 9: leftHanded.Value = !leftHanded.Value; break;
                case 10: handTiltDown.Value = Mathf.Clamp(handTiltDown.Value + direction * 5f, -60f, 60f); break;
                case 11: controllerBindings.Value = controllerBindings.Value == ControllerBindingLayout.Left
                    ? ControllerBindingLayout.Right : ControllerBindingLayout.Left; break;
                case ArcadeMenuRow:
                    arcadeCalibrationPage = true;
                    int cabinet = GetArcadeCalibrationCabinet(arcadePrefabFsm);
                    if (IsArcadeToolActive)
                        cabinet = activeArcadeToolCabinet;
                    if (System.Array.IndexOf(ReleasedCabinets, cabinet) >= 0)
                        arcadeCalibrationCabinet = cabinet;
                    settingsSelection = 0;
                    return;
                case 13: SetVrSettingsOpen(false); return;
            }
            settingsDirty = true;
        }

        private void ChangeArcadeCalibration(int row, int direction)
        {
            int cabinet = arcadeCalibrationCabinet;
            switch (row)
            {
                case 0:
                    arcadeCalibrationCabinet = VrArcadeMath.NextCabinet(ReleasedCabinets, cabinet, direction);
                    return;
                case 1:
                case 2:
                case 3:
                    if (cabinet == PowerPuckCalibration && row == 2)
                    {
                        powerPuckCenter.Value = Mathf.Clamp(powerPuckCenter.Value + direction, -20f, 20f);
                        break;
                    }
                    var offset = arcadeTuning[cabinet, row - 1];
                    if (offset == null)
                        return;
                    offset.Value = cabinet == PowerPuckCalibration
                        ? Mathf.Clamp(offset.Value + direction * 0.05f, 0f, 2f)
                        : Mathf.Clamp(offset.Value + direction * 0.005f, -0.20f, 0.20f);
                    break;
                case 4:
                    if (arcadeToolYaw[cabinet] != null)
                    {
                        var yaw = arcadeToolYaw[cabinet];
                        yaw.Value = Mathf.Clamp(yaw.Value + direction * 2f, -90f, 90f);
                        break;
                    }
                    if (cabinet == PowerPuckCalibration)
                    {
                        powerPuckControllerAim.Value = !powerPuckControllerAim.Value;
                        break;
                    }
                    if (arcadeAim[cabinet] == null)
                        return;
                    arcadeAim[cabinet].Value = (ArcadeAimMode)(((int)arcadeAim[cabinet].Value + direction + 3) % 3);
                    break;
                case 5:
                    var strength = arcadeTuning[cabinet, 3];
                    strength.Value = arcadeToolYaw[cabinet] != null
                        ? Mathf.Clamp(strength.Value + direction * 2f, -90f, 90f)
                        : Mathf.Clamp(strength.Value + direction * 0.05f, 0.5f, 1.5f);
                    break;
                case 6:
                    if (cabinet == ShootingGalleryCalibration || cabinet == WaterRaceCalibration)
                    {
                        var roll = cabinet == ShootingGalleryCalibration ? shootTheStarRoll : waterRaceRoll;
                        roll.Value = Mathf.Repeat(roll.Value + direction * 2f + 180f, 360f) - 180f;
                        break;
                    }
                    return;
                case 7:
                    for (int setting = 0; setting < 4; setting++)
                    {
                        if (arcadeTuning[cabinet, setting] != null)
                            arcadeTuning[cabinet, setting].Value = ArcadeDefaults[cabinet, setting];
                    }
                    if (arcadeAim[cabinet] != null)
                        arcadeAim[cabinet].Value = cabinet == SuperHoopsCalibration || cabinet == BalloonTimeCalibration ||
                            cabinet == BasketballShotCalibration
                            ? ArcadeAimMode.Controller : ArcadeAimMode.HorizontalGaze;
                    if (arcadeToolYaw[cabinet] != null)
                        arcadeToolYaw[cabinet].Value = cabinet == WhacABotCalibration ? 70f :
                            cabinet == ShootingGalleryCalibration ? -16f : 0f;
                    if (cabinet == ShootingGalleryCalibration) shootTheStarRoll.Value = 88f;
                    if (cabinet == WaterRaceCalibration) waterRaceRoll.Value = 0f;
                    if (cabinet == PowerPuckCalibration)
                    {
                        powerPuckCenter.Value = 0f;
                        powerPuckControllerAim.Value = true;
                        arcadeTuning[PowerPuckCalibration, 0].Value = 1f;
                        arcadeTuning[PowerPuckCalibration, 2].Value = 1f;
                    }
                    break;
                case 8:
                    arcadeCalibrationPage = false;
                    settingsSelection = ArcadeMenuRow;
                    return;
                case 9:
                    SetVrSettingsOpen(false);
                    return;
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
            settingsTitle = ComfortText(panel, font, "VR Settings", 39, TextAnchor.MiddleLeft, 0, 356, 684, 66);
            for (int i = 0; i < SettingRows; i++)
            {
                float y = SettingsTop - (i + 0.5f) * RowHeight;
                RectTransform row = ComfortRect(panel, "Setting", 0, y, 686, 43);
                settingsRows[i] = row.gameObject.AddComponent<Image>();
                settingsRows[i].raycastTarget = false;
                settingsLabels[i] = ComfortText(row, font, ComfortLabels[i],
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
            {
                bool visible = i < VisibleSettingRows;
                settingsRows[i].gameObject.SetActive(visible);
                if (!visible) continue;
                settingsRows[i].color = i == settingsSelection
                    ? new Color(0.12f, 0.31f, 0.37f) : new Color(0.07f, 0.11f, 0.16f);
                settingsLabels[i].text = (arcadeCalibrationPage ? CalibrationLabels : ComfortLabels)[i];
            }
            settingsTitle.text = arcadeCalibrationPage ? "Arcade calibration" : "VR Settings";
            settingsHelp.text = (arcadeCalibrationPage ? "Grip offsets follow the hand" : "Point + trigger") +
                " | " + (BindingSupportHandIndex == 0 ? "Left" : "Right") +
                " stick adjusts | " + (BindingActionHandIndex == 0 ? "Left" : "Right") + " B closes";
            if (arcadeCalibrationPage)
            {
                int cabinet = arcadeCalibrationCabinet;
                settingsValues[0].text = "<  " + ArcadeCabinets[cabinet] + "  >";
                for (int axis = 0; axis < 3; axis++)
                {
                    var offset = arcadeTuning[cabinet, axis];
                    settingsValues[1 + axis].text = offset == null ? "—" :
                        "<  " + (offset.Value * 100f).ToString("+0.0;-0.0;0.0") + " cm  >";
                }
                ArcadeAimMode? aim = arcadeAim[cabinet]?.Value;
                settingsValues[4].text = aim == null ? "—" : "<  " +
                    (aim == ArcadeAimMode.HorizontalGaze ? "Horizontal gaze" :
                     aim == ArcadeAimMode.FullGaze ? "Full gaze" : "Controller") + "  >";
                if (cabinet == PowerPuckCalibration)
                {
                    settingsLabels[1].text = "Side motion";
                    settingsLabels[2].text = "Paddle center";
                    settingsLabels[3].text = "Wrist turn";
                    settingsLabels[5].text = "Sensitivity";
                    settingsValues[1].text = "<  " + arcadeTuning[cabinet, 0].Value.ToString("P0") + "  >";
                    settingsValues[2].text = "<  " + powerPuckCenter.Value.ToString("+0;-0;0") + "°  >";
                    settingsValues[3].text = "<  " + arcadeTuning[cabinet, 2].Value.ToString("P0") + "  >";
                    settingsValues[4].text = powerPuckControllerAim.Value ? "<  Controller  >" : "<  Stock gaze  >";
                }
                settingsValues[5].text = "<  " + arcadeTuning[cabinet, 3].Value.ToString("P0") + "  >";
                if (arcadeToolYaw[cabinet] != null)
                {
                    settingsLabels[4].text = "Yaw";
                    settingsLabels[5].text = "Pitch";
                    settingsValues[4].text = "<  " + arcadeToolYaw[cabinet].Value.ToString("+0;-0;0") + "°  >";
                    settingsValues[5].text = "<  " + arcadeTuning[cabinet, 3].Value.ToString("+0;-0;0") + "°  >";
                }
                settingsValues[6].text = "—";
                settingsValues[7].text = "Restore defaults";
                if (cabinet == ShootingGalleryCalibration || cabinet == WaterRaceCalibration)
                {
                    settingsLabels[6].text = "Roll";
                    float roll = cabinet == ShootingGalleryCalibration ? shootTheStarRoll.Value : waterRaceRoll.Value;
                    settingsValues[6].text = "<  " + roll.ToString("+0;-0;0") + "°  >";
                }
                settingsValues[8].text = "VR Settings";
                settingsValues[9].text = "Done";
                return;
            }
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
            settingsValues[ArcadeMenuRow].text = "Open";
            settingsValues[13].text = "Done";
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
            if (vrSettingsCanvas == null || !TryGetTrackedActionAim(out Ray ray))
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

            // The stock seat already provides the baseline, including in bumper cars.
            return Vector3.up * VrArcadeMath.SeatHeight(vrHeight?.Value ?? 0f, vrSeated?.Value == true);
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
            if (!VrTeleportSelected || !CanUseMotionInput || !CanApplyOnFootBodyFollow() ||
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
