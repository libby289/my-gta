using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusLakeLandmarks
    {
        // The three arches and the embankment share a profile with the physical deck.
        // Local model coordinates. Scale the collision and the render mesh together at the bridge root.
        private const float WestX = -144f, EastX = 54.6f, CenterZ = 0f;
        private const float HalfWidth = 2.1f;
        private const float CrownHeight = 4.1f, FootingY = -1.75f;
        private const float RailWidth = .36f, RailHeight = .84f;
        private const int ArchSegments = 25;

        // From OSM path 324985481, projected in the same frame as the lake.
        // The longitudinal model axis is X. A NE direction requires negative Unity yaw.
        internal static readonly Vector2 LibraryWest = new(-75.797f, -149.268f);
        internal static readonly Vector2 LibraryEast = new(-24.295f, -120.569f);
        internal static readonly Vector2 MainWest = new(-72.053f, -4.715f);
        internal static readonly Vector2 MainEast = new(-12.081f, -5.226f);
        internal static readonly (Vector2 start, Vector2 end, string name)[] Crossings =
        {
            (MainWest, MainEast, "白鹭桥 · OSM 324750796"),
            (LibraryWest, LibraryEast, "图书馆东桥 · OSM 324985481")
        };

        internal static bool Near(Vector3 p, Vector2 start, Vector2 end, float margin)
        {
            Vector2 at = CampusSitePlan.Plan(p);
            Vector2 axis = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(at - start, axis) / axis.sqrMagnitude);
            return (at - start - axis * t).sqrMagnitude < (HalfWidth + margin) * (HalfWidth + margin);
        }

        internal static void BuildBridges(CampusMaterials materials, Transform parent)
        {
            foreach (var (start, end, name) in Crossings)
            {
                Vector2 axis = end - start;
                BuildBridgeAt(materials, parent, name, CampusSitePlan.World((start + end) * .5f),
                    -Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg, axis.magnitude);
            }
        }

        private static void BuildBridgeAt(CampusMaterials materials, Transform parent, string name,
            Vector3 midpoint, float yaw, float span)
        {
            var root = CampusGeometry.Child(parent, name).transform;
            float scale = span / (EastX - WestX);
            var rotation = Quaternion.Euler(0, yaw, 0);
            root.localPosition = midpoint - rotation * new Vector3((WestX + EastX) * .5f * scale, 0, 0);
            root.localRotation = rotation;
            // A 3.608 m design crown, about 4.19 m above the water. Height is estimated.
            root.localScale = new Vector3(scale, .88f, 1f);
            var batch = new CampusMeshBatch(root);
            if (CampusRebuiltSite.TryPlace("WhiteEgretBridge", root, new Vector3(0f, 0f, CenterZ)))
                batch = null;

            Material masonry = materials.Solid("White Egret Bridge · river stone", "858C88", .24f);
            Material dressed = materials.Solid("White Egret Bridge · dressed arch stone", "66716E", .26f);
            Material paleStone = materials.Solid("White Egret Bridge · pale railing stone", "CACDC4", .23f);
            Material capStone = materials.Solid("White Egret Bridge · chamfered stone caps", "E0E0D2", .28f);
            var profile = new List<Vector2>(112) { new Vector2(WestX, FootingY) };
            float middle = (WestX + EastX) * .5f;
            AddArch(batch, dressed, profile, middle - 36.5f, 15.4f, 3.43f);
            AddArch(batch, dressed, profile, middle, 20.5f, 4.64f);
            AddArch(batch, dressed, profile, middle + 36.5f, 15.4f, 3.43f);
            ExtendFooting(profile, EastX);

            float nearZ = CenterZ - HalfWidth, farZ = CenterZ + HalfWidth;
            var sections = new Vector3[profile.Count * 10];
            var triangles = new List<int>((profile.Count - 1) * 60 + 48);
            for (int i = 0; i < profile.Count; i++)
            {
                float x = profile[i].x, deckY = DeckHeight(x), railY = deckY + RailHeight;
                int start = i * 10;
                // Trace the collision cross-section from the near footing, across the walk, to the far footing.
                sections[start] = new Vector3(x, profile[i].y, nearZ);
                sections[start + 1] = new Vector3(x, deckY, nearZ);
                sections[start + 2] = new Vector3(x, railY, nearZ);
                sections[start + 3] = new Vector3(x, railY, nearZ + RailWidth);
                sections[start + 4] = new Vector3(x, deckY, nearZ + RailWidth);
                sections[start + 5] = new Vector3(x, deckY, farZ - RailWidth);
                sections[start + 6] = new Vector3(x, railY, farZ - RailWidth);
                sections[start + 7] = new Vector3(x, railY, farZ);
                sections[start + 8] = new Vector3(x, deckY, farZ);
                sections[start + 9] = new Vector3(x, profile[i].y, farZ);

                if (i == 0) continue;
                int previous = start - 10;
                for (int edge = 0; edge < 10; edge++)
                {
                    int next = (edge + 1) % 10;
                    AddQuad(triangles, previous + edge, previous + next, start + next, start + edge);
                }

                if (batch != null)
                {
                    batch.Quad(masonry, sections[previous], sections[previous + 1], sections[start + 1], sections[start]);
                    batch.Quad(masonry, sections[previous + 8], sections[previous + 9], sections[start + 9], sections[start + 8]);
                    batch.Quad(dressed, sections[previous + 9], sections[previous], sections[start], sections[start + 9]);
                    batch.Quad(materials.Paving, sections[previous + 1], sections[previous + 8], sections[start + 8], sections[start + 1]);

                    AddParapet(batch, dressed, paleStone, capStone, sections[previous + 1], sections[start + 1], nearZ + RailWidth * .5f);
                    AddParapet(batch, dressed, paleStone, capStone, sections[previous + 8], sections[start + 8], farZ - RailWidth * .5f);
                }
            }

            int last = sections.Length - 10;
            batch?.Quad(masonry, sections[0], sections[9], sections[8], sections[1]);
            batch?.Quad(masonry, sections[last], sections[last + 1], sections[last + 8], sections[last + 9]);
            // Split the end caps at the rail bases to share edges with the deck.
            AddQuad(triangles, 0, 9, 8, 5);
            AddQuad(triangles, 0, 5, 4, 1);
            AddQuad(triangles, 1, 4, 3, 2);
            AddQuad(triangles, 5, 8, 7, 6);
            AddQuad(triangles, last, last + 5, last + 8, last + 9);
            AddQuad(triangles, last, last + 1, last + 4, last + 5);
            AddQuad(triangles, last + 1, last + 2, last + 3, last + 4);
            AddQuad(triangles, last + 5, last + 6, last + 7, last + 8);

            if (batch != null)
            {
                AddPosts(batch, materials, paleStone, capStone);
                AddLifesavingRing(batch, materials);
                batch.Flush("White Egret masonry");
            }

            // One static, non-convex shell keeps the ramp continuous and leaves the arches open.
            var mesh = new Mesh { name = "White Egret Bridge collision" };
            mesh.vertices = sections;
            mesh.SetTriangles(triangles, 0);
            CampusGeometry.Child(root, "White Egret Bridge collider").AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static float DeckHeight(float x)
        {
            float t = (x - WestX) / (EastX - WestX);
            return CrownHeight * .5f * (1f - Mathf.Cos(2f * Mathf.PI * t));
        }

        private static void ExtendFooting(List<Vector2> profile, float endX)
        {
            float startX = profile[profile.Count - 1].x;
            int segments = Mathf.CeilToInt((endX - startX) / 2f);
            for (int i = 1; i <= segments; i++)
                profile.Add(new Vector2(Mathf.Lerp(startX, endX, (float)i / segments), FootingY));
        }

        private static void AddArch(CampusMeshBatch batch, Material dressed, List<Vector2> profile,
            float centerX, float halfSpan, float rise)
        {
            ExtendFooting(profile, centerX - halfSpan);
            float radius = (halfSpan * halfSpan + rise * rise) / (2f * rise);
            float circleY = FootingY + rise - radius;
            float sweep = Mathf.Asin(halfSpan / radius);
            Vector2 ArcPoint(float angle, float r) => new Vector2(centerX + r * Mathf.Sin(angle), circleY + r * Mathf.Cos(angle));

            float angleA = -sweep;
            for (int i = 1; i <= ArchSegments; i++)
            {
                float angleB = Mathf.Lerp(-sweep, sweep, (float)i / ArchSegments);
                profile.Add(i == ArchSegments ? new Vector2(centerX + halfSpan, FootingY) : ArcPoint(angleB, radius));

                if (batch == null)
                {
                    angleA = angleB;
                    continue;
                }

                // Recess the radial joints between the raised voussoirs.
                float joint = .023f / radius;
                bool keystone = i == (ArchSegments + 1) / 2;
                float outer = radius + (keystone ? .56f : .44f);
                Vector2 innerA = ArcPoint(angleA + joint, radius), innerB = ArcPoint(angleB - joint, radius);
                Vector2 outerA = ArcPoint(angleA + joint, outer), outerB = ArcPoint(angleB - joint, outer);
                AddArchStone(batch, dressed, innerB, innerA, outerA, outerB, CenterZ - HalfWidth, -.065f);
                AddArchStone(batch, dressed, innerA, innerB, outerB, outerA, CenterZ + HalfWidth, .065f);
                angleA = angleB;
            }
        }

        private static void AddArchStone(CampusMeshBatch batch, Material stone, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            float wallZ, float projection)
        {
            float z = wallZ + projection;
            var frontA = new Vector3(a.x, a.y, z);
            var frontB = new Vector3(b.x, b.y, z);
            var frontC = new Vector3(c.x, c.y, z);
            var frontD = new Vector3(d.x, d.y, z);
            Vector3 inset = Vector3.back * projection;
            batch.Quad(stone, frontA, frontB, frontC, frontD);
            batch.Quad(stone, frontB, frontA, frontA + inset, frontB + inset);
            batch.Quad(stone, frontC, frontB, frontB + inset, frontC + inset);
            batch.Quad(stone, frontD, frontC, frontC + inset, frontD + inset);
            batch.Quad(stone, frontA, frontD, frontD + inset, frontA + inset);
        }

        private static void AddParapet(CampusMeshBatch batch, Material baseStone, Material paleStone, Material capStone,
            Vector3 start, Vector3 end, float z)
        {
            AddBand(batch, baseStone, start, end, z, RailWidth, -.13f, .09f);
            AddBand(batch, paleStone, start, end, z, .27f, .09f, .55f);
            AddBand(batch, capStone, start, end, z, RailWidth, .72f, RailHeight);
        }

        private static void AddBand(CampusMeshBatch batch, Material stone, Vector3 start, Vector3 end,
            float z, float width, float bottom, float top)
        {
            float near = z - width * .5f, far = z + width * .5f;
            Vector3 Point(Vector3 at, float height, float edge) => new Vector3(at.x, at.y + height, edge);
            Vector3 a = Point(start, bottom, near), b = Point(end, bottom, near);
            Vector3 c = Point(end, top, near), d = Point(start, top, near);
            Vector3 e = Point(start, bottom, far), f = Point(end, bottom, far);
            Vector3 g = Point(end, top, far), h = Point(start, top, far);
            batch.Quad(stone, a, d, c, b);
            batch.Quad(stone, e, f, g, h);
            batch.Quad(stone, d, h, g, c);
            batch.Quad(stone, a, b, f, e);
            if (start.x == WestX) batch.Quad(stone, a, e, h, d);
            if (end.x == EastX) batch.Quad(stone, f, b, c, g);
        }

        private static void AddPosts(CampusMeshBatch batch, CampusMaterials materials, Material paleStone, Material capStone)
        {
            const int bays = 64;
            for (int i = 0; i <= bays; i++)
            {
                float x = Mathf.Lerp(WestX + .25f, EastX - .25f, (float)i / bays);
                for (int side = -1; side <= 1; side += 2)
                {
                    var foot = new Vector3(x, DeckHeight(x), CenterZ + side * (HalfWidth - RailWidth * .5f));
                    batch.Box(capStone, foot + Vector3.up * .12f, new Vector3(.48f, .24f, .43f));
                    batch.Box(paleStone, foot + Vector3.up * .50f, new Vector3(.32f, .77f, .39f));
                    batch.Box(capStone, foot + Vector3.up * .89f, new Vector3(.45f, .14f, .44f));
                    batch.Rod(paleStone, foot + Vector3.up * .96f, foot + Vector3.up * 1.04f, .19f, .14f, 8);

                    if (i % 8 == 4)
                    {
                        // Emissive glass carries the warm color without adding real-time lights.
                        batch.Rod(capStone, foot + Vector3.up, foot + Vector3.up * 2.25f, .048f, .037f, 8);
                        batch.Box(materials.DarkTrim, foot + Vector3.up * 2.24f, new Vector3(.23f, .075f, .23f));
                        batch.Rod(materials.Lamp, foot + Vector3.up * 2.28f, foot + Vector3.up * 2.60f, .105f, .151f, 6);
                        batch.Box(materials.DarkTrim, foot + Vector3.up * 2.61f, new Vector3(.35f, .073f, .35f));
                    }
                }
            }
        }

        private static void AddLifesavingRing(CampusMeshBatch batch, CampusMaterials materials)
        {
            const float x = (WestX + EastX) * .5f + .9f;
            var center = new Vector3(x, DeckHeight(x) + .53f, CenterZ - HalfWidth - .07f);
            Material orange = materials.Solid("White Egret Bridge · rescue float", "EA5B31", .42f);
            for (int i = 0; i < 24; ++i)
            {
                Vector3 Rim(int segment)
                {
                    float phase = 2f * Mathf.PI * segment / 24;
                    return center + new Vector3(Mathf.Cos(phase), Mathf.Sin(phase), 0) * .27f;
                }
                batch.Rod(i % 6 == 0 ? materials.White : orange, Rim(i), Rim(i + 1), .065f, .065f, 7);
            }
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }
}
