using System.Collections.Generic;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MelonLoader;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private struct TutorialPanelState
        {
            public float Alpha;
            public bool BlocksRaycasts;
            public bool Interactable;
            public bool AddedToPanel;
        }

        private readonly Dictionary<CanvasGroup, TutorialPanelState> hiddenTutorialPanels =
            new Dictionary<CanvasGroup, TutorialPanelState>();
        private bool hideVrTutorialPanels = true;
        private bool tutorialPanelsNeedScan = true;

        private void UpdateVrTutorialPanels()
        {
            if (Input.GetKeyDown(KeyCode.F3))
            {
                hideVrTutorialPanels = !hideVrTutorialPanels;
                tutorialPanelsNeedScan = true;
                MelonLogger.Msg("MOTION 0.6.1: VR tutorial panels " + (hideVrTutorialPanels ? "hidden" : "visible"));
            }

            if (!CanReadMotionInput || !hideVrTutorialPanels)
            {
                RestoreVrTutorialPanels();
                return;
            }

            if (!sessionStarted || !tutorialPanelsNeedScan)
                return;

            tutorialPanelsNeedScan = false;
            int previousCount = hiddenTutorialPanels.Count;
            foreach (PlayMakerFSM controller in UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>(true))
            {
                if (controller.FsmName != "HINTS HKey CNTRLR FSM")
                    continue;

                foreach (FsmState state in controller.Fsm.States)
                {
                    if (state.Name != "Move Up" && state.Name != "Move Down")
                        continue;

                    foreach (FsmStateAction action in state.Actions)
                    {
                        if (action is SetProperty property &&
                            property.targetProperty?.PropertyName == "anchoredPosition.y" &&
                            property.targetProperty.TargetObject?.Value is RectTransform rect &&
                            rect != null && rect.GetComponent<Canvas>() == null)
                            HideVrTutorialPanel(rect);
                    }
                }
            }

            foreach (RectTransform rect in UnityEngine.Object.FindObjectsOfType<RectTransform>(true))
            {
                if (rect.name == "Panel_GAME HINTS MENU" || rect.name == "Panel_GAME INSTRUCTIONS")
                    HideVrTutorialPanel(rect);
            }

            int added = hiddenTutorialPanels.Count - previousCount;
            if (added > 0)
                MelonLogger.Msg("MOTION 0.6.1: Hidden tutorial panels: " + added);
        }

        private void HideVrTutorialPanel(RectTransform rect)
        {
            CanvasGroup group = rect.GetComponent<CanvasGroup>();
            bool added = group == null;
            if (added)
                group = rect.gameObject.AddComponent<CanvasGroup>();
            if (hiddenTutorialPanels.ContainsKey(group))
                return;

            hiddenTutorialPanels.Add(group, new TutorialPanelState
            {
                Alpha = group.alpha,
                BlocksRaycasts = group.blocksRaycasts,
                Interactable = group.interactable,
                AddedToPanel = added
            });
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private void RestoreVrTutorialPanels()
        {
            foreach (var entry in hiddenTutorialPanels)
            {
                CanvasGroup group = entry.Key;
                if (group == null)
                    continue;
                group.alpha = entry.Value.Alpha;
                group.blocksRaycasts = entry.Value.BlocksRaycasts;
                group.interactable = entry.Value.Interactable;
                if (entry.Value.AddedToPanel)
                    UnityEngine.Object.Destroy(group);
            }
            if (hiddenTutorialPanels.Count > 0)
                tutorialPanelsNeedScan = true;
            hiddenTutorialPanels.Clear();
        }
    }
}
