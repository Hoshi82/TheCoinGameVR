using MelonLoader;
using Rewired;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private enum VrTurnMode { Smooth, Snap, Stock }

        private MelonPreferences_Category vrTurnSettings;
        private MelonPreferences_Entry<VrTurnMode> vrTurnMode;
        private MelonPreferences_Entry<float> smoothTurnSpeed;
        private MelonPreferences_Entry<float> snapTurnAngle;
        private float filteredTurnAxis;
        private bool snapTurnLatched;

        private bool CanDriveVrTurn => vrTurnMode != null && vrTurnMode.Value != VrTurnMode.Stock &&
            CanUseMotionInput && pmCameraBindingReady && pmEulerX != null;

        private void InitializeVrTurning()
        {
            vrTurnSettings = MelonPreferences.CreateCategory("TheCoinGameVR", "The Coin Game VR");
            vrTurnMode = vrTurnSettings.CreateEntry("TurnMode", VrTurnMode.Smooth, "Turn mode");
            smoothTurnSpeed = vrTurnSettings.CreateEntry("SmoothTurnSpeed", 110f, "Smooth turn degrees per second");
            snapTurnAngle = vrTurnSettings.CreateEntry("SnapTurnAngle", 30f, "Snap turn degrees");
            InitializeMotionInputPolicy();
            InitializeVrComfortSettings();
            MelonLogger.Msg("MOTION 0.9: F1 switches smooth, snap, and stock turning. Bracket keys adjust speed or angle.");
        }

        private void ResetVrTurnInput()
        {
            filteredTurnAxis = 0f;
            snapTurnLatched = true;
        }

        private void UpdateVrTurnSettings()
        {
            if (vrTurnSettings == null)
                return;

            bool changed = false;
            if (Input.GetKeyDown(KeyCode.F1))
            {
                vrTurnMode.Value = vrTurnMode.Value == VrTurnMode.Smooth ? VrTurnMode.Snap
                    : vrTurnMode.Value == VrTurnMode.Snap ? VrTurnMode.Stock : VrTurnMode.Smooth;
                ResetVrTurnInput();
                changed = true;
            }

            int step = (Input.GetKeyDown(KeyCode.RightBracket) ? 1 : 0) -
                (Input.GetKeyDown(KeyCode.LeftBracket) ? 1 : 0);
            if (step != 0 && vrTurnMode.Value != VrTurnMode.Stock)
            {
                if (vrTurnMode.Value == VrTurnMode.Snap)
                    snapTurnAngle.Value = Mathf.Clamp(snapTurnAngle.Value + step * 5f, 15f, 90f);
                else
                    smoothTurnSpeed.Value = Mathf.Clamp(smoothTurnSpeed.Value + step * 15f, 30f, 240f);
                changed = true;
            }

            if (changed)
            {
                vrTurnSettings.SaveToFile(false);
                MelonLogger.Msg("MOTION 0.9: Turning=" + vrTurnMode.Value + ", smooth=" +
                    smoothTurnSpeed.Value + " deg/s, snap=" + snapTurnAngle.Value + " deg");
            }
        }

        private void ApplyVrStickTurn()
        {
            if (!CanDriveVrTurn || !ReInput.isReady)
            {
                ResetVrTurnInput();
                return;
            }

            SampleMotionInput();
            float axis = lookStick.x;
            bool snap = vrTurnMode.Value == VrTurnMode.Snap;
            if (snap && Mathf.Abs(axis) < 0.25f)
            {
                snapTurnLatched = false;
                return;
            }
            if (axis == 0f && filteredTurnAxis == 0f)
                return;

            Player player = ReInput.players.GetPlayer(0);
            if (!HasActiveMap(player, "LookX") && !HasActiveMap(player, "CamLookX"))
            {
                ResetVrTurnInput();
                return;
            }

            float turn;
            if (snap)
            {
                if (snapTurnLatched || Mathf.Abs(axis) < 0.65f)
                    return;
                snapTurnLatched = true;
                turn = Mathf.Sign(axis) * Mathf.Clamp(snapTurnAngle.Value, 15f, 90f);
            }
            else
            {
                float elapsed = Mathf.Min(Time.unscaledDeltaTime, 0.06f);
                float shaped = axis * Mathf.Lerp(0.65f, 1f, Mathf.Abs(axis));
                filteredTurnAxis = Mathf.Lerp(filteredTurnAxis, shaped, 1f - Mathf.Exp(-elapsed / 0.045f));
                if (Mathf.Abs(filteredTurnAxis) < 0.002f)
                    filteredTurnAxis = 0f;
                turn = filteredTurnAxis * Mathf.Clamp(smoothTurnSpeed.Value, 30f, 240f) * elapsed;
            }

            if (turn != 0f)
                WriteFsmFloat(pmEulerX, ReadFsmFloat(pmEulerX, 0f) + turn);
        }
    }
}
