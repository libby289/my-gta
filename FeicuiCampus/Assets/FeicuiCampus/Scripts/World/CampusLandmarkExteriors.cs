using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusLandmarkExteriors
    {
        internal static void BuildGate(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Campus entrance · stone and glass").transform;
            root.localPosition = CampusSitePlan.Gate;
            root.localRotation = Quaternion.Euler(0, 180, 0);
            var geometry = new CampusMeshBatch(root);
            var stone = m.Solid("Entrance · pale warm stone", "BDB4A6", .26f);
            var joint = m.Solid("Entrance · stone seams", "8E897C", .18f);
            var mullion = m.Solid("Entrance · brushed window frames", "778891", .42f, .24f);
            var glass = m.Solid("Entrance · deep blue glass", "386378", .61f, .22f);
            var darkGlass = m.Solid("Entrance · dark blue glass", "294D64", .62f, .24f);
            const float top = 8.00f, depth = 5.60f, front = -depth * .5f;

            geometry.Box(stone, new Vector3(0, 7.41f, 0), new Vector3(32.25f, 1.13f, depth));
            geometry.Box(mullion, new Vector3(0, 8.03f, 0), new Vector3(32.45f, .12f, depth + .19f));
            geometry.Box(joint, new Vector3(0, 6.86f, front - .022f), new Vector3(32.04f, .075f, .069f));
            for (int i = -12; i <= 12; ++i)
                geometry.Box(joint, new Vector3(i * 1.285f, 7.43f, front - .009f), new Vector3(.020f, 1.02f, .032f));
            CampusArchitecture.Sign(root, "Stone lintel lettering", "合 肥 工 业 大 学", new Vector3(0, 7.50f, front - .038f), .93f,
                CampusMaterials.Paint("E8CC84"), chinese: true);
            CampusArchitecture.Sign(root, "Stone lintel inscription", "HEFEI UNIVERSITY OF TECHNOLOGY", new Vector3(0, 7.13f, front - .040f), .25f,
                CampusMaterials.Paint("F3E5C3"));

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 7.83f;
                geometry.Box(stone, new Vector3(x, top * .50f - .55f, 0), new Vector3(2.44f, top - 1.1f, depth));
                for (float y = .5f; y < 6.8f; y += .88f)
                    geometry.Box(joint, new Vector3(x, y, front - .015f), new Vector3(2.42f, .019f, .038f));
                CampusGeometry.Collider(root, "Entrance stone pier", new Vector3(x, 3.45f, 0), new Vector3(2.43f, 6.9f, depth));

                float wingX = side * 13.05f;
                geometry.Box(darkGlass, new Vector3(wingX, 3.37f, .11f), new Vector3(7.15f, 6.70f, depth - .18f));
                geometry.Box(stone, new Vector3(wingX, .26f, 0), new Vector3(7.29f, .52f, depth + .06f));
                for (int p = -3; p <= 3; ++p)
                {
                    float paneX = wingX + p * .985f;
                    for (int row = 0; row < 5; ++row)
                        geometry.Box((p + row) % 3 == 0 ? darkGlass : glass, new Vector3(paneX, 1.14f + row * 1.18f, front + .177f),
                            new Vector3(.958f, 1.155f, .061f));
                    geometry.Box(mullion, new Vector3(paneX - .485f, 3.48f, front + .12f), new Vector3(.041f, 5.88f, .086f));
                }
                for (int row = 0; row < 6; ++row)
                    geometry.Box(mullion, new Vector3(wingX, .55f + row * 1.18f, front + .12f), new Vector3(7.16f, .043f, .084f));
                geometry.Box(stone, new Vector3(side * 16.06f, 3.43f, 0), new Vector3(.71f, 6.86f, depth));
                CampusGeometry.Collider(root, "Entrance glass wing", new Vector3(wingX, 3.4f, 0), new Vector3(7.15f, 6.8f, depth));
            }
            geometry.Box(m.Lamp, new Vector3(0, 6.83f, -.75f), new Vector3(12.5f, .032f, .071f));
            geometry.Flush("Photograph reference · campus gate");
        }

        internal const float LibraryThresholdOffset = .60f;

        internal static void BuildLibrary(Transform parent, CampusBuilding building, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, building.Name).transform;
            root.SetPositionAndRotation(building.Position, building.Rotation);
            if (CampusAuthoredExteriors.TryAttach(root, building))
            {
                BuildAuthoredLibraryEntrance(root, building, m);
                return;
            }
            var mesh = new CampusMeshBatch(root);
            var stone = m.Solid("Library · pale silver granite", "CDCBC7", .25f);
            var tile = m.Solid("Library · recessed grey tile", "A0A39A", .23f);
            var joint = m.Solid("Library · granite joints", "AFB0AC", .22f);
            var belt = m.Solid("Library · blue-grey granite courses", "8D989A", .26f);
            var frame = m.Solid("Library · brushed aluminium", "838E8A", .42f, .24f);
            var glass = m.Solid("Library · smoke-grey glazing", "526267", .60f, .12f);
            var lightGlass = m.Solid("Library · pale grey-green glazing", "708583", .65f, .14f);
            var canopyGlass = m.Solid("Library · canopy glazing", "8DA59E", .72f, .15f);
            float width = building.Width, depth = building.Depth, height = building.Height;
            float halfWidth = width * .5f, front = -depth * .5f, back = depth * .5f;
            float landing = CampusLayout.LibraryLandingHeight;
            float recess = front + 1.94f;
            float roofDeck = Mathf.Lerp(landing, height, .885f);

            mesh.Box(tile, new Vector3(0, roofDeck * .5f, 2.20f), new Vector3(width, roofDeck, depth - 4.40f));
            CampusGeometry.Collider(root, "Library mass", new Vector3(0, height * .5f, 2.23f),
                new Vector3(width, height, depth - 4.45f));
            BuildFront();
            BuildLibraryStairs(root, mesh, stone, joint, width, front, recess);
            BuildRear();
            mesh.Flush("Photograph reference · curved library and tower");

            void BuildFront()
            {
                const int panels = 32, cheekPanels = 3;
                const float bow = 1.93f;
                float panelWidth = width / panels;
                float openingHalf = halfWidth - cheekPanels * panelWidth;
                float lintel = Mathf.Lerp(landing, height, .72f);
                float openingHeight = lintel - landing;
                float titleBand = Mathf.Lerp(lintel, height, .52f);
                float coreFront = front + 4.45f;
                float Face(float x) => front - .53f + bow * (x / halfWidth) * (x / halfWidth);

                // Deep stone cheeks and soffit give the bowed fascia a readable shadow line.
                for (int panel = 0; panel < panels; ++panel)
                {
                    float a = -halfWidth + panel * panelWidth, b = a + panelWidth;
                    bool cheek = panel < cheekPanels || panel >= panels - cheekPanels;
                    float bottom = cheek ? 0 : lintel;
                    CladdingBlock(mesh, stone, tile, new Vector3(a, bottom, Face(a)), new Vector3(b, bottom, Face(b)),
                        height, coreFront, coreFront);
                    for (float y = landing + .56f; y < height - .13f; y += .66f)
                        if (y > bottom) Course(joint, a, b, y, y + .018f, -.014f);
                    Course(joint, a + .012f, a + .035f, bottom + .025f, height - .085f, -.014f);
                    Course(belt, a, b, titleBand - .09f, titleBand + .09f, -.029f);
                    Course(stone, a, b, height - .11f, height, -.050f);
                    if (!cheek) continue;
                    Course(belt, a, b, landing, landing + .56f, -.026f);
                    float lowerBelt = landing + openingHeight * .29f;
                    float upperBelt = landing + openingHeight * .64f;
                    Course(belt, a, b, lowerBelt, lowerBelt + .16f, -.026f);
                    Course(belt, a, b, upperBelt, upperBelt + .16f, -.026f);
                }

                float threshold = front + LibraryThresholdOffset;
                float doorHead = landing + CampusArchitecture.DoorClearHeight;
                float doorOpeningHalf = CampusArchitecture.DoorHalfWidth + CampusArchitecture.VestibuleLiningThickness;
                float doorOpeningTop = doorHead + CampusArchitecture.VestibuleLiningThickness;
                float vestibuleBack = coreFront - .75f;
                float backing = recess + .09f;
                CampusArchitecture.BuildEntryWall(null, mesh, tile, "Library recess backing", halfWidth,
                    landing, lintel, backing, coreFront, doorOpeningHalf, doorOpeningTop);
                float screenHalf = openingHalf - .24f;
                BuildWindowStrip(mesh, glass, lightGlass, frame,
                    new Vector3(-screenHalf, landing + openingHeight * .345f, recess),
                    new Vector3(screenHalf, landing + openingHeight * .345f, recess), landing + openingHeight * .53f, 38, .72f);
                BuildWindowStrip(mesh, glass, lightGlass, frame,
                    new Vector3(-screenHalf, landing + openingHeight * .745f, recess),
                    new Vector3(screenHalf, landing + openingHeight * .745f, recess), landing + openingHeight * .945f, 38, .68f);

                float entryHalf = openingHalf * .55f;
                float entryHead = landing + openingHeight * .27f;
                CampusArchitecture.BuildEntryWall(null, mesh, m.DarkTrim, "Library entry backing", entryHalf,
                    landing, entryHead, recess - .032f, recess + .088f, doorOpeningHalf, doorOpeningTop);
                const float doorBayHalf = 2.85f;
                float glazingZ = threshold + .09f, transomBottom = doorHead + .09f, transomTop = doorHead + .36f;
                CampusArchitecture.EntryBox(root, mesh, m.DarkTrim, "Library door transom",
                    new Vector3(-doorBayHalf, transomBottom, glazingZ - .065f), new Vector3(doorBayHalf, transomTop, recess + .028f));
                CampusArchitecture.BuildOpenGlassDoors(root, mesh, m, frame, threshold, landing);
                CampusArchitecture.BuildVestibule(root, mesh, m, landing, threshold, vestibuleBack);
                // The existing top tread supports the doorway. Continue it past its rear edge into the vestibule.
                CampusArchitecture.EntryBox(root, mesh, stone, "Library vestibule floor",
                    new Vector3(-doorOpeningHalf, 0, recess + .18f), new Vector3(doorOpeningHalf, landing, vestibuleBack));
                for (int side = -1; side <= 1; side += 2)
                {
                    float panelLeft = side < 0 ? -doorBayHalf : doorOpeningHalf;
                    float panelRight = side < 0 ? -doorOpeningHalf : doorBayHalf;
                    BuildWindowStrip(mesh, glass, lightGlass, frame,
                        new Vector3(panelLeft, landing, glazingZ), new Vector3(panelRight, landing, glazingZ), transomBottom, 2, .77f);
                    CampusGeometry.Collider(root, "Library entry sidelight",
                        new Vector3((panelLeft + panelRight) * .5f, (landing + transomBottom) * .5f, glazingZ),
                        new Vector3(panelRight - panelLeft, transomBottom - landing, .12f));
                    float returnX = side * doorBayHalf;
                    CampusArchitecture.EntryBox(root, mesh, tile, "Library door bay return",
                        new Vector3(returnX - .08f, landing, glazingZ - .035f), new Vector3(returnX + .08f, transomTop, recess + .028f));

                    float left = side < 0 ? -screenHalf : entryHalf + .26f;
                    float right = side < 0 ? -entryHalf - .26f : screenHalf;
                    BuildWindowStrip(mesh, glass, lightGlass, frame,
                        new Vector3(left, landing + .30f, recess - .27f), new Vector3(right, landing + .30f, recess - .27f),
                        entryHead - .14f, 9, .46f);
                    float innerLeft = side < 0 ? -entryHalf + .35f : 3.12f;
                    float innerRight = side < 0 ? -3.12f : entryHalf - .35f;
                    BuildWindowStrip(mesh, m.Glass, glass, m.DarkTrim,
                        new Vector3(innerLeft, landing + .42f, recess - .073f),
                        new Vector3(innerRight, landing + .42f, recess - .073f), entryHead - .23f, 6, .58f);
                    // A shallow jamb frames each side of the fictional entry bay.
                    mesh.Box(tile, new Vector3(side * entryHalf, (landing + entryHead) * .5f, recess - .14f),
                        new Vector3(.47f, entryHead - landing, .48f));

                    var pillar = new Vector3(side * 11.90f, landing, front - .12f);
                    mesh.Rod(stone, pillar, new Vector3(pillar.x, lintel, pillar.z), .49f, .49f, 20);
                    for (float y = landing + 1.03f; y < lintel - .25f; y += 1.03f)
                    {
                        var collar = new Vector3(pillar.x, y, pillar.z);
                        mesh.Rod(joint, collar, collar + Vector3.up * .022f, .493f, .493f, 20);
                    }
                    CampusGeometry.Collider(root, "Library portico column", new Vector3(pillar.x, 7.38f, pillar.z),
                        new Vector3(.88f, 12.80f, .88f));
                }

                BuildCanopy(mesh, frame, canopyGlass, stone, openingHalf * .95f,
                    front - 4.28f, recess + .10f, landing + openingHeight * .68f);
                Color titleColor = CampusMaterials.Paint("E8CB82");
                for (int i = -1; i <= 1; ++i)
                {
                    string letter = i == -1 ? "图" : i == 0 ? "书" : "馆";
                    float x = i * openingHalf * .55f;
                    float yaw = -Mathf.Atan(2f * bow * x / (halfWidth * halfWidth)) * Mathf.Rad2Deg;
                    CampusArchitecture.Sign(root, "Gold library title " + letter, letter,
                        new Vector3(x, titleBand + .10f, Face(x) - .075f), 1.38f, titleColor, yaw: yaw, chinese: true);
                }

                void Course(Material material, float a, float b, float bottom, float top, float offset)
                {
                    var left = new Vector3(a, bottom, Face(a) + offset);
                    var right = new Vector3(b, bottom, Face(b) + offset);
                    WallPanel(mesh, material, left, right, top);
                }
            }

            void BuildRear()
            {
                const int bays = 28, towerBay = 12;
                float bayWidth = width / bays;
                float plinth = landing + .84f;
                float sill = plinth + .38f, head = roofDeck - .78f;
                float coping = height - .48f;
                float towerX = -halfWidth + towerBay * bayWidth;
                float Face(float x) => back + .045f + .66f * (1f - (x / halfWidth) * (x / halfWidth));
                Vector3 Point(float x, float y, float offset = 0) => new Vector3(x, y, Face(x) + offset);

                // Keep the rectangular plinth on the existing collider. Curve the wall and roof above it.
                for (int bay = 0; bay < bays; ++bay)
                {
                    float a = -halfWidth + bay * bayWidth, b = a + bayWidth;
                    CladdingBlock(mesh, belt, tile, Point(b, plinth), Point(a, plinth), sill, back - .03f, back - .03f);
                    CladdingBlock(mesh, stone, tile, Point(b, head), Point(a, head), roofDeck, back - .03f, back - .03f);
                    if (bay > 0 && bay < towerBay - 1)
                    {
                        // One tall curtain wall beside the tower, with heavier vertical frame bays.
                        Panel(bay % 4 == 0 ? lightGlass : glass, a, b, sill, head);
                        Panel(frame, a, a + (bay % 3 == 1 ? .14f : .052f), sill, head, .027f);
                        for (int row = 1; row < 5; ++row)
                        {
                            float y = Mathf.Lerp(sill, head, row / 5f);
                            Panel(frame, a, b, y, y + .055f, .027f);
                        }
                    }
                    else if (bay > towerBay && bay < bays - 1)
                    {
                        float storyHeight = (head - sill) / 4f;
                        for (int story = 0; story < 4; ++story)
                        {
                            float y = sill + story * storyHeight;
                            float ribbonHead = y + storyHeight * .40f;
                            Panel(bay % 5 == 0 ? lightGlass : glass, a, b, y, ribbonHead, -.021f);
                            Panel(frame, a, a + .057f, y, ribbonHead, .014f);
                            Panel(stone, a, b, ribbonHead, y + storyHeight);
                        }
                    }
                    else
                    {
                        Panel(stone, a, b, sill, head);
                    }

                    // Short piers carry the coping so the slots show sky from below.
                    CladdingBlock(mesh, stone, tile, Point(b, coping), Point(a, coping), height, Face(b) - .46f, Face(a) - .46f);
                    if (bay % 3 == 0 || bay == bays - 1)
                    {
                        float pierRight = bay == bays - 1 ? b : a + bayWidth * .25f;
                        CladdingBlock(mesh, stone, tile, Point(pierRight, roofDeck), Point(a, roofDeck), coping,
                            Face(pierRight) - .46f, Face(a) - .46f);
                    }
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (halfWidth + .017f);
                    float near = front + 4.77f, far = back - .83f;
                    for (int story = 0; story < 4; ++story)
                    {
                        float y = Mathf.Lerp(sill, head, story / 4f);
                        BuildWindowStrip(mesh, glass, lightGlass, frame,
                            new Vector3(x, y, side > 0 ? near : far), new Vector3(x, y, side > 0 ? far : near),
                            y + (head - sill) * .10f, 16);
                    }
                }
                BuildTower(mesh, stone, tile, glass, lightGlass, frame, towerX, Face(towerX) + .13f,
                    bayWidth * 2.44f, plinth, height * 1.82f);

                void Panel(Material material, float a, float b, float bottom, float top, float offset = 0) =>
                    WallPanel(mesh, material, Point(b, bottom, offset), Point(a, bottom, offset), top);

            }
        }

        // Closed local X/Z perimeter. Both the walking surface constraints and the atlas
        // follow the stepped wings and the deep northwest courtyard in Signature/library.py.
        internal static Vector2[] LibraryOutline(CampusBuilding building)
        {
            float recess = -building.Depth * .5f + 1.94f;
            var points = new System.Collections.Generic.List<Vector2>(50) { new(31.5f, -59.12f) };
            void Edge(float x, float z) => points.Add(new Vector2(x, z));
            Edge(42.5f, -47.45f);
            for (int i = 1; i <= 18; i++)
            {
                float angle = -.82f + i * .068f;
                Edge(4.13f + 59.53f * Mathf.Cos(angle), -5.3f + 57.78f * Mathf.Sin(angle));
            }
            Edge(58.2f, 17.2f); Edge(CampusLibrarySide.Start.x, CampusLibrarySide.Start.y);
            points.Add(CampusLibrarySide.End);
            Edge(1.7f, 54.6f);
            Edge(-16.1f, 62.81f); Edge(-19.5f, 38.7f); Edge(-36.7f, 39.2f); Edge(-36.7f, 45.1f);
            Edge(-55.7f, 51.6f); Edge(-56.2f, 20.8f); Edge(-63.58f, 19.3f); Edge(-63.58f, -11.4f);
            Edge(-62.6f, -17.8f); Edge(-60.1f, -25.1f); Edge(-56.33f, -32.7f); Edge(-52, -39.3f);
            Edge(-47, -45.7f); Edge(-41.2f, -51.32f); Edge(-35.4f, -55.9f); Edge(-31.5f, -59.12f);
            Edge(-21, -61.24f); Edge(-2.85f, recess);
            Edge(2.85f, recess); Edge(21, -61.24f); Edge(31.5f, -59.12f);
            return points.ToArray();
        }

        private static void BuildAuthoredLibraryEntrance(Transform root, CampusBuilding building, CampusMaterials m)
        {
            var entry = new CampusMeshBatch(root);
            var stone = m.Solid("Library · pale silver granite", "CDCBC7", .25f);
            float width = building.Width, depth = building.Depth, height = building.Height;
            float front = -depth * .5f, recess = front + 1.94f;
            float floor = building.DoorFloor, threshold = building.DoorLocalZ;
            float head = floor + CampusArchitecture.DoorClearHeight;
            float openingHalf = CampusArchitecture.DoorHalfWidth + CampusArchitecture.VestibuleLiningThickness;
            float vestibuleBack = front + 3.70f;
            var outline = LibraryOutline(building);
            for (int i = 1; i < outline.Length; ++i)
            {
                Vector2 start = outline[i - 1], end = outline[i];
                // Leave both doorways clear for their individual vestibule colliders.
                if (start == CampusLibrarySide.Start || start == new Vector2(-2.85f, recess)) continue;
                Vector2 delta = end - start;
                float yaw = -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                CampusGeometry.Collider(root, "Library wing", CampusSitePlan.World((start + end) * .5f, 10),
                    new Vector3(delta.magnitude + .18f, 20, .42f), yaw);
            }
            CampusLibrarySide.Build(root, m);
            var tower = CampusGeometry.Child(root, "Library tower").AddComponent<CapsuleCollider>();
            tower.center = new Vector3(42.5f, 14, -47.45f); tower.radius = 5.14f; tower.height = 43;
            CampusGeometry.Collider(root, "Library rear lobby", new Vector3(0, 7, -58.45f), new Vector3(43, 14, .4f));
            BuildLibraryStairs(root, null, null, null, width, front, recess);
            CampusArchitecture.BuildOpenGlassDoors(root, entry, m, m.Metal, threshold, floor);
            CampusArchitecture.BuildVestibule(root, entry, m, floor, threshold, vestibuleBack);
            CampusArchitecture.EntryBox(root, entry, stone, "Library vestibule floor",
                new Vector3(-openingHalf, 0, recess + .18f), new Vector3(openingHalf, floor, vestibuleBack));

            const float doorBayHalf = 2.85f;
            float glazingZ = threshold + .09f, transomBottom = head + .09f, transomTop = head + .36f;
            CampusArchitecture.EntryBox(root, entry, m.DarkTrim, "Library door transom",
                new Vector3(-doorBayHalf, transomBottom, glazingZ - .065f), new Vector3(doorBayHalf, transomTop, recess + .028f));
            for (int side = -1; side <= 1; side += 2)
            {
                float left = side < 0 ? -doorBayHalf : openingHalf;
                float right = side < 0 ? -openingHalf : doorBayHalf;
                BuildWindowStrip(entry, m.Glass, m.BrightGlass, m.Metal,
                    new Vector3(left, floor, glazingZ), new Vector3(right, floor, glazingZ), transomBottom, 2, .77f);
                CampusGeometry.Collider(root, "Library entry sidelight",
                    new Vector3((left + right) * .5f, (floor + transomBottom) * .5f, glazingZ),
                    new Vector3(right - left, transomBottom - floor, .12f));
                float x = side * doorBayHalf;
                CampusArchitecture.EntryBox(root, entry, stone, "Library door bay return",
                    new Vector3(x - .08f, floor, glazingZ - .035f), new Vector3(x + .08f, transomTop, recess + .028f));
                CampusGeometry.Collider(root, "Library portico column",
                    new Vector3(side * 11.90f, 7.38f, front - .12f), new Vector3(.88f, 12.80f, .88f));
                CampusGeometry.Collider(root, "Library inner column",
                    new Vector3(side * 6.13f, 5.90f, recess + .17f), new Vector3(.70f, 9.40f, .70f));
            }
            entry.Flush("Library landing, sliding doors and vestibule");
        }

        private static void BuildLibraryStairs(Transform root, CampusMeshBatch mesh, Material stone, Material joint,
            float width, float front, float recess)
        {
            const int treadsAcross = 14;
            float stairWidth = width - 2.1f;
            for (int level = 0; level < CampusLayout.LibraryStepCount; ++level)
            {
                float y = CampusLayout.LibraryStepRise * (level + 1);
                float nearEdge = front - 6.20f + level * .69f;
                float farEdge = recess + .18f;
                var step = new Vector3(0, y * .5f, (nearEdge + farEdge) * .5f);
                var span = new Vector3(stairWidth, y, farEdge - nearEdge);
                CampusGeometry.Collider(root, "Library stone stair " + level, step, span);
                if (mesh == null) continue;
                mesh.Box(stone, step, span);
                mesh.Box(joint, new Vector3(0, y + .006f, nearEdge + .065f), new Vector3(stairWidth, .012f, .07f));
                float exposed = level + 1 == CampusLayout.LibraryStepCount ? farEdge - nearEdge : .69f;
                for (int seam = 1; seam < treadsAcross; ++seam)
                {
                    float x = -stairWidth * .5f + stairWidth * (seam + (level % 2) * .22f) / treadsAcross;
                    mesh.Box(joint, new Vector3(x, y + .005f, nearEdge + exposed * .5f), new Vector3(.020f, .010f, exposed - .04f));
                }
            }
        }

        private static void BuildCanopy(CampusMeshBatch mesh, Material truss, Material glass, Material fixture,
            float halfSpan, float front, float rear, float rearHeight)
        {
            const int bays = 16;
            float bayWidth = 2f * halfSpan / bays;
            Vector3 lastNode = Vector3.zero;
            for (int bay = 0; bay < bays; ++bay)
            {
                float a = -halfSpan + bay * bayWidth, b = a + bayWidth;
                var aRear = new Vector3(a, rearHeight, rear);
                var aFront = new Vector3(a, rearHeight - .24f, front);
                var bFront = new Vector3(b, aFront.y, front);
                var bRear = new Vector3(b, rearHeight, rear);
                mesh.Quad(glass, aRear, bRear, bFront, aFront);
                mesh.Quad(glass, aFront, bFront, bRear, aRear);
                mesh.Beam(truss, aRear, aFront, .072f, .072f);
                if (bay == bays - 1) mesh.Beam(truss, bRear, bFront, .072f, .072f);
                mesh.Beam(truss, aFront, bFront, .105f, .105f);
                mesh.Beam(truss, aRear, bRear, .092f, .092f);
                for (int bar = 1; bar < 4; ++bar)
                {
                    float t = bar / 4f;
                    mesh.Beam(truss, Vector3.Lerp(aFront, aRear, t), Vector3.Lerp(bFront, bRear, t), .055f, .055f);
                }

                var node = new Vector3((a + b) * .5f, rearHeight - 1.15f, Mathf.Lerp(front, rear, .48f));
                mesh.Beam(truss, aRear, node, .058f, .058f);
                mesh.Beam(truss, bRear, node, .058f, .058f);
                mesh.Beam(truss, aFront, node, .058f, .058f);
                mesh.Beam(truss, bFront, node, .058f, .058f);
                if (bay > 0) mesh.Beam(truss, lastNode, node, .085f, .085f);
                if (bay % 3 == 1)
                    mesh.Box(fixture, node - Vector3.up * .084f, new Vector3(.18f, .18f, .18f));
                lastNode = node;
            }
        }

        private static void BuildTower(CampusMeshBatch mesh, Material stone, Material tile, Material glass,
            Material lightGlass, Material frame, float x, float rear, float width, float plinth, float top)
        {
            const float depth = 3.92f;
            float z = rear - depth * .5f;
            float crown = top - 4.84f;
            mesh.Box(stone, new Vector3(x, (top + plinth) * .5f, z), new Vector3(width, top - plinth, depth));

            float glassLeft = x - width * .38f, glassRight = x - width * .04f;
            float glassBottom = plinth + .28f, glassHead = crown - .59f;
            float glassZ = rear + .026f;
            BuildWindowStrip(mesh, glass, lightGlass, frame, new Vector3(glassRight, glassBottom, glassZ),
                new Vector3(glassLeft, glassBottom, glassZ), glassHead, 2);
            for (float y = glassBottom + 1.43f; y < glassHead - .27f; y += 1.43f)
                mesh.Beam(frame, new Vector3(glassLeft, y, glassZ + .025f), new Vector3(glassRight, y, glassZ + .025f), .067f, .067f);

            float crownRear = rear + .48f, crownHalf = width * .5f + .22f;
            float crownBack = rear - .70f;
            mesh.Box(tile, new Vector3(x, (crown + top) * .5f, (crownBack + crownRear) * .5f),
                new Vector3(crownHalf * 2f, top - crown, crownRear - crownBack));
            BuildWindowStrip(mesh, lightGlass, glass, frame, new Vector3(x + crownHalf, crown + .22f, crownRear + .022f),
                new Vector3(x - crownHalf, crown + .22f, crownRear + .022f), top - .38f, 4, .55f);
            BuildWindowStrip(mesh, lightGlass, glass, frame, new Vector3(x - crownHalf - .017f, crown + .22f, crownRear),
                new Vector3(x - crownHalf - .017f, crown + .22f, crownBack), top - .38f, 1, .55f);
            float capZ = (z - depth * .5f + crownRear) * .5f;
            float capDepth = crownRear - (z - depth * .5f);
            mesh.Box(stone, new Vector3(x, top - .13f, capZ), new Vector3(crownHalf * 2f + .18f, .33f, capDepth + .16f));
        }

        private static void BuildWindowStrip(CampusMeshBatch mesh, Material glass, Material lightGlass, Material frame,
            Vector3 left, Vector3 right, float top, int bays, float transom = 0)
        {
            Vector3 across = (right - left) / bays;
            Vector3 outwards = Vector3.Cross(Vector3.up, across).normalized * .031f;
            Vector3 rise = Vector3.up * (top - left.y);
            for (int bay = 0; bay < bays; ++bay)
            {
                var a = left + across * bay;
                WallPanel(mesh, bay == bays / 2 || bay % 7 == 3 ? lightGlass : glass, a, a + across, top);
                mesh.Beam(frame, a + outwards, a + outwards + rise, .061f, .061f);
            }
            mesh.Beam(frame, right + outwards, right + outwards + rise, .061f, .061f);
            mesh.Beam(frame, left + outwards, right + outwards, .075f, .075f);
            mesh.Beam(frame, left + outwards + rise, right + outwards + rise, .078f, .078f);
            if (transom > 0)
                mesh.Beam(frame, left + outwards + rise * transom, right + outwards + rise * transom, .055f, .055f);
        }

        private static void WallPanel(CampusMeshBatch mesh, Material material, Vector3 left, Vector3 right, float top)
        {
            Vector3 rise = Vector3.up * (top - left.y);
            mesh.Quad(material, right, left, left + rise, right + rise);
        }

        private static void CladdingBlock(CampusMeshBatch mesh, Material stone, Material reveal, Vector3 left, Vector3 right,
            float top, float leftInnerZ, float rightInnerZ)
        {
            Vector3 rise = Vector3.up * (top - left.y);
            var innerLeft = new Vector3(left.x, left.y, leftInnerZ);
            var innerRight = new Vector3(right.x, right.y, rightInnerZ);
            WallPanel(mesh, stone, left, right, top);
            WallPanel(mesh, reveal, innerRight, innerLeft, top);
            mesh.Quad(reveal, left + rise, innerLeft + rise, innerRight + rise, right + rise);
            mesh.Quad(reveal, innerLeft, left, right, innerRight);
            mesh.Quad(stone, left, innerLeft, innerLeft + rise, left + rise);
            mesh.Quad(stone, innerRight, right, right + rise, innerRight + rise);
        }
    }
}
