using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    internal static class CampusRebuiltRoads
    {
        private const string ResourceRoot = "Rebuild/Roads/";

        internal static bool TryBuildNetwork(Transform parent) => TryBuild(parent, false);
        internal static bool TryBuildLakeside(Transform parent) => TryBuild(parent, true);

        private static bool TryBuild(Transform parent, bool lakeside)
        {
            var network = Resources.Load<GameObject>(ResourceRoot + "CampusRoadNetwork");
            var promenade = Resources.Load<GameObject>(ResourceRoot + "CampusLakesideWalk");
            // Both layers were trimmed against one another. Use both imports or both legacy layers.
            if (!Usable(network) || !Usable(promenade)) return false;

            var source = lakeside ? promenade : network;
            // Preserve the FBX's imported basis and metre scale in campus space.
            var instance = Object.Instantiate(source, parent, false);
            instance.name = source.name + " · Blender";
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        private static bool Usable(GameObject model)
        {
            if (!model || model.GetComponentInChildren<Collider>(true)) return false;
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return false;
            foreach (var renderer in renderers)
            {
                if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return false;
            }
            return true;
        }
    }
}
