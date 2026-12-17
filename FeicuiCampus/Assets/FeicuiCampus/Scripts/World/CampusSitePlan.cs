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

    // Local tangent plane from 117.19785 E, 31.77148 N. One Unity unit = one metre.
    internal static class CampusSitePlan
    {
        internal static readonly Vector2[] Boundary = CampusOsmShoreline.Boundary;
        internal static readonly Vector2[] LakeOutline = CampusOsmShoreline.Outer;
        internal static readonly Vector2[] LakeIsland = CampusOsmShoreline.Island;
        internal const float ShoreTrailWidth = 3.3f;
        internal static readonly Vector2[] ShoreTrail = CampusOsmShoreline.Promenade;
        internal static readonly Rect LakeBounds = Bounds(LakeOutline);
        private static readonly Rect IslandBounds = Bounds(LakeIsland);

        internal static readonly Vector3 Gate = At(171.5f, 580.8f);
        internal static readonly CampusGate[] Gates =
        {
            new CampusGate("北门", Gate, 180, 51),
            new CampusGate("北侧门", At(35, 599.5f), 180, 7.2f),
            new CampusGate("西门", At(-590, -2), 90, 7.2f),
            new CampusGate("东门", At(473, 20), -90, 8.8f),
            new CampusGate("南门", At(137, -413), -52, 18f)
        };
        internal static readonly Vector2[] SportFields = { new(284, 488), new(513, 488) };
        internal static readonly Vector2 SportFieldSize = new(102, 165);
        internal static readonly Vector2 CourtsCenter = new(404, 430);
        internal static readonly Vector2 CourtsSize = new(100, 90);
        internal static readonly Vector3 TeachingCourt = At(169, -6);
        internal const float TeachingCourtRadius = 15.5f;
        internal static readonly CampusRoute[] Routes = CampusOsmShoreline.Routes;
        internal static readonly CampusRoute[] CityRoutes = CampusOsmShoreline.CityRoutes;

        internal static Vector3 At(float east, float north, float height = 0) => new Vector3(east, height, north);
        internal static Vector3 At(Vector3 point) => At(point.x, point.z, point.y);
        internal static Vector3 World(Vector2 position, float height = 0) => new Vector3(position.x, height, position.y);
        internal static Vector2 Plan(Vector3 position) => new Vector2(position.x, position.z);
        internal static bool ContainsCampus(Vector3 position) => Contains(Boundary, Plan(position));

        internal static float LakeDistance(Vector3 position)
        {
            Vector2 point = Plan(position);
            if (CampusJadeLake.WithinInfluence(point)) return CampusJadeLake.SignedDistance(point);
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
            foreach (var route in CityRoutes)
                if (NearPolyline(route.Points, point, route.Width * .5f + 2.2f + margin, false)) return true;
            if (!pavedOnly && NearStation(point, margin)) return true;
            if (!pavedOnly)
                foreach (var square in CampusOsmShoreline.PedestrianSquares)
                {
                    if (!Contains(square, point) && !NearPolyline(square, point, margin, true)) continue;
                    foreach (var bed in CampusOsmShoreline.PedestrianBeds)
                        if (Contains(bed, point) && !NearPolyline(bed, point, margin, true)) return false;
                    return true;
                }
            return !pavedOnly && NearPolyline(ShoreTrail, point, ShoreTrailWidth * .5f + margin, true);
        }

        internal static string RoadName(Vector3 world)
        {
            Vector2 point = Plan(world);
            for (int i = 0; i < CityRoutes.Length; ++i)
            {
                var route = CityRoutes[i];
                if (NearPolyline(route.Points, point, route.Width * .5f + 3.2f, false))
                    return CampusOsmShoreline.CityNames[i];
            }
            return null;
        }

        internal static bool NearStation(Vector2 point, float margin)
        {
            if (point.x < 85 - margin || point.x > 275 + margin || point.y < -575 - margin || point.y > -355 + margin)
                return false;
            foreach (var path in CampusOsmShoreline.MetroWalks)
                if (NearPolyline(path.Points, point, path.Width * .5f + margin, false)) return true;
            return false;
        }

        internal static bool InSportsGround(Vector3 position, float margin)
        {
            Vector2 point = Plan(position);
            foreach (Vector2 center in SportFields)
                if (WithinRectangle(point, center, SportFieldSize, margin)) return true;
            return CampusAquatics.Contains(position, margin)
                || WithinRectangle(point, CourtsCenter, CourtsSize, margin)
                || WithinRectangle(point, new Vector2(-476, 90), new Vector2(74, 112), margin)
                || WithinRectangle(point, new Vector2(-483, 171), new Vector2(84, 33), margin);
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
    }
}
