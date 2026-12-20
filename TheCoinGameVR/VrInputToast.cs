using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private Canvas inputToastCanvas;
        private CanvasGroup inputToastGroup;
        private Text inputToastText;
        private string inputToastMessage;
        private float inputToastUntil;
        private readonly List<Transform> inputToastForeground = new List<Transform>();

        private void ShowVrInputToast()
        {
            string mode = inputMode.Value == VrInputMode.Classic ? "Classic" : inputMode.Value.ToString();
            string device = MotionInputSelected
                ? "Pointer: " + (DominantHandIndex == 0 ? "Left" : "Right") + "   |   Buttons: " + controllerBindings.Value
                : "VR Settings: click both sticks   |   F6: cycle mode";
            inputToastMessage = mode + " active\n" + device;
            inputToastUntil = Time.unscaledTime + 3f;
        }

        private void UpdateVrInputToast()
        {
            bool visible = vrMasterWanted && sessionStarted && playerCamera != null &&
                Time.unscaledTime < inputToastUntil && !string.IsNullOrEmpty(inputToastMessage);
            if (!visible)
            {
                if (inputToastCanvas != null) inputToastCanvas.gameObject.SetActive(false);
                return;
            }
            if (inputToastCanvas == null)
            {
                inputToastCanvas = CreateComfortCanvas("TCGVR Input Notification", new Vector2(1000f, 150f), 32700);
                inputToastGroup = inputToastCanvas.gameObject.AddComponent<CanvasGroup>();
                inputToastGroup.interactable = false;
                inputToastGroup.blocksRaycasts = false;
                var background = inputToastCanvas.gameObject.AddComponent<Image>();
                background.color = new Color(0.025f, 0.04f, 0.06f, 0.9f);
                background.raycastTarget = false;
                inputToastText = ComfortText(inputToastCanvas.transform,
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), "", 36,
                    TextAnchor.MiddleCenter, 0f, 0f, 960f, 138f);
            }
            inputToastCanvas.gameObject.SetActive(true);
            inputToastText.text = inputToastMessage;
            inputToastGroup.alpha = Mathf.Clamp01((inputToastUntil - Time.unscaledTime) / 0.4f);
            Transform view = playerCamera.transform;
            float distance = Mathf.Max(2f, playerCamera.nearClipPlane + 0.3f);
            inputToastCanvas.transform.SetPositionAndRotation(view.position + view.forward * distance + view.up * 0.25f,
                view.rotation);
            inputToastCanvas.transform.localScale = Vector3.one * 0.001f;
        }

        private void DestroyVrInputToast()
        {
            if (inputToastCanvas != null) UnityEngine.Object.Destroy(inputToastCanvas.gameObject);
            inputToastCanvas = null;
            inputToastGroup = null;
            inputToastText = null;
        }
    }
}
