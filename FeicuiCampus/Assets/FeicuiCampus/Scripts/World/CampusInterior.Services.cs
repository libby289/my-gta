using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        // Only South 301 and the staff restaurant have confirmed floor assignments.
        // See Art/Rebuild/Services/Interiors.md for sources and game-space estimates.
        private static bool IsServiceBuilding(string id) =>
            id is "training" or "north" or "west-cafe" or "east-cafe" or "cafe-five";

        private static void ServiceFloor(Transform root, CampusMeshBatch b, CampusBuilding data, CampusMaterials m, int floor)
        {
            bool south = data.Id == "training";
            bool staff = data.Id == "west-cafe" && floor == 3;
            bool hall = south && floor == 3;
            bool bath = data.Id == "cafe-five";
            bool canteen = !staff && data.Id is ("east-cafe" or "west-cafe");
            Material accent = south ? m.BookRed : (bath || data.Id == "east-cafe") ? m.BookBlue : m.Jade;
            Material finish = hall ? m.Floorwood : staff ? m.Curbs : m.Paving;
            b.Box(finish, new Vector3(0, -.06f, 0), new Vector3(RoomDeckWidth, .12f, RoomDeckDepth));
            if (hall)
            {
                Auditorium301(root, b, m);
                return;
            }

            // A flush inlay keeps the full entry axis and the transverse path to the stair clear.
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(accent, new Vector3(side * 1.51f, .003f, -.64f), new Vector3(.062f, .005f, 9.94f));
                b.Box(m.Amber, new Vector3(side * 1.60f, .003f, -.64f), new Vector3(.022f, .005f, 9.94f));
                b.Box(accent, new Vector3(side * 8.16f, .76f, 9.012f), new Vector3(6.92f, .065f, .065f));
            }

            string title = staff ? "综合北楼  ·  教工餐厅" : data.Name;
            string line = data.Id switch
            {
                "training" => floor == 1 ? "接待厅      2F  校园作品展      3F  301 大会场" : "2F  校园作品展      3F  301 大会场",
                "north" => floor == 1 ? "邮政     ·     超市     ·     书讯" : "2F  休息区  ·  阅读角",
                "west-cafe" => staff ? "3F     STAFF DINING" : "就餐区       3F  教工餐厅",
                "east-cafe" => "就餐区      ·      节约粮食   按需取餐",
                _ => "仅展示前厅   ·   游戏内不提供服务"
            };
            ServiceHeader(root, b, m, accent, title, line, canteen);
            if (staff)
            {
                StaffDining(root, b, m);
                return;
            }

            if (floor > 1)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 5.4f;
                    for (int row = -1; row <= 1; ++row)
                        CeilingFixture(root, b, m, new Vector3(x, 4.475f, row * 5.25f), 3.12f, .33f);
                    PointLight(root, new Vector3(x, 3.62f, .35f), 9.8f, 12.5f, "FFF1DD");
                }
            }

            if (canteen)
                StudentDining(root, b, m, accent, floor, data.Id == "west-cafe");
            else if (floor == 1)
                VisitorFoyer(root, b, m, accent, south, bath);
            else if (south)
                StudentExhibition(root, b, m);
            else
            {
                ReceptionUpper(root, b, m);
                for (int side = -1; side <= 1; side += 2)
                    LakePrint(b, m, new Vector3(side * 8.54f, 2.10f, 8.94f), side, m.BookGreen);
            }
        }

        private static void ServiceHeader(Transform root, CampusMeshBatch b, CampusMaterials m, Material accent,
            string title, string line, bool abovePass)
        {
            // Hang the student canteen directory just above the menus so the subtitle
            // remains visible from eye level. Foyer and staff boards stay on the wall.
            Vector3 offset = abovePass ? new Vector3(0, .55f, -2.78f) : Vector3.zero;
            b.Box(m.WoodDark, offset + new Vector3(0, 3.18f, 8.98f), new Vector3(10.60f, 1.46f, .15f));
            b.Box(m.Ink, offset + new Vector3(0, 3.18f, 8.89f), new Vector3(10.38f, 1.32f, .06f));
            b.Box(accent, offset + new Vector3(0, 2.60f, 8.845f), new Vector3(10.37f, .135f, .03f));
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; ++i)
                    b.Box(m.Floorwood, new Vector3(side * (5.48f + i * .142f), 2.27f, 8.95f),
                        new Vector3(.075f, 4.32f, .18f));
                b.Box(m.Lamp, offset + new Vector3(side * 4.92f, 3.26f, 8.838f), new Vector3(.026f, .68f, .026f));
            }
            CampusArchitecture.Sign(root, "Building directory", title, offset + new Vector3(0, 3.45f, 8.82f),
                .79f, CampusMaterials.Paint("FFF3D7"), chinese: true);
            CampusArchitecture.Sign(root, "Visitor information", line, offset + new Vector3(0, 2.94f, 8.82f),
                .48f, CampusMaterials.Paint("C0E1D4"), chinese: true);
        }

        // Ground floor Service is (0, 3.65). Leave the staff spawn (1.60, 5.15) in front
        // of the counter, including the overhang of both the FBX and the fallback.
        private const float ServiceDeskZ = 6.64f;

        private static void VisitorFoyer(Transform root, CampusMeshBatch b, CampusMaterials m, Material accent,
            bool south, bool bath)
        {
            Counter(root, b, m, new Vector3(0, 0, ServiceDeskZ), 6.12f);
            if (!bath)
            {
                MonitorStation(root, b, m, new Vector3(-1.84f, 1.194f, ServiceDeskZ));
                Notebook(root, b, m, new Vector3(1.27f, 1.194f, ServiceDeskZ - .21f), -12f);
                DeskLamp(root, b, m, new Vector3(2.51f, 1.194f, ServiceDeskZ));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 6.24f;
                var p = new Vector3(x, 0, -1.32f);
                b.Box(bath ? m.BrightGlass : m.Carpet, p + Vector3.up * .01f, new Vector3(5.08f, .012f, 4.02f));
                Settee(root, b, m, p + Vector3.back * 1.25f, 3.68f, bath ? m.Carpet : m.Awning, facePositiveZ: true);
                Settee(root, b, m, p + Vector3.forward * 1.25f, 3.68f, south ? m.Orange : m.Jade);
                Table(root, b, m, p, 1.86f, .74f, FurnitureStyle.Office);
                Notebook(root, b, m, p + new Vector3(.26f, .808f, 0), 14, open: false);
                Plant(root, b, m, new Vector3(side * 9.52f, 0, -2.45f));
                Plant(root, b, m, new Vector3(side * 4.72f, 0, 7.95f));
                var bay = new Vector3(side * 8.70f, 0, 8.51f);
                if (south)
                {
                    LakePrint(b, m, new Vector3(bay.x, 2.25f, 8.94f), side, accent);
                    Settee(root, b, m, new Vector3(bay.x, 0, 6.36f), 3.45f, m.Awning);
                }
                else
                {
                    string label = bath ? (side < 0 ? "服务柜" : "等候区") : side < 0 ? "邮政" : "超市  ·  书讯";
                    ServiceCabinet(root, b, m, bay, label, accent, bath, side < 0);
                    if (bath)
                        Settee(root, b, m, new Vector3(side * 6.85f, 0, 3.32f), 3.22f, m.Carpet);
                    else if (side > 0)
                        Bookshelf(root, b, m, new Vector3(10.42f, 0, 3.21f), 90);
                    else
                        Table(root, b, m, new Vector3(-7.4f, 0, 4.09f), 2.72f, 1.08f, FurnitureStyle.Office);
                }
            }

            if (bath)
            {
                // Continuous dry wall with ceramic bands. No portal, hours or active desk equipment.
                for (int row = 0; row < 5; ++row)
                    for (int col = -10; col <= 10; ++col)
                        b.Box((col + row) % 4 == 0 ? m.BrightGlass : row == 0 ? accent : m.White,
                            new Vector3(col * .475f, .62f + .37f * row, 8.98f), new Vector3(.459f, .355f, .078f));
                b.Box(m.Ink, new Vector3(0, 1.37f, ServiceDeskZ - .36f), new Vector3(2.04f, .36f, .17f));
                CampusArchitecture.Sign(root, "Foyer only", "前厅展示", new Vector3(0, 1.37f, ServiceDeskZ - .46f),
                    .41f, CampusMaterials.Paint("E1F4F3"), chinese: true);
            }
            else if (south)
            {
                StairDestination(root, b, m, "3F  ·  301 大会场");
            }
            else
            {
                Notebook(root, b, m, new Vector3(-7.6f, .808f, 4.09f), 17);
                DeskLamp(root, b, m, new Vector3(-8.33f, .808f, 4.14f));
            }
        }

        private static void ServiceCabinet(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p,
            string label, Material accent, bool closed, bool mail)
        {
            b.Box(m.WoodDark, p + Vector3.up * 1.22f, new Vector3(3.64f, 2.44f, .76f));
            float lip = closed ? .10f : .33f;
            CampusGeometry.Collider(root, "Display cabinet", p + new Vector3(0, 1.5f, -lip / 2), new Vector3(3.64f, 3f, .76f + lip));
            b.Box(accent, p + new Vector3(0, 2.72f, 0), new Vector3(3.64f, .56f, .76f));
            CampusArchitecture.Sign(root, "Service bay", label, p + new Vector3(0, 2.72f, -.40f),
                .55f, CampusMaterials.Paint("FFF1D4"), chinese: true);
            b.Box(m.Lamp, p + new Vector3(0, 2.435f, -.42f), new Vector3(3.55f, .027f, .12f));
            for (int row = 0; row < 4; ++row)
                for (int col = 0; col < 6; ++col)
                {
                    Vector3 c = p + new Vector3((col - 2.5f) * .59f, .405f + row * .57f, -.398f);
                    int variation = (row * 5 + col * 3) % 7;
                    if (closed)
                    {
                        b.Box(variation < 2 ? m.BrightGlass : m.White, c, new Vector3(.57f, .546f, .056f));
                        b.Box(m.Metal, c + new Vector3(.19f, .09f, -.04f), new Vector3(.036f, .146f, .041f));
                        continue;
                    }
                    b.Box(m.Ink, c, new Vector3(.545f, .516f, .035f));
                    b.Box(m.Floorwood, c + new Vector3(0, -.26f, -.14f), new Vector3(.588f, .043f, .33f));
                    if (variation == 0) continue;
                    if (mail)
                    {
                        float h = .05f + .047f * variation;
                        var parcel = c + new Vector3(0, -.238f + h / 2, -.153f);
                        b.Box(variation > 2 ? m.Awning : m.White, parcel, new Vector3(.433f, h, .264f));
                        b.Box(m.BookGold, parcel + Vector3.back * .136f, new Vector3(.051f, h, .012f));
                        b.Box(m.White, parcel + new Vector3(.11f, 0, -.138f), new Vector3(.10f, .052f, .012f));
                    }
                    else
                        for (int k = -1; k <= 1; ++k)
                        {
                            float h = .22f + .046f * ((variation + k) % 5);
                            var item = c + new Vector3(k * .144f, -.238f + h / 2, -.154f);
                            b.Box(k == 0 ? m.Awning : variation < 4 ? m.BookBlue : m.BookGreen, item, new Vector3(.126f, h, .218f));
                            b.Box(m.White, item + Vector3.back * .111f, new Vector3(.091f, .061f, .012f));
                        }
                }
        }

        private static void StairDestination(Transform root, CampusMeshBatch b, CampusMaterials m, string destination)
        {
            // On the entry wall, visible when returning to the stair from the room.
            b.Box(m.Jade, new Vector3(8.49f, 2.03f, -8.965f), new Vector3(4.61f, .82f, .16f));
            CampusArchitecture.Sign(root, "Upper destination", destination, new Vector3(8.49f, 2.03f, -8.85f),
                .6f, CampusMaterials.Paint("FFF3D7"), 180, true);
        }

        // Two graphic studies of Liren Lake. Built into the floor batch, with no external
        // images, logos or per-print textures. The low bridges and reed beds are motifs.
        private static void LakePrint(CampusMeshBatch b, CampusMaterials m, Vector3 p, int side, Material sky)
        {
            b.Box(m.WoodDark, p, new Vector3(3.88f, 2.24f, .095f));
            b.Box(m.White, p + Vector3.back * .056f, new Vector3(3.78f, 2.14f, .025f));
            b.Box(sky, p + new Vector3(0, .37f, -.078f), new Vector3(3.46f, 1.04f, .02f));
            b.Box(m.Carpet, p + new Vector3(0, -.52f, -.078f), new Vector3(3.46f, .74f, .02f));
            b.Rod(m.Awning, p + new Vector3(.89f * side, .44f, -.09f),
                p + new Vector3(.89f * side, .44f, -.107f), .27f, .27f, 24);
            for (int i = -6; i <= 6; ++i)
            {
                float x = i * .25f;
                float h = .14f + .046f * ((i + 7) * 3 % 5);
                b.Ball(i % 3 == 0 ? m.Leaf : m.LeafDark, p + new Vector3(x, -.085f, -.121f),
                    new Vector3(.22f, h, .012f), 0, 8, 4);
                b.Box(m.BrightGlass, p + new Vector3(x, -.48f - .079f * ((i + 6) % 5), -.131f),
                    new Vector3(.11f + h, .022f, .014f));
                if (i % 2 == 0)
                    b.Box(m.White, p + new Vector3(x, -.277f, -.147f), new Vector3(.039f, .263f, .021f));
            }
            b.Box(m.Awning, p + new Vector3(0, -.138f, -.158f), new Vector3(3.43f, .058f, .024f));
            for (int i = 0; i < 4; ++i)
                b.Box(m.Awning, p + new Vector3(.89f * side, -.43f - .106f * i, -.168f),
                    new Vector3(.46f - .085f * i, .03f, .018f));
        }

        private static void StudentExhibition(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            // This is an invented student show, not a room number assigned to the smaller event hall.
            StairDestination(root, b, m, "3F  ·  301 大会场");
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.38f;
                b.Box(m.WoodDark, new Vector3(x, 1.57f, 2.01f), new Vector3(5.56f, 3.14f, .24f));
                CampusGeometry.Collider(root, "Exhibition screen", new Vector3(x, 1.57f, 1.94f), new Vector3(5.56f, 3.14f, .49f));
                for (int i = -14; i <= 14; ++i)
                    b.Box(m.Floorwood, new Vector3(x + i * .186f, 1.57f, 1.878f), new Vector3(.132f, 3.13f, .048f));
                LakePrint(b, m, new Vector3(x, 1.86f, 1.82f), side, side < 0 ? m.BookRed : m.BookBlue);
                CampusArchitecture.Sign(root, "Lake series", side < 0 ? "励人湖  ·  夕照" : "励人湖  ·  晴空",
                    new Vector3(x, .49f, 1.81f), .38f, CampusMaterials.Paint("FFF2DC"), chinese: true);
                GallerySpot(root, "Student work", new Vector3(x, 4.31f, -.83f), new Vector3(x, 2f, 1.8f), 7f, 75f);
                Settee(root, b, m, new Vector3(x, 0, -2.91f), 3.4f, m.Orange, facePositiveZ: true);
                GalleryObject(root, b, m, new Vector3(side * 9.43f, 0, -.93f), side < 0 ? 1 : 0, false);
                GalleryObject(root, b, m, new Vector3(side * 4.22f, 0, 5.5f), side < 0 ? 2 : 0, true);
                Plant(root, b, m, new Vector3(side * 9.38f, 0, 6.56f));
            }
        }

        // Numbered canteens identify a building group. Only the staff restaurant is
        // assigned a specific floor by the university. The counter bays are unnumbered.
        private static void StudentDining(Transform root, CampusMeshBatch b, CampusMaterials m, Material accent, int floor, bool west)
        {
            if (west) StairDestination(root, b, m, "3F  ·  教工餐厅");
            else StairDestination(root, b, m, "第三、第四、第五食堂");
            Counter(root, b, m, new Vector3(0, 0, ServiceDeskZ), 12.36f, CounterStyle.Dining);
            Material steel = DiningSteel(m);
            for (int i = -3; i <= 3; ++i)
            {
                float x = i * 1.69f;
                // Back-lit menu panels hang from the same fascia as the pass lamps.
                DiningMenu(root, b, m, new Vector3(x, 2.51f, ServiceDeskZ - .26f), 1.62f);
                var tray = new Vector3(x, 1.197f, ServiceDeskZ - .10f);
                b.Box(steel, tray + Vector3.up * .036f, new Vector3(1.28f, .072f, .68f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var lid = tray + new Vector3(side * .30f, .091f, 0);
                    b.Box(m.White, lid, new Vector3(.56f, .046f, .56f));
                    b.Box(steel, lid + Vector3.up * .045f, new Vector3(.176f, .048f, .042f));
                }
            }
            b.Box(accent, new Vector3(0, 2.89f, 6.38f), new Vector3(12.11f, .17f, .56f));
            b.Box(m.Lamp, new Vector3(0, 2.801f, 6.61f), new Vector3(11.96f, .031f, .079f));
            for (int i = -2; i <= 2; ++i)
                b.Rod(m.Metal, new Vector3(i * 2.87f, 2.96f, 6.38f), new Vector3(i * 2.87f, 4.57f, 6.38f),
                    .024f, .024f, 6);

            for (int side = -1; side <= 1; side += 2)
            {
                LakePrint(b, m, new Vector3(side * 8.59f, 2.31f, 8.95f), side, west ? m.BookGold : m.BookBlue);
                Plant(root, b, m, new Vector3(side * 9.80f, 0, 6.87f));
                for (int row = 0; row < 3; ++row)
                {
                    var p = new Vector3(side * 4.43f, 0, -3.43f + row * 3.26f);
                    bool booths = west ? floor == 2 : side == (floor == 1 ? 1 : -1);
                    DiningPlace(root, b, m, p, booths, west ? m.Awning : m.Carpet);
                    if (!west) DiningPendant(b, m, p, row);
                }
                // A window bar with a return shelf, separated from the main table run.
                var bar = new Vector3(side * 10.27f, 0, -.51f);
                SolidBox(root, b, m.WoodDark, "Window bar", bar + Vector3.up * .47f, new Vector3(.66f, .94f, 6.88f));
                b.Box(m.Floorwood, bar + Vector3.up * .989f, new Vector3(1.02f, .098f, 7.07f));
                for (int i = -2; i <= 2; ++i)
                {
                    var stool = bar + new Vector3(-side * .83f, 0, 1.27f * i);
                    b.Rod(m.Metal, stool, stool + Vector3.up * .63f, .136f, .058f, 8);
                    b.Rod(accent, stool + Vector3.up * .61f, stool + Vector3.up * .72f, .255f, .261f, 12);
                    CampusGeometry.Collider(root, "Bar stool", stool + Vector3.up * .36f, new Vector3(.50f, .72f, .50f));
                }
                b.Box(steel, new Vector3(side * 9.80f, .91f, 4.56f), new Vector3(2.09f, .088f, 1f));
                SolidBox(root, b, accent, "Tray return", new Vector3(side * 9.80f, .44f, 4.56f), new Vector3(1.97f, .88f, .93f));
                CampusArchitecture.Sign(root, "Tray return", "餐具回收", new Vector3(side * 9.80f, .61f, 4.07f),
                    .37f, CampusMaterials.Paint("FFF5DC"), chinese: true);
                for (int i = 0; i < 5; ++i)
                    b.Box(m.White, new Vector3(side * 9.28f, .97f + i * .032f, 4.56f), new Vector3(.56f, .027f, .39f), i * 2);
            }
        }

        // Glazed blue shades and curved timber baffles distinguish the shared dining
        // space by the dormitories. Everything stays above the existing table run.
        private static void DiningPendant(CampusMeshBatch b, CampusMaterials m, Vector3 p, int row)
        {
            float y = row == 1 ? 2.77f : 2.62f;
            for (int i = -4; i <= 4; ++i)
            {
                float h = .21f + .035f * (4 - Mathf.Abs(i));
                b.Box(m.Floorwood, p + new Vector3(i * .398f, 4.34f - h / 2, 0), new Vector3(.089f, h, 2.34f));
            }
            for (int i = -1; i <= 1; i += 2)
            {
                b.Box(m.Metal, p + new Vector3(0, 4.37f, i * .96f), new Vector3(3.49f, .088f, .079f));
                b.Box(m.Metal, p + new Vector3(i * 1.59f, 4.47f, i * .96f), new Vector3(.06f, .18f, .06f));
                Vector3 rim = p + new Vector3(i * .796f, y, 0);
                b.Rod(m.Metal, rim + Vector3.up * .27f, rim + Vector3.up * (4.2f - y), .016f, .016f, 6);
                b.Rod(m.BookBlue, rim, rim + Vector3.up * .29f, .349f, .095f, 16);
                b.Rod(m.Amber, rim + Vector3.up * .035f, rim - Vector3.up * .013f, .332f, .355f, 16);
                b.Rod(m.Lamp, rim, rim - Vector3.up * .026f, .31f, .316f, 16);
            }
        }

        private static void DiningPlace(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, bool booths, Material cushion)
        {
            Table(root, b, m, p, 2.61f, 1.14f, FurnitureStyle.Dining);
            for (int seat = -1; seat <= 1; seat += 2)
            {
                if (booths)
                    Settee(root, b, m, p + new Vector3(0, 0, seat * 1.035f), 2.71f, cushion, facePositiveZ: seat < 0);
                else
                    for (int col = -1; col <= 1; col += 2)
                    {
                        var c = p + new Vector3(col * .64f, 0, seat * .87f);
                        Chair(root, b, m, c, seat < 0 ? 0 : 180, FurnitureStyle.Dining);
                        CampusGeometry.Collider(root, "Cafe seat", c + new Vector3(0, .421f, seat * .042f), new Vector3(.45f, .842f, .52f));
                    }
                var cup = p + new Vector3(seat * .81f, .808f, seat * .27f);
                b.Rod(m.White, cup, cup + Vector3.up * .148f, .061f, .072f, 10);
                b.Rod(m.WoodDark, cup + Vector3.up * .149f, cup + Vector3.up * .154f, .061f, .061f, 10);
            }
            b.Box(cushion, p + new Vector3(0, .888f, 0), new Vector3(.266f, .16f, .17f));
            b.Box(m.White, p + new Vector3(0, .983f, 0), new Vector3(.125f, .056f, .031f));
        }

        // The fixed features follow the 2025 view of South 301. The screen carries an
        // original, undated slide. The 2026 performance had a temporary set.
        private static void Auditorium301(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            var velvet = m.Solid("301 · claret", "791E32", .12f);
            var runner = m.Solid("301 · red stage felt", "A5393F", .12f);
            var damask = m.Solid("301 · champagne curtain", "C5A674", .19f);
            var silver = m.Solid("301 · satin aluminium", "C5C6C8", .45f, .28f);
            var upholstery = m.Solid("301 · woven seat", "864151", .10f);
            b.Box(velvet, new Vector3(0, .006f, -.47f), new Vector3(2.42f, .01f, 8.96f));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(m.BookGold, new Vector3(side * 1.14f, .014f, -.47f), new Vector3(.031f, .006f, 8.96f));
                // Start after the stair jamb at z = -5.4.
                for (int i = 0; i < 14; ++i)
                {
                    float z = -4.65f + i;
                    b.Box(i % 3 == 1 ? m.Floorwood : m.Awning, new Vector3(side * 11.64f, 2.28f, z),
                        new Vector3(.156f, 4.38f, .969f));
                    b.Box(m.WoodDark, new Vector3(side * 11.54f, 1.13f, z), new Vector3(.063f, .78f, .976f));
                }
            }
            // Two contiguous rises, both below the player's 0.29 m step offset.
            SolidBox(root, b, runner, "301 · stage step", new Vector3(0, .085f, 4.30f), new Vector3(20.68f, .17f, .52f));
            SolidBox(root, b, runner, "301 · dais", new Vector3(0, .17f, 6.81f), new Vector3(20.68f, .34f, 4.50f));
            for (int i = 0; i < 2; ++i)
                b.Box(m.BookGold, new Vector3(0, .147f + .17f * i, 4.035f + .52f * i), new Vector3(20.66f, .033f, .018f));
            CampusGeometry.Collider(root, "301 · backdrop", new Vector3(0, 2.19f, 8.70f), new Vector3(20.65f, 3.70f, .70f));
            PleatedCloth(b, damask, 20.64f, .344f, 4.34f, 8.79f, 57, .111f);
            PleatedCloth(b, damask, 20.68f, 3.81f, 4.46f, 8.53f, 116, .045f);
            Projection301(root, b, m, silver);
            Presidium301(root, b, m, velvet);
            Seating301(root, b, m, upholstery);
            Ceiling301(root, b, m, silver);
            StairDestination(root, b, m, "301  ·  大会场");
        }

        // Continuous folds, facing the audience (-Z). A slightly gathered hem
        // gives both the short valance and the long drop a separate silhouette.
        private static void PleatedCloth(CampusMeshBatch b, Material cloth, float width, float bottom,
            float top, float z, int folds, float depth)
        {
            Vector3 Hem(int index, bool high)
            {
                float phase = index * (Mathf.PI / 4);
                float x = width * (index / (folds * 8f) - .5f);
                float wave = Mathf.Cos(phase) + .13f * Mathf.Sin(2 * phase);
                return new Vector3(x, high ? top : bottom + depth * .14f * (1 + wave),
                    z + wave * depth * (high ? .76f : 1f));
            }
            for (int i = 0; i < folds * 8; ++i)
                b.Quad(cloth, Hem(i, false), Hem(i, true), Hem(i + 1, true), Hem(i + 1, false));
        }

        private static void Projection301(Transform root, CampusMeshBatch b, CampusMaterials m, Material silver)
        {
            var screen = m.Emission("301 · projected rose", "AC3544", .49f);
            var line = m.Emission("301 · slide ink", "FCD7AE", .59f);
            b.Box(m.Ink, new Vector3(0, 2.71f, 8.405f), new Vector3(4.63f, 2.91f, .102f));
            b.Box(screen, new Vector3(0, 2.71f, 8.343f), new Vector3(4.43f, 2.68f, .032f));
            b.Rod(silver, new Vector3(-2.38f, 1.26f, 8.36f), new Vector3(2.38f, 1.26f, 8.36f), .033f, .033f, 9);
            CampusArchitecture.Sign(root, "301 slide", "大学生活动中心", new Vector3(0, 3.14f, 8.30f),
                .76f, CampusMaterials.Paint("FFF6DE"), chinese: true);
            CampusArchitecture.Sign(root, "301 caption", "翡翠湖校区  ·  综合南楼 301", new Vector3(0, 2.57f, 8.30f),
                .36f, CampusMaterials.Paint("FFE8CD"), chinese: true);
            // Thin line drawing of a library, colonnade, bridge and lake ripples.
            void Stroke(float x1, float y1, float x2, float y2) =>
                b.Beam(line, new Vector3(x1, y1, 8.308f), new Vector3(x2, y2, 8.308f), .014f, .014f);
            Stroke(-2.08f, 1.62f, 2.08f, 1.62f);
            Stroke(-.77f, 2.04f, .77f, 2.04f);
            Stroke(-.68f, 1.96f, .68f, 1.96f);
            for (int i = -4; i <= 4; ++i)
            {
                Stroke(i * .157f, 1.62f, i * .157f, 1.96f);
                Stroke(i * .44f - .13f, 1.52f, i * .44f + .15f, 1.52f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Stroke(s * .66f, 1.79f, s * 2.04f, 1.79f);
                for (int i = 0; i < 5; ++i)
                {
                    float x = s * (.82f + .27f * i);
                    Stroke(x, 1.62f, x, 1.79f);
                }
            }
        }

        private static void Presidium301(Transform root, CampusMeshBatch b, CampusMaterials m, Material velvet)
        {
            const float z = 6.29f;
            SolidBox(root, b, velvet, "301 · speakers' table", new Vector3(0, .73f, z), new Vector3(8.32f, .78f, .76f));
            b.Box(velvet, new Vector3(0, 1.13f, z), new Vector3(8.43f, .07f, .837f));
            PleatedCloth(b, velvet, 8.39f, .359f, 1.112f, z - .407f, 52, .021f);
            for (int i = -3; i <= 3; ++i)
            {
                float x = i * 1.122f;
                var seat = new Vector3(x, .34f, 7.045f);
                Chair(root, b, m, seat, 180, FurnitureStyle.Office);
                CampusGeometry.Collider(root, "301 · panel chair", seat + new Vector3(0, .43f, .05f), new Vector3(.46f, .86f, .52f));
                var cup = new Vector3(x + .29f, 1.166f, z + .07f);
                b.Rod(m.White, cup, cup + Vector3.up * .132f, .047f, .058f, 9);
                b.Rod(m.White, cup + Vector3.up * .13f, cup + Vector3.up * .154f, .067f, .038f, 9);
                var card = new Vector3(x, 1.17f, z - .283f);
                b.Beam(m.Awning, card, card + new Vector3(0, .108f, .059f), .23f, .009f);
                b.Beam(m.Awning, card + Vector3.forward * .118f, card + new Vector3(0, .108f, .059f), .23f, .009f);
                ConferenceMic(b, m, new Vector3(x - .25f, 1.17f, z + .07f));
            }
            var lectern = new Vector3(-6.20f, .34f, 5.95f);
            SolidBox(root, b, m.Awning, "301 · lectern", lectern + Vector3.up * .52f, new Vector3(.82f, 1.04f, .64f));
            b.Box(m.Floorwood, lectern + Vector3.up * .078f, new Vector3(.94f, .156f, .74f));
            b.Box(m.Awning, lectern + Vector3.up * 1.075f, new Vector3(1.055f, .196f, .814f));
            for (int i = -5; i <= 5; ++i)
                b.Box(m.Floorwood, lectern + new Vector3(i * .064f, .543f, -.326f), new Vector3(.022f, .75f, .018f));
            ConferenceMic(b, m, lectern + new Vector3(.26f, 1.174f, -.15f));
        }

        private static void ConferenceMic(CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            var elbow = p + new Vector3(0, .20f, .064f);
            var head = p + new Vector3(0, .267f, .183f);
            b.Box(m.Ink, p + Vector3.up * .015f, new Vector3(.105f, .03f, .147f));
            b.Beam(m.Metal, p, elbow, .012f, .012f);
            b.Beam(m.Metal, elbow, head, .012f, .012f);
            b.Ball(m.Ink, head, new Vector3(.023f, .028f, .051f), 0, 7, 4);
        }

        private static void Seating301(Transform root, CampusMeshBatch b, CampusMaterials m, Material cloth)
        {
            // One collider per six-seat section. Leave side aisles, a central aisle
            // and the full approach from z=-6.60, including the stair threshold.
            for (int side = -1; side <= 1; side += 2)
                for (int bank = 0; bank < 2; ++bank)
                    for (int row = 0; row < 6; ++row)
                    {
                        var p = new Vector3(side * (3.12f + 5.06f * bank), 0, -4.43f + row * 1.43f);
                        CampusGeometry.Collider(root, "301 · seat row", p + new Vector3(0, .49f, -.021f), new Vector3(3.62f, .98f, .61f));
                        b.Box(m.Metal, p + Vector3.up * .36f, new Vector3(3.54f, .092f, .135f));
                        for (int s = -1; s <= 1; s += 2)
                            b.Box(m.Metal, p + new Vector3(s * 1.20f, .18f, 0), new Vector3(.085f, .36f, .36f));
                        for (int i = 0; i <= 6; ++i)
                        {
                            float x = (i - 3) * .60f;
                            b.Box(m.WoodDark, p + new Vector3(x, .52f, -.118f), new Vector3(.045f, .362f, .11f));
                            b.Box(m.Floorwood, p + new Vector3(x, .70f, -.014f), new Vector3(.069f, .051f, .428f));
                            if (i == 6) continue;
                            Vector3 seat = p + Vector3.right * (x + .30f);
                            b.Box(cloth, seat + new Vector3(0, .46f, .036f), new Vector3(.52f, .117f, .475f));
                            b.Box(m.WoodDark, seat + new Vector3(0, .693f, -.25f), new Vector3(.525f, .56f, .069f));
                            b.Beam(cloth, seat + new Vector3(0, .48f, -.148f), seat + new Vector3(0, .99f, -.215f), .51f, .105f);
                            b.Box(m.Floorwood, seat + new Vector3(0, .885f, -.289f), new Vector3(.392f, .033f, .018f));
                        }
                    }
        }

        private static void Ceiling301(Transform root, CampusMeshBatch b, CampusMaterials m, Material silver)
        {
            var light = m.Emission("Services · opal diffuser", "FFF0DA", 1.4f);
            b.Box(m.DarkTrim, new Vector3(0, 4.49f, -1.30f), new Vector3(23.26f, .067f, 15.23f));
            for (int i = -6; i <= 6; ++i)
                b.Box(silver, new Vector3(i * 1.77f, 4.37f, -1.30f), new Vector3(.078f, .19f, 15.24f));
            for (int i = 0; i <= 8; ++i)
            {
                float z = -8.57f + i * 1.81f;
                b.Box(silver, new Vector3(0, 4.365f, z), new Vector3(23.17f, .177f, .074f));
                if (i == 8) break;
                for (int k = -6; k < 6; ++k)
                {
                    var p = new Vector3(k * 1.77f, 4.36f, z);
                    b.Beam(m.Metal, p, p + new Vector3(1.77f, 0, 1.81f), .061f, .061f);
                    b.Beam(m.Metal, p + Vector3.right * 1.77f, p + Vector3.forward * 1.81f, .061f, .061f);
                    if (i % 2 == 0 && k % 2 == 0)
                        b.Box(light, p - Vector3.up * .096f, new Vector3(.28f, .064f, .46f));
                }
            }
            // Keep the soffit short of the screen's top sightline from the rear cross-aisle.
            Vector3 Edge(float x, int j)
            {
                float angle = j * Mathf.PI / 16;
                return new Vector3(x, 4.51f - .40f * Mathf.Sin(angle), 6.55f - .40f * Mathf.Cos(angle));
            }
            for (int i = -9; i < 9; ++i)
            {
                float x = i * 1.28f;
                for (int j = 0; j < 8; ++j)
                {
                    b.Quad(silver, Edge(x, j), Edge(x + 1.28f, j), Edge(x + 1.28f, j + 1), Edge(x, j + 1));
                    b.Beam(m.DarkTrim, Edge(x, j), Edge(x, j + 1), .015f, .015f);
                }
                if (i % 2 == 0)
                    b.Rod(light, new Vector3(x + .64f, 4.14f, 6.89f), new Vector3(x + .64f, 4.085f, 6.89f), .117f, .117f, 12);
            }
            b.Box(silver, new Vector3(0, 4.31f, 6.955f), new Vector3(23.04f, .40f, .81f));
            var projector = new Vector3(0, 3.57f, 1.56f);
            b.Rod(m.Metal, projector + Vector3.up * .09f, projector + Vector3.up * .98f, .029f, .029f, 9);
            b.Box(m.Ink, projector + Vector3.up * .115f, new Vector3(.41f, .056f, .33f));
            b.Box(m.White, projector, new Vector3(.65f, .19f, .51f));
            var lens = projector + new Vector3(.16f, 0, .24f);
            b.Rod(m.Metal, lens, lens + Vector3.forward * .05f, .079f, .077f, 12);
            b.Rod(light, lens + Vector3.forward * .051f, lens + Vector3.forward * .06f, .059f, .059f, 12);
            for (int i = 0; i < 7; ++i)
                b.Box(m.Ink, projector + new Vector3(-.201f + i * .043f, .01f, -.258f), new Vector3(.019f, .095f, .014f));
            for (int side = -1; side <= 1; side += 2)
            {
                PointLight(root, new Vector3(side * 5.58f, 3.94f, -.84f), 9.1f, 12.4f, "FFF4DE");
                GallerySpot(root, "301 · curtain wash", new Vector3(side * 5.68f, 3.86f, 5.96f),
                    new Vector3(side * 5.38f, 1.79f, 8.77f), 14f, 102f);
            }
            PointLight(root, new Vector3(0, 3.72f, 5.06f), 5.5f, 9.2f, "FFE2C5");
        }

        private static Material DiningSteel(CampusMaterials m) =>
            m.Solid("Dining · brushed stainless steel", "BFC7C9", .66f, .52f);

        private static void StaffDining(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            // The 2023 refurbishment photo shows the pale buffet, black checkout,
            // hanging canopy and plant racks. Offset the island for an open centre aisle.
            const float x = -2.96f;
            var stone = m.Solid("Dining · white quartz", "E0E1DB", .48f);
            var steel = DiningSteel(m);
            var iron = m.Solid("Dining · powder coated iron", "222B31", .38f, .23f);
            var light = m.Emission("Services · opal diffuser", "FFF0DA", 1.4f);
            var island = new Vector3(x, 0, 1.01f);
            CampusGeometry.Collider(root, "Staff buffet", island + Vector3.up * .55f, new Vector3(2.59f, 1.10f, 8.88f));
            RoundedSlab(b, stone, island + Vector3.up * .143f, 2.38f, .286f, 8.66f, .70f);
            RoundedSlab(b, stone, island + new Vector3(0, .62f, .30f), 2.21f, .69f, 7.81f, .44f);
            RoundedSlab(b, stone, island + Vector3.up * .987f, 2.59f, .134f, 8.88f, .78f);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(steel, island + new Vector3(s * .64f, .618f, -3.81f), new Vector3(.061f, .66f, .78f));
                for (int i = 0; i < 6; ++i)
                {
                    var tray = island + new Vector3(s * .58f, 1.055f, -2.90f + i * 1.16f);
                    b.Box(steel, tray + Vector3.up * .112f, new Vector3(.75f, .224f, .935f));
                    b.Box(iron, tray + Vector3.up * .223f, new Vector3(.66f, .021f, .838f));
                    b.Box(m.Metal, tray + new Vector3(s * .388f, .122f, 0), new Vector3(.046f, .092f, .32f));
                    if ((i + s) % 3 == 0)
                    {
                        b.Box(steel, tray + Vector3.up * .262f, new Vector3(.74f, .063f, .92f));
                        b.Box(iron, tray + Vector3.up * .333f, new Vector3(.073f, .082f, .242f));
                    }
                    else
                    {
                        Vector3 hinge = tray + new Vector3(-s * .347f, .25f, 0);
                        b.Beam(steel, hinge, hinge + new Vector3(-s * .136f, .63f, 0), .053f, .91f);
                        b.Box(iron, hinge + new Vector3(-s * .195f, .53f, 0), new Vector3(.133f, .047f, .231f));
                        for (int j = -1; j <= 1; ++j)
                            b.Ball((i + j) % 2 == 0 ? m.BookGold : m.LeafLight, tray + new Vector3(j * .046f, .229f, j * .24f),
                                new Vector3(.247f, .079f, .156f), j * 13, 8, 4);
                    }
                }
            }

            // Reuse the project's transparent vitrine finish. Keep the open steel frame if
            // the kit is absent, so the suspended cover never becomes an opaque screen.
            if (InteriorKit.MuseumGlass)
                RoundedSlab(b, InteriorKit.MuseumGlass, island + Vector3.up * 2.34f, 2.73f, .081f, 8.95f, .58f);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(steel, island + new Vector3(s * 1.28f, 2.33f, 0), new Vector3(.079f, .113f, 8.19f));
                b.Box(steel, island + new Vector3(0, 2.33f, s * 4.05f), new Vector3(2.52f, .113f, .079f));
                for (int i = -1; i <= 1; ++i)
                {
                    var hook = island + new Vector3(s * 1.28f, 2.36f, i * 3.48f);
                    b.Rod(steel, hook, hook + Vector3.up * 2.19f, .024f, .024f, 7);
                }
                for (int i = -3; i <= 3; ++i)
                {
                    var lamp = island + new Vector3(s * 1.28f, 2.30f, i * 1.146f);
                    b.Rod(steel, lamp, lamp + Vector3.down * .129f, .063f, .099f, 8);
                    b.Rod(light, lamp + Vector3.down * .129f, lamp + Vector3.down * .15f, .079f, .089f, 8);
                }
                float tableX = s < 0 ? -9.08f : 6.89f;
                for (int i = -1; i <= 1; ++i)
                    DiningPlace(root, b, m, new Vector3(tableX, 0, .49f + i * 3.69f), false, m.Awning);
                for (int i = 0; i < 2; ++i)
                    PlantTrellis(root, b, m, iron, new Vector3(s < 0 ? -6.03f : 2.93f, 0, -2.09f + i * 5.36f));
            }

            var till = new Vector3(x, 0, -4.01f);
            SolidBox(root, b, iron, "Staff checkout", till + Vector3.up * .481f, new Vector3(2.06f, .962f, 1.16f));
            RoundedSlab(b, steel, till + Vector3.up * .979f, 2.19f, .105f, 1.22f, .12f);
            b.Box(iron, till + Vector3.up * 1.047f, new Vector3(1.92f, .036f, 1.026f));
            MonitorStation(root, b, m, till + new Vector3(-.42f, 1.067f, .04f));
            b.Box(m.White, till + new Vector3(.56f, 1.084f, -.12f), new Vector3(.58f, .038f, .438f), -8f);
            for (int i = 0; i < 7; ++i)
                b.Box(m.Metal, till + new Vector3(-.56f, .32f + .052f * i, -.586f), new Vector3(.51f, .016f, .019f));
            // Low sideboards leave the full loop behind the island open.
            for (int side = -1; side <= 1; side += 2)
            {
                var p = new Vector3(side * 3.05f, 0, 8.56f);
                SolidBox(root, b, m.Wood, "Dish sideboard", p + Vector3.up * .47f, new Vector3(4f, .94f, .80f));
                b.Box(stone, p + Vector3.up * .985f, new Vector3(4.06f, .09f, .87f));
                for (int i = -2; i <= 2; ++i)
                {
                    var door = p + new Vector3(i * .78f, .49f, -.41f);
                    b.Box(m.Floorwood, door, new Vector3(.76f, .79f, .046f));
                    b.Box(steel, door + new Vector3(0, .28f, -.038f), new Vector3(.25f, .025f, .034f));
                    for (int j = 0; j < 4 + (i + 3) % 3; ++j)
                    {
                        var plate = p + new Vector3(i * .52f, 1.03f + .038f * j, -.07f);
                        b.Rod(m.White, plate, plate + Vector3.up * .035f, .134f, .18f, 12);
                    }
                }
                LakePrint(b, m, new Vector3(side * 8.54f, 2.21f, 8.94f), side, m.BookGreen);
            }
            StaffCeiling(root, b, m, iron, stone, light);
        }

        // Rounded plan with four sampled corners. A single flat fan per face keeps
        // the rim and stone body continuous without intersecting cylinders.
        private static void RoundedSlab(CampusMeshBatch b, Material finish, Vector3 center,
            float width, float height, float depth, float radius)
        {
            const int samples = 6;
            Vector3 up = Vector3.up * (height * .5f);
            Vector3 Point(int index)
            {
                int corner = index / samples;
                float angle = (corner + index % samples / (samples - 1f)) * Mathf.PI * .5f;
                float x = (corner == 0 || corner == 3 ? 1 : -1) * (width * .5f - radius);
                float z = (corner < 2 ? 1 : -1) * (depth * .5f - radius);
                return center + new Vector3(x + radius * Mathf.Cos(angle), 0, z + radius * Mathf.Sin(angle));
            }
            for (int i = 0; i < samples * 4; ++i)
            {
                Vector3 a = Point(i), c = Point((i + 1) % (samples * 4));
                b.Quad(finish, a - up, a + up, c + up, c - up);
                b.Triangle(finish, center + up, c + up, a + up);
                b.Triangle(finish, center - up, a - up, c - up);
            }
        }

        private static void PlantTrellis(Transform root, CampusMeshBatch b, CampusMaterials m, Material iron, Vector3 p)
        {
            CampusGeometry.Collider(root, "Planter trellis", p + Vector3.up * .57f, new Vector3(.56f, 1.14f, 3.17f));
            b.Box(iron, p + Vector3.up * .77f, new Vector3(.54f, .06f, 3.13f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .235f;
                b.Box(iron, p + new Vector3(x, .947f, 0), new Vector3(.027f, .027f, 3.15f));
                for (int i = 0; i <= 3; ++i)
                {
                    float z = -1.56f + i * 1.04f;
                    b.Box(iron, p + new Vector3(x, .48f, z), new Vector3(.036f, .96f, .036f));
                    if (i == 3) break;
                    b.Beam(iron, p + new Vector3(x, .071f, z), p + new Vector3(x, .748f, z + 1.04f), .023f, .023f);
                    b.Beam(iron, p + new Vector3(x, .748f, z), p + new Vector3(x, .071f, z + 1.04f), .023f, .023f);
                }
            }
            for (int i = -3; i <= 3; ++i)
            {
                var pot = p + new Vector3(0, .8f, i * .443f);
                b.Rod(m.BookRed, pot, pot + Vector3.up * .226f, .118f, .181f, 8);
                for (int j = 0; j < 7; ++j)
                {
                    float a = j * 2.4f + i;
                    var leaf = pot + new Vector3(.16f * Mathf.Cos(a), .28f + j * .023f, .13f * Mathf.Sin(a));
                    b.Ball(j < 3 ? m.LeafDark : j % 2 == 0 ? m.Leaf : m.LeafLight, leaf,
                        new Vector3(.196f, .084f, .097f), -a * Mathf.Rad2Deg, 6, 4);
                }
            }
        }

        private static void StaffCeiling(Transform root, CampusMeshBatch b, CampusMaterials m, Material iron, Material stone, Material light)
        {
            b.Box(iron, new Vector3(0, 4.503f, 0), new Vector3(10.91f, .06f, 18.1f));
            for (int i = -15; i <= 15; ++i)
                b.Box(m.DarkTrim, new Vector3(i * .354f, 4.418f, 0), new Vector3(.025f, .11f, 18.08f));
            for (int i = -25; i <= 25; ++i)
                b.Box(m.DarkTrim, new Vector3(0, 4.417f, i * .354f), new Vector3(10.9f, .108f, .025f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 8.48f;
                b.Box(stone, new Vector3(x, 4.476f, 0), new Vector3(6.16f, .116f, 18.06f));
                for (int rail = -1; rail <= 1; rail += 2)
                    b.Box(stone, new Vector3(x + rail * 2.61f, 4.31f, 0), new Vector3(1.03f, .39f, 18.06f));
                for (int i = -4; i <= 4; ++i)
                {
                    float z = i * 2f;
                    b.Box(stone, new Vector3(x, 4.31f, z), new Vector3(4.22f, .39f, .59f));
                    b.Box(light, new Vector3(x, 4.395f, z + .46f), new Vector3(3.93f, .05f, .115f));
                    b.Rod(light, new Vector3(x, 4.138f, z), new Vector3(x, 4.09f, z), .114f, .114f, 10);
                    b.Rod(light, new Vector3(side * 3.91f, 4.396f, z), new Vector3(side * 3.91f, 4.326f, z), .137f, .137f, 10);
                }
                PointLight(root, new Vector3(side * 6.54f, 3.81f, .37f), 9f, 12.2f, "FFF7ED");
                PointLight(root, new Vector3(-1.48f, 3.72f, side * 4.20f), 6f, 10.6f, "FFF9F1");
            }
        }
    }
}
