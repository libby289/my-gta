using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // Standalone inserts for the surveyed FCX ground-floor reveals. No change to the door hosts.
    internal static class CampusServices
    {
        private const string Group = "Service windows";
        private const string Models = "Rebuild/Services/";

        // Share window anchors with the zoomed-in campus plan.
        internal static readonly (string Host, string Model, string Label, float X, float Z, float Yaw)[] Windows =
        {
            ("training", "Clinic", "校医院", -24.57143f, -20f, 0f),
            ("north", "Post", "邮政", 9.8125f, -12f, 0f),
            ("north", "Market", "教育超市", -9.8125f, -12f, 0f),
            ("north", "Books", "书店", -24f, -4.8f, 90f)
        };

        internal static Vector3 Position(CampusBuilding host, float x, float z) =>
            host.Position + host.Rotation * new Vector3(x, 0f, z);

        internal static void Build(Transform root, CampusMaterials m)
        {
            if (!root || root.Find(Group)) return;
            var group = CampusGeometry.Child(root, Group).transform;

            // The FBXs share their own enamel atlas and cover glass. Keep the campus palette untouched.
            foreach (var window in Windows)
            {
                var host = CampusLayout.Building(window.Host);
                if (window.Host == "training" ? Matches(host, 75f, 40f) : Matches(host, 48f, 24f))
                    Place(group, host, window.Model, window.X, window.Z, window.Yaw);
            }
        }

        // The procedural building fallback has no matching recesses.
        private static bool Matches(CampusBuilding host, float width, float depth) =>
            host.Width == width && host.Depth == depth &&
            Resources.Load<GameObject>("Rebuild/Architecture/FCX_" + host.Id);

        private static void Place(Transform group, CampusBuilding host, string model, float x, float z, float yaw)
        {
            var source = Resources.Load<GameObject>(Models + model);
            if (!source)
            {
                Debug.LogWarning($"Missing service display {Models}{model}.");
                return;
            }

            var anchor = CampusGeometry.Child(group, model).transform;
            anchor.SetPositionAndRotation(Position(host, x, z),
                host.Rotation * Quaternion.Euler(0f, yaw, 0f));
            var display = Object.Instantiate(source, anchor, false);
            var renderers = display.GetComponentsInChildren<MeshRenderer>();
            foreach (var renderer in renderers)
                renderer.shadowCastingMode = ShadowCastingMode.Off;

            // Beyond the reading distance the original recessed glazing remains visible.
            var lod = anchor.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.035f, renderers) });
            lod.RecalculateBounds();
        }
    }
}
