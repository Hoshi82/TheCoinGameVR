using System;
using HarmonyLib;
using HutongGames.PlayMaker;
using MelonLoader;
using Rewired;
using Rewired.Integration.PlayMaker;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private const float CoinButtonRadius = 0.065f;
        private bool coinButtonHookReady, coinButtonArmed;
        private int coinDropperSeenFrame = -1;
        private float coinButtonQueuedUntil;
        private Transform coinReader;
        private Vector3 coinButtonLocalPosition, coinButtonLocalNormal;
        private Fsm coinDropper;
        private GameObject coinButton;
        private Material coinButtonMaterial;
        private bool CoinButtonQueryActive { get; set; }

        private void InstallCoinPusherButton()
        {
            if (motionOwner != this)
                return;
            try
            {
                var action = AccessTools.Method(typeof(RewiredPlayerGetButton), "DoUpdate");
                if (action == null)
                    throw new MissingMethodException(typeof(RewiredPlayerGetButton).FullName, "DoUpdate");
                motionPatches.Patch(action,
                    prefix: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(PollCoinButton)),
                    finalizer: new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(EndCoinButtonPoll)));
                coinButtonHookReady = true;
                MelonLogger.Msg("MOTION 0.7: Physical coin-drop button enabled for supported coin pushers.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("MOTION 0.7: Coin pusher hook unavailable: " + ex.Message);
            }
        }

        private void RememberCoinPusherReader(RaycastHit hit)
        {
            if (!coinButtonHookReady || hit.collider.name != "POWER CNTRLR")
                return;
            SampleMotionInput();
            if ((motionReleased & TriggerButtons) == 0)
                return;

            ResetCoinPusherButton();
            coinReader = hit.collider.transform;
            Vector3 towardPlayer = hit.normal.normalized;
            coinButtonLocalPosition = coinReader.InverseTransformPoint(
                hit.point + towardPlayer * 0.15f + Vector3.up * 0.16f);
            coinButtonLocalNormal = coinReader.InverseTransformDirection(towardPlayer);
        }

        private static void PollCoinButton(RewiredPlayerGetButton __instance, out bool __state)
        {
            var owner = motionOwner;
            __state = owner?.CoinButtonQueryActive == true;
            if (owner == null)
                return;
            owner.CoinButtonQueryActive = false;
            if (!owner.coinButtonHookReady || owner.coinReader == null ||
                __instance.State?.Name != "Idle" || __instance.Fsm?.Name != "Coin Dropper FSM" ||
                __instance.playerId?.Value != 0 || __instance.actionName?.Value != "Interact" ||
                !owner.HasCoinButtonContext())
                return;

            Fsm fsm = __instance.Fsm;
            GameObject dropper = fsm.GameObject;
            if (dropper == null || (dropper.transform.position - owner.coinReader.position).sqrMagnitude > 6.25f)
                return;

            owner.coinDropper = fsm;
            owner.coinDropperSeenFrame = Time.frameCount;
            if (owner.coinButtonQueuedUntil > Time.unscaledTime)
            {
                owner.coinButtonQueuedUntil = 0f;
                owner.CoinButtonQueryActive = true;
                MelonLogger.Msg("MOTION 0.7: Physical button sent coin drop at " + dropper.name);
            }
        }

        private static void EndCoinButtonPoll(bool __state)
        {
            if (motionOwner != null)
                motionOwner.CoinButtonQueryActive = __state;
        }

        private bool HasCoinButtonContext()
        {
            return CanUseMotionInput && handAimEnabled && ReInput.isReady &&
                HasActiveMap(ReInput.players.GetPlayer(0), "Interact");
        }

        private void UpdateCoinPusherButton()
        {
            if (coinReader == null || coinDropper == null || Time.frameCount - coinDropperSeenFrame > 8 ||
                !HasCoinButtonContext() || !TryGetActionHandAim(out Ray hand))
            {
                HideCoinPusherButton();
                return;
            }

            Vector3 center = coinReader.TransformPoint(coinButtonLocalPosition);
            Vector3 normal = coinReader.TransformDirection(coinButtonLocalNormal).normalized;
            Vector3 tipOffset = hand.GetPoint(0.045f) - center;
            float depth = Vector3.Dot(tipOffset, normal);
            bool linedUp = (tipOffset - depth * normal).sqrMagnitude <= CoinButtonRadius * CoinButtonRadius;

            // A press starts in front of the button and crosses its face. Moving
            // sideways into it or keeping the controller there does not repeat.
            if (!linedUp)
                coinButtonArmed = false;
            else if (depth > 0.04f && depth < 0.25f)
                coinButtonArmed = true;
            else if (coinButtonArmed && depth <= 0.015f && depth >= -0.1f)
            {
                coinButtonArmed = false;
                coinButtonQueuedUntil = Time.unscaledTime + 0.18f;
            }

            EnsureCoinPusherButton();
            coinButton.transform.SetPositionAndRotation(center, Quaternion.LookRotation(normal));
            coinButton.SetActive(true);
            if (coinButtonMaterial != null)
                coinButtonMaterial.color = linedUp && depth <= 0.015f && depth >= -0.1f
                    ? new Color(1f, 0.8f, 0.2f) : new Color(0.1f, 0.9f, 0.85f);
        }

        private void EnsureCoinPusherButton()
        {
            if (coinButton != null)
                return;

            coinButton = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coinButton.name = "TCGVR Coin Drop Button";
            coinButton.transform.localScale = new Vector3(0.13f, 0.13f, 0.035f);
            var collider = coinButton.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            if (coinButtonMaterial == null)
            {
                Shader shader = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                if (shader != null)
                    coinButtonMaterial = new Material(shader);
            }
            if (coinButtonMaterial != null)
                coinButton.GetComponent<Renderer>().sharedMaterial = coinButtonMaterial;
            MelonLogger.Msg("MOTION 0.7: Coin-drop button shown at " + coinReader.name);
        }

        private void HideCoinPusherButton()
        {
            coinButtonArmed = false;
            coinButtonQueuedUntil = 0f;
            if (coinButton != null && coinButton.activeSelf)
                coinButton.SetActive(false);
        }

        private void ResetCoinPusherButton()
        {
            HideCoinPusherButton();
            coinReader = null;
            coinDropper = null;
            coinDropperSeenFrame = -1;
        }

        private void DestroyCoinPusherButton()
        {
            ResetCoinPusherButton();
            if (coinButton != null)
                UnityEngine.Object.Destroy(coinButton);
            if (coinButtonMaterial != null)
                UnityEngine.Object.Destroy(coinButtonMaterial);
        }
    }
}
