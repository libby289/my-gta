using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        // VShell owns the building name, entry mat, glazing, ceiling and lights.
        // The festival exhibits below are original set dressing. See Colleges/Entrances.md.
        private static void CollegeLobby(Transform root, CampusMeshBatch b, CampusBuilding data, CampusMaterials m)
        {
            var (title, colour, wing) = data.Id switch
            {
                "college-Design"   => ("湖畔小筑", m.Orange, -1),
                "college-Lab01"    => ("看见声音", m.BookBlue, -1),
                "college-Lab02"    => ("一束光的旅行", m.Jade, 1),
                "college-Lab05"    => ("桥与弧线", m.BookRed, -1),
                "college-Food"     => ("一粒麦的四季", m.BookGreen, 1),
                "college-CollegeA" => ("木作与榫卯", m.Wood, -1),
                "college-CollegeB" => ("轮齿的节拍", m.BookBlue, 1),
                "college-Fitness"  => ("追风", m.CourtRed, 1),
                "college-Lab03"    => ("脉冲花园", m.Jade, -1),
                "college-Lab04"    => ("环行星轨", m.Ink, 1),
                _ => throw new System.ArgumentException("Unknown college " + data.Id, nameof(data))
            };

            // Keep the sightline from Arrival to Service, and the full east cross-aisle at StairDoorZ.
            // A possible host greeter stands at (1.6, 5.15), in front of the worktop.
            const float deskZ = 6.55f;
            bool timber = data.Id is "college-Design" or "college-CollegeA";
            Counter(root, b, m, new Vector3(0, 0, deskZ), 5.10f, timber ? CounterStyle.Library : CounterStyle.Service);
            Notebook(root, b, m, new Vector3(-.67f, 1.193f, deskZ - .23f), -9);
            CollegeDeskLamp(root, b, m, new Vector3(-2.02f, 1.193f, deskZ + .24f));
            b.Box(m.Ink, new Vector3(0, 2.34f, 8.99f), new Vector3(6.45f, .61f, .105f));
            CampusArchitecture.Sign(root, data.Name + " · 一层展讯", "校园节开放日   ·   青年作品展",
                new Vector3(0, 2.35f, 8.916f), .52f, CampusMaterials.Paint("FFE3B3"), chinese: true);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(colour, new Vector3(s * 1.70f, .014f, -.52f), new Vector3(.10f, .01f, 9.43f));
                b.Box(m.BookGold, new Vector3(s * 1.81f, .014f, -.52f), new Vector3(.033f, .01f, 9.43f));
                for (int i = 0; i < 7; ++i)
                {
                    float x = s * (3.43f + i * .229f);
                    b.Box(i == 0 ? colour : m.Wood, new Vector3(x, 1.60f, 8.965f), new Vector3(.134f, 2.34f, .17f));
                }
            }

            CollegeDiptych(root, b, m, wing * 7.32f);
            CollegeReadingCorner(root, b, m, -wing * 7.46f, timber ? m.Orange : colour == m.BookBlue ? m.Carpet : m.Jade);
            var island = new Vector3(wing * 6.14f, 0, -.64f);
            CollegeCase(root, b, m, island, colour, title);
            var art = new CollegeModel(b, m, island + Vector3.up * .9f);
            switch (data.Id)
            {
                case "college-Design": art.Pavilion(); break;
                case "college-Lab01": art.Waves(); break;
                case "college-Lab02": art.Prism(); break;
                case "college-Lab03": art.PulseGarden(); break;
                case "college-Lab04": art.Orrery(); break;
                case "college-Lab05": art.Bridge(); break;
                case "college-Food": art.Wheat(); break;
                case "college-CollegeA": art.Joinery(); break;
                case "college-CollegeB": art.Wheels(); break;
                case "college-Fitness": art.Runners(); break;
            }
            CollegeActivity(root, b, m, data.Id, -wing * 6.58f);
        }

        private static void CollegeReadingCorner(Transform root, CampusMeshBatch b, CampusMaterials m, float x, Material cushion)
        {
            Settee(root, b, m, new Vector3(x, 0, 7.53f), 3.18f, cushion);
            var table = new Vector3(x, 0, 5.27f);
            SolidBox(root, b, m.WoodDark, "期刊矮桌", table + Vector3.up * .20f, new Vector3(2.04f, .40f, .77f));
            b.Box(m.Limestone, table + Vector3.up * .44f, new Vector3(2.12f, .08f, .83f));
            Notebook(root, b, m, table + new Vector3(-.53f, .48f, .08f), -12, false);
            Notebook(root, b, m, table + new Vector3(.33f, .48f, -.07f), 8);
            var pot = new Vector3(x + Mathf.Sign(x) * 2.47f, 0, 7.43f);
            Plant(root, b, m, pot);
            CampusGeometry.Collider(root, "绿植盆", pot + Vector3.up * .24f, new Vector3(.54f, .48f, .54f));
            for (int s = -1; s <= 1; s += 2)
                Poster(root, b, m, new Vector3(x + s * .88f, 2.18f, 8.985f), s > 0);
        }

        private static void CollegeCase(Transform root, CampusMeshBatch b, CampusMaterials m,
            Vector3 p, Material colour, string title)
        {
            b.Box(m.WoodDark, p + Vector3.up * .10f, new Vector3(4.08f, .20f, 1.72f));
            b.Box(colour, p + Vector3.up * .5f, new Vector3(4.32f, .66f, 1.94f));
            b.Box(m.Limestone, p + Vector3.up * .86f, new Vector3(4.42f, .08f, 2.02f));
            b.Box(m.Ink, p + new Vector3(0, .52f, -.988f), new Vector3(2.36f, .46f, .052f));
            CampusArchitecture.Sign(root, "作品 · " + title, title, p + new Vector3(0, .53f, -1.03f),
                .46f, CampusMaterials.Paint("FFF2D2"), chinese: true);

            // The kit includes the air below the glass. Align its authored 1.04 m sill to our slab.
            const float h = 1.73f;
            float sy = h / .761f;
            TryFixture(root, "VitrineLarge", p + Vector3.up * (.9f - 1.04f * sy),
                scale: new Vector3(4.25f / 1.365f, sy, 1.87f / 1.285f));
            for (int s = -1; s <= 1; s += 2)
                for (int t = -1; t <= 1; t += 2)
                    b.Box(m.Metal, p + new Vector3(s * 2.13f, .90f + h / 2, t * .94f), new Vector3(.042f, h, .042f));
            b.Box(m.Metal, p + Vector3.up * 2.66f, new Vector3(4.36f, .075f, 1.96f));
            b.Box(m.Lamp, p + Vector3.up * 2.61f, new Vector3(3.88f, .03f, .19f));
            CampusGeometry.Collider(root, "展柜 · " + title, p + Vector3.up * 1.35f, new Vector3(4.35f, 2.70f, 1.95f));
        }

        // A two-view accordion print. Each ridge hides the opposite facet as the
        // visitor moves along the brass line. No input binding, update or extra camera.
        private static void CollegeDiptych(Transform root, CampusMeshBatch b, CampusMaterials m, float x)
        {
            const int folds = 36;
            const float dz = .31f, pitch = .12f, wall = 8.865f, baseY = .76f;
            b.Box(m.WoodDark, new Vector3(x, 1.77f, 8.951f), new Vector3(4.48f, 2.20f, .18f));
            b.Box(m.Ink, new Vector3(x, 3.19f, 8.978f), new Vector3(4.45f, .48f, .12f));
            CampusArchitecture.Sign(root, "折画导览", "一湖两景   ·   沿铜线移步观画",
                new Vector3(x, 3.20f, 8.904f), .39f, CampusMaterials.Paint("FFE3B3"), chinese: true);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(m.WoodDark, new Vector3(x + s * 2.20f, 1.77f, 8.708f), new Vector3(.08f, 2.1f, .36f));
                b.Box(m.WoodDark, new Vector3(x, 1.77f + s * 1.05f, 8.704f), new Vector3(4.48f, .08f, .37f));
                var mark = new Vector3(x + s * 3.18f, .011f, 6.36f);
                b.Rod(m.BookGold, mark, mark + Vector3.up * .012f, .22f, .22f, 16);
                b.Rod(m.Ink, mark, mark + Vector3.up * .016f, .17f, .17f, 16);
            }
            b.Box(m.BookGold, new Vector3(x, .014f, 6.36f), new Vector3(6.34f, .009f, .052f));
            CampusGeometry.Collider(root, "折面画框", new Vector3(x, 1.77f, 8.79f), new Vector3(4.48f, 2.2f, .53f));

            for (int i = 0; i < folds; ++i)
            {
                float left = x + (i - folds / 2) * pitch;
                var hinge = new Vector3(left, baseY, wall);
                var ridge = new Vector3(left + pitch / 2, baseY, wall - dz);
                var next = hinge + Vector3.right * pitch;
                float u = (i + .5f) / folds;
                // The two sides share a waterline but have different silhouettes.
                float arch = .24f + .46f * Mathf.Sin(Mathf.PI * ((i % 12) + .5f) / 12);
                float bank = 1.07f + .105f * Mathf.Cos(15 * u) + .038f * Mathf.Sin(29 * u);
                Paint(hinge, ridge, 0, arch, m.Jade);
                Paint(hinge, ridge, arch, .81f, m.Limestone);
                Paint(hinge, ridge, .81f, .88f, m.WoodDark);
                Paint(hinge, ridge, .88f, bank, m.BookGreen);
                Sky(hinge, ridge, bank, u - .72f, m.BrightGlass, m.Awning);

                bool tower = i is >= 16 and <= 20 or >= 24 and <= 28;
                float horizon = tower ? 1.64f : i is >= 12 and <= 31 ? .98f : .75f + .045f * (i % 3);
                Paint(ridge, next, 0, .54f, m.Glass);
                Paint(ridge, next, .54f, horizon, m.Ink);
                Sky(ridge, next, horizon, u - .23f, m.Orange, m.BookGold);
            }

            void Sky(Vector3 a, Vector3 c, float bottom, float dx, Material sky, Material sun)
            {
                float r2 = .30f * .30f - dx * dx * 4.32f * 4.32f;
                if (r2 <= 0) { Paint(a, c, bottom, 2.02f, sky); return; }
                float radius = Mathf.Sqrt(r2);
                Paint(a, c, bottom, 1.56f - radius, sky);
                Paint(a, c, 1.56f - radius, 1.56f + radius, sun);
                Paint(a, c, 1.56f + radius, 2.02f, sky);
            }

            void Paint(Vector3 a, Vector3 c, float low, float high, Material pigment)
            {
                var lo = Vector3.up * low;
                var hi = Vector3.up * high;
                b.Quad(pigment, a + lo, a + hi, c + hi, c + lo);
            }
        }

        private static void CollegeDeskLamp(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            DeskLamp(root, b, m, p);
            CampusGeometry.Collider(root, "台灯", p + new Vector3(0, .235f, -.04f), new Vector3(.24f, .47f, .32f));
        }

        private static void CollegeActivity(Transform root, CampusMeshBatch b, CampusMaterials m, string id, float x)
        {
            if (id == "college-Fitness")
            {
                // A walkable rhythm trail. The footprints are paint, clear of the cross-aisle.
                b.Box(m.Sport, new Vector3(x, .014f, -.45f), new Vector3(3.90f, .012f, 7.1f));
                for (int lane = -1; lane <= 1; lane++)
                    b.Box(m.White, new Vector3(x + lane * 1.83f, .024f, -.45f), new Vector3(.052f, .007f, 6.91f));
                for (int i = 0; i < 9; i++)
                {
                    float foot = (i % 2 == 0 ? 1 : -1) * .21f;
                    b.Box(m.Awning, new Vector3(x - .92f + foot, .024f, -3.34f + i * .71f),
                        new Vector3(.134f, .007f, .32f), foot * 43f);
                    b.Box(m.BookGold, new Vector3(x + .92f, .024f, -3.34f + i * .71f), new Vector3(1.36f, .007f, .057f));
                }
                Vector3 rack = new Vector3(x - 2.94f, 0, -.4f);
                if (!TryFixture(root, "SportsRack", rack))
                {
                    b.Box(m.Wood, rack + Vector3.up * .42f, new Vector3(.57f, .84f, 2.4f));
                    for (int i = -1; i <= 1; i++)
                        b.Ball(m.Orange, rack + new Vector3(0, 1.04f, i * .72f), Vector3.one * .20f);
                }
                CampusGeometry.Collider(root, "球架", rack + Vector3.up * .62f, new Vector3(.66f, 1.24f, 2.5f));
                return;
            }

            var p = new Vector3(x, 0, -.71f);
            bool food = id == "college-Food";
            bool studio = id == "college-Design";
            var desk = food ? FurnitureStyle.Dining : studio ? FurnitureStyle.Office : FurnitureStyle.Lab;
            Table(root, b, m, p, 3.72f, 1.54f, desk);
            var surface = p + Vector3.up * (food || studio ? .807f : .818f);
            // Table() stops at .74 m. Match the visible top and keep jump landings off the taller props.
            CampusGeometry.Collider(root, "桌面", surface - Vector3.up * .04f, new Vector3(3.72f, .08f, 1.54f));
            if (food)
            {
                CampusGeometry.Collider(root, "果盘", surface + Vector3.up * .20f, new Vector3(3.30f, .40f, 1.05f));
                for (int tray = -1; tray <= 1; ++tray)
                {
                    var crate = surface + Vector3.right * (tray * 1.15f);
                    Material skin = tray < 0 ? m.BookRed : tray > 0 ? m.BookGreen : m.BookGold;
                    b.Box(m.Wood, crate + Vector3.up * .06f, new Vector3(1f, .12f, 1.05f));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        b.Box(m.WoodDark, crate + new Vector3(side * .48f, .15f, 0), new Vector3(.04f, .07f, 1.05f));
                        b.Box(m.WoodDark, crate + new Vector3(0, .15f, side * .50f), new Vector3(.92f, .07f, .05f));
                    }
                    for (int j = 0; j < 9; ++j)
                    {
                        var fruit = crate + new Vector3((j % 3 - 1) * .3f, .257f, (j / 3 - 1) * .32f);
                        b.Ball(skin, fruit, new Vector3(.139f, .144f, .139f), 0, 7, 4);
                        b.Ball(m.LeafDark, fruit + new Vector3(.042f, .14f, 0), new Vector3(.064f, .015f, .034f), j * 31, 5, 3);
                    }
                }
                return;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 chair = p + new Vector3(.87f * side, 0, -1.21f);
                Chair(root, b, m, chair, 0, studio ? FurnitureStyle.Office : FurnitureStyle.Lab);
                CampusGeometry.Collider(root, "工作椅", chair + new Vector3(0, .425f, -.05f), new Vector3(.46f, .85f, .52f));
            }
            Notebook(root, b, m, surface + new Vector3(.96f, 0, -.33f), -8);
            if (studio)
            {
                Easel(root, b, m, p + new Vector3(-1.25f, 0, 2.67f));
                Easel(root, b, m, p + new Vector3(1.25f, 0, 2.67f));
                CollegeDeskLamp(root, b, m, surface + new Vector3(-1.43f, 0, .35f));
                for (int i = 0; i < 3; ++i)
                    b.Rod(m.Awning, surface + new Vector3(-.95f, .074f, i * .17f - .35f),
                        surface + new Vector3(.39f, .074f, i * .17f - .35f), .07f, .07f, 10);
            }
            else if (id == "college-Lab02")
            {
                CampusGeometry.Collider(root, "色板", surface + new Vector3(0, .36f, .26f), new Vector3(2.96f, .72f, .26f));
                for (int i = 0; i < 7; ++i)
                    b.Box(CollegeModel.Spectrum(m, i), surface + new Vector3(-1.32f + .44f * i, .36f, .26f),
                        new Vector3(.31f, .72f, .095f), i * 12 - 36);
            }
            else if (id == "college-Lab03")
            {
                // Three offset note patterns, like the coloured traces inside the case.
                var board = surface + new Vector3(-.48f, 0, .22f);
                b.Box(m.Ink, board + Vector3.up * .06f, new Vector3(2.35f, .12f, .84f));
                CampusGeometry.Collider(root, "节拍灯阵", board + Vector3.up * .335f, new Vector3(2.35f, .67f, .84f));
                for (int i = 0; i < 11; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        float h = .10f + .079f * ((i + j * 3) % 6);
                        var led = board + new Vector3((i - 5) * .20f, .12f, (j - 1) * .23f);
                        b.Box(j == 1 ? m.Metal : m.Jade, led + Vector3.up * (h / 2), new Vector3(.139f, h, .14f));
                        b.Box(j == 1 ? m.Lamp : m.RoadReflector, led + Vector3.up * (h + .018f), new Vector3(.14f, .036f, .14f));
                    }
                CollegeDeskLamp(root, b, m, surface + new Vector3(1.47f, 0, .36f));
            }
            else if (id == "college-Lab04")
            {
                var stand = surface + new Vector3(-.31f, 0, .21f);
                CampusGeometry.Collider(root, "摆球架", stand + Vector3.up * .54f, new Vector3(2.72f, 1.08f, .79f));
                b.Box(m.WoodDark, stand + Vector3.up * .05f, new Vector3(2.72f, .10f, .79f));
                for (int s = -1; s <= 1; s += 2)
                {
                    var rail = stand + new Vector3(0, 1.04f, s * .30f);
                    b.Box(m.Metal, rail, new Vector3(2.52f, .072f, .072f));
                    for (int i = -1; i <= 1; i += 2)
                        b.Box(m.Metal, rail + new Vector3(i * 1.21f, -.47f, 0), new Vector3(.07f, .94f, .07f));
                }
                for (int i = -2; i <= 2; ++i)
                {
                    // Freeze the left pendulum at the far end of its arc.
                    float a = i == -2 ? -.86f : 0;
                    var pin = stand + new Vector3(.29f * i, 1.04f, 0);
                    var bob = pin + new Vector3(.69f * Mathf.Sin(a), -.69f * Mathf.Cos(a), 0);
                    b.Ball(i == -2 ? m.BookGold : m.BrightGlass, bob, Vector3.one * .145f, 0, 10, 6);
                    for (int s = -1; s <= 1; s += 2)
                        b.Beam(m.Awning, pin + Vector3.forward * (.30f * s), bob, .014f, .014f);
                }
            }
            else if (id == "college-Lab05")
            {
                // A straight truss seen alongside the curved bridge in the main case.
                var bed = surface + new Vector3(0, 0, .27f);
                b.Box(m.WoodDark, bed + Vector3.up * .035f, new Vector3(3.28f, .07f, .72f));
                CampusGeometry.Collider(root, "桁架模型", bed + Vector3.up * .32f, new Vector3(3.28f, .64f, .72f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var start = bed + new Vector3(-1.5f, .09f, side * .285f);
                    b.Box(m.Metal, start + Vector3.right * 1.5f, new Vector3(3.06f, .053f, .054f));
                    b.Box(m.Metal, start + new Vector3(1.5f, .52f, 0), new Vector3(2.46f, .053f, .054f));
                    for (int i = 0; i < 5; ++i)
                    {
                        Vector3 foot = start + Vector3.right * (.6f * i);
                        Vector3 top = foot + new Vector3(.3f, .52f, 0);
                        b.Beam(m.Orange, foot, top, .048f, .048f);
                        b.Beam(m.Orange, top, foot + Vector3.right * .6f, .048f, .048f);
                        if (side == 1) b.Beam(m.Metal, top, top + Vector3.back * .57f, .038f, .038f);
                    }
                }
            }
            else if (id == "college-CollegeA")
            {
                Vector3 station = surface + new Vector3(-.82f, 0, .09f);
                bool loaded = TryFixture(root, "MakerStation", station);
                if (!loaded)
                    b.Box(m.Metal, station + Vector3.up * .24f, new Vector3(1.11f, .48f, .74f));
                var size = loaded ? new Vector3(1.38f, .585f, .84f) : new Vector3(1.11f, .48f, .74f);
                CampusGeometry.Collider(root, "台式展具", station + Vector3.up * (size.y * .5f), size);
                var rack = surface + new Vector3(.91f, 0, .32f);
                CampusGeometry.Collider(root, "木样架", rack + Vector3.up * .238f, new Vector3(1.38f, .476f, .61f));
                b.Box(m.WoodDark, rack + Vector3.up * .047f, new Vector3(1.38f, .094f, .61f));
                for (int i = 0; i < 4; i++)
                {
                    var sample = rack + Vector3.right * ((i - 1.5f) * .322f);
                    var wood = i switch { 0 => m.Wood, 1 => m.Floorwood, 2 => m.WoodDark, _ => m.Wood };
                    b.Box(wood, sample + Vector3.up * .211f, new Vector3(.255f, .234f, .43f));
                    for (int q = 0; q <= i; ++q)
                        b.Box(wood, sample + new Vector3(0, .398f, (q - i * .5f) * .109f), new Vector3(.255f, .14f, .052f));
                }
            }
            else
            {
                Screen(-.68f, .16f);
                if (id == "college-CollegeB")
                {
                    Screen(.76f, .36f);
                    var spindle = surface + new Vector3(-1.51f, .20f, -.09f);
                    CampusGeometry.Collider(root, "轮轴剖面", spindle, new Vector3(.47f, .40f, 1.02f));
                    b.Box(m.Ink, spindle + Vector3.down * .166f, new Vector3(.46f, .068f, 1.02f));
                    b.Rod(m.Metal, spindle + Vector3.back * .49f, spindle + Vector3.forward * .49f, .053f, .053f);
                    for (int i = -2; i <= 2; i++)
                    {
                        var wheel = spindle + Vector3.forward * (i * .178f);
                        float r = i == 0 ? .184f : .148f;
                        b.Rod(i % 2 == 0 ? m.BookGold : m.BrightGlass, wheel + Vector3.back * .036f,
                            wheel + Vector3.forward * .036f, r, r, 12);
                    }
                }
                else
                {
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Vector3 speaker = surface + new Vector3(i * 1.53f, .31f, .19f);
                        CampusGeometry.Collider(root, "音箱", speaker, new Vector3(.39f, .62f, .40f));
                        b.Box(m.WoodDark, speaker, new Vector3(.39f, .62f, .37f));
                        Vector3 cone = speaker - Vector3.up * .085f;
                        b.Rod(m.Ink, cone, cone + Vector3.back * .21f, .15f, .15f, 12);
                        Vector3 tweeter = speaker + Vector3.up * .16f;
                        b.Rod(m.Ink, tweeter, tweeter + Vector3.back * .21f, .062f, .062f, 8);
                    }
                    Vector3 mixer = surface + new Vector3(.52f, .05f, .27f);
                    b.Box(m.Ink, mixer, new Vector3(1.02f, .10f, .57f));
                    for (int i = 0; i < 8; ++i)
                    {
                        Vector3 track = mixer + new Vector3((i - 3.5f) * .121f, .055f, 0);
                        b.Box(m.Metal, track, new Vector3(.021f, .012f, .435f));
                        b.Box(i == 7 ? m.BookGold : m.Awning, track + new Vector3(0, .017f, .15f * Mathf.Sin(i * 1.35f)),
                            new Vector3(.082f, .032f, .049f));
                    }
                }

                void Screen(float offset, float z)
                {
                    Vector3 pos = surface + new Vector3(offset, 0, z);
                    MonitorStation(root, b, m, pos);
                    CampusGeometry.Collider(root, "显示器", pos + new Vector3(0, .31f, .085f), new Vector3(.88f, .62f, .25f));
                }
            }
        }

        // Display coordinates are metres above the case deck. Keep the work
        // inside X ±2.10, Z ±.92 and Y 0..1.68, including beam thickness.
        private sealed class CollegeModel
        {
            private readonly CampusMeshBatch b;
            private readonly CampusMaterials m;
            private readonly Vector3 origin;

            internal CollegeModel(CampusMeshBatch batch, CampusMaterials materials, Vector3 top)
            {
                b = batch;
                m = materials;
                origin = top;
            }

            private Vector3 P(float x, float y, float z = 0f) => origin + new Vector3(x, y, z);

            private void Block(Material mat, float x, float y, float z, float w, float h, float depth)
                => b.Box(mat, P(x, y, z), new Vector3(w, h, depth));

            internal static Material Spectrum(CampusMaterials m, int index) => index switch
            {
                0 => m.BookRed, 1 => m.Orange, 2 => m.BookGold, 3 => m.BookGreen,
                4 => m.Jade, 5 => m.BrightGlass, _ => m.BookBlue
            };

            internal void Pavilion()
            {
                Block(m.Glass, 0, .038f, 0, 3.95f, .076f, 1.68f);
                Block(m.Limestone, -.26f, .135f, .12f, 3.17f, .12f, 1.2f);
                Block(m.BrightGlass, -.47f, .51f, .18f, 2.35f, .64f, .77f);
                for (int i = 0; i <= 8; ++i)
                {
                    float x = -1.68f + .34f * i;
                    float ridge = i % 2 == 0 ? 1.04f : 1.38f;
                    Block(m.Limestone, x, (.18f + ridge) / 2, -.31f, .067f, ridge - .18f, .34f);
                    b.Beam(m.BookRed, P(x, ridge, -.61f), P(x, ridge, .76f), .083f, .083f);
                    if (i == 8) continue;
                    float next = 2.42f - ridge;
                    Vector3 a = P(x, ridge, -.61f), c = P(x + .34f, next, -.61f);
                    Vector3 run = Vector3.forward * 1.37f;
                    Vector3 soffit = Vector3.up * -.026f;
                    b.Quad(m.Awning, a, a + run, c + run, c);
                    b.Quad(m.Orange, a + soffit, c + soffit, c + run + soffit, a + run + soffit);
                    b.Quad(m.BookRed, a + run, a + run + soffit, c + run + soffit, c + run);
                    b.Beam(m.BookRed, a, c, .062f, .062f);
                }
                for (int i = 0; i < 3; ++i)
                {
                    float riser = .119f - i * .035f;
                    Block(m.Limestone, 1.405f + i * .16f, .076f + riser / 2, .24f, .16f, riser, .35f);
                    var tree = P(1.76f - i * .12f, .59f + .19f * i, -.63f + i * .61f);
                    b.Rod(m.WoodDark, P(1.76f - i * .12f, .076f, -.63f + i * .61f), tree, .034f, .024f);
                    b.Ball(m.BookGreen, tree, new Vector3(.21f, .27f, .21f));
                }
            }

            internal void Waves()
            {
                Block(m.Ink, 0, .08f, 0, 3.89f, .16f, 1.21f);
                for (int row = -1; row <= 1; row += 2)
                {
                    Vector3 last = default;
                    for (int i = 0; i < 17; ++i)
                    {
                        float x = (i - 8) * .218f;
                        var point = P(x, .88f + row * .53f * Mathf.Sin(i * Mathf.PI * .1875f), row * .32f);
                        b.Rod(m.Metal, P(x, .16f, row * .32f), point, .017f, .017f, 6);
                        b.Ball(row < 0 ? m.BookGold : m.BrightGlass, point, Vector3.one * .089f, 0, 8, 5);
                        if (i > 0) b.Beam(m.Awning, last, point, .035f, .035f);
                        last = point;
                    }
                }
            }

            internal void Prism()
            {
                // Stylised optical sculpture with a triangular section and seven enamel rays.
                Vector3 a = P(-.92f, 0, -.36f), c = P(.40f, 0, -.36f), apex = P(-.26f, 1.50f, -.36f);
                Vector3 v = Vector3.forward * .72f;
                b.Triangle(m.BrightGlass, a, apex, c);
                b.Triangle(m.BrightGlass, a + v, c + v, apex + v);
                b.Quad(m.Glass, a, a + v, apex + v, apex);
                b.Quad(m.Jade, c, apex, apex + v, c + v);
                b.Beam(m.Lamp, P(-1.89f, .71f), P(-.43f, .71f), .067f, .067f);
                for (int i = 0; i < 7; ++i)
                    b.Beam(Spectrum(m, i), P(-.22f, .7f), P(1.86f, .17f + .216f * i), .074f, .074f);
                Block(m.Metal, -1.88f, .41f, 0, .14f, .82f, .26f);
                Block(m.Metal, 1.88f, .78f, 0, .11f, 1.56f, .5f);
            }

            internal void PulseGarden()
            {
                Block(m.Ink, 0, .083f, 0, 3.96f, .166f, 1.47f);
                Block(m.Jade, 0, .866f, .405f, 3.83f, 1.41f, .103f);
                Block(m.Ink, 0, .89f, .216f, .94f, .87f, .312f);
                Block(m.BookGold, 0, .89f, .033f, .68f, .63f, .064f);
                Block(m.Jade, 0, .89f, -.017f, .53f, .48f, .049f);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int i = 0; i < 5; ++i)
                    {
                        var edge = P(s * .425f, .89f + (i - 2) * .139f, .284f);
                        var knee = edge + Vector3.right * (s * (.27f + .084f * (i % 3)));
                        var corner = knee + new Vector3(s * .23f, (i - 2) * .135f, 0);
                        var contact = P(s * (1.67f - .093f * (i % 2)), .89f + (i - 2) * .274f, .284f);
                        b.Beam(m.BookGold, edge, knee, .065f, .08f);
                        b.Beam(m.BookGold, knee, corner, .042f, .073f);
                        b.Beam(m.BookGold, corner, contact, .042f, .073f);
                        b.Rod(m.BookGold, contact + Vector3.forward * .10f, contact, .088f, .088f, 10);
                        b.Rod(i % 2 == 0 ? m.Lamp : m.RoadReflector, contact, contact + Vector3.back * .05f, .048f, .048f, 8);
                    }
                }
                // An open standing ribbon crosses the board on brass pins.
                for (int i = 0; i < 4; ++i)
                {
                    float x = -1.74f + i * .87f;
                    var a = P(x, .34f, -.46f);
                    var p = a + Vector3.right * .21f;
                    var q = p + Vector3.up * (.38f + .22f * (i % 2));
                    var r = q + Vector3.right * .45f;
                    var t = p + Vector3.right * .45f;
                    b.Beam(m.RoadReflector, a, p, .045f, .06f);
                    b.Beam(m.RoadReflector, p, q, .045f, .06f);
                    b.Beam(m.RoadReflector, q, r, .045f, .06f);
                    b.Beam(m.RoadReflector, r, t, .045f, .06f);
                    b.Beam(m.RoadReflector, t, a + Vector3.right * .87f, .045f, .06f);
                    b.Rod(m.BookGold, p - Vector3.up * .174f, p, .029f, .029f, 6);
                }
            }

            internal void Orrery()
            {
                Block(m.Ink, 0, .05f, 0, 3.97f, .10f, 1.66f);
                var hub = P(0, .91f);
                b.Rod(m.BookGold, P(0, .10f), P(0, .19f), .53f, .43f, 20);
                b.Rod(m.Metal, P(0, .19f), hub, .145f, .093f, 10);
                b.Ball(m.BookGold, hub, Vector3.one * .34f, 0, 16, 9);
                for (int j = 0; j < 3; ++j)
                {
                    float slope = (j - 1) * .55f;
                    float extent = 1.23f + .275f * j;
                    Material enamel = j == 0 ? m.BrightGlass : j == 1 ? m.BookGold : m.Awning;
                    Vector3 Orbit(float angle)
                    {
                        float u = Mathf.Cos(angle), v = Mathf.Sin(angle);
                        return hub + new Vector3(extent * u, slope * u + .29f * v, (.52f + j * .081f) * v);
                    }
                    const int cuts = 40;
                    for (int i = 0; i < cuts; ++i)
                        b.Beam(enamel, Orbit(i * 2 * Mathf.PI / cuts), Orbit((i + 1) * 2 * Mathf.PI / cuts), .034f, .034f);
                    Vector3 planet = Orbit((j == 0 ? 2.9f : j == 1 ? 5.07f : .15f));
                    b.Beam(m.Metal, hub, planet, .028f, .028f);
                    b.Ball(j == 1 ? m.BookRed : m.BookBlue, planet, Vector3.one * (j == 0 ? .123f : .141f), 0, 10, 6);
                    var anchor = Orbit(j == 2 ? 3.14f : j == 0 ? 0 : 1.57f);
                    b.Rod(m.Metal, new Vector3(anchor.x, origin.y + .10f, anchor.z), anchor, .018f, .018f, 6);
                }
            }

            internal void Bridge()
            {
                Block(m.Glass, 0, .053f, 0, 3.95f, .106f, 1.58f);
                Block(m.Limestone, 0, .47f, 0, 3.91f, .11f, 1.1f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Block(m.WoodDark, s * 1.63f, .26f, 0, .34f, .32f, 1.19f);
                    Vector3 last = default;
                    for (int i = 0; i <= 16; ++i)
                    {
                        float t = (i - 8) / 8f;
                        Vector3 point = P(1.63f * t, .54f + .96f * (1f - t * t), s * .48f);
                        if (i > 0) b.Beam(m.BookRed, last, point, .084f, .084f);
                        if (i > 0 && i < 16)
                            b.Rod(m.Metal, P(t * 1.63f, .52f, s * .48f), point, .014f, .014f, 5);
                        if (s == 1 && i % 4 == 0)
                            b.Beam(m.Orange, point, point + Vector3.back * .96f, .059f, .059f);
                        last = point;
                    }
                }
            }

            internal void Wheat()
            {
                Block(m.Wood, 0, .11f, 0, 3.8f, .22f, 1.24f);
                Block(m.WoodDark, 0, .232f, 0, 3.65f, .033f, 1.10f);
                for (int i = 0; i < 9; i++)
                {
                    float x = (i - 4) * .40f, z = i % 2 == 0 ? .24f : -.24f;
                    float h = .47f + .07f * i;
                    var tip = P(x + .08f, h, z);
                    b.Rod(m.BookGreen, P(x, .24f, z), tip, .025f, .019f, 6);
                    b.Beam(m.BookGreen, P(x + .025f, .36f, z), P(x - .21f, h, z), .055f, .042f);
                    b.Rod(m.BookGold, tip, tip + Vector3.up * .49f, .019f, .011f, 5);
                    for (int k = 0; k < 6; ++k)
                    {
                        float s = k % 2 == 0 ? -1 : 1;
                        var grain = tip + new Vector3(.06f * s, .075f * k, 0);
                        b.Ball(i < 3 ? m.BookGreen : m.BookGold, grain, new Vector3(.069f, .098f, .076f), 0, 6, 4);
                        b.Beam(m.Awning, grain, grain + new Vector3(s * .065f, .162f, 0), .016f, .016f);
                    }
                }
            }

            internal void Joinery()
            {
                // Three exploded timber joints on brass display pins.
                for (int i = -1; i <= 1; ++i)
                {
                    float x = 1.31f * i, lift = (1 - i) * .21f;
                    Block(m.WoodDark, x, .09f, 0, 1.16f, .18f, 1.41f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Block(m.Wood, x + .34f * s, .42f, 0, .37f, .48f, .51f);
                        Block(m.Wood, x, .42f, s * .20f, .32f, .48f, .11f);
                        b.Rod(m.BookGold, P(x, .18f, s * .53f), P(x, .70f + lift, s * .53f), .024f, .024f, 6);
                    }
                    Block(m.Floorwood, x, .84f + lift, 0, .51f, .32f, 1.32f);
                    Block(m.Floorwood, x, .51f + lift, 0, .286f, .34f, .256f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Block(m.BookGold, x + s * .212f, .84f + lift, -.665f, .028f, .283f, .016f);
                        Block(m.Floorwood, x + s * .34f, .45f, -.257f, .211f, .038f, .016f);
                    }
                }
            }

            internal void Wheels()
            {
                Block(m.Ink, 0, .69f, .48f, 3.93f, 1.38f, .18f);
                for (int i = -1; i <= 1; ++i)
                {
                    float radius = i == 0 ? .637f : .47f;
                    Vector3 hub = P(i * 1.16f, i == 0 ? .87f : .69f, -.09f);
                    Material rim = i == 0 ? m.BookGold : m.BrightGlass;
                    b.Rod(m.Metal, hub + Vector3.forward * .56f, hub + Vector3.back * .21f, .155f, .155f, 14);
                    b.Rod(rim, hub, hub + Vector3.back * .24f, .084f, .084f, 10);
                    int teeth = i == 0 ? 20 : 15;
                    for (int k = 0; k < teeth; k++)
                    {
                        float angle = 2 * Mathf.PI * k / teeth + i * .18f;
                        Vector3 Point(float a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius;
                        var r = Point(angle);
                        b.Beam(rim, hub + r, hub + Point(angle + 2 * Mathf.PI / teeth), .084f, .16f);
                        b.Beam(rim, hub + r * .975f, hub + r * 1.16f, .087f, .15f);
                        if (k % (i == 0 ? 4 : 3) == 0) b.Beam(rim, hub, hub + r, .093f, .12f);
                    }
                }
            }

            internal void Runners()
            {
                Block(m.Sport, 0, .046f, 0, 4f, .092f, 1.65f);
                for (int i = -1; i <= 1; ++i)
                {
                    Material suit = i == 0 ? m.CourtRed : i < 0 ? m.BookGold : m.BookBlue;
                    float x = i * 1.27f;
                    Vector3 Joint(float u, float y, float z = 0) => P(x + u, y, i * .39f + z);
                    Vector3 hip = Joint(0, .77f), neck = Joint(.17f, 1.24f);
                    b.Ball(suit, hip, new Vector3(.12f, .105f, .126f), 0, 8, 4);
                    b.Rod(suit, hip, neck, .116f, .154f);
                    b.Rod(suit, neck, Joint(.20f, 1.35f), .072f, .062f, 7);
                    b.Ball(suit, Joint(.21f, 1.42f), Vector3.one * .137f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float z = s * .105f;
                        float stride = .28f + .092f * i;
                        var knee = Joint(.09f + s * stride, s > 0 ? .62f : .38f, z);
                        var heel = Joint(s > 0 ? .18f : -.50f, s > 0 ? .156f : .39f + stride * .46f, z);
                        var shoulder = Joint(.154f, 1.19f, z);
                        var elbow = Joint(.12f - s * .26f, 1.01f, z * 1.52f);
                        var wrist = Joint(.32f - s * .185f, 1.08f - s * .20f, z * 1.48f);
                        b.Rod(suit, hip, knee, .091f, .073f);
                        b.Ball(suit, knee, Vector3.one * .076f, 0, 7, 4);
                        b.Rod(suit, knee, heel, .074f, .048f);
                        b.Ball(m.Awning, heel + Vector3.right * .056f, new Vector3(.136f, .064f, .062f), 0, 7, 4);
                        b.Ball(suit, shoulder, Vector3.one * .076f, 0, 7, 4);
                        b.Rod(suit, shoulder, elbow, .071f, .052f);
                        b.Ball(suit, elbow, Vector3.one * .057f, 0, 7, 4);
                        b.Rod(suit, elbow, wrist, .056f, .042f);
                        b.Ball(suit, wrist, Vector3.one * .058f, 0, 7, 4);
                    }
                }
            }
        }
    }
}
