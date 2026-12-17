using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        // The school records a fourth-floor screening room and a fifth-floor history
        // gallery. The reading room, model displays and scaled plan are interpretations.
        // See Art/Rebuild/Services/Interiors.md for the source of each date.
        private static void LibraryAnnex(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            bool museum = floor == 5;
            b.Box(museum ? m.Limestone : m.Floorwood, new Vector3(0, -.04f, 0),
                new Vector3(RoomDeckWidth, .08f, RoomDeckDepth));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(museum ? m.BookGold : m.Carpet, new Vector3(side * 1.21f, .006f, .65f),
                    new Vector3(.073f, .009f, 12.01f));
                PointLight(root, new Vector3(side * 5.49f, 3.61f, .46f), !museum && side < 0 ? 5.2f : 9.4f,
                    12.7f, museum ? "FFF1DC" : "FFF6E9");
            }
            if (museum) HistoryGallery(root, b, m);
            else MediaReadingRoom(root, b, m);
        }

        private static void MediaReadingRoom(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            StairDestination(root, b, m, "4F 视听   ·   5F 校史馆");
            // The audience-facing 2025 photo shows warm ochre recliners, timber strips,
            // a dark ceiling and light acoustic panels. Only the left bay is tiered.
            Material leather = m.Solid("Library · ochre seat", "B97953", .37f);
            Material charcoal = m.Solid("Library · acoustic charcoal", "34363B", .14f);
            Material diffuser = m.Emission("Services · opal diffuser", "FFF0DA", 1.4f);
            const float x = -6.52f;
            b.Box(charcoal, new Vector3(x, 4.413f, 1.92f), new Vector3(10.06f, .19f, 14.08f));
            b.Box(charcoal, new Vector3(x, 2.18f, 8.92f), new Vector3(10.06f, 4.34f, .21f));
            b.Box(charcoal, new Vector3(-11.64f, 2.18f, 1.90f), new Vector3(.16f, 4.35f, 14.13f));
            SolidBox(root, b, charcoal, "Screening room divider", new Vector3(-1.58f, 1.88f, 2.79f),
                new Vector3(.20f, 3.76f, 10.19f));
            for (int i = 0; i < 6; ++i)
            {
                float z = -3.86f + 2.23f * i;
                b.Box(m.Awning, new Vector3(-11.52f, 2.16f, z), new Vector3(.075f, 2.96f, 1.46f));
                if (i > 1) b.Box(m.Awning, new Vector3(-1.71f, 2.03f, z), new Vector3(.075f, 2.87f, 1.46f));
                for (int j = -2; j <= 2; ++j)
                {
                    float a = x + j * 1.89f;
                    b.Box(m.Awning, new Vector3(a, 4.259f, z), new Vector3(1.26f, .115f, 1.11f));
                    b.Rod(diffuser, new Vector3(a, 4.33f, z + .82f), new Vector3(a, 4.25f, z + .82f), .091f, .091f, 10);
                }
            }
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 7; ++i)
                    b.Box(m.Floorwood, new Vector3(x + side * (3.68f + i * .17f), 2.08f, 8.75f),
                        new Vector3(.094f, 4.10f, .14f));
            b.Box(m.Ink, new Vector3(x, 2.45f, 8.65f), new Vector3(7.08f, 3.32f, .14f));
            var screen = m.Emission("Library · standby screen", "345366", .40f);
            b.Box(screen, new Vector3(x, 2.45f, 8.554f), new Vector3(6.78f, 3.05f, .065f));
            CampusArchitecture.Sign(root, "Screening room", "图书馆  ·  放映厅", new Vector3(x, 2.81f, 8.50f),
                .78f, CampusMaterials.Paint("FFE7B3"), chinese: true);
            CampusArchitecture.Sign(root, "Screening caption", "4F     /     SCREENING ROOM", new Vector3(x, 2.17f, 8.50f),
                .48f, CampusMaterials.Paint("DCEDE7"));
            b.Box(m.Metal, new Vector3(x, 3.97f, -1.72f), new Vector3(.053f, .75f, .06f));
            b.Box(m.Ink, new Vector3(x, 3.63f, -1.72f), new Vector3(.61f, .24f, .49f));
            b.Rod(diffuser, new Vector3(x, 3.63f, -1.48f), new Vector3(x, 3.63f, -1.41f), .061f, .061f, 10);

            // A shallow lead-in and two terraces under the back rows, all risers 15 cm.
            SolidBox(root, b, charcoal, "Screening approach", new Vector3(x, .075f, -1.99f), new Vector3(9.58f, .15f, .58f));
            for (int row = 0; row < 3; ++row)
            {
                float y = .15f * (2 - row), z = -.49f + 2.42f * row;
                if (row < 2)
                    SolidBox(root, b, charcoal, "Screening terrace", new Vector3(x, y / 2, z), new Vector3(9.58f, y, 2.42f));
                b.Box(m.BookGold, new Vector3(x, y + .006f, z - 1.163f), new Vector3(9.54f, .011f, .061f));
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = new Vector3(x + side * 2.065f, y, z);
                    CampusGeometry.Collider(root, "Screening seats", p + Vector3.up * .56f, new Vector3(2.62f, 1.12f, .88f));
                    for (int i = -1; i <= 1; ++i)
                    {
                        Vector3 c = p + Vector3.right * (i * .844f);
                        b.Box(charcoal, c + Vector3.up * .26f, new Vector3(.67f, .52f, .72f));
                        b.Box(leather, c + new Vector3(0, .56f, .06f), new Vector3(.688f, .162f, .68f));
                        b.Beam(leather, c + new Vector3(0, .53f, -.21f), c + new Vector3(0, 1.13f, -.35f), .669f, .155f);
                        b.Box(leather, c + new Vector3(0, 1.049f, -.249f), new Vector3(.64f, .192f, .128f));
                    }
                    for (int i = 0; i <= 3; ++i)
                        b.Box(m.WoodDark, p + new Vector3((i - 1.5f) * .844f, .729f, -.01f), new Vector3(.099f, .085f, .76f));
                }
            }

            b.Box(m.Jade, new Vector3(5.72f, 3.08f, 8.94f), new Vector3(8.07f, .96f, .153f));
            CampusArchitecture.Sign(root, "Fourth floor reading", "4F   ·   阅览区", new Vector3(5.72f, 3.08f, 8.83f),
                .76f, CampusMaterials.Paint("FFF4D3"), chinese: true);
            for (int i = 0; i < 3; ++i)
            {
                float z = -2.57f + 3.71f * i;
                StudyIsland(root, b, m, new Vector3(5.12f, 0, z), m.Jade, i);
                Bookshelf(root, b, m, new Vector3(10.83f, 0, z), 90);
                CeilingFixture(root, b, m, new Vector3(5.12f, 4.475f, z), 3.8f, .48f);
            }
            Settee(root, b, m, new Vector3(5.1f, 0, 7.76f), 3.65f, m.Carpet);
            Plant(root, b, m, new Vector3(8.16f, 0, 7.56f));
        }

        private static void HistoryGallery(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            var bronze = m.Solid("Library · aged brass", "C7A069", .44f, .39f);
            var lacquer = m.Solid("Library · seal red", "833936", .24f);
            StairDestination(root, b, m, "5F  ·  校史馆");
            CeilingFinish(root, CampusBuildingKind.Arts, false);
            b.Box(lacquer, new Vector3(0, 3.79f, 8.937f), new Vector3(22.58f, .934f, .19f));
            CampusArchitecture.Sign(root, "History gallery", "合肥工业大学  ·  校史馆", new Vector3(0, 3.81f, 8.802f),
                .90f, CampusMaterials.Paint("FFE1AA"), chinese: true);
            for (int i = 0; i < 4; ++i)
            {
                float x = (i - 1.5f) * 5.54f;
                var p = new Vector3(x, 1.86f, 8.915f);
                b.Box(m.WoodDark, p, new Vector3(5.42f, 2.73f, .243f));
                b.Box(i % 2 == 0 ? m.Ink : m.Jade, p + Vector3.back * .137f, new Vector3(5.27f, 2.58f, .057f));
                b.Box(bronze, p + new Vector3(0, .515f, -.176f), new Vector3(5.54f, .033f, .013f));
                b.Rod(bronze, p + new Vector3(-2.20f, .515f, -.19f), p + new Vector3(-2.20f, .515f, -.217f), .081f, .081f, 12);
                var (chapter, line1, line2, line3, line4) = i switch
                {
                    0 => ("办学起点", "1945   学校创建", "1947   安徽省立工业专科学校",
                        "1951   淮南煤矿工业专科学校", "1955   更名为合肥矿业学院"),
                    1 => ("校名与沿革", "1958   更名为合肥工业大学", "1960   成为全国重点大学",
                        "1997   原合肥工业大学与安徽工学院", "           合并组建新的合肥工业大学"),
                    2 => ("走进翡翠湖", "2001   翡翠湖校区动工建设", "2002   首届新生入驻校区",
                        "           校园依托低洼地形营造生态谷", "           图书馆与建艺馆临水而建"),
                    _ => ("新的里程", "2005   进入国家“211工程”建设行列", "2017   入选“双一流”建设高校",
                        "2022   入选第二轮“双一流”建设高校", "2025   建校八十周年")
                };
                CampusArchitecture.Sign(root, "History chapter", chapter, p + new Vector3(-2.242f, .891f, -.207f),
                    .61f, CampusMaterials.Paint("FFDA9E"), 0, true, TextAnchor.MiddleLeft);
                CampusArchitecture.Sign(root, "History timeline", $"{line1}\n{line2}\n{line3}\n{line4}",
                    p + new Vector3(-2.25f, -.326f, -.21f), .37f, CampusMaterials.Paint("F5F0DD"), 0, false, TextAnchor.MiddleLeft);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 5.58f, 0, 1.83f);
                SolidBox(root, b, m.WoodDark, "History exhibit", p + Vector3.up * .47f, new Vector3(5.74f, .94f, 2.44f));
                b.Box(bronze, p + Vector3.up * .957f, new Vector3(5.81f, .055f, 2.49f));
                b.Box(m.Ink, p + Vector3.up * 1.009f, new Vector3(5.76f, .063f, 2.46f));
                b.Box(lacquer, p + new Vector3(0, .573f, -1.232f), new Vector3(4.79f, .473f, .051f));
                CampusArchitecture.Sign(root, "Exhibit caption", side < 0 ? "主题装置   ·   1997 两校合并" : "建筑模型   ·   翡翠湖校区图书馆",
                    p + new Vector3(0, .583f, -1.28f), .389f, CampusMaterials.Paint("FFEDC9"), chinese: true);
                if (side < 0) MergerSculpture(b, m, p + Vector3.up * 1.041f, bronze, lacquer);
                else LibraryMiniature(b, m, p + Vector3.up * 1.041f, bronze);
                GallerySpot(root, "History case wash", p + new Vector3(0, 4.30f, -.77f), p + Vector3.up * 1.32f, 10.3f, 88f);
                Settee(root, b, m, new Vector3(p.x, 0, -3.71f), 3.39f, m.Awning, facePositiveZ: true);
                Plant(root, b, m, new Vector3(side * 9.96f, 0, 5.16f));
                for (int i = -1; i <= 1; ++i)
                    CeilingFixture(root, b, m, new Vector3(p.x, 4.43f, 1.04f + i * 5.71f), 3.16f, .32f);
            }
            b.Box(m.Ink, new Vector3(0, 2.18f, -8.95f), new Vector3(10.01f, 1.12f, .15f));
            CampusArchitecture.Sign(root, "University motto", "厚德   笃学   崇实   尚新", new Vector3(0, 2.21f, -8.85f),
                .76f, CampusMaterials.Paint("F4CE92"), 180, true);
        }

        // Two cast bands rise from the open pages and meet at a brass ring. This is
        // an original visual interpretation of the 1997 merger, not an archival object.
        private static void MergerSculpture(CampusMeshBatch b, CampusMaterials m, Vector3 p, Material bronze, Material red)
        {
            b.Box(red, p + Vector3.up * .044f, new Vector3(4.66f, .088f, 1.78f));
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; ++i)
                {
                    var a = p + new Vector3(0, .10f + i * .03f, 0);
                    var c = p + new Vector3(side * 2.16f, .12f + i * .044f, 0);
                    b.Beam(i == 3 ? m.White : m.Awning, a, c, .021f, 1.61f);
                }
                Vector3 start = p + new Vector3(side * 1.97f, .251f, .14f);
                for (int i = 1; i <= 22; ++i)
                {
                    float t = i / 22f;
                    Vector3 end = p + new Vector3(side * (1.97f * (1 - t) + .18f * Mathf.Sin(t * 2 * Mathf.PI)),
                        .25f + .78f * t + .35f * Mathf.Sin(t * Mathf.PI), .14f);
                    b.Beam(side < 0 ? red : m.Jade, start, end, .115f, .36f);
                    b.Beam(bronze, start + Vector3.back * .187f, end + Vector3.back * .187f, .032f, .027f);
                    start = end;
                }
            }
            for (int i = 0; i < 36; ++i)
            {
                float a = i * Mathf.PI / 18, c = (i + 1) * Mathf.PI / 18;
                b.Beam(bronze, p + new Vector3(.54f * Mathf.Cos(a), 1.55f + .54f * Mathf.Sin(a), .14f),
                    p + new Vector3(.54f * Mathf.Cos(c), 1.55f + .54f * Mathf.Sin(c), .14f), .115f, .22f);
            }
        }

        private static void LibraryMiniature(CampusMeshBatch b, CampusMaterials m, Vector3 p, Material bronze)
        {
            b.Box(m.BrightGlass, p + Vector3.up * .03f, new Vector3(5.28f, .06f, 2.18f));
            b.Box(m.Awning, p + new Vector3(0, .08f, .184f), new Vector3(5.08f, .065f, 1.56f));
            for (int i = -8; i <= 8; ++i)
            {
                float angle = i * .095f;
                Vector3 c = p + new Vector3(3.09f * Mathf.Sin(angle), .12f, 2.688f - 3.09f * Mathf.Cos(angle));
                float yaw = -angle * Mathf.Rad2Deg;
                b.Box(m.Limestone, c + Vector3.up * .315f, new Vector3(.336f, .645f, .612f), yaw);
                var face = c + Quaternion.Euler(0, yaw, 0) * Vector3.back * .316f;
                b.Box(m.Glass, face + Vector3.up * .29f, new Vector3(.231f, .54f, .032f), yaw);
                for (int j = 1; j <= 4; ++j)
                    b.Box(m.White, face + Vector3.up * (j * .122f), new Vector3(.285f, .022f, .045f), yaw);
                b.Box(bronze, face + Vector3.up * .59f, new Vector3(.306f, .029f, .038f), yaw);
            }
            var tower = p + new Vector3(-1.89f, .117f, .51f);
            b.Rod(m.Limestone, tower, tower + Vector3.up * 1.56f, .157f, .148f, 18);
            b.Rod(m.BrightGlass, tower + Vector3.up * 1.12f, tower + Vector3.up * 1.36f, .262f, .262f, 16);
            b.Rod(m.Glass, tower + Vector3.up * 1.54f, tower + Vector3.up * 1.71f, .208f, .274f, 18);
            b.Rod(bronze, tower + Vector3.up * 1.705f, tower + Vector3.up * 1.742f, .301f, .301f, 18);
            b.Rod(m.Metal, tower + Vector3.up * 1.73f, tower + Vector3.up * 2.13f, .021f, .014f, 7);
            b.Ball(bronze, tower + Vector3.up * 2.08f, Vector3.one * .046f, 0, 7, 4);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; ++i)
                {
                    var tree = p + new Vector3(side * (1.08f + i * .389f), .101f, -.58f + i * .091f);
                    b.Rod(m.Wood, tree, tree + Vector3.up * .16f, .021f, .019f, 6);
                    b.Ball(i % 2 == 0 ? m.Leaf : m.LeafLight, tree + Vector3.up * .204f, new Vector3(.115f, .139f, .105f), 0, 7, 4);
                }
        }

        // Shared by the library reading room and the top-floor residence study.
        private static void StudyIsland(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, Material colour, int variant)
        {
            Table(root, b, m, p, 3.63f, 1.35f);
            b.Box(colour, p + Vector3.up * .97f, new Vector3(3.34f, .326f, .037f));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 c = p + new Vector3(i * .849f, 0, s * 1.044f);
                    Chair(root, b, m, c, s < 0 ? 0 : 180);
                    CampusGeometry.Collider(root, "Study seat", c + new Vector3(0, .43f, s * .05f), new Vector3(.46f, .86f, .53f));
                }
                Notebook(root, b, m, p + new Vector3(s * .802f, .817f, s * .34f),
                    (s > 0 ? 180 : 0) + (variant % 3 - 1) * 9f, open: (s > 0) == (variant % 2 == 0));
                b.Box(m.Metal, p + new Vector3(s * 1.56f, 1.110f, 0), new Vector3(.046f, .61f, .047f));
            }
            b.Box(colour, p + Vector3.up * 1.424f, new Vector3(3.32f, .061f, .185f));
            b.Box(m.Lamp, p + Vector3.up * 1.388f, new Vector3(3.04f, .021f, .146f));
        }
    }
}
