using UnityEngine;

namespace FeicuiCampus
{
    // Coordinates follow build_colleges.py: X to the right when facing the door,
    // Y up, -Z away from the wall. The recorded gate is on the glazing, 18 cm out.
    internal sealed class CampusCollegeDetails
    {
        private static float Width(string model) => model switch
        {
            "Design" => 16.8f,
            "Lab01" or "Lab02" or "Lab03" or "Lab04" => 7.5f,
            "Lab05" => 9.8f,
            "Food" => 12.2f,
            "Fitness" => 8.8f,
            _ => 10.6f
        };

        internal static bool OnApproach(string model, Vector2 gate, Vector2 foot, Vector2 p, float margin)
        {
            Vector2 delta = p - gate;
            if (delta.sqrMagnitude > (14f + margin) * (14f + margin)) return false;
            Vector2 n = (foot - gate).normalized;
            float x = delta.y * n.x - delta.x * n.y;
            float d = Vector2.Dot(delta, n) + .18f;
            float reach = model == "Design" ? 10.5f : 8.8f;
            if (d < -margin || d > reach + margin) return false;
            float half = Width(model) * .5f + 1f;
            if (model == "Food" && x < 0f) half = 9.6f;
            if (model == "Fitness") half = 7f;
            return Mathf.Abs(x) <= half + margin;
        }

        private const float Deck = .38f;     // clears the FBX's 0.36 m granite and 8 mm nosing
        private const float Run = 4.8f;
        private const string Materials = "Rebuild/Architecture/Materials/FCX_";
        private static Material Surface(string name) => Resources.Load<Material>(Materials + name);

        private readonly Material granite = Surface("Granite"), metal = Surface("Frame");
        private readonly Material alloy = Surface("Alloy"), light = Surface("SignIvory");
        private readonly Material glass = Surface("GlassSmoke"), accent;
        private readonly Transform entry;
        private readonly CampusMeshBatch batch;
        private readonly float width, depth;
        private readonly string model;

        private CampusCollegeDetails(Transform parent, string key, Vector2 gate, Vector2 foot)
        {
            model = key;
            width = Width(key);
            depth = (foot - gate).magnitude + .18f - .66f; // approach is at the lowest riser
            Vector2 n = (foot - gate).normalized;
            Vector2 wall = gate - n * .18f;
            entry = CampusGeometry.Child(parent, key + " · 外门厅").transform;
            entry.localPosition = new Vector3(wall.x, 0f, wall.y);
            entry.localRotation = Quaternion.LookRotation(new Vector3(-n.x, 0f, -n.y));
            batch = new CampusMeshBatch(entry);
            accent = Surface(key switch
            {
                "Design" => "Terracotta",
                "Food" => "DiningJade",
                "Fitness" => "SportBlue",
                "CollegeA" => "Terracotta",
                "CollegeB" => "StoneLight",
                "Lab03" => "RoofBlue",
                _ => "BlueTrim"
            });
        }

        internal static Renderer[] Attach(Transform parent, string model, Vector2 gate, Vector2 foot,
            MeshRenderer envelope, MeshRenderer fittings)
        {
            var portal = new CampusCollegeDetails(parent, model, gate, foot);
            portal.Approach();
            portal.Porch();
            return portal.Finish(envelope, fittings);
        }

        private static Vector3 At(float x, float y, float outwards) => new Vector3(x, y, -outwards);

        private void Box(Material surface, float x, float y, float d, float w, float h, float length,
            bool solid = false)
        {
            Vector3 center = At(x, y, d), size = new Vector3(w, h, length);
            batch.Box(surface, center, size);
            if (!solid) return;
            var collider = entry.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        private void Sign(string text, float x, float y, float d, float size)
        {
            CampusArchitecture.Sign(entry, "门牌 · " + text, text, At(x, y, d), size,
                CampusGeometry.Html("FFF2D6"), chinese: true);
        }

        // Follow the outside of the existing steps; never put colliders on the visual LOD.
        private void Approach()
        {
            float lip = depth - .11f;
            Box(granite, 0, .025f, depth + 1.58f, width + .36f, .064f, 2.14f);
            Box(granite, 0, Deck - .022f, (lip + .32f) / 2f, width - .28f, .044f, lip - .32f, true);
            Box(metal, 0, Deck + .003f, 1.02f, 2.87f, .006f, 1.14f);
            for (int i = 0; i < 11; ++i)
                Box(alloy, 0, Deck + .008f, .52f + .1f * i, 2.81f, .005f, .018f);

            // Flush drain grilles on the apron, clear of both ramp variants.
            if (model != "Fitness")
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (model == "Food" && side < 0) continue;
                    float length = width * .5f - 1.46f;
                    float x = side * (1.32f + length * .5f);
                    Box(metal, x, .058f, depth + .84f, length, .006f, .115f);
                    for (int j = -1; j <= 1; ++j)
                        Box(alloy, x, .062f, depth + .84f + j * .032f, length, .004f, .012f);
                }
            }

            if (model == "Food" || model == "Fitness")
            {
                // Food borders the east road. At Fitness the pool and an east-west
                // walk leave no room for a straight ramp. Continue along the walk.
                bool sport = model == "Fitness";
                float x = sport ? 0f : -2.52f;
                float half = sport ? 1.55f : 1.12f;
                // Allow for the diagonal link to (543, 329) on the east end of the pool walk.
                float front = sport ? 6.90f : 6.52f;
                float centre = (4.40f + front) * .5f;
                float rampHalf = (front - 4.40f) * .5f;
                Box(granite, x, Deck / 2f, (front + lip) / 2f, half * 2f, Deck, front - lip, true);
                Guard(At(x - half, Deck, front - .04f), At(x + half, Deck, front - .04f));
                Ramp(At(x - half, Deck, centre), Vector3.left, rampHalf, !sport, true);
                if (sport)
                    Ramp(At(half, Deck, centre), Vector3.right, rampHalf, true, false);
                else
                {
                    // East landing meets the sidewalk, leaving the centre steps open.
                    Box(granite, -7.94f, .025f, 5.59f, 3.32f, .064f, 2.63f);
                    Guard(At(x + half, Deck, front - .04f), At(x + half, Deck, lip + .07f));
                }
            }
            else
            {
                Ramp(At(0, Deck, lip), Vector3.back, 1.07f, true, true);
            }
        }

        // side points to the right looking down the slope in the local plan.
        private void Ramp(Vector3 top, Vector3 direction, float half, bool left, bool right)
        {
            Vector3 bottom = top + direction * Run - Vector3.up * Deck;
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            Vector3 edge = side * half;
            Vector3 down = Vector3.down * .40f;
            batch.Quad(granite, top - edge, top + edge, bottom + edge, bottom - edge);
            batch.Quad(granite, top - edge, bottom - edge, bottom - edge + down, top - edge + down);
            batch.Quad(granite, top + edge, top + edge + down, bottom + edge + down, bottom + edge);
            var rotation = Quaternion.LookRotation(top - bottom);
            var floor = CampusGeometry.Collider(entry, "缓坡", (top + bottom + rotation * down) * .5f,
                new Vector3(half * 2, .40f, (top - bottom).magnitude));
            floor.transform.localRotation = rotation;
            Vector3 offset = side * (half - .04f);
            if (left) Guard(top - offset, bottom - offset);
            if (right) Guard(top + offset, bottom + offset);
            for (int i = 1; i <= 3; i++)
            {
                Vector3 a = Vector3.Lerp(top, bottom, .2f * i) + Vector3.up * .004f;
                batch.Beam(alloy, a - side * (half - .15f), a + side * (half - .15f), .012f, .012f);
            }
        }

        private void Guard(Vector3 a, Vector3 b)
        {
            int spans = Mathf.CeilToInt((a - b).magnitude / 1.36f);
            for (int i = 0; i <= spans; i++)
            {
                Vector3 foot = Vector3.Lerp(a, b, (float)i / spans);
                batch.Rod(metal, foot, foot + Vector3.up * .9f, .032f, .032f, 6);
            }
            batch.Rod(alloy, a + Vector3.up * .9f, b + Vector3.up * .9f, .038f, .038f, 8);
            batch.Rod(alloy, a + Vector3.up * .65f, b + Vector3.up * .65f, .025f, .025f, 6);
            var rail = CampusGeometry.Collider(entry, "栏杆", (a + b) * .5f + Vector3.up * .46f,
                new Vector3(.076f, .92f, (a - b).magnitude));
            rail.transform.localRotation = Quaternion.LookRotation(a - b);
        }

        private void Porch()
        {
            if (model == "Design") { Design(); return; }
            if (model == "Fitness") { Fitness(); return; }

            bool food = model == "Food";
            bool engineering = model == "CollegeA" || model == "CollegeB";
            float gap = food ? 4.12f : engineering ? 2.58f : model == "Lab05" ? 2.3f : 1.8f;
            float span = width * .5f - .42f - gap;
            Box(metal, 0, 3.58f, 2.85f, width - .66f, .45f, .34f, true);
            Box(accent, 0, 3.6f, 3.04f, width - .72f, .32f, .07f);
            Box(light, 0, 3.34f, 2.8f, gap * 1.55f, .036f, .095f);

            // Close the 0.62 m slot between each pier and sidelight; a player
            // cannot fit through it. Leave the centre open up to the original doors.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (gap + span * .5f);
                Box(glass, x, 1.87f, 2.85f, span, 2.98f, .13f, true);
                Box(metal, x, .52f, 2.85f, span, .28f, .18f);
                Box(alloy, x, 2.84f, 2.85f, span, .06f, .17f);
                Box(light, x, 1.62f, 2.85f, span, .055f, .15f);
                Box(metal, s * gap, 1.87f, 2.85f, .10f, 2.98f, .24f);
                Box(metal, s * (gap + span), 1.87f, 2.85f, .12f, 2.98f, .2f);

                float jamb = s * (width * .5f - .38f);
                Box(glass, jamb, 1.87f, 2.48f, .13f, 2.98f, .7f, true);
                Box(metal, jamb, .52f, 2.48f, .17f, .28f, .7f);
                Box(light, jamb, 1.62f, 2.48f, .15f, .055f, .7f);
                if (engineering) TrainingWing(x, span);
                else if (food)
                {
                    Box(accent, x, 1.91f, 2.98f, .18f, 3.04f, .15f);
                    for (int i = 0; i < 3; ++i)
                        Box(alloy, x, 2.94f + i * .14f, 3.08f, span, .038f, .4f);
                    Box(accent, s * (width * .5f - .2f), 2.07f, 3.36f, .47f, 3.36f, .16f);
                }
                else LaboratoryWing(s, x, span);
            }
            if (food)
            {
                // Continue the green accent on the existing north elevation.
                for (int s = -1; s <= 1; s += 2)
                    Box(accent, s * 4.65f, 4.18f, 3.82f, 3.60f, .62f, .11f);
                Box(accent, 0, 3.82f, 3.81f, width + 1f, .09f, .14f);
            }
        }

        private void LaboratoryWing(int side, float x, float span)
        {
            // The five lab portals use their map numbers, with alternating jambs.
            int number = model switch
            {
                "Lab01" => 1, "Lab02" => 2, "Lab03" => 3, "Lab04" => 4, _ => 5
            };
            if (side == (number % 2 == 0 ? 1 : -1))
            {
                Box(accent, x, 1.91f, 2.99f, span - .18f, 2.94f, .13f);
                Box(light, x, .87f, 3.07f, span * .46f, .042f, .035f);
                Sign(number.ToString(), x, 1.96f, 3.09f, 2.34f);
            }
            else if (number == 5)
            {
                for (int i = 0; i < 6; ++i)
                    Box(alloy, x, 2.32f + i * .17f, 3.1f, span, .065f, .48f);
            }
            else if (number is 3 or 4)
            {
                // A stepped brass trace on 03, four rising fins on 04.
                for (int i = 0; i < number; ++i)
                {
                    float pin = x + (i - (number - 1) * .5f) * .32f;
                    float y = 1.48f + i * .43f;
                    Box(light, pin, (.56f + y) / 2f, 3.045f, .068f, y - .56f, .21f);
                    if (number == 3)
                    {
                        Box(alloy, pin - .09f, y, 3.05f, .24f, .067f, .16f);
                        batch.Rod(light, At(pin - .18f, y, 3.04f), At(pin - .18f, y, 3.18f), .09f, .09f, 10);
                    }
                    else Box(accent, pin, (y + 3.22f) / 2, 3.045f, .124f, 3.22f - y, .21f);
                }
            }
            else
                for (int i = 0; i < number; ++i)
                    Box(light, x + (i - .5f * (number - 1)) * .47f, 1.98f, 3.04f, .11f, 2.74f, .36f);

            if (number == 5)
            {
                for (int i = 0; i < 3; ++i)
                    Box(accent, side * 7.8f, 3.45f + .22f * i, .83f, 5.46f, .07f, 1.16f);
                batch.Rod(metal, At(side * 8.35f, 4.77f, .22f),
                    At(side * 8.35f, 3.48f, 1.39f), .032f, .032f);
            }
        }

        private void TrainingWing(float x, float span)
        {
            bool low = model == "CollegeA";
            if (x < 0)
            {
                Box(metal, x, 1.92f, 3.01f, span - .08f, 2.87f, .18f);
                for (int j = -1; j <= 1; j += 2)
                    Box(accent, x + j * (span / 2 - .15f), 1.92f, 3.13f, .15f, 2.87f, .18f);
                Sign(low ? "A" : "B", x, 1.97f, 3.13f, 2.08f);
            }
            else if (low)
            {
                for (int i = -3; i <= 3; ++i)
                    Box(accent, x + i * span / 7f, 1.94f, 3.01f, .18f, 2.8f, .16f);
                for (int i = -4; i <= 4; ++i)
                    Box(metal, x, 1.94f + i * .32f, 3.03f, span, .16f, .15f);
            }
            else
            {
                for (int i = -1; i <= 1; ++i)
                {
                    Box(accent, x + i * .78f, 1.89f, 3.06f, .27f, 2.99f, .35f);
                    Box(light, x + i * .78f, 1.89f, 3.255f, .24f, 2.99f, .06f);
                }
            }
        }

        private void Fitness()
        {
            // Low, open shelter and a pair of recessed changing benches by the pool walk.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 2.98f;
                Box(metal, x, .61f, 1.03f, 1.97f, .46f, .52f, true);
                for (int i = 0; i < 4; ++i)
                    Box(alloy, x, .835f, .82f + i * .14f, 2.02f, .07f, .115f);
                Box(accent, x, 1.12f, .76f, 2f, .55f, .11f, true);
                Box(accent, s * 4.2f, 2.14f, 3.36f, .45f, 3.48f, .16f);
                for (int i = 0; i < 2; ++i)
                    Box(accent, s * 9.48f, 3.76f + i * .25f, .72f, 9.2f, .10f, .97f);
                for (int i = 0; i < 3; ++i)
                {
                    float pin = s * (5.69f + i * 3.74f);
                    Box(metal, pin, 4.73f, .24f, .13f, .15f, .18f);
                    batch.Rod(metal, At(pin, 4.73f, .26f), At(pin, 3.8f, 1.16f), .036f, .036f);
                }
            }
            Box(accent, 0, 3.74f, 3.68f, 9.81f, .19f, .34f);
        }

        private void Design()
        {
            // Red steel lattice under the existing 8.65 m canopy.
            const float y = 8.17f;
            for (int i = 0; i <= 4; ++i)
                Box(accent, 0, y + .04f, .4f + i * 1.19f, 16.1f, .17f, .13f);
            for (int bay = 0; bay < 5; ++bay)
            {
                float x = -7.9f + bay * 3.16f;
                Box(accent, x, y, 2.77f, .14f, .22f, 4.89f);
                batch.Beam(accent, At(x, y, .41f), At(x + 3.16f, y, 5.16f), .11f, .11f);
                batch.Beam(accent, At(x, y, 5.16f), At(x + 3.16f, y, .41f), .11f, .11f);
            }
            Box(accent, 7.9f, y, 2.77f, .14f, .22f, 4.89f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(metal, s * 8.2f, 4.31f, 5.46f, .69f, 7.85f, .18f);
                for (int i = 0; i < 7; ++i)
                    Box(granite, s * 8.2f, .94f + i * 1.12f, 5.55f, .67f, 1.09f, .09f);
                Box(accent, s * 7.81f, 4.28f, 2.89f, .15f, 7.84f, .26f);
            }

            // A low faceted rooflight at the left return. Its base is solid;
            // the glass slopes meet at the apex well outside the central aisle.
            const float x0 = -7.1f, x1 = -3.66f, mid = (x0 + x1) * .5f;
            Box(granite, mid, .66f, 2.48f, 3.6f, .56f, 2.9f, true);
            var peak = At(mid, 2.36f, 2.48f);
            Vector3[] ring = { At(x0, .94f, 1.12f), At(x1, .94f, 1.12f),
                At(x1, .94f, 3.84f), At(x0, .94f, 3.84f) };
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Length];
                batch.Triangle(glass, a, b, peak);
                batch.Beam(metal, a, peak, .065f, .065f);
                batch.Beam(metal, (a + b) * .5f, peak, .045f, .045f);
                batch.Beam(metal, a, b, .09f, .09f);
            }
            var roof = new Mesh { name = "建艺馆 · 采光顶碰撞",
                vertices = new[] { ring[0], ring[1], ring[2], ring[3], peak },
                triangles = new[] { 0,1,4, 1,2,4, 2,3,4, 3,0,4, 0,2,1, 0,3,2 } };
            entry.gameObject.AddComponent<MeshCollider>().sharedMesh = roof;
            Box(metal, 5.39f, 1.91f, 2.89f, 3.19f, .81f, .20f, true);
            for (int s = -1; s <= 1; s += 2)
                Box(accent, 5.39f + s * 1.52f, 1.17f, 2.89f, .10f, 1.58f, .12f, true);
            Sign("建筑与艺术学院", 5.39f, 1.92f, 3.015f, .56f);
        }

        private Renderer[] Finish(MeshRenderer envelope, MeshRenderer fittings)
        {
            // The FBX now owns the full lintel text, including the A/B suffix.
            batch.Flush("首层 · " + model);
            var close = entry.gameObject.AddComponent<LODGroup>();
            close.SetLODs(new[] { new LOD(.115f, entry.GetComponentsInChildren<Renderer>()) });
            close.RecalculateBounds();
            return new Renderer[] { envelope, fittings };
        }
    }
}
