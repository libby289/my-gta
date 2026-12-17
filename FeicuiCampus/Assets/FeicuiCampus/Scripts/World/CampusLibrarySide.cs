using UnityEngine;

namespace FeicuiCampus
{
    // The five-bay wall between the two wings of the northwest court (Signature/library.py).
    // Door space is at grade under the track. +X goes right on approach, +Z walks into the library.
    internal static class CampusLibrarySide
    {
        internal static readonly Vector2 Start = new(24.5f, -11.9f);
        internal static readonly Vector2 End = new(.6f, 8.4f);
        private static readonly Vector2 Span = End - Start;
        internal static readonly Vector3 LocalOrigin = CampusSitePlan.World((Start + End) * .5f);
        internal static readonly float LocalYaw = Mathf.Atan2(-Span.y, Span.x) * Mathf.Rad2Deg;
        private static readonly Quaternion LocalRotation = Quaternion.Euler(0, LocalYaw, 0);
        private const int Steps = 5;
        private const float Rise = .15f, Run = .46f, Approach = 5f, HalfStair = 4.3f;
        private const float Landing = Approach - (Steps - 1) * Run;
        internal const float Ground = Steps * Rise;
        internal const float CrossPlane = .51f;

        internal static Quaternion Rotation(CampusBuilding library) => library.Rotation * LocalRotation;
        internal static Vector3 Origin(CampusBuilding library) => library.Position + library.Rotation * LocalOrigin;
        internal static Vector3 ToLocal(CampusBuilding library, Vector3 world) =>
            Quaternion.Inverse(Rotation(library)) * (world - Origin(library));
        internal static Vector3 Entrance(CampusBuilding library) =>
            Origin(library) + Rotation(library) * new Vector3(0, Ground + .045f, -1.28f);
        internal static Vector3 ExitPoint(CampusBuilding library, float doorwayX = 0f) =>
            Entrance(library) + Rotation(library) * new Vector3(doorwayX, .025f, 0);
        internal static Vector3 Outward(CampusBuilding library) => Rotation(library) * Vector3.back;

        internal static void Build(Transform library, CampusMaterials m)
        {
            var door = CampusGeometry.Child(library, "Library · northwest entrance").transform;
            door.SetLocalPositionAndRotation(LocalOrigin, LocalRotation);
            const float half = CampusArchitecture.DoorHalfWidth, head = Ground + CampusArchitecture.DoorClearHeight;
            const float back = 3.50f;
            // Replace this one perimeter edge. Keep the original corner overlap at the two wing junctions.
            CampusArchitecture.BuildEntryWall(door, null, null, "Library NW facade", Span.magnitude * .5f + .09f,
                0, 20, -.21f, .21f, half, head);
            void Box(string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
                CampusArchitecture.EntryBox(door, null, null, name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));

            Box("NW vestibule back", -half, half, Ground, head + .32f, back, back + .12f);
            Box("NW vestibule ceiling", -half, half, head + .20f, head + .32f, .21f, back);
            Box("NW glass canopy", -5.04f, 5.04f, 4.05f, 4.36f, -3.96f, 0);
            Box("NW canopy fascia", -5.04f, 5.04f, 3.66f, 4.60f, -3.96f, -3.73f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (half + .06f);
                Box("NW vestibule return", x - .06f, x + .06f, Ground, head + .32f, .21f, back + .12f);
                float pier = side * 3.16f;
                Box("NW stone pier", pier - .54f, pier + .54f, Ground, 4.45f, -.50f, -.21f);
                float rail = side * 3.83f;
                Box("NW landing rail", rail - .052f, rail + .052f, Ground, Ground + .94f, -Landing + .11f, -.42f);
                Vector3 a = new(rail, Rise, -Approach + .11f), b = new(rail, Ground, -Landing + .11f);
                var rake = CampusGeometry.Collider(door, "NW stair handrail", (a + b) * .5f + Vector3.up * .47f,
                    new Vector3(.104f, .90f, (b - a).magnitude));
                rake.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, b - a);
            }
            for (int i = 0; i < Steps; ++i)
            {
                float front = -Approach + i * Run;
                Box("NW stone stair " + (i + 1), -HalfStair, HalfStair, 0, Rise * (i + 1),
                    front, i == Steps - 1 ? 0 : front + Run);
            }
            Box("NW vestibule floor", -half, half, 0, Ground, 0, back);
            var lights = library.GetComponentInParent<CampusStreetlights>();
            if (lights) lights.Add(door.TransformPoint(new Vector3(0, 3.88f, -2.12f)));
            BuildWalk(door, m);
        }

        private static void BuildWalk(Transform door, CampusMaterials m)
        {
            // RoadSetts for OSM way 325190004 is clipped at world Z -74.98 by the rectangular library plot.
            // Cut the far end on that line, with a small overlap. Keep the long walk out of the building LOD.
            const float half = 2.32f, flare = 11f, grade = .055f;
            var walk = new CampusMeshBatch(door);
            float EndZ(float x) => (-74.78f - door.TransformPoint(new Vector3(x, 0, 0)).z) / door.forward.z;
            Vector3 Point(float x, float z) => new(x, grade, z);
            void Band(Material mat, float l, float r, float lNear, float rNear)
            {
                walk.Quad(mat, Point(l, EndZ(l)), Point(l, -flare), Point(r, -flare), Point(r, EndZ(r)));
                walk.Quad(mat, Point(l, -flare), Point(lNear, -Approach), Point(rNear, -Approach), Point(r, -flare));
            }
            Band(m.Curbs, -half, -half + .22f, -HalfStair, -HalfStair + .22f);
            Band(m.Paving, -half + .22f, half - .22f, -HalfStair + .22f, HalfStair - .22f);
            Band(m.Curbs, half - .22f, half, HalfStair - .22f, HalfStair);
            // Match the diagonal cut and splayed apron with one static surface. The lanterns stay separate.
            Vector3[] rim =
            {
                Point(-half, EndZ(-half)), Point(-half, -flare), Point(-HalfStair, -Approach),
                Point(HalfStair, -Approach), Point(half, -flare), Point(half, EndZ(half))
            };
            var surface = new Mesh
            {
                name = "NW walk surface", vertices = rim,
                triangles = new[] { 0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4 }
            };
            door.gameObject.AddComponent<MeshCollider>().sharedMesh = surface;
            for (int i = 0; i < rim.Length; ++i)
            {
                Vector3 a = rim[i], b = rim[(i + 1) % rim.Length];
                walk.Quad(m.Curbs, a, a - Vector3.up * grade, b - Vector3.up * grade, b);
            }
            for (int i = 0; i < 6; ++i)
            {
                float z = -11f - 13f * i;
                walk.Box(m.Curbs, new Vector3(0, grade, z), new Vector3(4.20f, .008f, .18f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (half + .24f);
                    walk.Box(m.Curbs, new Vector3(x, .09f, z), new Vector3(.40f, .18f, .40f));
                    walk.Box(m.DarkTrim, new Vector3(x, .43f, z), new Vector3(.24f, .50f, .24f));
                    walk.Box(m.Lamp, new Vector3(x, .75f, z), new Vector3(.21f, .14f, .21f));
                    walk.Box(m.DarkTrim, new Vector3(x, .85f, z), new Vector3(.29f, .06f, .29f));
                    CampusGeometry.Collider(door, "NW path lantern", new Vector3(x, .44f, z), new Vector3(.29f, .88f, .29f));
                }
            }
            walk.Flush("Library · granite walk to northwest plaza");
        }
    }
}
