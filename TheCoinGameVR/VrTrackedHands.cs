using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using MelonLoader;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private struct TrackedHand
        {
            public Transform Wrist;
            public Transform CardThumb, CardIndex;
            public Transform UpperArm, Forearm;
            public Transform Prop;
            public Renderer PropRenderer;
            public Quaternion GripToWrist;
            public Vector3 SavedPosition;
            public Vector3 SavedPropPosition;
            public Quaternion SavedRotation, SavedUpperRotation, SavedForearmRotation, SavedPropRotation;
            public bool PoseApplied;
            public bool PropMoved;
            public float NextPropSearch;
        }

        private readonly TrackedHand[] trackedHands = new TrackedHand[2];
        private SkinnedMeshRenderer trackedHandRenderer, posedHandRenderer;
        private GameObject trackedArmObject;
        private SkinnedMeshRenderer armSkin;
        private MeshRenderer armVisual;
        private Mesh armMesh, bakedArmMesh;
        private bool trackedHandModelsEnabled = true;
        private bool showPhysicalWatch;
        private PlayMakerFSM cardArmFsm;
        private readonly List<Renderer> hiddenHandProps = new List<Renderer>();
        private readonly List<Renderer> watchAccessoryMeshes = new List<Renderer>();
        private readonly List<Renderer> handTicketMeshes = new List<Renderer>();
        private readonly List<Light> watchAccessoryLights = new List<Light>();
        private readonly List<Light> suppressedWatchLights = new List<Light>();
        private Transform accessoryPlayerRoot;

        private void UpdateVrTrackedHandsToggle()
        {
            if (Input.GetKeyDown(KeyCode.Insert))
            {
                showPhysicalWatch = !showPhysicalWatch;
                MelonLogger.Msg("MOTION 1.1.4: Wrist watch model " + (showPhysicalWatch ? "visible" : "hidden"));
            }
            if (Input.GetKeyDown(KeyCode.Home))
            {
                trackedHandModelsEnabled = !trackedHandModelsEnabled;
                MelonLogger.Msg("MOTION 1.1.1: Tracked arm models " +
                    (trackedHandModelsEnabled ? "enabled" : "disabled"));
            }
        }

        private void BindVrHandBones()
        {
            trackedHandRenderer = bodyRenderer;
            ReleaseVrArmMesh();
            Array.Clear(trackedHands, 0, trackedHands.Length);
            Transform[] bones = bodyRenderer.bones;
            foreach (Transform bone in bones)
            {
                if (bone == null)
                    continue;
                string name = HandBoneSuffix(bone);
                if (name == "lefthand" || name == "handleft")
                    trackedHands[0].Wrist = bone;
                else if (name == "righthand" || name == "handright")
                    trackedHands[1].Wrist = bone;
                else if (name == "leftarm" || name == "leftupperarm")
                    trackedHands[0].UpperArm = bone;
                else if (name == "rightarm" || name == "rightupperarm")
                    trackedHands[1].UpperArm = bone;
                else if (name == "leftforearm" || name == "leftlowerarm")
                    trackedHands[0].Forearm = bone;
                else if (name == "rightforearm" || name == "rightlowerarm")
                    trackedHands[1].Forearm = bone;
            }

            for (int i = 0; i < trackedHands.Length; i++)
            {
                Transform wrist = trackedHands[i].Wrist;
                if (wrist != null)
                {
                    trackedHands[i].GripToWrist = DeriveGripToWrist(wrist, i == 0);
                    foreach (Transform finger in wrist.GetComponentsInChildren<Transform>(true))
                    {
                        string suffix = HandBoneSuffix(finger);
                        if (suffix.EndsWith("thumb3", StringComparison.Ordinal)) trackedHands[i].CardThumb = finger;
                        if (suffix.EndsWith("index3", StringComparison.Ordinal)) trackedHands[i].CardIndex = finger;
                    }
                }
            }

            cardArmFsm = null;
            foreach (PlayMakerFSM fsm in playerRoot.GetComponentsInChildren<PlayMakerFSM>(true))
            {
                if (fsm.FsmStates == null || !Array.Exists(fsm.FsmStates, state => state.Name == "InsertCard_HIGH") ||
                    !Array.Exists(fsm.FsmStates, state => state.Name == "InsertCard_LOW"))
                    continue;
                cardArmFsm = fsm;
                break;
            }
            MelonLogger.Msg("MOTION 1.1.5: Card animation FSM " +
                (cardArmFsm != null ? cardArmFsm.gameObject.name : "<not found>"));

            if (HasArm(0) && HasArm(1))
                CreateVrArmMesh(bones);
            MelonLogger.Msg("MOTION 1.1.4: Hand bones left=" +
                (trackedHands[0].Wrist != null ? trackedHands[0].Wrist.name : "<none>") + ", right=" +
                (trackedHands[1].Wrist != null ? trackedHands[1].Wrist.name : "<none>") +
                ", arm mesh=" + (armMesh != null ? armMesh.vertexCount.ToString() : "<none>"));
        }

        private bool HasArm(int index)
        {
            TrackedHand hand = trackedHands[index];
            return hand.Wrist != null && hand.Forearm != null && hand.UpperArm != null &&
                hand.Wrist.IsChildOf(hand.Forearm) && hand.Forearm.IsChildOf(hand.UpperArm);
        }

        private void CreateVrArmMesh(Transform[] bones)
        {
            Mesh source = originalBodyMesh;
            if (source == null)
                return;
            var armBones = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                armBones[i] = bones[i] != null && (bones[i].IsChildOf(trackedHands[0].UpperArm) ||
                    bones[i].IsChildOf(trackedHands[1].UpperArm));

            BoneWeight[] sourceWeights = source.boneWeights;
            if (sourceWeights.Length != source.vertexCount)
                return;
            var influence = new float[source.vertexCount];
            for (int i = 0; i < influence.Length; i++)
                influence[i] = GetVertexHandWeight(sourceWeights[i], armBones);

            Vector3[] sourcePositions = source.vertices, sourceNormals = source.normals;
            Vector4[] sourceTangents = source.tangents;
            Vector2[] sourceUv = source.uv;
            Color32[] sourceColors = source.colors32;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var colors = new List<Color32>();
            var weights = new List<BoneWeight>();
            var indices = new List<int>[source.subMeshCount];
            var remap = new Dictionary<int, int>();

            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                int[] triangles = source.GetTriangles(submesh);
                var kept = indices[submesh] = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (influence[triangles[i]] + influence[triangles[i + 1]] +
                        influence[triangles[i + 2]] < 1.65f)
                        continue;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        int vertex = triangles[i + corner];
                        if (!remap.TryGetValue(vertex, out int mapped))
                        {
                            mapped = positions.Count;
                            remap.Add(vertex, mapped);
                            positions.Add(sourcePositions[vertex]);
                            weights.Add(sourceWeights[vertex]);
                            if (sourceNormals.Length == influence.Length) normals.Add(sourceNormals[vertex]);
                            if (sourceTangents.Length == influence.Length) tangents.Add(sourceTangents[vertex]);
                            if (sourceUv.Length == influence.Length) uv.Add(sourceUv[vertex]);
                            if (sourceColors.Length == influence.Length) colors.Add(sourceColors[vertex]);
                        }
                        kept.Add(mapped);
                    }
                }
            }
            if (positions.Count == 0)
                return;

            armMesh = new Mesh { name = "TCGVR Arm Skin", bindposes = source.bindposes };
            if (positions.Count > 65535)
                armMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            armMesh.SetVertices(positions);
            if (normals.Count > 0) armMesh.SetNormals(normals);
            if (tangents.Count > 0) armMesh.SetTangents(tangents);
            if (uv.Count > 0) armMesh.SetUVs(0, uv);
            if (colors.Count > 0) armMesh.SetColors(colors);
            armMesh.boneWeights = weights.ToArray();
            armMesh.subMeshCount = indices.Length;
            for (int i = 0; i < indices.Length; i++)
                armMesh.SetTriangles(indices[i], i, false);
            armMesh.RecalculateBounds();

            trackedArmObject = new GameObject("TCGVR First Person Arms");
            trackedArmObject.layer = bodyRenderer.gameObject.layer;
            trackedArmObject.transform.SetParent(bodyRenderer.transform, false);
            armSkin = trackedArmObject.AddComponent<SkinnedMeshRenderer>();
            armSkin.sharedMesh = armMesh;
            armSkin.bones = bones;
            armSkin.rootBone = bodyRenderer.rootBone;
            armSkin.enabled = false;
            bakedArmMesh = new Mesh { name = "TCGVR Posed Arms" };
            bakedArmMesh.MarkDynamic();
            trackedArmObject.AddComponent<MeshFilter>().sharedMesh = bakedArmMesh;
            armVisual = trackedArmObject.AddComponent<MeshRenderer>();
            armVisual.sharedMaterials = bodyRenderer.sharedMaterials;
            armVisual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            armVisual.enabled = false;
        }

        private static string HandBoneSuffix(Transform bone)
        {
            string name = bone.name;
            return name.Substring(name.LastIndexOf(':') + 1).Replace("_", "").ToLowerInvariant();
        }

        private static Quaternion DeriveGripToWrist(Transform wrist, bool left)
        {
            Transform middle = null, index = null, pinky = null;
            foreach (Transform bone in wrist.GetComponentsInChildren<Transform>(true))
            {
                string name = HandBoneSuffix(bone);
                if (name.EndsWith("middle1", StringComparison.Ordinal)) middle = bone;
                if (name.EndsWith("index1", StringComparison.Ordinal)) index = bone;
                if (name.EndsWith("pinky1", StringComparison.Ordinal) ||
                    name.EndsWith("little1", StringComparison.Ordinal)) pinky = bone;
            }

            Vector3 forward = middle != null ? middle.position - wrist.position : wrist.up;
            Vector3 span = index != null && pinky != null ? index.position - pinky.position : wrist.right;
            Vector3 up = Vector3.Cross(forward, left ? -span : span);
            if (forward.sqrMagnitude < 0.000001f || up.sqrMagnitude < 0.000001f)
                return Quaternion.Inverse(Quaternion.LookRotation(wrist.up, wrist.forward)) * wrist.rotation;
            return Quaternion.Inverse(Quaternion.LookRotation(forward, up)) * wrist.rotation;
        }

        private void HideVrPlayerAccessories()
        {
            if (accessoryPlayerRoot != playerRoot)
            {
                accessoryPlayerRoot = playerRoot;
                watchAccessoryMeshes.Clear();
                handTicketMeshes.Clear();
                watchAccessoryLights.Clear();
                if (playerRoot != null)
                {
                    foreach (Transform attachment in playerRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (attachment.name == "UnCountedTickets Group")
                            handTicketMeshes.AddRange(attachment.GetComponentsInChildren<Renderer>(true));
                        else if (attachment.name == "Watch_Modern FBX")
                        {
                            watchAccessoryMeshes.AddRange(attachment.GetComponentsInChildren<Renderer>(true));
                            watchAccessoryLights.AddRange(attachment.GetComponentsInChildren<Light>(true));
                        }
                    }
                }
            }

            foreach (Renderer renderer in handTicketMeshes)
                HideVrAccessoryRenderer(renderer);

            if (showPhysicalWatch && !IsVrWatchOpen && originalVrWatchLayout.Canvas == null &&
                (motionHeld & WatchToggle) == 0)
                return;

            foreach (Renderer renderer in watchAccessoryMeshes)
                HideVrAccessoryRenderer(renderer);
            foreach (Light light in watchAccessoryLights)
            {
                if (light == null || !light.isActiveAndEnabled)
                    continue;
                suppressedWatchLights.Add(light);
                light.enabled = false;
            }
        }

        private void HideVrAccessoryRenderer(Renderer renderer)
        {
            if (renderer == null || renderer.forceRenderingOff)
                return;
            hiddenHandProps.Add(renderer);
            renderer.forceRenderingOff = true;
        }

        private void BeginVrTrackedHandPose()
        {
            if (!CanReadMotionInput) return;
            HideVrPlayerAccessories();
            if (IsVrWatchOpen)
            {
                if (bodyRenderer != null && bodyRenderer.enabled)
                {
                    posedHandRenderer = bodyRenderer;
                    bodyRenderer.enabled = false;
                }
                return;
            }

            bool arcadePreview = CanPreviewArcadeCalibration || CanPreviewArcadeTool;
            bool arcadePose = arcadePreview || (CanUseMotionInput && IsTrackedArcadePoseActive());
            if (!trackedHandModelsEnabled || (!CanUseMotionInput && !arcadePreview) ||
                (!CanApplyOnFootBodyFollow() && !arcadePose) ||
                motionTrackingCamera != playerCamera || !bodyMeshModified ||
                bodyRenderer == null || !bodyRenderer.gameObject.activeInHierarchy ||
                (!bodyRenderer.enabled && !arcadePose))
                return;
            try
            {
                if (trackedHandRenderer != bodyRenderer)
                    BindVrHandBones();
                if (armVisual != null)
                    PoseAndBakeVrArms();
            }
            catch (Exception ex)
            {
                EndVrTrackedHandPose();
                trackedHandModelsEnabled = false;
                MelonLogger.Warning("MOTION 1.1.1: Arm model test disabled: " + ex.Message);
            }
        }

        private void PoseAndBakeVrArms()
        {
            string cardState = cardArmFsm != null ? cardArmFsm.ActiveStateName : null;
            bool insertingCard = cardState == "Which Height?" || cardState == "InsertCard_HIGH" ||
                cardState == "InsertCard_MID" || cardState == "InsertCard_LOW";
            for (int i = 0; i < trackedHands.Length; i++)
            {
                ref TrackedHand hand = ref trackedHands[i];
                // Use the stock right-arm pose during the cabinet reader animation.
                if (i == 1 && insertingCard && DominantHandIndex == 1)
                    continue;
                if (hand.Wrist == null || TCGVR_GetMotionSample(i, out MotionSample sample) != 1 ||
                    sample.gripValid != 1)
                    continue;

                Quaternion grip = motionTrackingRotation *
                    new Quaternion(-sample.grx, -sample.gry, sample.grz, sample.grw);
                Vector3 wrist = motionTrackingOrigin + motionTrackingRotation *
                    new Vector3(sample.gx, sample.gy, -sample.gz) - grip * Vector3.forward * 0.04f;

                hand.SavedPosition = hand.Wrist.localPosition;
                hand.SavedRotation = hand.Wrist.localRotation;
                hand.SavedUpperRotation = hand.UpperArm.localRotation;
                hand.SavedForearmRotation = hand.Forearm.localRotation;
                hand.PoseApplied = true;
                float tiltDown = handTiltDown == null ? 30f : Mathf.Clamp(handTiltDown.Value, -60f, 60f);
                Quaternion palm = VrHandPoseMath.PalmRotation(grip, tiltDown, i == 0);
                PoseVrArm(ref hand, wrist, palm * hand.GripToWrist, i == 0);
                if (i == 0 && showPhysicalWatch)
                    AlignVrWatch(ref hand);

                // Held-item proxies hide only the originals they actually replace.
                // Keep unsupported attachments visible instead of making them disappear.
            }
            if (trackedHands[0].PoseApplied || trackedHands[1].PoseApplied)
            {
                armSkin.BakeMesh(bakedArmMesh);
                armVisual.enabled = true;
                if (bodyRenderer.enabled)
                {
                    posedHandRenderer = bodyRenderer;
                    bodyRenderer.enabled = false;
                }
            }
        }

        private void AlignVrWatch(ref TrackedHand hand)
        {
            bool propVisible = hand.PropRenderer != null && hand.PropRenderer.enabled &&
                hand.PropRenderer.gameObject.activeInHierarchy;
            if (!propVisible && Time.unscaledTime >= hand.NextPropSearch)
            {
                hand.NextPropSearch = Time.unscaledTime + 0.5f;
                foreach (Transform child in hand.Forearm.GetComponentsInChildren<Transform>(true))
                {
                    if (!child.name.StartsWith("Watch_Modern", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var renderer = child.GetComponentInChildren<MeshRenderer>(true);
                    if (renderer == null)
                        continue;
                    hand.Prop = child;
                    hand.PropRenderer = renderer;
                    break;
                }
            }
            if (hand.Prop == null || hand.PropRenderer == null || !hand.PropRenderer.enabled ||
                !hand.PropRenderer.gameObject.activeInHierarchy)
                return;

            Transform mesh = hand.PropRenderer.transform;
            var bounds = hand.PropRenderer.localBounds;
            hand.SavedPropPosition = hand.Prop.localPosition;
            hand.SavedPropRotation = hand.Prop.localRotation;
            hand.PropMoved = true;

            // Align the thin axis of the band with the forearm, or the thin
            // axis of the card with the palm. Keep the nearest face orientation.
            Vector3 size = bounds.size;
            Vector3 thin = size.x <= size.y && size.x <= size.z ? Vector3.right :
                size.y <= size.z ? Vector3.up : Vector3.forward;
            Vector3 current = mesh.TransformDirection(thin);
            Vector3 desired = (hand.Wrist.position - hand.Forearm.position).normalized;
            if (desired.sqrMagnitude > 0.0001f)
            {
                if (Vector3.Dot(current, desired) < 0f)
                    desired = -desired;
                Quaternion correctionRotation = Quaternion.FromToRotation(current, desired);
                hand.Prop.rotation = Quaternion.RotateTowards(Quaternion.identity, correctionRotation,
                    22f) * hand.Prop.rotation;
            }

            Vector3 target = Vector3.MoveTowards(hand.Wrist.position, hand.Forearm.position, 0.045f);
            hand.Prop.position += Vector3.ClampMagnitude(target - mesh.TransformPoint(bounds.center), 0.12f);
        }

        private void PoseVrArm(ref TrackedHand hand, Vector3 target, Quaternion wristRotation, bool left)
        {
            Vector3 shoulder = hand.UpperArm.position;
            Vector3 elbow = hand.Forearm.position;
            float upperLength = (elbow - shoulder).magnitude;
            float foreLength = (hand.Wrist.position - elbow).magnitude;
            Vector3 towardHand = target - shoulder;
            if (upperLength < 0.001f || foreLength < 0.001f || towardHand.sqrMagnitude < 0.000001f)
                return;

            Vector3 axis = towardHand.normalized;
            float distance = Mathf.Clamp(towardHand.magnitude,
                Mathf.Abs(upperLength - foreLength) + 0.001f, upperLength + foreLength - 0.001f);
            Transform view = playerCamera.transform;
            Vector3 bend = Vector3.ProjectOnPlane(-view.up + view.right * (left ? -0.65f : 0.65f), axis);
            if (bend.sqrMagnitude < 0.0001f)
                bend = Vector3.ProjectOnPlane(-view.forward, axis);
            float along = (upperLength * upperLength - foreLength * foreLength + distance * distance) /
                (2f * distance);
            Vector3 targetElbow = shoulder + axis * along + bend.normalized *
                Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            hand.UpperArm.rotation = Quaternion.FromToRotation(elbow - shoulder, targetElbow - shoulder) *
                hand.UpperArm.rotation;
            Vector3 limitedTarget = shoulder + axis * distance;
            hand.Forearm.rotation = Quaternion.FromToRotation(hand.Wrist.position - hand.Forearm.position,
                limitedTarget - hand.Forearm.position) * hand.Forearm.rotation;
            hand.Wrist.SetPositionAndRotation(Vector3.MoveTowards(limitedTarget, target, 0.09f), wristRotation);
        }

        private void EndVrTrackedHandPose()
        {
            foreach (Renderer renderer in hiddenHandProps)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }
            hiddenHandProps.Clear();
            foreach (Light light in suppressedWatchLights)
            {
                if (light != null)
                    light.enabled = true;
            }
            suppressedWatchLights.Clear();
            for (int i = 0; i < trackedHands.Length; i++)
            {
                ref TrackedHand hand = ref trackedHands[i];
                if (!hand.PoseApplied)
                    continue;
                if (hand.PropMoved && hand.Prop != null)
                {
                    hand.Prop.localPosition = hand.SavedPropPosition;
                    hand.Prop.localRotation = hand.SavedPropRotation;
                }
                hand.PropMoved = false;
                if (hand.Wrist != null)
                {
                    hand.Wrist.localPosition = hand.SavedPosition;
                    hand.Wrist.localRotation = hand.SavedRotation;
                    hand.Forearm.localRotation = hand.SavedForearmRotation;
                    hand.UpperArm.localRotation = hand.SavedUpperRotation;
                }
                hand.PoseApplied = false;
            }
            if (posedHandRenderer != null)
                posedHandRenderer.enabled = true;
            if (armVisual != null)
                armVisual.enabled = false;
            posedHandRenderer = null;
        }

        private void ReleaseVrArmMesh()
        {
            if (trackedArmObject != null) UnityEngine.Object.Destroy(trackedArmObject);
            if (armMesh != null) UnityEngine.Object.Destroy(armMesh);
            if (bakedArmMesh != null) UnityEngine.Object.Destroy(bakedArmMesh);
            trackedArmObject = null;
            armMesh = bakedArmMesh = null;
            armSkin = null;
            armVisual = null;
        }
    }
}
