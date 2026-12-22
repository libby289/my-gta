using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    internal static class CampusCharacterVisual
    {
        private const string ResourcePath = "Rebuild/Characters/";
        private static readonly int OutfitTint = Shader.PropertyToID("_OutfitTint");
        private static readonly string[] Residents = { "Field", "Studio", "Track", "Field", "Track", "Studio" };

        internal static string Resident(int variant) => Residents[(int)((uint)variant % Residents.Length)];

        // The imported skin uses bind matrices from Blender. An identity-axis pivot hierarchy
        // continues to own gameplay rotations, avoiding a conversion of every legacy pose.
        internal static bool TryAttach(Transform root, string design, Color clothing, bool showBag,
            Transform hips, Transform chest, Transform head, Transform pack,
            Transform leftArm, Transform rightArm, Transform leftElbow, Transform rightElbow,
            Transform leftThigh, Transform rightThigh, Transform leftKnee, Transform rightKnee,
            Transform leftFoot, Transform rightFoot)
        {
            var prefab = Resources.Load<GameObject>(ResourcePath + design);
            var surface = Resources.Load<Material>(ResourcePath + "CharacterSurface");
            if (!prefab || !surface)
            {
                Debug.LogWarning($"Campus character '{design}' is missing its FBX or surface.", root);
                return false;
            }

            var instance = Object.Instantiate(prefab, root, false);
            // Unity brings the right-handed Blender asset in facing -Z. Align the imported
            // visual to CampusPlayer's +Z and pair the corresponding signed side anchors.
            instance.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            instance.name = design + " · skinned character";
            var targets = new Dictionary<string, Transform>
            {
                {"FC_Hips", hips}, {"FC_Chest", chest}, {"FC_Head", head}, {"FC_Pack", pack},
                {"FC_Arm.R", leftArm}, {"FC_Arm.L", rightArm}, {"FC_Elbow.R", leftElbow}, {"FC_Elbow.L", rightElbow},
                {"FC_Thigh.R", leftThigh}, {"FC_Thigh.L", rightThigh}, {"FC_Knee.R", leftKnee}, {"FC_Knee.L", rightKnee},
                {"FC_Foot.R", leftFoot}, {"FC_Foot.L", rightFoot}
            };
            var imported = new Dictionary<string, Transform>();
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var renderer in renderers)
                foreach (var bone in renderer.bones)
                    if (bone && targets.ContainsKey(bone.name)) imported[bone.name] = bone;

            if (renderers.Length != 4 || imported.Count != targets.Count)
            {
                Debug.LogWarning($"Campus character '{design}' has an incomplete Blender rig.", root);
                instance.SetActive(false);
                Object.Destroy(instance);
                return false;
            }

            foreach (var (name, target) in targets)
            {
                var bone = imported[name];
                // Leave the imported pre-rotation and metre scale intact while moving the bone
                // under its corresponding gameplay pivot. The resulting offset is a bind offset.
                bone.SetParent(target, true);
            }

            var near = new List<Renderer>(2);
            var far = new List<Renderer>(2);
            var colors = new MaterialPropertyBlock();
            colors.SetColor(OutfitTint, clothing);
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = surface;
                renderer.SetPropertyBlock(colors);
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                renderer.allowOcclusionWhenDynamic = true;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    skinned.updateWhenOffscreen = false;
                    skinned.skinnedMotionVectors = true;
                }

                bool isBag = renderer.name.StartsWith("FC_Bag", System.StringComparison.Ordinal);
                renderer.enabled = showBag || !isBag;
                if (!renderer.enabled) continue;

                // Imported clips are deliberately absent. Keep a conservative animated bound so
                // manual jumps, strokes and seated poses never pop out of the camera or shadow map.
                var bounds = renderer.localBounds;
                bounds.Expand(new Vector3(.12f, .18f, .12f));
                renderer.localBounds = new Bounds(bounds.center,
                    Vector3.Max(bounds.size, Vector3.one * 2.5f));
                var list = renderer.name.EndsWith("_LOD1", System.StringComparison.Ordinal) ? far : near;
                list.Add(renderer);
            }

            var lod = instance.AddComponent<LODGroup>();
            var levels = new[]
            {
                new LOD(.19f, near.ToArray()) { fadeTransitionWidth = .075f },
                new LOD(.008f, far.ToArray()) { fadeTransitionWidth = .12f }
            };
            // Characters are small, high-contrast silhouettes. Dithered CrossFade is sampled
            // through TAA as a moving noise mask and makes NPCs and the stylized milk frog blink
            // at their LOD boundary. The far LOD is already very distant, so a stable hard switch
            // is less distracting than a persistent shimmer.
            lod.fadeMode = LODFadeMode.None;
            lod.animateCrossFading = false;
            lod.SetLODs(levels);
            lod.RecalculateBounds();
            lod.localReferencePoint = Vector3.up * .89f;
            // Keep the authored character scale while giving the cross-fade enough room to avoid
            // a visible switch at the edge of the camera's culling volume.
            lod.size = Mathf.Max(lod.size, 1.8f);
            return true;
        }
    }
}
