using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    /// <summary>
    /// Places the surveyed botanical beds generated from the Liren Lake shoreline plan.
    /// The FBX contains near and distant meshes under each surveyed bed pivot.  Runtime
    /// LOD groups keep the detailed petals close to the player while retaining a readable
    /// shoreline silhouette across the large campus.
    /// </summary>
    internal static class CampusLittoral
    {
        private const string ResourcePath = "Rebuild/Littoral/LirenBeds";
        private const string RootName = "Liren Lake · surveyed botanical beds";

        internal static void Build(Transform parent)
        {
            if (!parent) return;
            if (parent.Find(RootName)) return;

            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (!prefab)
            {
                Debug.LogWarning($"CampusLittoral: missing Resources/{ResourcePath}. The procedural shoreline remains active.");
                return;
            }

            var root = new GameObject(RootName).transform;
            root.SetParent(parent, false);
            var instance = Object.Instantiate(prefab, root, false);
            instance.name = "Liren Lake · lotus, reed and water-lily beds";

            int lodCount = 0;
            foreach (var pivot in SurveyPivots(instance.transform))
            {
                var fine = ChildRenderers(pivot, "_Fine");
                var mass = ChildRenderers(pivot, "_Mass");
                if (fine.Length == 0 || mass.Length == 0) continue;

                var group = pivot.gameObject.GetComponent<LODGroup>();
                if (!group) group = pivot.gameObject.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(new[]
                {
                    new LOD(.145f, fine),
                    new LOD(.028f, mass)
                });
                group.RecalculateBounds();
                ++lodCount;
            }

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.receiveShadows = true;
                renderer.shadowCastingMode = renderer.name.Contains("_Mass")
                    ? ShadowCastingMode.Off
                    : ShadowCastingMode.On;
            }

            Debug.Log($"CampusLittoral: placed surveyed Liren Lake beds with {lodCount} runtime LOD groups.");
        }

        private static IEnumerable<Transform> SurveyPivots(Transform root)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (!child || child == root) continue;
                if (child.name.EndsWith("_Fine") || child.name.EndsWith("_Mass")) continue;
                if (FindChild(child, "_Fine") && FindChild(child, "_Mass")) yield return child;
            }
        }

        private static Renderer[] ChildRenderers(Transform root, string suffix)
        {
            var child = FindChild(root, suffix);
            return child ? child.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        private static Transform FindChild(Transform root, string suffix)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child != root && child.name.EndsWith(suffix)) return child;
            }
            return null;
        }
    }
}
