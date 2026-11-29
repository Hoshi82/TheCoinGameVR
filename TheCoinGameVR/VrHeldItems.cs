using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private sealed class HeldItemVisual
        {
            internal MeshRenderer Source, Visual;
            internal MeshFilter Filter;
            internal readonly List<Material> Materials = new List<Material>();
            internal GameObject Object;
            internal bool SavedForceRenderingOff;
            internal bool Active;
            internal Vector3 GripOffset;
            internal Quaternion GripRotation;
        }

        private readonly Dictionary<MeshRenderer, HeldItemVisual> heldItemVisuals =
            new Dictionary<MeshRenderer, HeldItemVisual>();
        private readonly List<MeshRenderer> heldItemSources = new List<MeshRenderer>();
        private readonly List<MeshRenderer> staleItemSources = new List<MeshRenderer>();
        private readonly MaterialPropertyBlock heldItemProperties = new MaterialPropertyBlock();
        private Transform heldItemPlayerRoot;
        private bool heldItemVisualsFailed;

        private void BeginVrHeldItemVisuals()
        {
            if (heldItemVisualsFailed || !CanUseMotionInput || !CanApplyOnFootBodyFollow() ||
                motionTrackingCamera != playerCamera || bodyRenderer == null)
                return;
            try
            {
                if (heldItemPlayerRoot != playerRoot)
                {
                    ReleaseVrHeldItemVisuals();
                    heldItemPlayerRoot = playerRoot;
                }
                // Capture stock attachment poses BEFORE the arm bones are posed for VR.
                if (trackedHandRenderer != bodyRenderer)
                    BindVrHandBones();
                if (TCGVR_GetMotionSample(DominantHandIndex, out MotionSample sample) != 1 || sample.gripValid != 1)
                    return;
                Quaternion targetRotation = motionTrackingRotation *
                    new Quaternion(-sample.grx, -sample.gry, sample.grz, sample.grw);
                Vector3 targetPosition = motionTrackingOrigin + motionTrackingRotation *
                    new Vector3(sample.gx, sample.gy, -sample.gz);

                PruneVrHeldItemVisuals();
                for (int handIndex = 0; handIndex < trackedHands.Length; handIndex++)
                {
                    TrackedHand hand = trackedHands[handIndex];
                    if (hand.Wrist == null) continue;
                    Quaternion sourceRotation = hand.Wrist.rotation * Quaternion.Inverse(hand.GripToWrist);
                    Quaternion inverseSource = Quaternion.Inverse(sourceRotation);
                    heldItemSources.Clear();
                    hand.Wrist.GetComponentsInChildren(false, heldItemSources);
                    foreach (MeshRenderer source in heldItemSources)
                    {
                        if (!source.enabled || !source.gameObject.activeInHierarchy || source.forceRenderingOff ||
                            IsVrWatchAttachment(source.transform, hand.Wrist))
                            continue;
                        MeshFilter filter = source.GetComponent<MeshFilter>();
                        if (filter == null || filter.sharedMesh == null) continue;
                        // Proxies contain rendering components only. Never clone or move
                        // the gameplay object, its scripts, rigidbody, collider or parent.
                        HeldItemVisual item = GetVrHeldItemVisual(source);
                        Vector3 offset = inverseSource * (source.transform.position - hand.Wrist.position);
                        Quaternion relativeRotation = inverseSource * source.transform.rotation;
                        if (handIndex != DominantHandIndex)
                        {
                            offset = VrHeldItemMath.MirrorPosition(offset);
                            relativeRotation = VrHeldItemMath.MirrorRotation(relativeRotation);
                        }
                        item.GripOffset = offset;
                        item.GripRotation = relativeRotation;
                        item.Filter.sharedMesh = filter.sharedMesh;
                        source.GetSharedMaterials(item.Materials);
                        item.Visual.SetSharedMaterials(item.Materials);
                        source.GetPropertyBlock(heldItemProperties);
                        item.Visual.SetPropertyBlock(heldItemProperties);
                        item.Object.layer = source.gameObject.layer;
                        item.Object.transform.SetPositionAndRotation(targetPosition + targetRotation * offset,
                            targetRotation * relativeRotation);
                        item.Object.transform.localScale = source.transform.lossyScale;
                        item.SavedForceRenderingOff = source.forceRenderingOff;
                        item.Active = true;
                        source.forceRenderingOff = true;
                        item.Visual.enabled = true;
                    }
                }
            }
            catch (Exception ex)
            {
                EndVrHeldItemVisuals();
                heldItemVisualsFailed = true;
                MelonLogger.Warning("Left-hand item visuals disabled after an error; stock objects restored: " + ex);
            }
        }

        private void PositionVrHeldItemVisualsAtHand()
        {
            if (!CanUseMotionInput || TCGVR_GetMotionSample(DominantHandIndex, out MotionSample sample) != 1 ||
                sample.gripValid != 1) return;
            TrackedHand hand = trackedHands[DominantHandIndex];
            Vector3 position = motionTrackingOrigin + motionTrackingRotation * new Vector3(sample.gx, sample.gy, -sample.gz);
            Quaternion rotation = motionTrackingRotation * new Quaternion(-sample.grx, -sample.gry, sample.grz, sample.grw);
            // Arm IK can limit reach. Attach visuals to the wrist that was actually
            // rendered, rather than leaving them at an unreachable controller pose.
            if (hand.PoseApplied && hand.Wrist != null)
            {
                position = hand.Wrist.position;
                rotation = hand.Wrist.rotation * Quaternion.Inverse(hand.GripToWrist);
            }
            foreach (HeldItemVisual item in heldItemVisuals.Values)
            {
                if (!item.Active || item.Visual == null) continue;
                item.Object.transform.SetPositionAndRotation(position + rotation * item.GripOffset,
                    rotation * item.GripRotation);
                if (item.Source.name.IndexOf("PlayersClubCard", StringComparison.OrdinalIgnoreCase) < 0) continue;
                Bounds bounds = item.Filter.sharedMesh.bounds;
                Vector3 scale = VrHeldItemMath.FitCardScale(bounds.size, item.Source.transform.lossyScale);
                Vector3 size = Vector3.Scale(bounds.size, scale);
                Vector3 normal = Mathf.Abs(size.x) <= Mathf.Abs(size.y) && Mathf.Abs(size.x) <= Mathf.Abs(size.z)
                    ? Vector3.right : Mathf.Abs(size.y) <= Mathf.Abs(size.z) ? Vector3.up : Vector3.forward;
                Vector3 width = Mathf.Abs(size.x) >= Mathf.Abs(size.y) && Mathf.Abs(size.x) >= Mathf.Abs(size.z)
                    ? Vector3.right : Mathf.Abs(size.y) >= Mathf.Abs(size.z) ? Vector3.up : Vector3.forward;
                if (normal == width) continue;
                Quaternion cardRotation = Quaternion.LookRotation(rotation * Vector3.up, rotation * Vector3.right) *
                    Quaternion.Inverse(Quaternion.LookRotation(normal, width));
                Vector3 center = position + rotation * new Vector3(0f, 0.008f, 0.08f);
                if (hand.PoseApplied && hand.CardThumb != null && hand.CardIndex != null)
                    center = (hand.CardThumb.position + hand.CardIndex.position) * 0.5f + rotation * Vector3.up * 0.008f;
                item.Object.transform.localScale = scale;
                item.Object.transform.SetPositionAndRotation(
                    center - cardRotation * Vector3.Scale(bounds.center, scale), cardRotation);
            }
        }

        private static bool IsVrWatchAttachment(Transform item, Transform wrist)
        {
            for (Transform current = item; current != null; current = current.parent)
            {
                if (current.name.StartsWith("Watch_Modern", StringComparison.OrdinalIgnoreCase)) return true;
                if (current == wrist) break;
            }
            return false;
        }

        private HeldItemVisual GetVrHeldItemVisual(MeshRenderer source)
        {
            if (heldItemVisuals.TryGetValue(source, out HeldItemVisual item)) return item;
            var visualObject = new GameObject("TCGVR Held Item Visual - " + source.name);
            visualObject.hideFlags = HideFlags.HideAndDontSave;
            item = new HeldItemVisual { Source = source, Object = visualObject };
            // Register immediately so cleanup also covers partial construction failures.
            heldItemVisuals.Add(source, item);
            item.Filter = visualObject.AddComponent<MeshFilter>();
            item.Visual = visualObject.AddComponent<MeshRenderer>();
            item.Visual.enabled = false;
            item.Visual.shadowCastingMode = ShadowCastingMode.Off;
            item.Visual.receiveShadows = source.receiveShadows;
            item.Visual.lightProbeUsage = source.lightProbeUsage;
            item.Visual.reflectionProbeUsage = source.reflectionProbeUsage;
            MelonLogger.Msg("Motion held-item visual: " + source.name + " -> " +
                (DominantHandIndex == 0 ? "left" : "right") + " hand");
            return item;
        }

        private void EndVrHeldItemVisuals()
        {
            foreach (HeldItemVisual item in heldItemVisuals.Values)
            {
                if (item.Visual != null) item.Visual.enabled = false;
                if (item.Active && item.Source != null)
                    item.Source.forceRenderingOff = item.SavedForceRenderingOff;
                item.Active = false;
            }
        }

        private void PruneVrHeldItemVisuals()
        {
            staleItemSources.Clear();
            foreach (var entry in heldItemVisuals)
                if (entry.Key == null || (playerRoot != null && !entry.Key.transform.IsChildOf(playerRoot)))
                    staleItemSources.Add(entry.Key);
            foreach (MeshRenderer source in staleItemSources)
            {
                HeldItemVisual item = heldItemVisuals[source];
                if (item.Object != null) UnityEngine.Object.Destroy(item.Object);
                heldItemVisuals.Remove(source);
            }
        }

        private void ReleaseVrHeldItemVisuals()
        {
            EndVrHeldItemVisuals();
            foreach (HeldItemVisual item in heldItemVisuals.Values)
                if (item.Object != null) UnityEngine.Object.Destroy(item.Object);
            heldItemVisuals.Clear();
            heldItemSources.Clear();
            staleItemSources.Clear();
            heldItemPlayerRoot = null;
        }
    }
}
