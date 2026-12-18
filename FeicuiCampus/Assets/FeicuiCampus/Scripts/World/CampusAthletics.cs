using UnityEngine;

namespace FeicuiCampus
{
    // Local metric coordinates, © OpenStreetMap contributors. No CampusSitePlan.Scale here.
    internal static class CampusAthletics
    {
        private const string Root = "Rebuild/Athletics/";

        // OSM way 931362734, with the outer eaves reserved against procedural planting.
        internal static readonly Vector2 DanxiaStandCentre = new(220.3f, 484.2f);
        internal static readonly Vector2 DanxiaStandCanopy = new(40, 54);

        [System.Serializable]
        private sealed class Fixture
        {
            public Vector3 center = Vector3.zero;
            public Vector3 size = Vector3.zero;
        }

        [System.Serializable]
        private sealed class Layout
        {
            public Fixture[] fixtures = System.Array.Empty<Fixture>();
        }

        internal static void Build(Transform parent)
        {
            Place(parent, "Track400", 284, 488);
            // The ground-floor passage spans the service road at Z=487.
            Place(parent, "DanxiaStand", DanxiaStandCentre.x, DanxiaStandCentre.y);
            Place(parent, "Track400", 513, 488, 180f);
            Place(parent, "VolleyballPark", 404, 430);
            Place(parent, "WestPitch", -476, 90);
            Place(parent, "NorthBasketball", -483, 171);
        }

        private static void Place(Transform parent, string asset, float east, float north, float yaw = 0f)
        {
            GameObject model = Resources.Load<GameObject>(Root + asset);
            TextAsset solids = Resources.Load<TextAsset>(Root + asset + "Solids");
            if (!model || !solids)
            {
                Debug.LogError($"Incomplete athletics asset at {Root}{asset}");
                return;
            }

            // Keep Blender's imported basis separate from the local, metre-scaled collision frame.
            Transform site = CampusGeometry.Child(parent, asset).transform;
            site.SetLocalPositionAndRotation(new Vector3(east, 0f, north), Quaternion.Euler(0f, yaw, 0f));
            GameObject visual = Object.Instantiate(model, site, false);
            visual.name = asset + " · Blender";
            foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>())
                if (renderer.name.StartsWith("Surface_", System.StringComparison.Ordinal))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The terrain owns ground contact. Blender exports only raised solid fixtures, in Unity XYZ.
            foreach (Fixture fixture in JsonUtility.FromJson<Layout>(solids.text).fixtures)
            {
                BoxCollider collider = site.gameObject.AddComponent<BoxCollider>();
                collider.center = fixture.center;
                collider.size = fixture.size;
            }
        }
    }
}
