using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    // Surface landmarks only. Survey, frontage assumptions and clearances in Art/Rebuild/Metro/README.md.
    internal sealed class CampusMetro : MonoBehaviour
    {
        private const string Group = "工大翡翠湖校区站 · 地面出入口";
        private const string Folder = "Rebuild/Metro/";

        // Map anchors in campus space. Each exit is the shutter centre at grade.
        internal static readonly Vector3 Exit1 = new(240.265f, 0f, -455.644f);
        internal static readonly Vector3 Exit2 = new(132.8f, 0f, -536.6f);
        internal static readonly Vector3 Exit3 = new(183.971f, 0f, -397.578f);
        internal static readonly Vector3 SouthGateSign = new(153.7f, 0f, -407.75f);

        private readonly List<Vector3> lampPositions = new();

        // CampusEnvironment attaches the shared night-light pool after building the gates.
        private void Start()
        {
            var pool = GetComponentInParent<CampusStreetlights>();
            if (pool)
                foreach (var point in lampPositions)
                    pool.Add(point);
            lampPositions.Clear();
        }

        internal static void Build(Transform root, CampusMaterials m)
        {
            if (!root || root.Find(Group)) return;

            // All materials, including the bilingual lightboxes, are bound by the FBX importers.
            var pavilion = Resources.Load<GameObject>(Folder + "MetroPavilion");
            if (!pavilion)
            {
                Debug.LogWarning("Missing MetroPavilion. No metro markers or colliders placed.");
                return;
            }

            var station = CampusGeometry.Child(root, Group).transform;
            var metro = station.gameObject.AddComponent<CampusMetro>();
            var walks = Resources.Load<GameObject>(Folder + "MetroWalks");
            // OSM 8570567784..6. Local -Z looks out of each shutter, +Z goes under the canopy.
            // Exit 2 is set back from service way 1545613928. The underground stop stays unmarked.
            Place(1, Exit1, -138.1f);
            Place(2, Exit2, 51.8f);
            if (Place(3, Exit3, -136.4f)) WalkMarker(station);

            bool Place(int number, Vector3 position, float yaw)
            {
                var lettering = Resources.Load<GameObject>(Folder + "MetroExit" + number);
                if (!lettering)
                {
                    Debug.LogWarning($"Missing MetroExit{number}. Skipping this entrance.");
                    return false;
                }

                var pivot = CampusGeometry.Child(station, number + " 号口").transform;
                pivot.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                Object.Instantiate(pavilion, pivot, false);
                Object.Instantiate(lettering, pivot, false);
                FitColliders(pivot);
                LimitDetail(pivot);
                // Independent bounds keep the walking surfaces and tree LODs out of the roof LOD.
                var court = walks ? walks.transform.Find("Court" + number) : null;
                if (court)
                {
                    Object.Instantiate(court.gameObject, pivot, false);
                    metro.Furnish(pivot, number);
                }
                else Debug.LogWarning($"Missing MetroWalks/Court{number}. Leaving existing terrain clear.");
                return true;
            }
        }

        private void Furnish(Transform pivot, int number)
        {
            // Local X/Z, then height or yaw. Art/Rebuild/Metro/approaches.py reads these same
            // positions to cut the tree grilles and check clear widths before FBX export.
            const float grade = .036f;
            void Tree(float x, float z, float height)
            {
                var point = new Vector3(x, grade, z);
                if (CampusRebuiltNature.TryAdd(pivot, CampusRebuiltNature.Kind.Broadleaf, pivot.TransformPoint(point), height))
                    CampusGeometry.Collider(pivot, "Tree trunk", point + 1.18f * Vector3.up, new(.37f, 2.36f, .37f));
            }

            void Shrub(float x, float z, float height) =>
                CampusRebuiltNature.TryAdd(pivot, CampusRebuiltNature.Kind.Shrub, pivot.TransformPoint(new Vector3(x, 0, z)), height);

            void Lamp(float x, float z, float yaw)
            {
                var point = new Vector3(x, grade, z);
                if (!CampusRebuiltProps.TryLamp(pivot, point, yaw)) return;
                lampPositions.Add(pivot.TransformPoint(point + Quaternion.Euler(0, yaw, 0) * CampusRebuiltProps.LampLightOffset));
                CampusGeometry.Collider(pivot, "Walk light", point + Vector3.up * 2.17f, new(.21f, 4.34f, .21f));
            }

            void Bench(float x, float z, float yaw)
            {
                var point = new Vector3(x, grade, z);
                if (!CampusRebuiltProps.TryBench(pivot, point, yaw)) return;
                CampusGeometry.Collider(pivot, "Waiting bench", point + .25f * Vector3.up, new(2.13f, .5f, .62f), yaw);
                var back = Quaternion.Euler(0, yaw, 0) * new Vector3(0, .7f, .228f);
                CampusGeometry.Collider(pivot, "Bench back", point + back, new(2.10f, .47f, .13f), yaw);
            }

            void Bin(float x, float z, float yaw)
            {
                var point = new Vector3(x, grade, z);
                if (CampusRebuiltProps.TryBin(pivot, point, yaw))
                    CampusGeometry.Collider(pivot, "Sorting bin", point + .50f * Vector3.up, new(1.02f, 1f, .46f), yaw);
            }

            switch (number)
            {
                case 1:
                    Tree(-7.55f, -5.9f, 6.25f);
                    Tree(-7.55f, 4.25f, 5.9f);
                    Tree(-7.55f, 11.55f, 6.45f);
                    Tree(8.44f, 4.2f, 6.1f);
                    Tree(13.8f, -2.7f, 6.4f);
                    Tree(22.5f, -9.2f, 6.05f);
                    Tree(8.45f, 18.35f, 6.25f);
                    Lamp(-7.45f, -.65f, 90f);
                    Lamp(7.9f, -2.45f, -90f);
                    Lamp(2.25f, 17.8f, 90f);
                    Lamp(21.5f, -3.35f, 180f);
                    Bench(-7.5f, -3.12f, -90f);
                    Bench(-7.5f, 7.6f, -90f);
                    Bin(-7.5f, 1.1f, -90f);
                    Shrub(10.85f, 4.35f, .74f);
                    Shrub(10.82f, 3.34f, .64f);
                    Shrub(10.87f, 5.45f, .68f);
                    break;
                case 2:
                    Tree(-9.18f, -2.65f, 6.1f);
                    Tree(-9.18f, 8.05f, 6.4f);
                    Tree(-13f, -9.45f, 6.3f);
                    Tree(-13.5f, 15.2f, 6.15f);
                    Tree(1.52f, 15.25f, 6.3f);
                    Lamp(-8.68f, 2.9f, 90f);
                    Lamp(3.55f, 11.8f, -90f);
                    Lamp(-14.9f, -3.65f, 180f);
                    Bench(-8.84f, .32f, -90f);
                    Bench(-8.84f, 5.35f, -90f);
                    Bin(-7.8f, -8.65f, -90f);
                    Shrub(-11.56f, .52f, .78f);
                    Shrub(-11.54f, 1.67f, .67f);
                    Shrub(-11.53f, 2.71f, .61f);
                    break;
                case 3:
                    Tree(-3.87f, -8.61f, 5.35f);
                    Tree(-4.15f, 13.9f, 5.85f);
                    Tree(8.52f, 4.28f, 6.4f);
                    Tree(4.22f, 17.14f, 5.85f);
                    Tree(15.64f, 20.4f, 6.1f);
                    Lamp(-5.1f, -1.4f, 90f);
                    Lamp(8.28f, .55f, -90f);
                    Lamp(6.85f, 20.68f, 110f);
                    Bench(8.38f, 7.65f, 90f);
                    Bench(14.38f, 22.94f, 112f);
                    Bin(8.33f, 10.14f, 90f);
                    Shrub(10.87f, 6.9f, .72f);
                    Shrub(10.85f, 7.98f, .65f);
                    Shrub(10.86f, 9.02f, .7f);
                    break;
            }
        }

        private static void FitColliders(Transform pivot)
        {
            // The landing sits on the existing terrain. Only the shallow nosings need a walkable slope.
            void Box(string name, Vector3 center, Vector3 size, float pitch = 0)
            {
                var box = CampusGeometry.Collider(pivot, name, center, size);
                if (pitch != 0) box.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            Box("Closed shutter and enclosure", new(0, 1.55f, 4.51f), new(4.76f, 3.1f, 9.42f));
            Box("Canopy", new(0, 3.31f, 3.92f), new(5.24f, .39f, 11.18f), 3.66f);
            Box("Station fascia", new(0, 3.04f, -1.47f), new(4.98f, .8f, .35f));
            Box("Back fascia", new(0, 2.55f, 9.33f), new(4.67f, .72f, .45f));
            Box("Threshold", new(0, .058f, -.71f), new(4.1f, .11f, 1.08f), -6.1f);
            for (int side = -1; side <= 1; side += 2)
                Box("Handrail", new(side * 1.902f, .54f, -.87f), new(.105f, 1.07f, 1.33f));

            Box("Map cabinet", new(2.844f, 1.36f, 0), new(.95f, 2.72f, .46f));
            Box("Pylon", new(2.844f, 3.25f, 0), new(.31f, 1.08f, .28f));
            Box("Exit number", new(2.844f, 4.35f, 0), new(1.10f, 1.17f, .44f));
        }

        private static void WalkMarker(Transform station)
        {
            var model = Resources.Load<GameObject>(Folder + "MetroWalk");
            if (!model)
            {
                Debug.LogWarning("Missing MetroWalk pedestrian sign.");
                return;
            }

            // Outside the east edge of the south gate apron. Both arrows follow local +X.
            var post = CampusGeometry.Child(station, "南门外 · 步行往 3 号口").transform;
            post.SetLocalPositionAndRotation(SouthGateSign, Quaternion.Euler(0, -17f, 0));
            Object.Instantiate(model, post, false);
            CampusGeometry.Collider(post, "Sign base", new(0, .10f, 0), new(.47f, .2f, .42f));
            CampusGeometry.Collider(post, "Sign post", new(0, 1.25f, 0), new(.19f, 2.2f, .19f));
            CampusGeometry.Collider(post, "Direction blade", new(0, 2.64f, 0), new(2.88f, .63f, .27f));
        }

        private static void LimitDetail(Transform pivot)
        {
            var close = pivot.GetComponentsInChildren<MeshRenderer>();
            var distant = new List<Renderer>();
            foreach (var renderer in close)
                if (!renderer.name.EndsWith("_Close", System.StringComparison.Ordinal))
                    distant.Add(renderer);

            // Keep numbering and the closed shutter at both distances. Drop bolts, ribs and tactile studs first.
            var group = pivot.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.14f, close), new LOD(.022f, distant.ToArray()) });
            group.RecalculateBounds();
        }
    }
}
