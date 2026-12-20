using System;
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusHudMap
    {
        internal static readonly Vector2 Size = new(264, 256);

        private const float Inset = 12f;
        private const int Supersample = 6;
        internal static readonly float Scale = Mathf.Min(
            (Size.x - 2f * Inset) / (2f * CampusLayout.HalfWidth),
            (Size.y - 2f * Inset) / (2f * CampusLayout.HalfDepth));

        private static readonly Color32 Outside = new(15, 29, 41, 255);
        private static readonly Color32 Land = new(30, 53, 58, 255);
        private static readonly Color32 BoundaryEdge = new(94, 137, 126, 255);
        private static readonly Color32 Shoreline = new(91, 153, 151, 255);
        private static readonly Color32 Water = new(36, 81, 107, 255);
        private static readonly Color32 Island = new(54, 83, 73, 255);
        private static readonly Color32 CityRoad = new(63, 86, 103, 255);
        private static readonly Color32 Metro = new(113, 206, 244, 255);
        private static readonly Color32 PavedRoad = new(99, 122, 123, 255);
        private static readonly Color32 Footpath = new(68, 97, 94, 255);
        private static readonly Color32 ShorePath = new(119, 151, 123, 255);
        private static readonly Color32 Field = new(51, 88, 74, 255);
        private static readonly Color32 FieldLine = new(96, 133, 113, 255);
        private static readonly Color32 FeatureEdge = new(18, 31, 40, 255);
        private static readonly Color32 Roof = new(97, 128, 130, 255);
        private static readonly Color32 Residence = new(75, 104, 119, 255);
        private static readonly Color32 Bridge = new(174, 134, 86, 255);
        private static readonly Color32 ClosedGate = new(246, 163, 99, 255);
        private static readonly Color32 Gate = new(140, 193, 172, 255);
        private static readonly Color32 Plaza = new(192, 171, 142, 255);

        // Map coordinates are centered on the world origin, with +X right and +Z up.
        internal static Vector2 Project(Vector3 point) => Project(new Vector2(point.x, point.z));
        internal static Vector2 Project(Vector2 point) => point * Scale;

        internal static Texture2D Draw()
        {
            int width = Mathf.RoundToInt(Size.x * Supersample);
            int height = Mathf.RoundToInt(Size.y * Supersample);
            Vector2 halfSize = Size * .5f;
            var pixels = new Color32[width * height];
            Array.Fill(pixels, Outside);

            Vector2[] boundary = ProjectPoints(CampusSitePlan.Boundary);
            Vector2[] lake = ProjectPoints(CampusSitePlan.LakeOutline);
            Vector2[] island = ProjectPoints(CampusSitePlan.LakeIsland);
            var jade = ProjectPoints(CampusJadeLake.Outer);
            Polygon(boundary, Land);
            Polygon(jade, Water);
            Polygon(ProjectPoints(CampusJadeLake.Island), Island);
            Polyline(jade, 1f, Shoreline, closed: true);
            foreach (var square in CampusOsmShoreline.PedestrianSquares) Polygon(ProjectPoints(square), Footpath);
            foreach (var bed in CampusOsmShoreline.PedestrianBeds) Polygon(ProjectPoints(bed), Land);
            foreach (var avenue in CampusSitePlan.CityRoutes)
                Polyline(ProjectPoints(avenue.Points), Mathf.Max(1.1f, avenue.Width * Scale), CityRoad);

            Vector2 fieldSize = CampusSitePlan.SportFieldSize * Scale;
            foreach (Vector2 field in CampusSitePlan.SportFields)
            {
                Vector2 center = Project(field);
                Rectangle(center, fieldSize + Vector2.one * 1.4f, 0, FieldLine);
                Rectangle(center, fieldSize, 0, Field);
                Vector2 halfMidline = fieldSize.x >= fieldSize.y
                    ? Vector2.up * (fieldSize.y * .5f)
                    : Vector2.right * (fieldSize.x * .5f);
                Segment(center - halfMidline, center + halfMidline, .8f, FieldLine);
            }

            Rectangle(Project(CampusSitePlan.CourtsCenter), CampusSitePlan.CourtsSize * Scale, 0, Field);
            Rectangle(Project(new Vector2(-476, 90)), new Vector2(74, 112) * Scale, 0, Field);
            Rectangle(Project(new Vector2(-483, 171)), new Vector2(84, 33) * Scale, 0, Field);
            Rectangle(Project(CampusAquatics.Center), new Vector2(26.4f, 45.6f) * Scale, -.00367f, FieldLine);
            Rectangle(Project(CampusAquatics.Center), new Vector2(21, 40) * Scale, -.00367f, Water);
            foreach (var plot in CampusColleges.Footprints) Polygon(ProjectPoints(plot), Roof);
            foreach (var courtPlot in CampusColleges.Courtyards) Polygon(ProjectPoints(courtPlot), Land);
            foreach (var path in CampusOsmShoreline.MetroWalks)
                Polyline(ProjectPoints(path.Points), Mathf.Max(.86f, path.Width * Scale), Footpath);
            DrawRoutes(paved: false);
            DrawRoutes(paved: true);
            Vector2 court = Project(CampusSitePlan.TeachingCourt);
            Segment(court, court, 2f * CampusSitePlan.TeachingCourtRadius * Scale, PavedRoad);
            Polyline(ProjectPoints(CampusSitePlan.ShoreTrail), 1.4f, ShorePath, closed: true);
            Polygon(lake, Water);
            Polygon(island, Island);
            Polyline(lake, 1.3f, Shoreline, closed: true);
            Polyline(island, 1f, Shoreline, closed: true);

            foreach (var building in CampusLayout.Buildings)
            {
                if (building.Id == "innovation")
                {
                    var workshop = ProjectPoints(CampusWorkshop.Outline);
                    Polyline(workshop, 1.2f, FeatureEdge, closed: true);
                    Polygon(workshop, Roof);
                    continue;
                }
                if (building.Id == "library")
                {
                    Vector2[] outline = CampusLandmarkExteriors.LibraryOutline(building);
                    var rotation = building.Rotation;
                    for (int i = 0; i < outline.Length; ++i)
                        outline[i] = Project(building.Position + rotation * CampusSitePlan.World(outline[i]));
                    Polyline(outline, 1.2f, FeatureEdge);
                    Polygon(outline, Roof);
                    continue;
                }
                Vector2 footprint = new Vector2(building.Width, building.Depth) * Scale;
                Vector2 center = Project(building.Position);
                float angle = -building.Yaw * Mathf.Deg2Rad;
                Rectangle(center, footprint + Vector2.one * 1.2f, angle, FeatureEdge);
                Rectangle(center, footprint, angle, building.Kind == CampusBuildingKind.Residence ? Residence : Roof);
                if (building.Id == "science")
                {
                    // Read the map at ground level: the two skywalks are not a solid podium.
                    var axis = ProjectPoints(CampusSciencePassage.Axis);
                    Polyline(axis, 2f * CampusSciencePassage.HalfWidth * Scale, FeatureEdge);
                    Polyline(axis, CampusSciencePassage.WalkWidth * Scale, Plaza);
                }
                if (building.Kind == CampusBuildingKind.Residence)
                {
                    var back = building.Position + building.Rotation * Vector3.forward * building.CourtSpan;
                    var link = (building.Position + back) * .5f + building.Rotation * Vector3.right * building.CourtLinkX;
                    Rectangle(Project(back), footprint, angle, Residence);
                    Rectangle(Project(link), new Vector2(building.CourtLinkWidth, building.CourtGap) * Scale, angle, Residence);
                    if (building.HasEastCourtWing)
                    {
                        Vector3 mid = (building.Position + back) * .5f;
                        EastWing(building.CourtInnerX, building.CourtOuterX, building.CourtGap);
                        EastWing(building.CourtCoreX, building.CourtInnerX, 15.2f);
                        void EastWing(float west, float east, float depth)
                        {
                            Vector3 spot = mid + building.Rotation * Vector3.right * ((west + east) * .5f);
                            Rectangle(Project(spot), new Vector2(east - west, depth) * Scale, angle, Residence);
                        }
                    }
                }
            }

            Polyline(boundary, 1.4f, BoundaryEdge, closed: true);
            foreach (var (start, end, name) in CampusLakeLandmarks.Crossings)
            {
                Segment(Project(start), Project(end), 3.2f, FeatureEdge);
                Segment(Project(start), Project(end), 2f, Bridge);
            }

            foreach (var crossing in CampusPrecincts.Decks)
                Segment(Project(crossing.start), Project(crossing.end), 1.55f, Bridge);
            foreach (CampusGate entrance in CampusSitePlan.Gates)
            {
                Vector2 gate = Project(entrance.Position);
                float angle = -entrance.Yaw * Mathf.Deg2Rad;
                Rectangle(gate, new Vector2(8, 5), angle, FeatureEdge);
                Rectangle(gate, new Vector2(6.4f, 2.7f), angle, entrance.Closed ? ClosedGate : Gate);
            }
            foreach (Vector3 exit in new[] { CampusMetro.Exit1, CampusMetro.Exit2, CampusMetro.Exit3 })
            {
                var position = Project(exit);
                Segment(position, position, 4.3f, FeatureEdge);
                Segment(position, position, 2.7f, Metro);
            }
            foreach (var window in CampusServices.Windows)
            {
                var host = CampusLayout.Building(window.Host);
                var location = Project(CampusServices.Position(host, window.X, window.Z));
                Rectangle(location, new Vector2(1.25f, 1.25f), 0, Plaza);
            }
            var pond = Project(CampusGardenWater.LibraryPondCenter);
            Segment(pond, pond, 3.6f, Water);
            var fountain = Project(CampusGardenWater.FountainCenter);
            Segment(fountain, fountain, 2.5f, Shoreline);
            Vector2 plaza = Project(CampusPlaza.Center);
            Segment(plaza, plaza, 9f, FeatureEdge);
            Segment(plaza, plaza, 6.5f, Plaza);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Feicui Campus · site plan",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;

            void DrawRoutes(bool paved)
            {
                foreach (var route in CampusSitePlan.Routes)
                {
                    if (route.Paved != paved)
                        continue;

                    float strokeWidth = Mathf.Max(paved ? 1.6f : 1.1f, route.Width * Scale);
                    Polyline(ProjectPoints(route.Points), strokeWidth, paved ? PavedRoad : Footpath);
                }
            }

            // Coverage uses texel centers in the same map space as the HUD markers.
            int Column(float x) => Mathf.CeilToInt((x + halfSize.x) * Supersample - .5f);
            int Row(float y) => Mathf.CeilToInt((y + halfSize.y) * Supersample - .5f);
            float SampleX(int x) => (x + .5f) / Supersample - halfSize.x;
            float SampleY(int y) => (y + .5f) / Supersample - halfSize.y;

            void Polygon(Vector2[] points, Color32 color)
            {
                if (points.Length < 3)
                    return;

                float bottom = points[0].y, top = bottom;
                foreach (Vector2 point in points)
                {
                    bottom = Mathf.Min(bottom, point.y);
                    top = Mathf.Max(top, point.y);
                }

                var crossings = new float[points.Length];
                int firstRow = Mathf.Max(0, Row(bottom));
                int pastLastRow = Mathf.Min(height, Row(top));
                for (int y = firstRow; y < pastLastRow; y++)
                {
                    float sample = SampleY(y);
                    int count = 0;
                    Vector2 previous = points[points.Length - 1];
                    foreach (Vector2 point in points)
                    {
                        if ((previous.y > sample) != (point.y > sample))
                            crossings[count++] = previous.x + (point.x - previous.x) * (sample - previous.y) / (point.y - previous.y);
                        previous = point;
                    }

                    Array.Sort(crossings, 0, count);
                    for (int i = 0; i + 1 < count; i += 2)
                    {
                        int first = Mathf.Max(0, Column(crossings[i]));
                        int pastLast = Mathf.Min(width, Column(crossings[i + 1]));
                        for (int x = first; x < pastLast; x++)
                            pixels[y * width + x] = color;
                    }
                }
            }

            void Rectangle(Vector2 center, Vector2 size, float angle, Color32 color)
            {
                Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 right = axis * (size.x * .5f);
                Vector2 up = new Vector2(-axis.y, axis.x) * (size.y * .5f);
                Polygon(new[] { center - right - up, center + right - up, center + right + up, center - right + up }, color);
            }

            void Polyline(Vector2[] points, float strokeWidth, Color32 color, bool closed = false)
            {
                for (int i = 1; i < points.Length; i++)
                    Segment(points[i - 1], points[i], strokeWidth, color);
                if (closed && points.Length > 1)
                    Segment(points[points.Length - 1], points[0], strokeWidth, color);
            }

            // Round caps join bends without gaps and also let a single point draw a dot.
            void Segment(Vector2 from, Vector2 to, float strokeWidth, Color32 color)
            {
                float radius = strokeWidth * .5f;
                Vector2 padding = Vector2.one * radius;
                Vector2 min = Vector2.Min(from, to) - padding;
                Vector2 max = Vector2.Max(from, to) + padding;
                int firstX = Mathf.Max(0, Column(min.x)), pastLastX = Mathf.Min(width, Column(max.x));
                int firstY = Mathf.Max(0, Row(min.y)), pastLastY = Mathf.Min(height, Row(max.y));
                Vector2 direction = to - from;
                float lengthSquared = direction.sqrMagnitude;
                float inverseLengthSquared = lengthSquared > 0f ? 1f / lengthSquared : 0f;
                float radiusSquared = radius * radius;

                for (int y = firstY; y < pastLastY; y++)
                {
                    float dy = SampleY(y) - from.y;
                    for (int x = firstX; x < pastLastX; x++)
                    {
                        var offset = new Vector2(SampleX(x) - from.x, dy);
                        float along = Mathf.Clamp01(Vector2.Dot(offset, direction) * inverseLengthSquared);
                        if ((offset - direction * along).sqrMagnitude <= radiusSquared)
                            pixels[y * width + x] = color;
                    }
                }
            }
        }

        private static Vector2[] ProjectPoints(Vector2[] points)
        {
            var projected = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                projected[i] = Project(points[i]);
            return projected;
        }
    }
}
