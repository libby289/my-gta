using UnityEngine;

namespace FeicuiCampus
{
    // Art/Rebuild/Signature/science.py: only a turn into the west lobby changes scenes.
    // The paving and both bridges stay in the exterior, on the main north–south walk.
    internal static class CampusSciencePassage
    {
        internal const float Floor = .078f, HalfWidth = 6.25f, WalkWidth = 7.5f;
        internal static readonly Vector3 Door = new(-HalfWidth, 0, -22f);
        internal static readonly Quaternion DoorFacing = Quaternion.Euler(0, -90f, 0);
        // Survey paths stop at the old footprint. Stitch them without redrawing the whole road mesh.
        internal static readonly Vector2[] Axis =
        {
            new(169, 173), new(168, 182.5f), new(168, 237.5f), new(167, 253)
        };

        internal static void Build(Transform root, CampusBuilding data, CampusMaterials m, bool authored)
        {
            var batch = new CampusMeshBatch(root);
            // Use the same cutouts in the low-detail fallback and the imported facade.
            var fallback = authored ? null : batch;
            void Body(string name, float x0, float x1, float bottom, float top, float near, float far) =>
                CampusArchitecture.EntryBox(root, fallback, m.Limestone, name, new(x0, bottom, near), new(x1, top, far));
            for (int side = -1; side <= 1; side += 2)
            {
                void Wing(string name, float inner, float outer, float top, float near, float far) =>
                    Body(name, side < 0 ? -outer : inner, side < 0 ? -inner : outer, 0, top, near, far);
                Wing("Science podium", 12.5f, 95.94f, 16.62f, -27.45f, -3.66f);
                Wing("Science wing", 55.65f, 95.94f, 16.62f, -3.66f, 27.45f);
                Wing("Science tower", 13.25f, 55.65f, data.Height, -3.75f, 27.32f);
                Wing("Tower plinth", 12.5f, 13.25f, Floor, -3.66f, 27.32f);
                Wing("North arcade pier", 8.76f, 9.84f, 8f, 13.56f, 14.64f);
                Wing("North arcade pier", 8.76f, 9.84f, 8f, 25.28f, 26.36f);
            }
            Body("East lobby", HalfWidth, 12.5f, 0, 5.88f, -27.5f, -16.5f);
            Body("South glazed link", -12.5f, 12.5f, 5.44f, 16.62f, -27.5f, -16.5f);
            Body("North glazed link", -13.3f, 13.3f, 7.56f, 15.13f, 13.4f, 26.52f);
            Body("Level court", -12.5f, 12.5f, -.05f, Floor, -27.5f, 27.5f);
            BuildLobby(root, m, authored);
            // The south edge already touches the paved teaching plaza (Survey/plan.py).
            NorthApproach(root, batch, m);
            Direction(root, batch, m, -22, 4.80f, 5.88f);
            Direction(root, batch, m, 24, 5.65f, 8);
            batch.Flush("Twin towers · through walk and signs");
            var lights = root.GetComponentInParent<CampusStreetlights>();
            if (!lights) return;
            foreach (float x in new[] { -2.25f, 2.25f })
            {
                lights.Add(root.TransformPoint(x, 5.54f, -22));
                lights.Add(root.TransformPoint(x, 7.62f, 20));
            }
        }

        private static void BuildLobby(Transform root, CampusMaterials m, bool authored)
        {
            var door = CampusGeometry.Child(root, "Science · west lobby").transform;
            door.SetLocalPositionAndRotation(Door, DoorFacing);
            var batch = new CampusMeshBatch(door);
            const float lining = CampusArchitecture.VestibuleLiningThickness;
            CampusArchitecture.BuildEntryWall(door, authored ? null : batch, m.Limestone, "West lobby", 5.5f,
                0, 5.88f, 0, HalfWidth, CampusArchitecture.DoorHalfWidth + lining,
                Floor + CampusArchitecture.DoorClearHeight + lining);
            CampusArchitecture.BuildOpenGlassDoors(door, batch, m, m.Metal, 0, Floor);
            CampusArchitecture.BuildVestibule(door, batch, m, Floor, 0, 3f);
            CampusArchitecture.Sign(door, "Lobby name", "翡翠科教楼    入口", new(0, 3.15f, -.10f), .61f,
                CampusMaterials.Paint("FFF1CF"), chinese: true);
            CampusArchitecture.Sign(door, "Lobby subtitle", "SCIENCE CENTRE     /     ENTRY", new(0, 2.74f, -.10f),
                .30f, CampusMaterials.Paint("D2E1DC"));
            batch.Flush("Glazed entrance · west side");
        }

        private static void NorthApproach(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Vector3 a = root.InverseTransformPoint(CampusSitePlan.World(Axis[2]));
            Vector3 z = root.InverseTransformPoint(CampusSitePlan.World(Axis[3]));
            a.y = z.y = Floor;
            Vector3 Edge(Vector3 p, float x) => p + Vector3.right * x;
            void Band(Material mat, float x0, float x1) => b.Quad(mat, Edge(a,x0), Edge(z,x0), Edge(z,x1), Edge(a,x1));
            const float half = WalkWidth * .5f;
            Band(m.Curbs, -half, -half + .2f);
            Band(m.Paving, -half + .2f, half - .2f);
            Band(m.Curbs, half - .2f, half);
            // Make the walking plane match the skewed joins, keeping the bevels out of physics.
            var rim = new[] { Edge(a, -half), Edge(z, -half), Edge(z, half), Edge(a, half) };
            var deck = new Mesh { name = "North court approach", vertices = rim, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            root.gameObject.AddComponent<MeshCollider>().sharedMesh = deck;
            for (int i = 0; i < rim.Length; ++i)
            {
                Vector3 p = rim[i], q = rim[(i + 1) % rim.Length];
                b.Quad(m.Curbs, p, p - Floor * Vector3.up, q - Floor * Vector3.up, q);
            }
        }

        private static void Direction(Transform root, CampusMeshBatch b, CampusMaterials m, float z, float y, float roof)
        {
            b.Box(m.Ink, new(0, y, z), new(4.2f, .94f, .16f));
            b.Box(m.Metal, new(0, y - .466f, z), new(4.24f, .038f, .18f));
            for (int face = -1; face <= 1; face += 2)
            {
                b.Box(m.Metal, new(face * 1.55f, (roof + y) * .5f, z), new(.046f, roof - y, .046f));
                b.Box(m.Lamp, new(0, y + .453f, z + face * .084f), new(4.17f, .019f, .012f));
                b.Box(m.Amber, new(face * .97f, y, z + face * .084f), new(.029f, .61f, .012f));
                Vector3 arrow = new(face * 1.51f, y, z + face * .094f);
                b.Box(m.White, arrow, new(.065f, .49f, .025f));
                for (int s = -1; s <= 1; s += 2)
                    b.Beam(m.White, arrow + Vector3.up * .246f, arrow + new Vector3(s * .22f, .022f, 0), .065f, .025f);
                float yaw = face > 0 ? 180 : 0;
                CampusArchitecture.Sign(root, "Destination", face > 0 ? "教学区" : "北 门",
                    new(-face * .55f, y + .163f, z + face * .1f), .57f, Color.white, yaw, true);
                CampusArchitecture.Sign(root, "Destination EN", face > 0 ? "TEACHING AREA" : "NORTH GATE",
                    new(-face * .55f, y - .211f, z + face * .1f), .28f, CampusMaterials.Paint("CAE0DB"), yaw);
            }
        }
    }
}
