using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        private static void BuildUpperFloor(Transform root, CampusBuilding building, CampusMaterials m, int floor)
        {
            var b = new CampusMeshBatch(root);
            bool libraryAnnex = building.Id == "library" && floor >= 4;
            bool noWindows = libraryAnnex || building.Id == "training" && floor == 3;
            RoomEnvelope(root, b, m, building.Kind, sideWindows: !noWindows);
            StairEntry(root, b, m, floor);
            if (libraryAnnex || building.Id == "dorm-m")
            {
                if (libraryAnnex) LibraryAnnex(root, b, m, floor);
                else ResidenceThirteen(root, b, m, floor);
                b.Flush($"F{floor} · {building.Name}");
                return;
            }
            if (IsServiceBuilding(building.Id))
            {
                ServiceFloor(root, b, building, m, floor);
                b.Flush($"F{floor} · {building.Name}");
                return;
            }
            CeilingFinish(root, building.Kind, workshop: floor > 2);

            // The front cross-aisle (at the stair door's Z) and the central aisle link all the room layouts.
            Material deck = m.Floorwood;
            Material accent;
            string title;
            switch (building.Kind)
            {
                case CampusBuildingKind.Library:
                    accent = floor == 2 ? m.BookGreen : m.BookGold;
                    title = floor == 2 ? "READING ROOM" : "SPECIAL COLLECTIONS";
                    LibraryUpper(root, b, m, floor);
                    break;
                case CampusBuildingKind.Lecture:
                    deck = m.Limestone;
                    accent = floor == 2 ? m.Jade : m.BookBlue;
                    title = floor == 2 ? "SEMINAR HALL" : "PROJECT STUDIO";
                    LectureUpper(root, b, m, floor);
                    break;
                case CampusBuildingKind.Science:
                    deck = m.Paving;
                    accent = floor == 3 ? m.Amber : m.BookBlue;
                    title = ScienceUpper(root, b, m, floor);
                    break;
                case CampusBuildingKind.Arts:
                    accent = floor == 2 ? m.Orange : m.BookRed;
                    title = floor == 2 ? "EXHIBITION GALLERY" : "ART WORKSHOP";
                    ArtsUpper(root, b, m, floor);
                    break;
                case CampusBuildingKind.Residence:
                    accent = floor == 2 ? m.BookBlue : m.BookGreen;
                    title = floor == 2 ? "STUDENT ROOMS" : "COMMON STUDY";
                    ResidenceUpper(root, b, m, floor);
                    break;
                case CampusBuildingKind.Dining:
                    accent = m.Orange;
                    title = building.Name;
                    DiningUpper(root, b, m);
                    break;
                case CampusBuildingKind.Sport:
                    accent = m.Sport;
                    title = "TRAINING STUDIO";
                    SportUpper(root, b, m);
                    break;
                default:
                    accent = m.Jade;
                    title = "VISITOR LOUNGE";
                    ReceptionUpper(root, b, m);
                    break;
            }

            b.Box(deck, new Vector3(0, -.04f, 0), new Vector3(RoomDeckWidth, .08f, RoomDeckDepth));
            b.Box(m.Carpet, new Vector3(0, .009f, .38f), new Vector3(2.12f, .014f, 10.52f));
            b.Box(accent, new Vector3(0, .59f, 9.043f), new Vector3(23.44f, .11f, .046f));
            b.Box(m.Ink, new Vector3(0, 3.44f, 9.015f), new Vector3(9.1f, .73f, .094f));
            b.Box(accent, new Vector3(0, 3.13f, 8.957f), new Vector3(8.95f, .09f, .022f));
            CampusArchitecture.Sign(root, "Upper room sign", $"F{floor}  ·  {title}", new Vector3(0, 3.48f, 8.96f), .78f,
                CampusMaterials.Paint("FFE3B3"));

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.35f;
                for (int row = -1; row <= 1; ++row)
                {
                    float z = row * 5.25f;
                    CeilingFixture(root, b, m, new Vector3(x, 4.475f, z), 3.12f, .33f);
                }
                PointLight(root, new Vector3(x, 3.62f, .35f), 9.8f, 12.5f, "FFF1DD", spotShadow: side < 0);
            }
            b.Flush($"F{floor} · {title}");
        }

        private static void LibraryUpper(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                bool reading = floor == 2;
                for (int i = 0; i < 3; ++i)
                    Bookshelf(root, b, m, new Vector3(side * (reading ? 9.55f : 7.65f), 0, -2.50f + i * 4.05f), side * 90f);

                for (int i = 0; i < 2; ++i)
                {
                    Vector3 p = new Vector3(side * 4.55f, 0, -.95f + i * 4.25f);
                    if (reading)
                    {
                        Table(root, b, m, p, 2.8f, 1.48f);
                        Chair(root, b, m, p + new Vector3(-.64f, 0, -1.02f), 0);
                        Chair(root, b, m, p + new Vector3(.64f, 0, -1.02f), 0);
                        DeskLamp(root, b, m, p + new Vector3(-.92f, .81f, .42f));
                        Notebook(root, b, m, p + new Vector3(.4f, .808f, -.18f), 16);
                    }
                    else
                    {
                        CampusGeometry.Collider(root, "Collections cabinet", p + Vector3.up * .47f, new Vector3(2.44f, .94f, 1.18f));
                        if (!TryFixture(root, "CollectionsCabinet", p))
                        {
                            b.Box(m.WoodDark, p + Vector3.up * .47f, new Vector3(2.44f, .94f, 1.18f));
                            b.Box(m.Awning, p + Vector3.up * .971f, new Vector3(2.27f, .064f, 1.04f));
                            for (int j = -1; j <= 1; ++j)
                            {
                                b.Box(j == 0 ? m.BookGold : m.BookRed, p + new Vector3(j * .68f, 1.027f, .05f), new Vector3(.43f, .053f, .39f), 9 * j);
                                b.Box(m.White, p + new Vector3(j * .68f, 1.009f, -.32f), new Vector3(.23f, .016f, .096f));
                            }
                        }
                    }
                }
                Plant(root, b, m, new Vector3(side * 3.10f, 0, 7.14f));
            }
        }

        private static void LectureUpper(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            bool seminar = floor == 2;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < (seminar ? 3 : 2); ++row)
                {
                    Vector3 p = new Vector3(side * 4.68f, 0, -2.56f + row * (seminar ? 3.02f : 5.24f));
                    float depth = seminar ? .90f : 1.95f;
                    Table(root, b, m, p, 3.58f, depth, seminar ? FurnitureStyle.Teaching : FurnitureStyle.Study);
                    for (int seat = -1; seat <= 1; seat += 2)
                    {
                        Chair(root, b, m, p + new Vector3(seat * .91f, 0, -depth / 2 - .33f), 0,
                            seminar ? FurnitureStyle.Teaching : FurnitureStyle.Study);
                        Notebook(root, b, m, p + new Vector3(seat * .91f, .808f, -.21f), seat * 11f + 3f * row);
                        if (!seminar)
                            Chair(root, b, m, p + new Vector3(seat * .91f, 0, depth / 2 + .33f), 180);
                    }
                }
                WallBoard(root, b, m, new Vector3(side * 5.02f, 1.91f, 8.80f), seminar ? 5.08f : 3.60f, seminar ? m.Carpet : m.White);
            }
            if (seminar) Table(root, b, m, new Vector3(0, 0, 6.82f), 2.12f, .85f, FurnitureStyle.Office);
        }

        private static string ScienceUpper(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < (floor == 2 ? 3 : 2); ++row)
                {
                    Vector3 p = new Vector3(side * 5.30f, 0, -2.56f + row * (floor == 2 ? 3.45f : 4.60f));
                    Table(root, b, m, p, 4.12f, floor == 4 ? 1.84f : 1.48f, FurnitureStyle.Lab);
                    for (int end = -1; end <= 1; end += 2)
                    {
                        Vector3 station = p + new Vector3(end * 1.04f, .81f, .19f);
                        if (floor == 2)
                        {
                            MonitorStation(root, b, m, station);
                            Chair(root, b, m, p + new Vector3(end * 1.04f, 0, -1.05f), 0, FurnitureStyle.Lab);
                        }
                        else if (floor == 3)
                        {
                            if (!TryFixture(root, "MakerStation", station))
                            {
                                b.Box(m.DarkTrim, station, new Vector3(1.38f, .03f, .84f));
                                b.Box(m.Amber, station + Vector3.up * .16f, new Vector3(.48f, .28f, .42f));
                                b.Rod(m.Metal, station + new Vector3(.40f, .035f, .14f), station + new Vector3(.40f, .47f, .14f), .085f, .085f, 8);
                            }
                        }
                        else if (!TryFixture(root, "MicroscopeStation", station))
                        {
                            b.Rod(m.Metal, station, station + Vector3.up * .39f, .25f, .086f, 9);
                            b.Ball(row == 0 ? m.BrightGlass : m.BookGold, station + Vector3.up * .65f, new Vector3(.32f, .28f, .32f), 0, 10, 6);
                        }
                    }
                }
                WallBoard(root, b, m, new Vector3(side * 5.38f, 2.0f, 8.80f), 5.42f, floor == 4 ? m.Glass : m.White);
                if (floor == 3)
                    SolidBox(root, b, m.DarkTrim, "Workshop storage", new Vector3(side * 8.85f, .65f, 6.45f), new Vector3(2.8f, 1.30f, 1.28f));
                if (floor == 4)
                    Counter(root, b, m, new Vector3(side * 5.38f, 0, 6.75f), 4.3f);
            }
            return floor == 2 ? "COMPUTING LAB" : floor == 3 ? "MAKER WORKSHOP" : "OBSERVATION LAB";
        }

        private static void ArtsUpper(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 3; ++row)
                {
                    Vector3 p = new Vector3(side * 5.3f, 0, -2.63f + row * 3.87f);
                    if (floor == 2)
                    {
                        GalleryObject(root, b, m, p, row, large: true);
                    }
                    else
                    {
                        Table(root, b, m, p, 2.74f, 1.49f);
                        Chair(root, b, m, p + new Vector3(.62f, 0, -1.03f), 0);
                        Notebook(root, b, m, p + new Vector3(-.46f, .808f, .20f), side * 12f);
                        Notebook(root, b, m, p + new Vector3(.63f, .808f, .14f), -side * 8f, open: false);
                        Easel(root, b, m, p + new Vector3(side * 3.45f, 0, .21f));
                    }
                }
                if (floor == 2)
                {
                    for (int i = -1; i <= 1; ++i)
                        Poster(root, b, m, new Vector3(side * 5.52f + i * 1.68f, 1.99f, 8.80f), i == 0);
                    GalleryWallWash(root, side * 5.52f);
                }
                else
                    WallBoard(root, b, m, new Vector3(side * 5.52f, 1.99f, 8.80f), 4.16f, m.Awning);
            }
        }

        private static void ResidenceUpper(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 2; ++row)
                {
                    float z = -1.97f + row * 5.40f;
                    if (floor == 2)
                    {
                        Vector3 p = new Vector3(side * 8.62f, 0, z);
                        CampusGeometry.Collider(root, "Bed frame", p + Vector3.up * .26f, new Vector3(2.41f, .52f, 1.26f));
                        if (!TryFixture(root, row == 0 ? "DormBedNavy" : "DormBedJade", p, side == 1 ? 0 : 180))
                        {
                            b.Box(m.WoodDark, p + Vector3.up * .26f, new Vector3(2.41f, .52f, 1.26f));
                            b.Box(m.White, p + Vector3.up * .565f, new Vector3(2.34f, .16f, 1.20f));
                            b.Box(row == 0 ? m.BookBlue : m.Carpet, p + new Vector3(-side * .28f, .67f, 0), new Vector3(1.73f, .095f, 1.23f));
                            b.Box(m.Awning, p + new Vector3(side * .77f, .69f, 0), new Vector3(.53f, .105f, .78f));
                            b.Box(m.Wood, p + new Vector3(side * 1.20f, .53f, 0), new Vector3(.14f, 1.06f, 1.35f));
                        }
                        SolidBox(root, b, m.Limestone, "Dorm bay divider", new Vector3(side * 8.73f, 1.17f, z + 2.16f),
                            new Vector3(5.95f, 2.34f, .16f));
                        Vector3 desk = new Vector3(side * 5.32f, 0, z - .45f);
                        Table(root, b, m, desk, 1.65f, .78f, FurnitureStyle.Office);
                        Chair(root, b, m, desk + new Vector3(0, 0, -.70f), 0);
                        DeskLamp(root, b, m, desk + new Vector3(side * .56f, .81f, .20f));
                    }
                    else
                    {
                        Vector3 p = new Vector3(side * 4.40f, 0, z);
                        Table(root, b, m, p, 2.72f, 1.38f);
                        Chair(root, b, m, p + new Vector3(-.57f, 0, -.98f), 0);
                        Chair(root, b, m, p + new Vector3(.57f, 0, -.98f), 0);
                        DeskLamp(root, b, m, p + new Vector3(.97f, .81f, .35f));
                        Bookshelf(root, b, m, new Vector3(side * 9.40f, 0, z + .10f), side * 90);
                    }
                }
                if (floor == 3) Settee(root, b, m, new Vector3(side * 4.97f, 0, 6.83f), 3.12f, m.Carpet);
            }
        }

        private static void DiningUpper(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 2; ++row)
                {
                    Vector3 p = new Vector3(side * 5.0f, 0, -2.22f + row * 4.61f);
                    Table(root, b, m, p, 2.92f, 1.02f, FurnitureStyle.Dining);
                    Settee(root, b, m, p + new Vector3(0, 0, 1.07f), 3.04f, m.Orange);
                    Settee(root, b, m, p + new Vector3(0, 0, -1.07f), 3.04f, m.Awning, facePositiveZ: true);
                    for (int i = -1; i <= 1; ++i)
                    {
                        Vector3 cup = p + new Vector3(i * .72f, .808f, .15f * i);
                        b.Rod(m.White, cup, cup + Vector3.up * .133f, .063f, .079f, 8);
                    }
                }
            Counter(root, b, m, new Vector3(0, 0, 7.16f), 9.0f, CounterStyle.Dining);
            for (int i = -2; i <= 2; ++i)
                DiningMenu(root, b, m, new Vector3(i * 1.54f, 2.54f, 8.79f), 1.39f);
        }

        private static void SportUpper(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 5.34f, 0, .42f);
                b.Box(m.Sport, p + Vector3.up * .013f, new Vector3(4.25f, .021f, 7.86f));
                for (int i = -1; i <= 1; ++i)
                {
                    b.Box(m.CourtRed, p + new Vector3(i * 1.27f, .029f, -.05f), new Vector3(.91f, .014f, 3.44f));
                    b.Box(m.White, p + new Vector3(i * 1.27f, .039f, -1.64f), new Vector3(.83f, .010f, .055f));
                }
                Settee(root, b, m, new Vector3(p.x, 0, 6.72f), 3.86f, m.Jade);
                Vector3 rack = new Vector3(side * 9.90f, 0, 1.45f);
                CampusGeometry.Collider(root, "Training equipment rack", rack + Vector3.up * .47f, new Vector3(.72f, .94f, 2.64f));
                if (!TryFixture(root, "SportsRack", rack))
                {
                    b.Box(m.Metal, rack + Vector3.up * .47f, new Vector3(.72f, .94f, 2.64f));
                    for (int i = -1; i <= 1; ++i)
                        b.Ball(i == 0 ? m.BookGold : m.Orange, rack + new Vector3(0, 1.15f, i * .72f), new Vector3(.21f, .21f, .21f), 0, 10, 5);
                }
            }
        }

        private static void ReceptionUpper(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 5.60f, 0, .72f);
                b.Box(m.Carpet, p + Vector3.up * .009f, new Vector3(4.93f, .014f, 4.64f));
                Table(root, b, m, p, 1.89f, .96f, FurnitureStyle.Office);
                Settee(root, b, m, p + new Vector3(0, 0, 1.25f), 3.15f, m.Jade);
                Chair(root, b, m, p + new Vector3(-.59f, 0, -.88f), 0, FurnitureStyle.Office);
                Chair(root, b, m, p + new Vector3(.59f, 0, -.88f), 0, FurnitureStyle.Office);
                Notebook(root, b, m, p + new Vector3(.34f, .808f, -.05f), 23, open: false);
                Bookshelf(root, b, m, new Vector3(side * 9.68f, 0, 4.42f), side * 90);
                Plant(root, b, m, new Vector3(side * 7.40f, 0, 6.77f));
            }
            Counter(root, b, m, new Vector3(0, 0, 7.06f), 5.08f);
        }

        private static void DeskLamp(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            if (TryFixture(root, "DeskLamp", p)) return;
            b.Rod(m.Metal, p, p + Vector3.up * .43f, .075f, .032f, 8);
            b.Ball(m.Lamp, p + Vector3.up * .445f, new Vector3(.14f, .054f, .14f), 0, 8, 5);
        }

        private static void WallBoard(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float width, Material surface)
        {
            string asset = surface == m.Carpet ? "Chalkboard" : "Whiteboard";
            if (TryFixture(root, asset, p, scale: new Vector3(width / 4.8f, 1, 1))) return;
            b.Box(m.DarkTrim, p, new Vector3(width, 1.92f, .14f));
            b.Box(surface, p + Vector3.back * .078f, new Vector3(width - .23f, 1.68f, .034f));
            for (int row = -1; row <= 1; ++row)
                b.Box(m.BookBlue, p + new Vector3(-width * .15f, row * .35f, -.101f), new Vector3(width * (.55f + row * .13f), .042f, .017f));
        }

        private static void Easel(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            CampusGeometry.Collider(root, "Workshop easel", p + Vector3.up * .95f, new Vector3(.93f, 1.90f, .76f));
            if (TryFixture(root, "WorkshopEasel", p)) return;
            for (int side = -1; side <= 1; side += 2)
                b.Beam(m.Wood, p + new Vector3(side * .43f, .02f, -.28f), p + new Vector3(side * .15f, 1.99f, .12f), .079f, .079f);
            b.Beam(m.Wood, p + new Vector3(0, .02f, .43f), p + new Vector3(0, 1.83f, .10f), .081f, .075f);
            b.Box(m.Awning, p + new Vector3(0, 1.45f, -.095f), new Vector3(.91f, .81f, .071f));
            b.Box(m.Orange, p + new Vector3(-.13f, 1.58f, -.136f), new Vector3(.34f, .22f, .018f));
            b.Box(m.BookBlue, p + new Vector3(.16f, 1.30f, -.137f), new Vector3(.48f, .20f, .018f));
        }

        private static void Settee(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float width, Material cushion,
            bool facePositiveZ = false)
        {
            Vector3 back = p + new Vector3(0, .66f, facePositiveZ ? -.37f : .37f);
            Vector3 baseCenter = p + Vector3.up * .27f;
            CampusGeometry.Collider(root, "Seat base", baseCenter, new Vector3(width, .54f, .92f));
            CampusGeometry.Collider(root, "Seat back", back, new Vector3(width, .68f, .20f));
            string asset = cushion == m.Orange ? "RustSettee" : cushion == m.Awning ? "SandSettee" :
                cushion == m.Carpet ? "NavySettee" : "JadeSettee";
            if (TryFixture(root, asset, p, facePositiveZ ? 0 : 180, new Vector3(width / 3.15f, 1, 1))) return;
            b.Box(m.WoodDark, baseCenter, new Vector3(width, .54f, .92f));
            b.Box(cushion, p + Vector3.up * .55f, new Vector3(width - .12f, .16f, .84f));
            b.Box(cushion, back, new Vector3(width, .68f, .20f));
        }
    }
}

