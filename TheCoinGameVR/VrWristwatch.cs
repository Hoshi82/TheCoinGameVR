using System.Collections.Generic;
using HutongGames.PlayMaker;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private const string WristwatchCanvasName = "Canvas_INGAME Watch";
        private Canvas wristwatchCanvas;
        private FsmBool watchOpenVariable;
        private bool lastWristwatchOpen;
        private GameObject watchPointer, watchPointerTarget;
        private Material watchPointerMaterial;
        private EventSystem watchPointerEventSystem;
        private PointerEventData watchPointerEvent;
        private readonly List<RaycastResult> watchPointerHits = new List<RaycastResult>();
        private GraphicRaycaster[] watchRaycasters;
        private CanvasState originalVrWatchLayout;
        private CanvasScaler watchCanvasScaler;
        private Font watchReadingFont;
        private RectTransform watchLargeReader;
        private Text watchLargeReaderText;
        private Graphic watchMessageBody;
        private string watchDisplayedMessage;
        private readonly List<System.Action> restoreWatchText = new List<System.Action>();
        private float originalWatchScaleFactor, originalWatchPixelsPerUnit;
        private const float WatchPixelsPerUnit = 2f;
        private bool vrWatchLayoutNeedsUpdate;
        private long watchPointerTicks;
        private readonly List<Transform> watchForegroundObjects = new List<Transform>();
        private readonly List<int> watchOriginalLayers = new List<int>();
        private int watchForegroundLayer = -1;
        private bool removeVrSkyDither = true, vrSkyDitherLogged;
        private static readonly int SkyDitherProperty = Shader.PropertyToID("_DitheringIntensity");

        private bool IsVrWatchOpen => watchOpenVariable?.Value == true;

        private void UpdateVrSkyDitherToggle()
        {
            if (Input.GetKeyDown(KeyCode.F2))
            {
                removeVrSkyDither = !removeVrSkyDither;
                MelonLogger.Msg("MOTION 0.9.2: Sky dithering " + (removeVrSkyDither ? "off in VR" : "stock"));
            }
        }

        private void BeginWatchForeground()
        {
            bool watchActive = IsVrWatchOpen && wristwatchCanvas != null && wristwatchCanvas.isActiveAndEnabled &&
                wristwatchCanvas.renderMode == RenderMode.WorldSpace;
            bool settingsActive = vrSettingsOpen && vrSettingsCanvas != null && vrSettingsCanvas.isActiveAndEnabled;
            bool tunnelActive = vrTunnelCanvas != null && vrTunnelCanvas.isActiveAndEnabled;
            bool toastActive = inputToastCanvas != null && inputToastCanvas.isActiveAndEnabled;
            if (!watchActive && !settingsActive && !tunnelActive && !toastActive)
                return;

            for (int layer = 31; layer >= 8; layer--)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                {
                    watchForegroundLayer = layer;
                    break;
                }
            }
            if (watchForegroundLayer < 0)
                return;

            if (watchActive)
                wristwatchCanvas.GetComponentsInChildren(true, watchForegroundObjects);
            if (watchActive && watchPointer != null && watchPointer.activeSelf)
                watchForegroundObjects.Add(watchPointer.transform);
            AddVrComfortForeground(settingsActive, tunnelActive, watchForegroundObjects);
            if (toastActive)
            {
                inputToastCanvas.GetComponentsInChildren(true, inputToastForeground);
                watchForegroundObjects.AddRange(inputToastForeground);
            }
            foreach (Transform item in watchForegroundObjects)
            {
                watchOriginalLayers.Add(item.gameObject.layer);
                item.gameObject.layer = watchForegroundLayer;
            }
        }

        private void EndWatchForeground()
        {
            for (int i = 0; i < watchOriginalLayers.Count; i++)
            {
                if (watchForegroundObjects[i] != null)
                    watchForegroundObjects[i].gameObject.layer = watchOriginalLayers[i];
            }
            watchForegroundObjects.Clear();
            watchOriginalLayers.Clear();
            watchForegroundLayer = -1;
        }

        private void RenderEyeWithWatchForeground(Camera eye)
        {
            int mask = eye.cullingMask;
            CameraClearFlags clear = eye.clearFlags;
            Material sky = CanReadMotionInput && removeVrSkyDither ? RenderSettings.skybox : null;
            bool changeSky = sky != null && sky.shader != null &&
                sky.shader.name.StartsWith("Enviro/", System.StringComparison.Ordinal) &&
                sky.HasProperty(SkyDitherProperty);
            float dithering = changeSky ? sky.GetFloat(SkyDitherProperty) : 0f;
            try
            {
                if (changeSky && dithering != 0f)
                {
                    sky.SetFloat(SkyDitherProperty, 0f);
                    if (!vrSkyDitherLogged)
                    {
                        vrSkyDitherLogged = true;
                        MelonLogger.Msg("MOTION 0.9.2: Suppressing Enviro sky dithering in stereo (" + dithering + ").");
                    }
                }

                if (watchForegroundLayer < 0)
                {
                    eye.Render();
                    return;
                }

                int foreground = 1 << watchForegroundLayer;
                eye.cullingMask = mask & ~foreground;
                eye.Render();
                eye.cullingMask = foreground;
                eye.clearFlags = CameraClearFlags.Depth;
                PositionVrTunnelForEye(eye);
                eye.Render();
            }
            finally
            {
                if (changeSky && dithering != 0f && sky != null)
                    sky.SetFloat(SkyDitherProperty, dithering);
                if (watchForegroundLayer >= 0)
                {
                    eye.cullingMask = mask;
                    eye.clearFlags = clear;
                }
            }
        }

        private void UpdateVrWristwatch()
        {
            if (!vrMasterWanted || !sessionStarted)
            {
                RestoreVrWatchLayout();
                ResetVrWatchPointer();
                return;
            }

            if (watchOpenVariable == null && playerRoot != null)
                watchOpenVariable = FsmVariables.GlobalVariables?.FindFsmBool("WATCH MenuIsOpen");

            bool open = IsVrWatchOpen;
            if (open != lastWristwatchOpen)
            {
                lastWristwatchOpen = open;
                MelonLogger.Msg("MOTION 0.8.1: Watch " + (open ? "opened" : "closed"));
            }

            if (!open || !CanReadMotionInput)
            {
                RestoreVrWatchLayout();
                ResetVrWatchPointer();
                return;
            }

            SampleMotionInput();
            UpdateLargeWatchReader();
            if ((motionPressed & TriggerButtons) == 0 || watchPointerTarget == null ||
                wristwatchCanvas == null || watchPointerEventSystem != EventSystem.current ||
                !watchPointerTarget.activeInHierarchy)
                return;

            GameObject selected = watchPointerTarget;
            watchPointerEventSystem.SetSelectedGameObject(selected);
            watchPointerEvent.pressPosition = watchPointerEvent.position;
            ExecuteEvents.Execute(selected, watchPointerEvent, ExecuteEvents.pointerClickHandler);
        }

        private void SetVrWatchCanvas(Canvas canvas)
        {
            if (wristwatchCanvas == canvas && watchRaycasters != null)
                return;
            wristwatchCanvas = canvas;
            watchRaycasters = canvas.GetComponentsInChildren<GraphicRaycaster>(true);
        }

        private bool PreparePersistentVrWatch(Canvas canvas, Camera eyeCamera)
        {
            if (!CanReadMotionInput) return false;
            if (!canvas.isRootCanvas || !IsSourceCanvasVisible(canvas) ||
                !(canvas.transform is RectTransform rect) || playerCamera == null)
                return false;

            if (originalVrWatchLayout.Canvas != canvas)
            {
                if (originalVrWatchLayout.Canvas != null)
                    return false;
                Vector2 pixels = rect.rect.size;
                if (pixels.x <= 1f || pixels.y <= 1f)
                    return false;

                originalVrWatchLayout = new CanvasState
                {
                    Canvas = canvas,
                    RenderMode = canvas.renderMode,
                    WorldCamera = canvas.worldCamera,
                    PlaneDistance = canvas.planeDistance,
                    Rect = rect,
                    AnchorMin = rect.anchorMin,
                    AnchorMax = rect.anchorMax,
                    Pivot = rect.pivot,
                    SizeDelta = rect.sizeDelta,
                    AnchoredPosition = rect.anchoredPosition,
                    LocalPosition = rect.localPosition,
                    LocalRotation = rect.localRotation,
                    LocalScale = rect.localScale
                };
                originalWatchScaleFactor = canvas.scaleFactor;
                watchCanvasScaler = canvas.GetComponent<CanvasScaler>();
                canvas.renderMode = RenderMode.WorldSpace;
                // World-space CanvasScaler uses this factor to rasterize legacy UI text.
                if (watchCanvasScaler != null && watchCanvasScaler.isActiveAndEnabled)
                {
                    originalWatchPixelsPerUnit = watchCanvasScaler.dynamicPixelsPerUnit;
                    watchCanvasScaler.dynamicPixelsPerUnit =
                        Mathf.Max(originalWatchPixelsPerUnit, WatchPixelsPerUnit);
                }
                else
                    watchCanvasScaler = null;
                canvas.scaleFactor = Mathf.Max(canvas.scaleFactor, WatchPixelsPerUnit,
                    watchCanvasScaler != null ? watchCanvasScaler.dynamicPixelsPerUnit : 0f);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = pixels;
                SizeVrWatch(rect, pixels);
                SetVrWatchCanvas(canvas);
                ApplyVrWatchMessageTypography(canvas);
                CreateLargeWatchReader(canvas);
                vrWatchLayoutNeedsUpdate = true;
                MelonLogger.Msg("MOTION 0.9.1: Retained watch layout while open.");
            }
            if (canvas.worldCamera != eyeCamera)
                canvas.worldCamera = eyeCamera;
            PositionVrWatch(rect, eyeCamera);
            return true;
        }

        private static bool TryGetWatchMessageRegion(Transform label, Transform canvas, out bool reader)
        {
            for (Transform parent = label; parent != null && parent != canvas; parent = parent.parent)
            {
                reader = parent.name == "Panel_MESSAGE READER CNTRL";
                if (reader || parent.name == "Panel_ALL MESSAGES" || parent.name == "Content_ALL MESSAGES")
                    return true;
            }
            reader = false;
            return false;
        }

        private void ApplyVrWatchMessageTypography(Canvas canvas)
        {
            if (watchReadingFont == null)
                watchReadingFont = Font.CreateDynamicFontFromOSFont("Segoe UI", 48);
            Color readableText = new Color(0.97f, 0.97f, 0.97f);

            foreach (Text label in canvas.GetComponentsInChildren<Text>(true))
            {
                if (!TryGetWatchMessageRegion(label.transform, canvas.transform, out bool reader))
                    continue;

                Font font = label.font;
                Color color = label.color;
                int size = label.fontSize;
                int bestFitMax = label.resizeTextMaxSize;
                restoreWatchText.Add(() =>
                {
                    if (label == null)
                        return;
                    label.font = font;
                    label.color = color;
                    label.fontSize = size;
                    label.resizeTextMaxSize = bestFitMax;
                });

                if (watchReadingFont != null)
                    label.font = watchReadingFont;
                label.color = new Color(readableText.r, readableText.g, readableText.b, color.a);
                float multiplier = reader ? 1.30f : 1.12f;
                label.fontSize = Mathf.RoundToInt(size * multiplier);
                label.resizeTextMaxSize = Mathf.RoundToInt(bestFitMax * multiplier);
            }

            TMP_FontAsset readingFont = TMP_Settings.defaultFontAsset;
            foreach (TextMeshProUGUI label in canvas.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (!TryGetWatchMessageRegion(label.transform, canvas.transform, out bool reader))
                    continue;

                TMP_FontAsset font = label.font;
                Material material = label.fontSharedMaterial;
                Color color = label.color;
                float size = label.fontSize;
                float maxSize = label.fontSizeMax;
                restoreWatchText.Add(() =>
                {
                    if (label == null)
                        return;
                    label.font = font;
                    label.fontSharedMaterial = material;
                    label.color = color;
                    label.fontSize = size;
                    label.fontSizeMax = maxSize;
                });

                if (readingFont != null)
                {
                    label.font = readingFont;
                    label.fontSharedMaterial = readingFont.material;
                }
                label.color = new Color(readableText.r, readableText.g, readableText.b, color.a);
                float multiplier = reader ? 1.30f : 1.12f;
                label.fontSize = size * multiplier;
                label.fontSizeMax = maxSize * multiplier;
            }

            MelonLogger.Msg("MOTION 1.1.9: Retuned watch message labels: " + restoreWatchText.Count);
        }

        private void CreateLargeWatchReader(Canvas canvas)
        {
            if (watchReadingFont == null)
                return;

            foreach (Graphic label in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if ((label.name == "Text_MessageDATA" || label.name == "Text_Message") &&
                    (label is Text || label is TextMeshProUGUI) &&
                    TryGetWatchMessageRegion(label.transform, canvas.transform, out bool reader) && reader)
                {
                    watchMessageBody = label;
                    if (label.name == "Text_MessageDATA")
                        break;
                }
            }
            if (watchMessageBody == null)
                return;

            var panel = new GameObject("VR Large Message Reader", typeof(RectTransform),
                typeof(Image), typeof(RectMask2D));
            watchLargeReader = (RectTransform)panel.transform;
            watchLargeReader.SetParent(canvas.transform, false);
            watchLargeReader.anchorMin = new Vector2(0.06f, 0.14f);
            watchLargeReader.anchorMax = new Vector2(0.94f, 0.80f);
            watchLargeReader.offsetMin = watchLargeReader.offsetMax = Vector2.zero;
            Image background = panel.GetComponent<Image>();
            background.color = new Color(0.025f, 0.025f, 0.025f);
            background.raycastTarget = false;

            var body = new GameObject("Message", typeof(RectTransform), typeof(Text));
            watchLargeReaderText = body.GetComponent<Text>();
            watchLargeReaderText.font = watchReadingFont;
            watchLargeReaderText.color = Color.white;
            watchLargeReaderText.fontSize = Mathf.Max(18,
                Mathf.RoundToInt(((RectTransform)canvas.transform).rect.height * 0.046f));
            watchLargeReaderText.horizontalOverflow = HorizontalWrapMode.Wrap;
            watchLargeReaderText.verticalOverflow = VerticalWrapMode.Overflow;
            watchLargeReaderText.supportRichText = true;
            watchLargeReaderText.raycastTarget = false;
            RectTransform textRect = watchLargeReaderText.rectTransform;
            textRect.SetParent(watchLargeReader, false);
            textRect.anchorMin = new Vector2(0.05f, 1f);
            textRect.anchorMax = new Vector2(0.95f, 1f);
            textRect.pivot = new Vector2(0.5f, 1f);
            panel.SetActive(false);
            UpdateLargeWatchReader();
        }

        private void UpdateLargeWatchReader()
        {
            if (watchLargeReader == null || watchMessageBody == null)
                return;

            bool visible = watchMessageBody.isActiveAndEnabled;
            if (watchLargeReader.gameObject.activeSelf != visible)
            {
                watchLargeReader.gameObject.SetActive(visible);
                watchDisplayedMessage = null;
            }
            if (!visible)
                return;

            string message = watchMessageBody is Text legacy ? legacy.text :
                ((TextMeshProUGUI)watchMessageBody).text;
            RectTransform textRect = watchLargeReaderText.rectTransform;
            float padding = watchLargeReaderText.fontSize * 0.55f;
            if (watchDisplayedMessage != message)
            {
                watchDisplayedMessage = message;
                watchLargeReaderText.text = message;
                textRect.sizeDelta = new Vector2(0f, watchLargeReaderText.preferredHeight);
                textRect.anchoredPosition = new Vector2(0f, -padding);
            }
            float maxScroll = Mathf.Max(0f, textRect.rect.height + padding * 2f - watchLargeReader.rect.height);
            float scroll = textRect.anchoredPosition.y + padding;
            scroll = Mathf.Clamp(scroll - lookStick.y * watchLargeReader.rect.height * Time.unscaledDeltaTime,
                0f, maxScroll);
            textRect.anchoredPosition = new Vector2(0f, scroll - padding);
        }

        private void RestoreVrWatchLayout()
        {
            if (watchLargeReader != null)
            {
                watchLargeReader.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(watchLargeReader.gameObject);
            }
            watchLargeReader = null;
            watchLargeReaderText = null;
            watchMessageBody = null;
            watchDisplayedMessage = null;
            foreach (System.Action restore in restoreWatchText)
                restore();
            restoreWatchText.Clear();
            if (watchCanvasScaler != null)
                watchCanvasScaler.dynamicPixelsPerUnit = originalWatchPixelsPerUnit;
            watchCanvasScaler = null;
            RestoreHudCanvas(originalVrWatchLayout);
            if (originalVrWatchLayout.Canvas != null)
                originalVrWatchLayout.Canvas.scaleFactor = originalWatchScaleFactor;
            originalVrWatchLayout = default(CanvasState);
            vrWatchLayoutNeedsUpdate = false;
        }

        private void PositionVrWatch(RectTransform rect, Camera eyeCamera)
        {
            Transform view = playerCamera.transform;
            float distance = Mathf.Max(1.25f, eyeCamera.nearClipPlane + 0.16f);
            rect.SetPositionAndRotation(view.position + view.forward * distance - view.up * 0.086f,
                view.rotation);
        }

        private static void SizeVrWatch(RectTransform rect, Vector2 menuSize)
        {
            float width = Mathf.Min(1.95f, menuSize.x / menuSize.y * 1.36f);
            float scale = width / menuSize.x;
            Vector3 parentScale = rect.parent != null ? rect.parent.lossyScale : Vector3.one;
            rect.localScale = new Vector3(
                scale / Mathf.Max(0.00001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(0.00001f, Mathf.Abs(parentScale.y)),
                scale / Mathf.Max(0.00001f, Mathf.Abs(parentScale.z)));
        }

        private void UpdateVrWatchPointerForEye(Camera eyeCamera)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            UpdateVrWatchPointer(eyeCamera);
            watchPointerTicks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }

        private void UpdateVrWatchPointer(Camera eyeCamera)
        {
            // Use one shared pointer and raycast result for both eyes.
            if (eyeCamera != leftEyeCamera)
                return;

            watchPointerTarget = null;
            if (!IsVrWatchOpen || !CanReadMotionInput || wristwatchCanvas == null ||
                wristwatchCanvas.worldCamera != eyeCamera ||
                !(wristwatchCanvas.transform is RectTransform rect) || !TryGetTrackedActionAim(out Ray ray))
            {
                ResetVrWatchPointer();
                return;
            }

            var plane = new Plane(rect.forward, rect.position);
            if (!plane.Raycast(ray, out float distance))
            {
                ResetVrWatchPointer();
                return;
            }

            Vector3 world = ray.GetPoint(distance);
            Vector3 local = rect.InverseTransformPoint(world);
            if (!rect.rect.Contains(new Vector2(local.x, local.y)))
            {
                ResetVrWatchPointer();
                return;
            }

            EventSystem events = EventSystem.current;
            if (events != null)
            {
                if (watchPointerEventSystem != events)
                {
                    watchPointerEventSystem = events;
                    watchPointerEvent = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
                }

                watchPointerEvent.position = eyeCamera.WorldToScreenPoint(world);
                watchPointerHits.Clear();
                if (watchRaycasters == null || watchRaycasters.Length == 0)
                    events.RaycastAll(watchPointerEvent, watchPointerHits);
                else
                {
                    foreach (GraphicRaycaster raycaster in watchRaycasters)
                    {
                        if (raycaster != null && raycaster.isActiveAndEnabled)
                            raycaster.Raycast(watchPointerEvent, watchPointerHits);
                    }
                }

                GameObject front = FindFrontWatchGraphic(rect);
                if (front != null)
                {
                    GameObject clickable = ExecuteEvents.GetEventHandler<IPointerClickHandler>(front);
                    if (clickable != null && clickable.transform.IsChildOf(rect))
                        watchPointerTarget = clickable;
                }
            }

            EnsureVrWatchPointer();
            watchPointer.transform.position = world - rect.forward * 0.012f;
            if (watchPointerMaterial != null)
                watchPointerMaterial.color = watchPointerTarget != null
                    ? new Color(0.1f, 1f, 0.85f) : Color.white;
            if (!watchPointer.activeSelf)
                watchPointer.SetActive(true);
        }

        private GameObject FindFrontWatchGraphic(RectTransform rect)
        {
            RaycastResult best = default(RaycastResult);
            foreach (RaycastResult hit in watchPointerHits)
            {
                if (hit.gameObject == null || !hit.gameObject.transform.IsChildOf(rect))
                    continue;
                int layer = SortingLayer.GetLayerValueFromID(hit.sortingLayer);
                int bestLayer = SortingLayer.GetLayerValueFromID(best.sortingLayer);
                if (best.gameObject == null || layer > bestLayer ||
                    (layer == bestLayer && (hit.sortingOrder > best.sortingOrder ||
                    (hit.sortingOrder == best.sortingOrder && (hit.depth > best.depth ||
                    (hit.depth == best.depth && hit.distance < best.distance))))))
                    best = hit;
            }
            return best.gameObject;
        }

        private void EnsureVrWatchPointer()
        {
            if (watchPointer != null)
                return;

            watchPointer = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            watchPointer.name = "TCGVR Watch Pointer";
            watchPointer.transform.localScale = Vector3.one * 0.016f;
            var collider = watchPointer.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            if (watchPointerMaterial == null)
            {
                Shader shader = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                if (shader != null)
                    watchPointerMaterial = new Material(shader);
            }
            if (watchPointerMaterial != null)
                watchPointer.GetComponent<Renderer>().sharedMaterial = watchPointerMaterial;
        }

        private void ResetVrWatchPointer()
        {
            watchPointerTarget = null;
            if (watchPointer != null && watchPointer.activeSelf)
                watchPointer.SetActive(false);
        }

        private void DestroyVrWatchPointer()
        {
            RestoreVrWatchLayout();
            ResetVrWatchPointer();
            if (watchPointer != null)
                UnityEngine.Object.Destroy(watchPointer);
            if (watchPointerMaterial != null)
                UnityEngine.Object.Destroy(watchPointerMaterial);
            if (watchReadingFont != null)
                UnityEngine.Object.Destroy(watchReadingFont);
        }
    }
}
