using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        private const float StoreyHeight = 5f;
        private const float RoomWallHeight = 4.75f;
        private const float RoomDeckWidth = 23.8f;
        private const float RoomDeckDepth = 18.55f;
        private const float SideWallX = 11.87f;
        private const float SideWallHalfLength = 9.28f;

        public readonly Transform Root;
        public readonly Vector3 Arrival, Exit, Service;
        internal const float ExitPlane = -8.58f;
        public int FloorCount { get; }

        private CampusInterior(Transform root, int floorCount)
        {
            Root = root;
            FloorCount = floorCount;
            Arrival = root.position + new Vector3(0, .07f, -7.84f);
            Exit = root.position + new Vector3(0, .09f, -8.43f);
            Service = root.position + new Vector3(0, .09f, 3.65f);
        }

        /// <summary>Returns the one-based storey nearest the position's local height.</summary>
        public int FloorAt(Vector3 worldPosition)
        {
            float localHeight = Root.InverseTransformPoint(worldPosition).y;
            return Mathf.Clamp(1 + Mathf.FloorToInt(localHeight / StoreyHeight + .5f), 1, FloorCount);
        }

        /// <summary>Returns a clear point just above the shared stair landing on a one-based storey.</summary>
        public Vector3 FloorLanding(int floor)
        {
            if (floor < 1 || floor > FloorCount)
                throw new System.ArgumentOutOfRangeException(nameof(floor));

            return Root.TransformPoint(new Vector3(StairDividerX, (floor - 1) * StoreyHeight + .09f, StairDoorZ));
        }

        private static int Storeys(CampusBuildingKind kind) => kind switch
        {
            CampusBuildingKind.Science => 4,
            CampusBuildingKind.Library or CampusBuildingKind.Arts or CampusBuildingKind.Lecture or CampusBuildingKind.Residence => 3,
            _ => 2
        };

        public static CampusInterior Build(Transform parent, CampusBuilding data, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Interior · " + data.Name).transform;
            int index = System.Array.FindIndex(CampusLayout.Buildings, x => x.Id == data.Id);
            root.localPosition = data.InteriorOrigin(index);
            int floorCount = Storeys(data.Kind);
            var b = new CampusMeshBatch(root);
            VShell(root, b, data, m);
            switch (data.Kind)
            {
                case CampusBuildingKind.Library: Library(root, b, m); break;
                case CampusBuildingKind.Lecture: ClassRoom(root, b, m); break;
                case CampusBuildingKind.Dining: Commons(root, b, m); break;
                case CampusBuildingKind.Science: Laboratory(root, b, m); break;
                case CampusBuildingKind.Arts: Gallery(root, b, m); break;
                case CampusBuildingKind.Residence: Residence(root, b, m); break;
                case CampusBuildingKind.Sport: Arena(root, b, m); break;
                default: Reception(root, b, m); break;
            }
            StairEntry(root, b, m, 1);
            b.Flush(data.Eng + " · playable interior");
            BuildStairLevel(root, m, 1, floorCount);

            for (int floor = 2; floor <= floorCount; ++floor)
            {
                var level = CampusGeometry.Child(root, $"Floor {floor}").transform;
                level.localPosition = Vector3.up * ((floor - 1) * StoreyHeight);
                BuildUpperFloor(level, data, m, floor);
                BuildStairLevel(level, m, floor, floorCount);
            }
            return new CampusInterior(root, floorCount);
        }

        private static void VShell(Transform root, CampusMeshBatch b, CampusBuilding data, CampusMaterials m)
        {
            b.Box(m.Floorwood, new Vector3(0, -.09f, 0), new Vector3(RoomDeckWidth, .18f, RoomDeckDepth));
            for (int i = 0; i < 23; ++i)
                b.Box(i % 4 == 0 ? m.WoodDark : m.Wood, new Vector3(-11.0f + i, .004f, 0), new Vector3(.025f, .007f, 18.1f));
            CampusGeometry.Collider(root, "Walkable floor", new Vector3(0, -.102f, 0), new Vector3(RoomDeckWidth, .204f, RoomDeckDepth));
            RoomEnvelope(root, b, m, true);
            for (int row = -1; row <= 1; ++row)
                for (int col = -1; col <= 1; ++col)
                {
                    float x = col * 6.9f, z = row * 5.8f;
                    b.Box(m.DarkTrim, new Vector3(x, 4.46f, z), new Vector3(2.8f, .12f, .37f));
                    b.Box(m.Lamp, new Vector3(x, 4.38f, z), new Vector3(2.60f, .04f, .28f));
                    if (col == 0 || row == 0) PointLight(root, new Vector3(x, 3.78f, z), row == 0 ? 4.4f : 3.0f, 12.4f);
                }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(m.DarkTrim, new Vector3(side * 1.67f, 1.21f, -9.04f), new Vector3(.79f, 2.39f, .14f));
                b.Box(m.BrightGlass, new Vector3(side * 1.67f, 1.22f, -8.955f), new Vector3(.66f, 2.18f, .055f));
            }
            b.Box(m.Floorwood, new Vector3(0, -.09f, -10.05f), new Vector3(2.40f, .18f, 2.2f));
            b.Box(m.BrightGlass, new Vector3(0, 1.34f, -10.89f), new Vector3(2.36f, 2.73f, .06f));
            b.Box(m.Curbs, new Vector3(0, 2.48f, -9.77f), new Vector3(2.60f, .22f, 1.90f));
            b.Box(m.RoadReflector, new Vector3(0, 2.84f, -8.97f), new Vector3(1.15f, .26f, .07f));
            CampusArchitecture.Sign(root, "Interior exit sign", "出口   EXIT", new Vector3(0, 2.85f, -8.92f), .42f,
                CampusMaterials.Paint("193D4A"), 180, true);
            b.Box(m.Carpet, new Vector3(0, .013f, -7.15f), new Vector3(2.92f, .016f, 3.45f));
            b.Box(m.Ink, new Vector3(0, 3.32f, 9.065f), new Vector3(10.0f, .86f, .09f));
            CampusArchitecture.Sign(root, "Interior room name", data.Id == "west-cafe" ? "第一食堂 · 一楼" : data.Name,
                new Vector3(0, 3.42f, 8.997f), .98f, CampusMaterials.Paint("FFDEAF"), chinese: true);
            CampusArchitecture.Sign(root, "Interior room tag", data.Eng, new Vector3(0, 3.11f, 8.996f),
                .47f, CampusMaterials.Paint("ACCECA"));
        }

        private static void RoomEnvelope(Transform root, CampusMeshBatch b, CampusMaterials m, bool groundFloor = false)
        {
            const float h = RoomWallHeight;
            // Each ceiling collider also supports the room directly above it. The stairwell has its own slabs.
            const float slabDepth = .48f;
            CampusGeometry.Collider(root, "Ceiling", new Vector3(0, StoreyHeight - slabDepth / 2, 0),
                new Vector3(23.85f, slabDepth, 18.88f));
            b.Box(m.Plaster, new Vector3(0, h + .03f, 0), new Vector3(23.9f, .41f, 18.86f));
            for (int side = -1; side <= 1; side += 2)
            {
                if (side == 1)
                {
                    StairDoorWall(root, b, m);
                }
                else
                {
                    Vector3 sideCenter = new Vector3(-SideWallX, h / 2, 0);
                    Vector3 sideSize = new Vector3(.26f, h, SideWallHalfLength * 2);
                    b.Box(m.Plaster, sideCenter, sideSize);
                    CampusGeometry.Collider(root, "Side wall", sideCenter, sideSize);
                    b.Box(m.Ink, new Vector3(-11.71f, .20f, 0), new Vector3(.04f, .39f, 18.36f));
                }
                Vector3 endCenter = new Vector3(0, h / 2, side * 9.21f);
                Vector3 endSize = new Vector3(23.81f, h, .29f);
                if (side < 0 && groundFloor)
                {
                    const float aperture = 2.40f;
                    float sideWidth = (endSize.x - aperture) * .5f;
                    for (int jamb = -1; jamb <= 1; jamb += 2) EndWall(endCenter + Vector3.right * jamb * (aperture * .5f + sideWidth * .5f),
                        new Vector3(sideWidth, h, endSize.z));
                    EndWall(new Vector3(0, (h + 2.35f) * .5f, endCenter.z), new Vector3(aperture, h - 2.35f, endSize.z));
                }
                else EndWall(endCenter, endSize);

                void EndWall(Vector3 center, Vector3 size)
                {
                    b.Box(m.Plaster, center, size);
                    CampusGeometry.Collider(root, "End wall", center, size);
                }
                b.Box(m.Ink, new Vector3(0, .20f, side * 9.03f), new Vector3(23.44f, .39f, .043f));
                for (int i = -2; i <= 2; ++i)
                {
                    if (side == 1 && i == -2 || groundFloor && side == -1 && i == 0) continue;
                    float z = i * 2.94f;
                    b.Box(m.WoodDark, new Vector3(side * 11.64f, 2.32f, z), new Vector3(.10f, 2.05f, 2.48f));
                    b.Box(m.BrightGlass, new Vector3(side * 11.57f, 2.32f, z), new Vector3(.041f, 1.79f, 2.22f));
                    b.Box(m.Metal, new Vector3(side * 11.52f, 2.32f, z), new Vector3(.07f, 1.81f, .055f));
                    b.Box(m.Metal, new Vector3(side * 11.52f, 2.31f, z), new Vector3(.07f, .056f, 2.24f));
                }
            }
        }

        private static void Library(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = -1; row <= 1; ++row)
                    Bookshelf(root, b, m, new Vector3(side * 7.11f, 0, 5.8f + row * 3.6f), 90);
                for (int i = 0; i < 2; ++i)
                {
                    Vector3 p = new Vector3(side * 4.0f, 0, -3.1f + i * 3.10f);
                    Table(root, b, m, p, 2.55f, 1.21f);
                    Chair(b, m, p + new Vector3(.68f, 0, -.87f), 0);
                    Chair(b, m, p + new Vector3(-.68f, 0, -.87f), 0);
                    b.Box(m.BookGreen, p + new Vector3(.31f, .814f, .04f), new Vector3(.31f, .052f, .22f), 12);
                    b.Box(m.BookGold, p + new Vector3(-.57f, .815f, -.16f), new Vector3(.22f, .058f, .30f), -7);
                    b.Rod(m.Ink, p + new Vector3(-.98f, .79f, .32f), p + new Vector3(-.98f, 1.22f, .32f), .055f, .025f, 6);
                    b.Ball(m.Lamp, p + new Vector3(-.98f, 1.24f, .32f), new Vector3(.135f, .044f, .135f), 0, 8, 4);
                }
            }
            Counter(root, b, m, new Vector3(0, 0, 5f), 5.1f);
            b.Box(m.BookRed, new Vector3(.68f, 1.214f, 4.89f), new Vector3(.39f, .06f, .28f), 11);
            b.Box(m.Lamp, new Vector3(0, 1.087f, 4.31f), new Vector3(4.2f, .038f, .035f));
            b.Box(m.Carpet, new Vector3(0, .010f, 1.78f), new Vector3(3.1f, .017f, 5.21f));
            Plant(b, m, new Vector3(-3.5f, 0, 5.8f));
            Plant(b, m, new Vector3(3.5f, 0, 5.8f));
        }

        private static void ClassRoom(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Ink, new Vector3(0, 2.01f, 8.79f), new Vector3(9.74f, 2.13f, .14f));
            b.Box(m.Carpet, new Vector3(0, 2.00f, 8.69f), new Vector3(9.31f, 1.85f, .06f));
            for (int line = -2; line <= 2; ++line)
                b.Box(m.BrightGlass, new Vector3(-3.2f + Mathf.Abs(line) * .25f, 2 + line * .25f, 8.65f), new Vector3(1.22f + line * .19f, .036f, .011f));
            Counter(root, b, m, new Vector3(0, 0, 6.54f), 2.8f);
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 3; ++row)
                    for (int col = 0; col < 2; ++col)
                    {
                        Vector3 p = new Vector3(side * (2.7f + 3.2f * col), 0, -.9f + row * 2.35f);
                        Table(root, b, m, p, 2.64f, .65f);
                        Chair(b, m, p + new Vector3(-.64f, 0, -.72f), 0);
                        Chair(b, m, p + new Vector3(.64f, 0, -.72f), 0);
                    }
        }

        private static void Commons(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Counter(root, b, m, new Vector3(0, 0, 5.12f), 11.9f);
            for (int i = -4; i <= 4; ++i)
            {
                b.Box(i % 2 == 0 ? m.Jade : m.Orange, new Vector3(i * 1.23f, 2.63f, 5.18f), new Vector3(1.19f, .53f, .47f));
                b.Box(m.White, new Vector3(i * 1.23f, 2.66f, 4.92f), new Vector3(.89f, .36f, .018f));
                b.Box(m.Curbs, new Vector3(i * 1.23f, 1.22f, 5.11f), new Vector3(.49f, .07f, .39f));
            }
            for (int side = -1; side <= 1; side += 2)
                for (int j = -1; j <= 1; ++j)
                {
                    Vector3 p = new Vector3(side * 5.18f, 0, j * 3.05f);
                    Table(root, b, m, p, 2.6f, 1.78f);
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Chair(b, m, p + new Vector3(x * .61f, 0, -1.19f), 0);
                        Chair(b, m, p + new Vector3(x * .61f, 0, 1.19f), 180);
                    }
                }
        }

        private static void Laboratory(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.White, new Vector3(0, 2.04f, 8.74f), new Vector3(9.8f, 1.87f, .16f));
            for (int i = -3; i <= 3; ++i)
                b.Box(m.Jade, new Vector3(i * .98f, 2.02f + .14f * (i % 3), 8.649f), new Vector3(.8f, .034f, .02f));
            for (int side = -1; side <= 1; side += 2)
                for (int i = -1; i <= 1; ++i)
                {
                    Vector3 p = new Vector3(side * 5.55f, 0, i * 3.55f);
                    Table(root, b, m, p, 4.02f, 1.6f);
                    for (int x = -1; x <= 1; ++x)
                    {
                        b.Box(m.Ink, p + new Vector3(x * 1.26f, 1.16f, .27f), new Vector3(.86f, .59f, .13f));
                        b.Box(m.RoadReflector, p + new Vector3(x * 1.26f, 1.16f, .194f), new Vector3(.67f, .41f, .023f));
                        b.Box(m.Metal, p + new Vector3(x * 1.26f, .82f, -.39f), new Vector3(.64f, .051f, .26f));
                        Chair(b, m, p + new Vector3(x * 1.26f, 0, -1.1f), 0);
                    }
                }
        }

        private static void Gallery(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Carpet, new Vector3(0, .016f, 1.4f), new Vector3(7.64f, .028f, 13.1f));
            b.Box(m.Jade, new Vector3(0, .22f, 6.85f), new Vector3(10.5f, .44f, 3.65f));
            CampusGeometry.Collider(root, "Gallery stage", new Vector3(0, .22f, 6.85f), new Vector3(10.5f, .44f, 3.65f));
            for (int i = -2; i <= 2; i++)
            {
                b.Box(m.WoodDark, new Vector3(i * 1.79f, 2.0f, 8.80f), new Vector3(1.53f, 1.18f, .14f));
                b.Box(i % 2 == 0 ? m.LeafLight : m.Amber, new Vector3(i * 1.79f, 2.0f, 8.704f), new Vector3(1.36f, 1.01f, .045f));
                b.Box(m.Carpet, new Vector3(i * 1.79f, 1.85f, 8.677f), new Vector3(1.21f, .32f, .033f), 0);
            }
            for (int s = -1; s <= 1; s += 2)
                for (int j = -1; j <= 1; j++)
                {
                    Vector3 p = new Vector3(s * 7.68f, 0, j * 4.6f);
                    b.Box(m.Curbs, p + Vector3.up * .50f, new Vector3(1.22f, 1.0f, 1.22f));
                    b.Rod(m.Metal, p + Vector3.up, p + new Vector3(.17f, 1.56f, -.14f), .225f, .098f, 7);
                    b.Ball(j % 2 == 0 ? m.BookGold : m.Metal, p + new Vector3(.16f, 1.71f, -.15f), new Vector3(.27f, .42f, .28f), 0, 9, 5);
                    CampusGeometry.Collider(root, "Gallery plinth", p + Vector3.up * .50f, new Vector3(1.22f, 1.0f, 1.22f));
                }
        }

        private static void Residence(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Carpet, new Vector3(0, .014f, 2.14f), new Vector3(7.5f, .024f, 7.86f));
            Counter(root, b, m, new Vector3(0, 0, 6.51f), 4.9f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 4.3f, 0, 2.2f);
                b.Box(m.Jade, p + Vector3.up * .32f, new Vector3(1.07f, .60f, 3.72f));
                b.Box(m.Jade, p + new Vector3(side * .39f, .77f, 0), new Vector3(.33f, .57f, 3.68f));
                for (int i = -1; i <= 1; ++i)
                    b.Box(i == 0 ? m.Awning : m.Carpet, p + new Vector3(-side * .04f, .64f, i * 1.19f), new Vector3(.84f, .18f, 1.15f));
                CampusGeometry.Collider(root, "Common room bench", p + Vector3.up * .33f, new Vector3(1.07f, .66f, 3.72f));
                Table(root, b, m, p + new Vector3(side * 2.84f, 0, -4.65f), 2.4f, 1.12f);
                Plant(b, m, p + new Vector3(0, 0, 3.44f));
                for (int k = 0; k < 6; k++)
                    b.Box(k % 2 == 0 ? m.Metal : m.Jade, new Vector3(side * 10.75f, 1.20f, -4.9f + k * 1.01f), new Vector3(.83f, 2.40f, .95f));
            }
        }

        private static void Arena(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Sport, new Vector3(0, .010f, .25f), new Vector3(20.6f, .016f, 13.3f));
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(m.White, new Vector3(s * 9.96f, .021f, .25f), new Vector3(.063f, .006f, 12.47f));
                b.Box(m.White, new Vector3(0, .021f, .25f + s * 6.18f), new Vector3(19.92f, .006f, .063f));
                b.Box(m.Metal, new Vector3(s * 9.85f, 2.55f, .25f), new Vector3(.081f, 1.23f, 1.8f));
                b.Ball(m.Amber, new Vector3(s * 8.86f, 1.96f, .25f), new Vector3(.36f, .07f, .33f), 0, 12, 4);
            }
            b.Box(m.White, new Vector3(0, .021f, .25f), new Vector3(.058f, .006f, 12.4f));
            for (int i = 0; i < 36; ++i)
            {
                float a = i * Mathf.PI * 2 / 36, z = (i + 1) * Mathf.PI * 2 / 36;
                b.Beam(m.White, new Vector3(Mathf.Cos(a) * 2.12f, .024f, .25f + Mathf.Sin(a) * 2.12f),
                    new Vector3(Mathf.Cos(z) * 2.12f, .024f, .25f + Mathf.Sin(z) * 2.12f), .048f, .007f);
            }
        }

        private static void Reception(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Counter(root, b, m, new Vector3(0, 0, 5.2f), 8.7f);
            for (int s = -1; s <= 1; s += 2)
            {
                Plant(b, m, new Vector3(s * 5.51f, 0, 4.6f));
                for (int i = 0; i < 4; ++i)
                    Chair(b, m, new Vector3(s * (5.9f + .81f * i), 0, -3.3f), 18 * s);
                Bookshelf(root, b, m, new Vector3(s * 8.45f, 0, 4.93f), 90);
            }
        }

        private static void Counter(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float w)
        {
            b.Box(m.Jade, p + Vector3.up * .55f, new Vector3(w, 1.10f, 1.35f));
            b.Box(m.Floorwood, p + Vector3.up * 1.15f, new Vector3(w + .22f, .092f, 1.56f));
            for (int i = 0; i < Mathf.CeilToInt(w); ++i)
                b.Box(m.WoodDark, p + new Vector3(-w * .46f + i * .93f, .53f, -.686f), new Vector3(.034f, .80f, .031f));
            CampusGeometry.Collider(root, "Service counter", p + Vector3.up * .595f, new Vector3(w, 1.19f, 1.36f));
        }

        private static void Table(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float w, float d)
        {
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(m.Metal, p + new Vector3(x * (w / 2 - .16f), .38f, z * (d / 2 - .13f)), new Vector3(.074f, .76f, .063f));
            b.Box(m.Floorwood, p + Vector3.up * .758f, new Vector3(w, .099f, d));
            CampusGeometry.Collider(root, "Table collision", p + Vector3.up * .37f, new Vector3(w, .74f, d));
        }

        private static void Chair(CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(m.Metal, p + q * new Vector3(x * .172f, .22f, z * .169f), new Vector3(.046f, .44f, .049f), yaw);
            b.Box(m.Jade, p + Vector3.up * .47f, new Vector3(.44f, .074f, .42f), yaw);
            b.Box(m.Jade, p + q * new Vector3(0, .67f, -.19f), new Vector3(.42f, .37f, .071f), yaw);
        }

        private static void Bookshelf(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw)
        {
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            Material[] covers = { m.BookRed, m.BookBlue, m.BookGold, m.BookGreen, m.Awning };
            b.Box(m.WoodDark, p + q * new Vector3(0, 1.28f, .19f), new Vector3(2.6f, 2.53f, .13f), yaw);
            for (int i = -1; i <= 1; i += 2)
                b.Box(m.Wood, p + q * new Vector3(i * 1.25f, 1.29f, -.012f), new Vector3(.16f, 2.57f, .55f), yaw);
            for (int tier = 0; tier <= 4; ++tier)
            {
                float y = .20f + tier * .53f;
                b.Box(m.Wood, p + q * new Vector3(0, y, -.02f), new Vector3(2.45f, .10f, .52f), yaw);
                for (int book = 0; book < 14; ++book)
                {
                    if ((tier * 19 + book * 3) % 11 == 0) continue;
                    float h = .19f + ((book * 3 + tier) % 8) * .026f;
                    b.Box(covers[(tier * 7 + book * 3) % covers.Length], p + q * new Vector3(-1.106f + book * .164f, y + h / 2 + .047f, -.03f),
                        new Vector3(.092f + .012f * (book % 4), h, .39f), yaw);
                }
            }
            CampusGeometry.Collider(root, "Shelf collision", p + q * new Vector3(0, 1.29f, 0), new Vector3(2.60f, 2.57f, .55f), yaw);
        }

        private static void Plant(CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            b.Rod(m.Orange, p, p + Vector3.up * .47f, .215f, .306f, 9);
            b.Rod(m.WoodDark, p + Vector3.up * .45f, p + Vector3.up * .48f, .27f, .27f, 9);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                var l = p + new Vector3(Mathf.Cos(a) * .35f, .81f + i * .08f, Mathf.Sin(a) * .35f);
                b.Beam(m.LeafDark, p + Vector3.up * .46f, l, .025f, .027f);
                b.Ball(i % 3 == 0 ? m.LeafLight : m.Leaf, l, new Vector3(.262f, .168f, .14f), -a * Mathf.Rad2Deg, 7, 4);
            }
        }

        private static void PointLight(Transform root, Vector3 p, float intensity, float range)
        {
            var obj = CampusGeometry.Child(root, "Warm ceiling fill");
            obj.transform.localPosition = p;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = CampusMaterials.Paint("FFE0B8");
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }
    }
}
