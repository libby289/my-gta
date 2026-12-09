using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusPlaza
    {
        internal static readonly Vector3 Center = CampusSitePlan.At(-10, 118.3f);
        internal const float FootprintScale = 1.85f;
        private const float StageHeight = .075f, StageRadius = 10.6f;
        private const float StairRise = .152f, StairTread = .91f;
        private const int StairCount = 6;

        internal static bool Contains(Vector3 p, float margin = 0f)
        {
            Vector3 offset = (p - Center) / FootprintScale;
            margin /= FootprintScale;
            return Mathf.Abs(offset.x) < 20.4f + margin && offset.z > -StageRadius - margin && offset.z < 21.0f + margin;
        }

        internal static void Build(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Dongfeng Plaza · lakeside amphitheatre").transform;
            root.localPosition = Center;
            root.localScale = new Vector3(FootprintScale, 1, FootprintScale);
            bool hasModel = CampusRebuiltSite.TryPlace("DongfengPlaza", root, Vector3.zero);
            CampusMeshBatch batch = hasModel ? null : new CampusMeshBatch(root);
            var groundVertices = new List<Vector3>();
            var groundTriangles = new List<int>();
            Material plazaPaving = m.Solid("Plaza · ivory granite paving", "D4CBC0", .28f);
            Material promenade = m.Solid("Plaza · light grey promenade", "B5B5AF", .26f);
            Material rose = m.Solid("Plaza · rose granite inlay", "B37F78", .26f);
            Material edge = m.Solid("Plaza · pale rose risers", "C49C8B", .25f);
            Material sail = m.Solid("Plaza · ivory tensioned fabric", "F8F0DA", .29f);
            Material steel = m.Solid("Plaza · powder-coated mast", "DAE0D9", .43f, .12f);

            const int sectors = 96;
            for (int i = 0; i < sectors; i++)
            {
                float a = i * 360f / sectors, b = (i + 1) * 360f / sectors;
                var center = Vector3.up * StageHeight;
                var aEdge = Polar(StageRadius, StageHeight, a);
                var bEdge = Polar(StageRadius, StageHeight, b);
                batch?.Triangle(plazaPaving, center, bEdge, aEdge);
                ColliderTri(center, bEdge, aEdge);
                Ring(rose, StageRadius - .23f, StageRadius, StageHeight + .011f, a, b);
                for (int band = 1; band <= 3; band++)
                {
                    float radius = band * 2.58f;
                    Ring(rose, radius - .12f, radius + .12f, StageHeight + .012f, a, b);
                }
                if (i % 8 == 0)
                    batch?.Strip(rose, Polar(2.48f, 0, a), Polar(StageRadius - .1f, 0, a), .16f, StageHeight + .014f);
                batch?.Quad(edge, Polar(StageRadius, -.77f, a), aEdge, bEdge, Polar(StageRadius, -.77f, b));
            }

            // The outer promenade rises before the stepped seating descends to the open stage.
            const int seatingSegments = 48;
            for (int i = 0; i < seatingSegments; i++)
            {
                float a = 5f + 170f * i / seatingSegments;
                float b = 5f + 170f * (i + 1) / seatingSegments;
                float tA = EndTaper(a), tB = EndTaper(b);
                for (int step = 0; step < StairCount; step++)
                {
                    float inner = StageRadius + step * StairTread;
                    float stepA = StageHeight + (step + 1) * StairRise * tA;
                    float stepB = StageHeight + (step + 1) * StairRise * tB;
                    Surface(plazaPaving, Polar(inner, stepA, a), Polar(inner, stepB, b),
                        Polar(inner + StairTread, stepB, b), Polar(inner + StairTread, stepA, a));
                    if (tA + tB > .001f)
                        Surface(edge, Polar(inner, StageHeight + step * StairRise * tA, a),
                            Polar(inner, StageHeight + step * StairRise * tB, b), Polar(inner, stepB, b), Polar(inner, stepA, a));
                    batch?.Quad(rose, Polar(inner + .01f, stepA + .011f, a), Polar(inner + .01f, stepB + .011f, b),
                        Polar(inner + .097f, stepB + .011f, b), Polar(inner + .097f, stepA + .011f, a));
                }
                float rim = StageRadius + StairCount * StairTread;
                float yA = StageHeight + StairCount * StairRise * tA, yB = StageHeight + StairCount * StairRise * tB;
                Surface(plazaPaving, Polar(rim, yA, a), Polar(rim, yB, b), Polar(rim + 1.14f, yB, b), Polar(rim + 1.14f, yA, a));
                Surface(promenade, Polar(rim + 1.14f, yA, a), Polar(rim + 1.14f, yB, b),
                    Polar(rim + 4.62f, StageHeight, b), Polar(rim + 4.62f, StageHeight, a));
            }

            Vector3 left = Mast(new Vector3(-15.2f, .56f, 6.1f), new Vector3(-13.8f, 7.8f, 5.42f));
            Vector3 leftCrown = Mast(new Vector3(-5.3f, .96f, 15.0f), new Vector3(-6.3f, 8.72f, 13.6f));
            Vector3 rightCrown = Mast(new Vector3(4.7f, .96f, 15.25f), new Vector3(5.65f, 9.32f, 12.9f));
            Vector3 right = Mast(new Vector3(15.15f, .65f, 6.15f), new Vector3(13.9f, 10.12f, 4.91f));
            Vector3 leftLow = Stay(new Vector3(-12.1f, .37f, 15.7f), 3.0f);
            Vector3 rightLow = Stay(new Vector3(11.0f, .49f, 15.55f), 2.9f);
            Vector3 centerLow = Stay(new Vector3(-1.85f, .37f, 19.1f), 2.55f);
            Sail(left, leftCrown, leftLow, .68f);
            Sail(leftCrown, rightCrown, centerLow, .91f);
            Sail(rightCrown, right, rightLow, .83f);
            Cable(left, new Vector3(-19.46f, .17f, 8.5f));
            Cable(leftCrown, new Vector3(-9.0f, .18f, 20.25f));
            Cable(rightCrown, new Vector3(8.0f, .18f, 21.0f));
            Cable(right, new Vector3(19.5f, .18f, 9.1f));

            var plaque = new Vector3(2.85f, .35f, 20.75f);
            batch?.Box(edge, plaque, new Vector3(3.3f, .52f, .66f));
            batch?.Box(rose, plaque + Vector3.up * .275f, new Vector3(3.52f, .085f, .77f));
            CampusArchitecture.Sign(root, "Dongfeng Plaza inscription", "东 风 广 场", plaque + new Vector3(0, .065f, .346f),
                .45f, CampusMaterials.Paint("FFF1CC"), 180, chinese: true);

            batch?.Flush("Dongfeng Plaza · stone rings, seating and membrane sails");
            var collisionMesh = new Mesh { name = "Dongfeng Plaza walkable surface" };
            collisionMesh.SetVertices(groundVertices);
            collisionMesh.SetTriangles(groundTriangles, 0);
            CampusGeometry.Child(root, "Dongfeng Plaza deck and steps").AddComponent<MeshCollider>().sharedMesh = collisionMesh;

            Vector3 Mast(Vector3 bottom, Vector3 cap)
            {
                batch?.Box(m.Curbs, bottom, new Vector3(.72f, .32f, .72f));
                CampusGeometry.Collider(root, "Canopy mast", (bottom + cap) * .5f, new Vector3(.57f, cap.y - bottom.y, .58f));
                for (int i = 0; i < 3; i++)
                {
                    Vector3 foot = Polar(.28f, 0, i * 120f);
                    Vector3 tip = foot * .38f;
                    batch?.Rod(steel, bottom + foot, cap + tip, .048f, .030f, 8);
                    for (int r = 1; r < 15; r++)
                    {
                        float y = (float)r / 15;
                        Vector3 at = Vector3.Lerp(bottom + foot, cap + tip, y);
                        Vector3 otherFoot = Polar(.28f, 0, (i + 1) * 120f);
                        Vector3 other = Vector3.Lerp(bottom + otherFoot, cap + otherFoot * .38f, y);
                        batch?.Beam(steel, at, other, .035f, .031f);
                    }
                }
                batch?.Rod(steel, cap + Vector3.down * .13f, cap + Vector3.up * .10f, .16f, .095f, 10);
                return cap;
            }

            Vector3 Stay(Vector3 foot, float height)
            {
                Vector3 tip = foot + Vector3.up * height;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 leg = Polar(.44f, 0, i * 120f);
                    batch?.Rod(steel, foot + leg, tip, .033f, .025f, 7);
                }
                CampusGeometry.Collider(root, "Canopy stay", foot + Vector3.up * height * .5f, new Vector3(.55f, height, .55f));
                return tip;
            }

            void Sail(Vector3 a, Vector3 b, Vector3 c, float sag)
            {
                if (batch == null) return;
                const int splits = 15;
                var centroid = (a + b + c) / 3f;
                Vector3 Point(int i, int j)
                {
                    float u = (float)i / splits, v = (float)j / splits, w = 1f - u - v;
                    float curvature = u * v + v * w + u * w;
                    return Vector3.Lerp(a * w + b * u + c * v, centroid, .76f * curvature) - Vector3.up * (3f * sag * curvature);
                }
                void Membrane(Vector3 p, Vector3 q, Vector3 r)
                {
                    batch?.Triangle(sail, p, q, r);
                    batch?.Triangle(sail, r, q, p);
                }
                for (int i = 0; i < splits; i++)
                    for (int j = 0; j < splits - i; j++)
                    {
                        Membrane(Point(i, j), Point(i + 1, j), Point(i, j + 1));
                        if (i + j < splits - 1) Membrane(Point(i + 1, j), Point(i + 1, j + 1), Point(i, j + 1));
                    }
                for (int i = 0; i < splits; i++)
                {
                    batch?.Beam(steel, Point(i, 0), Point(i + 1, 0), .041f, .036f);
                    batch?.Beam(steel, Point(0, i), Point(0, i + 1), .041f, .036f);
                    batch?.Beam(steel, Point(i, splits - i), Point(i + 1, splits - i - 1), .041f, .036f);
                }
            }

            void Cable(Vector3 mast, Vector3 foot)
            {
                batch?.Box(m.Curbs, foot, new Vector3(.44f, .23f, .44f));
                batch?.Beam(steel, mast, foot + Vector3.up * .13f, .024f, .021f);
            }

            void Ring(Material material, float inner, float outer, float y, float start, float end)
            {
                batch?.Quad(material, Polar(inner, y, start), Polar(inner, y, end),
                    Polar(outer, y, end), Polar(outer, y, start));
            }

            void Surface(Material material, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
            {
                batch?.Quad(material, v0, v1, v2, v3);
                ColliderTri(v0, v1, v2);
                ColliderTri(v0, v2, v3);
            }

            void ColliderTri(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < .000001f) return;
                int offset = groundVertices.Count;
                groundVertices.Add(a); groundVertices.Add(b); groundVertices.Add(c);
                groundTriangles.Add(offset); groundTriangles.Add(offset + 1); groundTriangles.Add(offset + 2);
            }
        }

        private static Vector3 Polar(float radius, float height, float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(radius * Mathf.Cos(angle), height, radius * Mathf.Sin(angle));
        }

        private static float EndTaper(float degrees) => Mathf.Clamp01(Mathf.Min(degrees - 5f, 175f - degrees) / 15f);
    }
}
