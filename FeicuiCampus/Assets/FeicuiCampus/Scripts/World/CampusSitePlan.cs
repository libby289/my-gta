using UnityEngine;

namespace FeicuiCampus
{
    internal readonly struct CampusRoute
    {
        internal readonly Vector2[] Points;
        internal readonly float Width;
        internal readonly bool Paved;

        internal CampusRoute(float width, bool paved, params Vector2[] points)
        {
            Width = width;
            Paved = paved;
            Points = points;
        }
    }

    internal readonly struct CampusGate
    {
        internal readonly string Name;
        internal readonly Vector3 Position;
        internal readonly float Yaw, ClearWidth;

        internal CampusGate(string name, Vector3 position, float yaw, float clearWidth)
        {
            Name = name;
            Position = position;
            Yaw = yaw;
            ClearWidth = clearWidth;
        }
    }

    // North is +Z. All positions are authored in game space from broad public views.
    // The site boundary, shoreline, and circulation are shared by the scene and HUD.
    internal static class CampusSitePlan
    {
        // Best-fit scale from the north-up Baidu view. Local modelling units are metres.
        internal const float Scale = 3f;
        internal static readonly Vector2[] Boundary = RoundLoop(1,
            P(-183, 77), P(-169, 131), P(-129, 157), P(-74, 175), P(-21, 190),
            P(38, 202), P(104, 197), P(191, 193), P(195, 141), P(190, 83),
            P(181, 32), P(163, -25), P(140, -71), P(100, -119), P(45, -155),
            P(-11, -185), P(-53, -202), P(-79, -157), P(-111, -126),
            P(-142, -91), P(-167, -56), P(-188, -16), P(-196, 27));

        internal static readonly Vector2[] LakeOutline = RoundLoop(2,
            P(-37, 98), P(-29, 108), P(-16, 114), P(-4, 113), P(9, 108),
            P(17, 98), P(18, 86), P(15, 72), P(12, 60), P(10, 46),
            P(12, 33), P(13, 22), P(11, 12), P(12, 1), P(17, -12),
            P(20, -21), P(27, -33), P(29, -50), P(31, -65), P(36, -78),
            P(39, -93), P(36, -110), P(30, -122), P(20, -132), P(9, -134),
            P(2, -127), P(-2, -115), P(-4, -104), P(-12, -92), P(-18, -76),
            P(-19, -63), P(-15, -49), P(-11, -39), P(-11, -28), P(-17, -16),
            P(-21, -5), P(-20, 7), P(-24, 18), P(-27, 31), P(-34, 43),
            P(-40, 53), P(-46, 65), P(-47, 78), P(-43, 90));

        internal static readonly Vector2[] LakeIsland = RoundLoop(2,
            P(5, -92), P(11, -87), P(18, -92), P(22, -104), P(17, -119), P(9, -113), P(6, -103));

        internal const float ShoreTrailWidth = 4.0f;
        internal static readonly Vector2[] ShoreTrail = OffsetClockwiseLoop(LakeOutline, 8.3f);
        internal static readonly Vector2[] LakeEdge = OffsetClockwiseLoop(LakeOutline, 1.6f);
        internal static readonly Rect LakeBounds = Bounds(LakeOutline);
        private static readonly Rect IslandBounds = Bounds(LakeIsland);

        internal static readonly Vector3 Gate = BoundaryPoint(49, 200.5f);
        internal static readonly CampusGate[] Gates =
        {
            new CampusGate("北门", Gate, 180, 14),
            new CampusGate("北侧门", BoundaryPoint(-151, 142.5f), 147, 7.2f),
            new CampusGate("西门", BoundaryPoint(-192.4f, 8), 90, 7.2f),
            new CampusGate("东门", BoundaryPoint(178.9f, 25), -103, 8.8f),
            new CampusGate("东南门", BoundaryPoint(91.5f, -124.7f), -52, 8.2f)
        };
        internal static readonly Vector2[] SportFields = { P(112, 153), P(158, 153) };
        internal static readonly Vector2 SportFieldSize = new Vector2(102, 165);
        internal static readonly Vector2 CourtsCenter = P(136.5f, 152);
        internal static readonly Vector2 CourtsSize = new Vector2(29, 101);
        internal static readonly Vector3 TeachingCourt = At(119, -7.8f);
        internal const float TeachingCourtRadius = 16.5f;

        internal static readonly CampusRoute[] Routes =
        {
            new CampusRoute(10.8f, true, P(49, 215), P(49, 153), P(57, 118), P(64, 82),
                P(66, 45), P(65, 0), P(59, -35), P(52, -67), P(46, -96), P(39, -122)),
            new CampusRoute(9.2f, true, P(-139, 0), P(126, 0)),
            new CampusRoute(7.1f, true, P(-139, 0), P(-145, 30), P(-143, 64), P(-116, 99),
                P(-88, 111), P(-75, 132), P(-44, 151), P(-13, 160), P(49, 160)),
            new CampusRoute(6.8f, true, P(58, 113), P(82, 119), P(137, 119), P(174, 119)),
            new CampusRoute(6.6f, true, P(65, 82), P(83, 86), P(128, 89), P(171, 84), P(169, 64),
                P(165, 19), P(158, 2)),
            new CampusRoute(4.7f, false, P(-139, 0), P(-120, -22), P(-104, -48), P(-100, -78),
                P(-80, -112), P(-61, -131), P(-33, -148), P(1, -150), P(39, -122)),
            new CampusRoute(3.6f, false, P(-47.4f, -68), P(-42, -67), P(-33, -56), P(-31, -35), P(-36, -17), P(-43, 0)),
            new CampusRoute(3.4f, false, P(-44, 151), P(-29, 143), P(-13, 142), P(12, 143), P(29, 147), P(49, 153)),
            new CampusRoute(3.3f, false, P(-75, 132), P(-88, 122), P(-108, 121), P(-114, 118), P(-116, 106), P(-136, 106), P(-158, 105), P(-176, 84), P(-168, 64)),
            new CampusRoute(3.5f, false, P(-75, 132), P(-79, 123), P(-76, 112), P(-66, 105), P(-60, 81), P(-58, 57), P(-51, 51)),
            new CampusRoute(3.4f, false, P(20.8f, 56), P(37, 58), P(64, 62)),
            new CampusRoute(3.3f, false, P(66, 44), P(87, 47), P(122, 47)),
            new CampusRoute(3.6f, false, P(63, -14), P(84, -13), P(119, -11), P(148, -5)),
            new CampusRoute(3.0f, false, P(51, -68), P(68, -65), P(94, -65), P(116, -59)),
            new CampusRoute(3.2f, false, P(80, 118), P(80, 160), P(92, 185), P(136, 187), P(174, 179)),
            new CampusRoute(9.0f, true, P(-158, 147), P(-151, 142.5f), P(-150, 126), P(-149, 113), P(-141, 105), P(-125, 105), P(-116, 99)),
            new CampusRoute(5.8f, false, P(-201, 8), P(-192.4f, 8), P(-170, 5), P(-139, 0)),
            new CampusRoute(7.8f, true, P(190, 23), P(178.9f, 25), P(170, 29), P(161, 31)),
            new CampusRoute(6.4f, true, P(101, -133), P(91.5f, -124.7f), P(77, -112), P(63, -106), P(42, -105)),
            new CampusRoute(6.1f, true, P(-116, 98), P(-114, 109), P(-107, 116), P(-94, 116), P(-81, 127), P(-75, 132), P(-30, 133), P(8, 144), P(38, 153)),
            new CampusRoute(5.0f, false, P(66, 31), P(83, 31.5f), P(119, 31.5f), P(119, 14), P(119, -46), P(109, -67)),
            new CampusRoute(4.8f, false, P(67, -40), P(87, -41), P(105, -43), P(119, -46), P(148, -43)),
            new CampusRoute(4.8f, false, P(63, 5), P(89, 6), P(117, 7), P(149, 6)),
            new CampusRoute(3.6f, false, P(-44, -68), P(-26, -70)),
            new CampusRoute(3.8f, false, P(-52, 56), P(-43, 56)),
            new CampusRoute(3.5f, false, P(-9, 143), P(-10, 135), P(-10, 127)),
            new CampusRoute(4.0f, false, P(161, 31), P(149, 31.5f), P(119, 31.5f))
        };

        internal static Vector3 At(float east, float north, float height = 0) => new Vector3(east * Scale, height, north * Scale);
        internal static Vector3 At(Vector3 point) => At(point.x, point.z, point.y);
        internal static Vector3 World(Vector2 position, float height = 0) => new Vector3(position.x, height, position.y);
        internal static Vector2 Plan(Vector3 position) => new Vector2(position.x, position.z);
        internal static bool ContainsCampus(Vector3 position) => Contains(Boundary, Plan(position));

        internal static float LakeDistance(Vector3 position)
        {
            Vector2 point = Plan(position);
            float dx = Mathf.Max(Mathf.Max(LakeBounds.xMin - point.x, point.x - LakeBounds.xMax), 0f);
            float dz = Mathf.Max(Mathf.Max(LakeBounds.yMin - point.y, point.y - LakeBounds.yMax), 0f);
            if (dx > 18f || dz > 18f) return Mathf.Sqrt(dx * dx + dz * dz);
            float shore = SignedDistance(LakeOutline, point);
            if (shore < 0f && IslandBounds.Contains(point))
                return Mathf.Max(shore, -SignedDistance(LakeIsland, point));
            return shore;
        }

        internal static float GroundHeight(float shoreDistance)
        {
            if (shoreDistance >= 3.25f) return 0;
            if (shoreDistance >= 0) return Mathf.SmoothStep(CampusLayout.WaterHeight, 0, shoreDistance / 3.25f);
            return Mathf.SmoothStep(CampusLayout.WaterHeight, -1.82f, -shoreDistance / 5.4f);
        }

        internal static bool OnRoute(Vector3 world, float margin, bool pavedOnly)
        {
            Vector2 point = Plan(world);
            foreach (CampusRoute route in Routes)
            {
                if (pavedOnly && !route.Paved) continue;
                float clearance = route.Width * .5f + (route.Paved ? 1.95f : 0f) + margin;
                if (NearPolyline(route.Points, point, clearance, false)) return true;
            }
            return !pavedOnly && NearPolyline(ShoreTrail, point, ShoreTrailWidth * .5f + margin, true);
        }

        internal static bool InSportsGround(Vector3 position, float margin)
        {
            Vector2 point = Plan(position);
            foreach (Vector2 center in SportFields)
                if (WithinRectangle(point, center, SportFieldSize, margin)) return true;
            return WithinRectangle(point, CourtsCenter, CourtsSize, margin);
        }

        private static bool WithinRectangle(Vector2 point, Vector2 center, Vector2 size, float margin) =>
            Mathf.Abs(point.x - center.x) <= size.x * .5f + margin && Mathf.Abs(point.y - center.y) <= size.y * .5f + margin;

        private static bool NearPolyline(Vector2[] points, Vector2 point, float distance, bool loop)
        {
            int count = loop ? points.Length : points.Length - 1;
            for (int i = 0; i < count; ++i)
                if (SegmentSquaredDistance(point, points[i], points[(i + 1) % points.Length]) < distance * distance) return true;
            return false;
        }

        private static float SignedDistance(Vector2[] points, Vector2 point)
        {
            float nearest = float.PositiveInfinity;
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[j], b = points[i];
                nearest = Mathf.Min(nearest, SegmentSquaredDistance(point, a, b));
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return Mathf.Sqrt(nearest) * (inside ? -1f : 1f);
        }

        internal static bool Contains(Vector2[] points, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[j], b = points[i];
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static float SegmentSquaredDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 v = b - a;
            float fraction = Mathf.Clamp01(Vector2.Dot(p - a, v) / Mathf.Max(v.sqrMagnitude, .000001f));
            return (p - a - v * fraction).sqrMagnitude;
        }

        private static Rect Bounds(Vector2[] points)
        {
            Vector2 min = points[0], max = min;
            foreach (var point in points)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Vector2[] RoundLoop(int iterations, params Vector2[] source)
        {
            for (int step = 0; step < iterations; ++step)
            {
                var next = new Vector2[source.Length * 2];
                for (int i = 0; i < source.Length; ++i)
                {
                    Vector2 a = source[i], b = source[(i + 1) % source.Length];
                    next[i * 2] = Vector2.Lerp(a, b, .24f);
                    next[i * 2 + 1] = Vector2.Lerp(a, b, .76f);
                }
                source = next;
            }
            return source;
        }

        private static Vector2[] OffsetClockwiseLoop(Vector2[] loop, float distance)
        {
            var result = new Vector2[loop.Length];
            for (int i = 0; i < loop.Length; ++i)
            {
                Vector2 tangent = (loop[(i + 1) % loop.Length] - loop[(i + loop.Length - 1) % loop.Length]).normalized;
                result[i] = loop[i] + new Vector2(-tangent.y, tangent.x) * distance;
            }
            return result;
        }

        private static Vector3 BoundaryPoint(float east, float north)
        {
            Vector2 target = P(east, north), nearest = target;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < Boundary.Length; i++)
            {
                Vector2 start = Boundary[i], end = Boundary[(i + 1) % Boundary.Length];
                Vector2 segment = end - start;
                float alpha = Mathf.Clamp01(Vector2.Dot(target - start, segment) / segment.sqrMagnitude);
                Vector2 point = start + segment * alpha;
                float squared = (point - target).sqrMagnitude;
                if (squared >= distance) continue;
                distance = squared;
                nearest = point;
            }
            return World(nearest);
        }

        private static Vector2 P(float east, float north) => new Vector2(east * Scale, north * Scale);
    }
}
