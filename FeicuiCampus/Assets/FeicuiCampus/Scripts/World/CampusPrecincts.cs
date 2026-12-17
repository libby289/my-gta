using UnityEngine;

namespace FeicuiCampus
{
    // Secondary crossings, open corridors and planted forecourts. All coordinates in the survey plane.
    internal static class CampusPrecincts
    {
        internal static readonly (Vector2 start, Vector2 end, float width, bool pier)[] Decks =
        {
            (new(-51.5f, -272.4f), new(-27.6f, -259.9f), 3.2f, true),
            (new(-64, 210), new(-49, 214), 3.05f, false)
        };

        internal static bool OnCrossing(Vector3 p, float margin)
        {
            foreach (var span in CampusLakeLandmarks.Crossings)
                if (CampusLakeLandmarks.Near(p, span.start, span.end, margin)) return true;
            Vector2 at = CampusSitePlan.Plan(p);
            foreach (var span in Decks)
            {
                Vector2 d = span.end - span.start;
                float t = Mathf.Clamp01(Vector2.Dot(at - span.start, d) / d.sqrMagnitude);
                if ((at - span.start - t * d).sqrMagnitude < Mathf.Pow(span.width * .5f + margin, 2)) return true;
            }
            return false;
        }

        internal static bool Protected(Vector3 p, float margin) => OnCrossing(p, margin) ||
            InRect(p, -16, 280, 18, 4, margin) || InRect(p, 168, 164, 67, 22, margin) || InRect(p, -92, -139, 11, 29, margin) ||
            InRect(p, 171, 537, 27, 44, margin) || InRect(p, 91, 490, 51, 7, margin) ||
            InRect(p, 169, -5, 120, 9, margin) || InRect(p, 400, 500, 60, 11, margin) ||
            InRect(p, 133, -9, 4, 20, margin) || InRect(p, 212, -9, 4, 20, margin) ||
            InRect(p, 76, 467, 27, 5, margin) || InRect(p, 93, 390, 39, 4, margin) ||
            InRect(p, -313, 287, 27, 4, margin) || InRect(p, 146, 495, 10, 8, margin);

        private static bool InRect(Vector3 p, float x, float z, float halfX, float halfZ, float margin) =>
            Mathf.Abs(p.x - x) < halfX + margin && Mathf.Abs(p.z - z) < halfZ + margin;

        internal static void Build(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "励人湖 · waterfront and galleries").transform;
            District(root, m);
            Forecourt(root, m);
            foreach (var span in Decks) TimberDeck(root, m, span.start, span.end, span.width, span.pier);
            // Covered connections between No. 8/6 and No. 7/5, and the rear teaching courts.
            Gallery(root, m, 133, -27, 10, 3);
            Gallery(root, m, 212, -27, 8, 3);
            Gallery(root, m, 90, 68.5f, 85.5f, 2);
            Gallery(root, m, 250, 68.5f, 85.5f, 2);
            Gallery(root, m, 95, -110, -94.5f, 2);
            Gallery(root, m, 247, -112, -94.5f, 2);
            var b = new CampusMeshBatch(root);
            for (int side = -1; side <= 1; side += 2)
            {
                Bed(b, m, 171.5f + side * 3.36f, 539, 1.55f, 14.6f);
                Bed(b, m, 171.5f + side * 3.36f, 561, 1.55f, 8.1f);
                Bed(b, m, 168 + side * 42.5f, 151, 36, 4.2f);
                Bed(b, m, 169 + side * 14, 24, 3.2f, 30);
                Bed(b, m, 169 + side * 14, -35, 3.2f, 20);
                for (int i = 0; i < 5; i++)
                {
                    float x = 168 + side * (29 + i * 7.4f);
                    CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, new Vector3(x, .19f, 151), 6.8f + i % 3 * .55f);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 foot = new Vector3(182 + i * 2.4f, 0, 163);
                float height = i == 1 ? 12.3f : 11.5f;
                b.Rod(m.Metal, foot, foot + Vector3.up * height, .095f, .055f, 12);
                b.Ball(m.BookGold, foot + Vector3.up * height, Vector3.one * .13f);
            }
            b.Box(m.Limestone, new Vector3(184.4f, .19f, 163), new Vector3(8.2f, .38f, 2.6f));
            CampusGeometry.Collider(root, "Flagpole base", new Vector3(184.4f, .19f, 163), new Vector3(8.2f, .38f, 2.6f));
            b.Flush("Stone borders, clipped hedges and forecourt");
        }

        private static void District(Transform root, CampusMaterials m)
        {
            var model = Resources.Load<GameObject>("Rebuild/Site/District");
            var texture = Resources.Load<Texture2D>("Rebuild/Site/Neighborhood");
            if (!model || !texture) { Debug.LogError("Missing district panorama"); return; }
            var blocks = Object.Instantiate(model, root, false);
            blocks.name = "合肥 · 街区远景";
            Material Facade(string palette, string tint)
            {
                var material = m.Solid(palette, tint, .17f);
                material.SetTexture("_BaseMap", texture);
                return material;
            }
            var warm = Facade("Warm stucco", "F1D3BC");
            var cool = Facade("Blue grey", "BCD1DC");
            var ivory = Facade("Ivory balconies", "EAE7DD");
            var roof = m.Solid("Parapet caps", "7A848B");
            foreach (var renderer in blocks.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var name = slots[i] ? slots[i].name : "";
                    slots[i] = name.Contains("Slate") ? roof : name.Contains("Cool") ? cool : name.Contains("Warm") ? warm : ivory;
                }
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // A ground skirt prevents a hard horizon line when the campus is seen from above.
            var apron = new CampusMeshBatch(root);
            // The western ground and the Jade Lake basin now share the terrain mesh.
            for (int side = -1; side <= 1; side += 2)
                apron.Box(m.GrassShade, new Vector3(923f, -.2f, side * 1445f), new Vector3(2554, .30f, 1510));
            apron.Box(m.GrassShade, new Vector3(1451f, -.2f, 0), new Vector3(1498, .30f, 1380));
            apron.Flush("Distant ground");
        }

        private static void Forecourt(Transform root, CampusMaterials m)
        {
            var b = new CampusMeshBatch(root);
            for (int side = -1; side <= 1; side += 2)
            {
                var inner = new Vector3(171.5f + side * 25.3f, 0, 581);
                var outer = new Vector3(side == 1 ? 202 : 141, 0, 601.45f);
                var delta = outer - inner;
                var yaw = Quaternion.LookRotation(delta).eulerAngles.y;
                for (int row = 0; row < 2; row++)
                    b.Box(row == 0 ? m.Curbs : m.LeafDark, (inner + outer) * .5f + Vector3.up * (.16f + row * .53f),
                        new Vector3(1.35f, row == 0 ? .32f : .77f, delta.magnitude), yaw);
                CampusGeometry.Collider(root,"Gate hedge",(inner + outer) * .5f + Vector3.up * .55f,
                    new Vector3(1.38f, 1.1f, delta.magnitude), yaw);
                for (int k = 0; k < 4; k++)
                {
                    var p = Vector3.Lerp(inner, outer, (k + .5f) * .25f);
                    CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, p + Vector3.right * (2f * side), 8 + k % 2);
                }
            }
            // Garden courts between paired lecture wings, with paved access kept open at each entrance.
            foreach (float x in new[] { 74f, 91f, 123f, 141f, 198f, 216f, 263f, 278f })
            foreach (float z in new[] { 1.8f, -15.5f })
            {
                Bed(b,m,x,z,11.5f,3.5f);
                CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, new Vector3(x, .18f, z), 7.8f);
            }
            // Stagger the two paths past the west and east teaching wings.
            foreach (float z in new[] { -102f, -64f, 48f, 112.5f })
            foreach (float x in new[] { 83f, 99f, 132f, 144f, 204f, 217f, 258f, 269f })
            {
                var p = new Vector3(x, 0, z);
                if (CampusSitePlan.OnRoute(p, .7f, false) || CampusLayout.InBuildingPlot(p, .85f)) continue;
                CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, p, 8.3f + Mathf.Sin(x + z));
                for (int j = -3; j <= 3; j++)
                    b.Ball(j % 3 == 0 ? m.Leaf : m.LeafDark, p + new Vector3(j * .76f, .29f, 0), new Vector3(.57f, .47f, .6f), x + j, 8, 5);
            }
            foreach (var hall in CampusLayout.Buildings)
            {
                if (hall.Kind != CampusBuildingKind.Residence) continue;
                var center = hall.Position + Vector3.forward * (hall.CourtSpan * .5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = center.z + side * 6.1f;
                    foreach (float offset in hall.HasEastCourtWing ? new[] { -12.2f, -.8f } : new[] { -10f, 6f })
                    {
                        float x = center.x + offset;
                        if (CampusSitePlan.OnRoute(new Vector3(x, 0, z), 1.3f, false)) continue;
                        Bed(b, m, x, z, 9.5f, 2.3f);
                        CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf,
                            new Vector3(x, .17f, z), 6.2f + Mathf.Cos(x + z));
                    }
                }
            }
            PlazaHedges(b, m);
            b.Flush("Entry returns and teaching gardens");
        }

        // Four clipped privet characters on the approach lawn, legible looking south towards the lake.
        private static void PlazaHedges(CampusMeshBatch batch, CampusMaterials m)
        {
            string[][] strokes = {
                new[]{"18 88", "48 41", "01 91"},
                new[]{"39 31", "69 61", "17 24", "87 74", "01 91"},
                new[]{"29 21 11", "07 37", "04 35", "49 41", "49 89 87 76", "45 85 73 51", "55 73 91"},
                new[]{"09 99 90 00 09", "27 77", "25 75", "22 72", "57 52", "64 73"}
            };
            for (int i = 0; i < strokes.Length; ++i)
            {
                float east = -16 + (1.5f - i) * 7.5f + (i < 2 ? 1.3f : -1.3f);
                Vector3 Point(string v) => new Vector3(east - (v[0] - '0' - 4.5f) * .55f,
                    .33f, 280f - (v[1] - '0' - 4.5f) * .57f);
                foreach (var stroke in strokes[i])
                {
                    var points = stroke.Split(' ');
                    for (int k = 1; k < points.Length; ++k)
                    {
                        var a = Point(points[k - 1]);
                        var d = Point(points[k]) - a;
                        batch.Box(m.LeafDark, a + d * .5f, new Vector3(.52f, .58f, d.magnitude + .46f),
                            Quaternion.LookRotation(d).eulerAngles.y);
                        int count = Mathf.CeilToInt(d.magnitude / .34f);
                        for (int j = 0; j <= count; ++j)
                            batch.Ball(j % 5 == 1 ? m.LeafDark : m.Leaf, a + d * ((float)j / count) + Vector3.up * .26f,
                                new Vector3(.33f, .17f, .33f), j * 83f, 7, 4);
                    }
                }
            }
        }

        private static void Bed(CampusMeshBatch b, CampusMaterials m, float x, float z, float w, float d)
        {
            b.Box(m.Curbs, new Vector3(x, .105f, z), new Vector3(w, .21f, d));
            b.Box(m.Shore, new Vector3(x, .209f, z), new Vector3(w - .24f, .035f, d - .24f));
            bool across = w > d;
            float length = Mathf.Max(w, d);
            for (float k = .7f; k < length - .29f; k += .89f)
            {
                float shift = k - length * .5f;
                Vector3 p = new Vector3(x, .35f + .04f * Mathf.Sin(k), z) + (across ? Vector3.right : Vector3.forward) * shift;
                b.Ball(k % 4 > 2 ? m.Leaf : m.LeafDark, p, new Vector3(.64f, .38f, .61f), k, 9, 5);
            }
        }

        private static void Gallery(Transform parent, CampusMaterials m, float x, float south, float north, int levels)
        {
            var site = CampusGeometry.Child(parent, "教学区 · 架空连廊").transform;
            site.localPosition = new Vector3(x, 0, (south + north) * .5f);
            var b = new CampusMeshBatch(site);
            float length = north - south;
            int bays = Mathf.CeilToInt(length / 6.5f);
            float height = 3.53f + levels * 3.19f;
            for (int k = 0; k <= levels; k++)
            {
                float y = 3.53f + k * 3.19f;
                b.Box(m.Plaster, new Vector3(0, y, 0), new Vector3(4.75f, .34f, length + .2f));
                b.Box(m.DarkTrim, new Vector3(0, y + .18f, 0), new Vector3(4.65f, .052f, length + .18f));
                if (k == levels) break;
                foreach (float side in new[] { -1.95f, 1.95f })
                {
                    b.Box(m.Limestone, new Vector3(side, y + .47f, 0), new Vector3(.17f, .56f, length));
                    b.Box(m.Metal, new Vector3(side, y + 1.21f, 0), new Vector3(.092f, .073f, length));
                    for (int i = 0; i < bays * 6; i++)
                        b.Box(m.Metal, new Vector3(side, y + .97f, length * (i / (bays * 6f) - .5f)), new Vector3(.046f, .47f, .046f));
                }
            }
            for (int i = 1; i < bays; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                var center = new Vector3(side * 1.94f, height * .5f, length * ((float)i / bays - .5f));
                var size = new Vector3(.48f, height, .56f);
                b.Box(m.Plaster, center, size);
                CampusGeometry.Collider(site, "Gallery pier", center, size);
            }
            CampusGeometry.Collider(site, "Overhead gallery", new Vector3(0, (3.36f + height) * .5f, 0), new Vector3(4.72f, height - 3.36f, length));
            b.Flush("Open gallery · precast bays");
        }

        private static void TimberDeck(Transform parent, CampusMaterials m, Vector2 start, Vector2 end, float width, bool pier)
        {
            var site = CampusGeometry.Child(parent, pier ? "南湖 · 观景栈台" : "励人湖 · 木栈桥").transform;
            site.SetLocalPositionAndRotation(CampusSitePlan.World((start + end) * .5f), Quaternion.LookRotation(CampusSitePlan.World(end - start)));
            var b = new CampusMeshBatch(site);
            float length = (end - start).magnitude, half = length * .5f;
            int planks = Mathf.CeilToInt(length / .24f), posts = Mathf.CeilToInt(length / 2.1f);
            var deck = new Vector3(width, .26f, length);
            b.Box(m.WoodDark, new Vector3(0, -.054f, 0), deck);
            CampusGeometry.Collider(site, "Boardwalk deck", new Vector3(0, -.035f, 0), deck);
            for (int i = 0; i < planks; i++)
            {
                float z = length * ((i + .5f) / planks - .5f);
                b.Box(i % 7 == 4 ? m.WoodDark : m.Wood, new Vector3(0, .079f, z), new Vector3(width + .02f, .038f, length / planks - .009f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * .5f - .14f);
                for (int i = 0; i <= posts; i++)
                {
                    float z = length * ((float)i / posts - .5f);
                    b.Box(m.WoodDark, new Vector3(x, .54f, z), new Vector3(.13f, 1.12f, .13f));
                    b.Box(m.Metal, new Vector3(x, 1.118f, z), new Vector3(.155f, .072f, .155f));
                    if (i % 2 == 0) b.Rod(m.Curbs, new Vector3(x, -2, z), new Vector3(x, 0, z), .19f, .18f, 10);
                }
                b.Box(m.Wood, new Vector3(x, 1.07f, 0), new Vector3(.155f, .09f, length));
                for (int k = 0; k < 3; k++) b.Box(m.Metal, new Vector3(x, .32f + k * .24f, 0), new Vector3(.035f, .033f, length));
                CampusGeometry.Collider(site, "Deck rail", new Vector3(x, .56f, 0), new Vector3(.16f, 1.11f, length));
            }
            if (pier)
            {
                for (int k = 0; k < 4; k++) b.Box(m.Wood, new Vector3(0, .32f + k * .25f, half), new Vector3(width, .088f, .14f));
                CampusGeometry.Collider(site, "Lookout end rail", new Vector3(0, .56f, half), new Vector3(width, 1.1f, .16f));
            }
            b.Flush("Timber decking, cap rails and piers");
        }
    }
}
