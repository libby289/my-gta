using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    public static class CampusEnvironment
    {
        public static Transform Build(Transform parent, CampusMaterials materials)
        {
            var root = CampusGeometry.Child(parent, "Feicui Campus · exterior").transform;
            Terrain(root, materials);
            CampusJadeLake.Build(root, materials);
            Roads(root, materials);
            Shoreline(root, materials);
            CampusLittoral.Build(root);
            CampusPlaza.Build(root, materials);
            CampusColleges.Build(root);
            CampusPrecincts.Build(root, materials);
            var lights = root.gameObject.AddComponent<CampusStreetlights>();
            CampusGateModels.BuildNorthGate(root, materials, lights);
            CampusGateModels.BuildSideGates(root, materials, lights);
            CampusMetro.Build(root, materials);
            CampusServices.Build(root, materials);
            CampusGardenWater.Build(root, materials);
            CampusAquatics.Build(root, materials);
            Grounds(root, materials, lights);
            CampusAvenues.Build(root, materials, lights);
            CampusDressing.Exteriors(root, materials);
            Landscape(root, materials);
            var buildings = CampusGeometry.Child(root, "Buildings and entrances").transform;
            foreach (var b in CampusLayout.Buildings) CampusArchitecture.Facade(buildings, b, materials);
            return root;
        }

        private static void Terrain(Transform parent, CampusMaterials m)
        {
            if (CampusRebuiltSite.TryBuildGround(parent, m))
            {
                CampusWater.Build(parent, m);
                return;
            }

            const float margin = 12f;
            var bounds = CampusSitePlan.LakeBounds;
            float[] east = TerrainAxis(CampusLayout.HalfWidth, bounds.xMin - margin, bounds.xMax + margin);
            float[] north = TerrainAxis(CampusLayout.HalfDepth, bounds.yMin - margin, bounds.yMax + margin);
            int nx = east.Length, nz = north.Length;
            var vertices = new Vector3[nx * nz];
            var uv = new Vector2[vertices.Length];
            var shoreDistances = new float[vertices.Length];
            var triangles = new int[(nx - 1) * (nz - 1) * 6];
            int next = 0;
            for (int z = 0; z < nz; ++z)
            for (int x = 0; x < nx; ++x)
            {
                int index = z * nx + x;
                var position = new Vector3(east[x], 0, north[z]);
                shoreDistances[index] = CampusSitePlan.LakeDistance(position);
                position.y = CampusSitePlan.GroundHeight(shoreDistances[index]);
                vertices[index] = position;
                uv[index] = new Vector2(position.x, position.z);
                if (x == nx - 1 || z == nz - 1) continue;
                triangles[next++] = index;
                triangles[next++] = index + nx;
                triangles[next++] = index + nx + 1;
                triangles[next++] = index;
                triangles[next++] = index + nx + 1;
                triangles[next++] = index + 1;
            }
            GameObject terrain = CampusGeometry.Child(parent, "Campus land and Liren Lake basin");
            var ground = new Mesh { name = "Campus terrain and shore", indexFormat = IndexFormat.UInt32 };
            ground.vertices = vertices;
            ground.uv = uv;
            ground.triangles = triangles;
            ground.RecalculateNormals();
            ground.RecalculateTangents();
            terrain.AddComponent<MeshFilter>().sharedMesh = ground;
            terrain.AddComponent<MeshCollider>().sharedMesh = ground;
            terrain.AddComponent<MeshRenderer>().sharedMaterial = m.Grass;

            BuildLakeSurface(parent, m.Water, vertices, shoreDistances, nx, nz);
            CampusWater.Build(parent, m);
        }

        private static float[] TerrainAxis(float halfExtent, float detailStart, float detailEnd)
        {
            var axis = new List<float> { -halfExtent };
            Section(-halfExtent, detailStart, 5f);
            Section(detailStart, detailEnd, 1.72f);
            Section(detailEnd, halfExtent, 5f);
            return axis.ToArray();

            void Section(float start, float end, float spacing)
            {
                int steps = Mathf.CeilToInt((end - start) / spacing);
                for (int i = 1; i <= steps; i++) axis.Add(Mathf.Lerp(start, end, (float)i / steps));
            }
        }

        private static void BuildLakeSurface(Transform parent, Material water, Vector3[] terrain, float[] distances, int width, int depth)
        {
            // Use the terrain's diagonal for each cell. The terrain itself clips the waterline and island.
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var remap = new Dictionary<int, int>();
            for (int z = 0; z < depth - 1; ++z)
            for (int x = 0; x < width - 1; ++x)
            {
                int southwest = z * width + x;
                int northwest = southwest + width;
                AddTriangle(southwest, northwest, northwest + 1);
                AddTriangle(southwest, northwest + 1, southwest + 1);
            }
            var surface = new Mesh { name = "Liren Lake · shaded water surface", indexFormat = IndexFormat.UInt32 };
            surface.SetVertices(vertices);
            surface.SetUVs(0, uv);
            surface.SetTriangles(triangles, 0);
            var result = CampusGeometry.Child(parent, "Liren Lake · water");
            result.AddComponent<MeshFilter>().sharedMesh = surface;
            result.layer = 4;
            var renderer = result.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            void AddTriangle(int a, int b, int c)
            {
                if (distances[a] >= 0f && distances[b] >= 0f && distances[c] >= 0f) return;
                triangles.Add(LakeVertex(a));
                triangles.Add(LakeVertex(b));
                triangles.Add(LakeVertex(c));
            }

            int LakeVertex(int index)
            {
                if (remap.TryGetValue(index, out int existing)) return existing;
                int slot = vertices.Count;
                remap.Add(index, slot);
                Vector3 point = terrain[index];
                point.y = CampusLayout.WaterHeight;
                vertices.Add(point);
                uv.Add(new Vector2(Mathf.Clamp01(1f + distances[index] / 4.1f), 0));
                return slot;
            }
        }

        private static void Roads(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Campus lanes and public walks").transform;
            var b = new CampusMeshBatch(root);
            if (!CampusRebuiltRoads.TryBuildNetwork(root)) BuildLegacyRoadSurfaces(b, m);
            b.Flush("Campus paving, main axis and lakeside crossing");
        }

        private static void BuildLegacyRoadSurfaces(CampusMeshBatch b, CampusMaterials m)
        {
            foreach (CampusRoute route in CampusSitePlan.Routes)
            {
                if (!route.Paved)
                {
                    Ribbon(b, m.Paving, route.Points, route.Width, 0, .046f);
                    continue;
                }
                Ribbon(b, m.Asphalt, route.Points, route.Width, 0, .024f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Ribbon(b, m.Curbs, route.Points, .26f, side * (route.Width * .5f + .08f), .062f);
                    Ribbon(b, m.Path, route.Points, 1.82f, side * (route.Width * .5f + 1.13f), .047f);
                }
                if (route.Width >= 9)
                {
                    for (int i = 1; i < route.Points.Length; ++i)
                    {
                        Vector3 from = CampusSitePlan.World(route.Points[i - 1]);
                        Vector3 end = CampusSitePlan.World(route.Points[i]);
                        Vector3 direction = (end - from).normalized;
                        float length = Vector3.Distance(from, end);
                        for (float d = 7f; d < length - 7; d += 8.5f)
                            b.Strip(m.White, from + direction * d, from + direction * (d + 2.8f), .095f, .039f);
                    }
                }
            }
            foreach (CampusBuilding building in CampusLayout.Buildings)
                if (building.Id != "science") // paved by the through-court, not a spur through the far wall
                    b.Strip(m.Paving, building.Entrance - building.Outward * 1f, building.Entrance + building.Outward * 19f, 4.45f, .052f);
            CampusBuilding library = CampusLayout.Building("library");
            Vector3 forecourt = library.Entrance + library.Outward * 8.5f;
            forecourt.y = .024f;
            b.Box(m.Paving, forecourt, new Vector3(library.Width + 1, .048f, 10.2f), library.Yaw);
            b.Box(m.Paving, CampusLayout.EventDesk + new Vector3(0, -.061f, 1.25f), new Vector3(19.0f, .056f, 12.2f));
        }

        private static void Ribbon(CampusMeshBatch b, Material material, Vector2[] points, float width, float offset, float y, bool loop = false)
        {
            int segments = loop ? points.Length : points.Length - 1;
            for (int i = 0; i < segments; ++i)
            {
                int next = (i + 1) % points.Length;
                Vector2 nearNormal = NormalAt(i), farNormal = NormalAt(next);
                float low = offset - width * .5f, high = offset + width * .5f;
                b.Quad(material, CampusSitePlan.World(points[i] + nearNormal * high, y),
                    CampusSitePlan.World(points[i] + nearNormal * low, y),
                    CampusSitePlan.World(points[next] + farNormal * low, y),
                    CampusSitePlan.World(points[next] + farNormal * high, y));
            }

            Vector2 NormalAt(int index)
            {
                int before = index == 0 ? (loop ? points.Length - 1 : 0) : index - 1;
                int after = index == points.Length - 1 ? (loop ? 0 : index) : index + 1;
                Vector2 leftSegment = (points[index] - points[before]).normalized;
                Vector2 rightSegment = (points[after] - points[index]).normalized;
                Vector2 tangent = (leftSegment + rightSegment).normalized;
                Vector2 reference = leftSegment.sqrMagnitude > 0 ? leftSegment : rightSegment;
                if (tangent.sqrMagnitude < .05f) tangent = reference;
                return new Vector2(tangent.y, -tangent.x) / Mathf.Max(.64f, Vector2.Dot(tangent, reference));
            }
        }

        private static void Shoreline(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Liren Lake promenades and viewpoints").transform;
            var b = new CampusMeshBatch(root);
            var random = new System.Random(10311);
            Vector2[] shore = CampusOsmShoreline.Bank;
            Vector2[] path = CampusSitePlan.ShoreTrail;
            bool rebuiltPaths = CampusRebuiltRoads.TryBuildLakeside(root);
            if (!rebuiltPaths)
            {
                Ribbon(b, m.Path, path, CampusSitePlan.ShoreTrailWidth, 0, .050f, true);
                Ribbon(b, m.Curbs, path, .11f, -1.92f, .064f, true);
            }
            for (int i = 0; i < shore.Length; ++i)
            {
                int next = (i + 1) % shore.Length;
                var middle = CampusSitePlan.World((path[i] + path[next]) * .5f);
                bool crossing = Mathf.Abs(middle.z - CampusLayout.BridgeZ) < 3.6f
                    || Mathf.Abs(middle.z - CampusLayout.MainRoad) < 7.3f;
                if (crossing || CampusPrecincts.OnCrossing(middle, 4f) || CampusPlaza.Contains(middle, 2f)) continue;
                for (int tuft = 0; i % 3 == 0 && tuft < 3; ++tuft)
                {
                    Vector2 atWater = Vector2.Lerp(shore[i], shore[next], Next(random, 1f));
                    Vector2 onBank = Vector2.MoveTowards(atWater, (path[i] + path[next]) * .5f, 1.6f);
                    Vector3 p = CampusSitePlan.World(Vector2.Lerp(atWater, onBank, .55f + Next(random, .44f)));
                    p.y = CampusLayout.GroundHeight(p) + .025f;
                    float h = .35f + Next(random, .62f);
                    if (CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Reed, p, h)) continue;
                    b.Beam(i % 4 == 0 ? m.LeafLight : m.Leaf, p, p + new Vector3(.11f, h, -.16f), .047f, .026f);
                }
                if (i % 3 != 0 || middle.z < -85 || Vector3.Distance(middle, CampusLayout.PavilionView) < 12) continue;
                Vector3 a = CampusSitePlan.World(Vector2.Lerp(shore[i], path[i], .64f), .75f);
                Vector3 c = CampusSitePlan.World(Vector2.Lerp(shore[next], path[next], .64f), .75f);
                var footingOffset = Vector3.down * .69f;
                if (!CampusRebuiltCivil.TryLakeshoreRail(root, a + footingOffset, c + footingOffset))
                {
                    b.Box(m.Ink, a + Vector3.down * .32f, new Vector3(.13f, .73f, .13f));
                    b.Beam(m.WoodDark, a, c, .077f, .088f);
                }
            }
            if (!rebuiltPaths)
            {
                b.Strip(m.Paving, new Vector3(CampusLayout.BridgeWestX - 4.2f, 0, CampusLayout.BridgeZ),
                    new Vector3(CampusLayout.BridgeWestX, 0, CampusLayout.BridgeZ), 4.1f, .048f);
                b.Strip(m.Paving, new Vector3(CampusLayout.BridgeEastX, 0, CampusLayout.BridgeZ),
                    new Vector3(CampusLayout.BridgeEastX + 8f, 0, CampusLayout.BridgeZ + 1), 4.1f, .048f);
                b.Strip(m.Paving, CampusPlaza.Center + Vector3.forward * (19.95f * CampusPlaza.FootprintScale),
                    CampusPlaza.Center + Vector3.forward * (23.3f * CampusPlaza.FootprintScale), 3.45f, .053f);
            }
            CampusLakeLandmarks.BuildBridges(m, root);
            Pavilion(b, m, root);
            b.Flush("Liren Lake promenades, lookout and White Egret Bridge");
        }

        private static void Pavilion(CampusMeshBatch b, CampusMaterials m, Transform root)
        {
            var center = CampusLayout.PavilionView + new Vector3(1.65f, 0, .12f);
            center.y = .14f;
            bool imported = CampusRebuiltSite.TryPlace("ShoreLookout", root, center);
            if (!imported)
            {
                b.Box(m.Curbs, center - Vector3.up * .088f, new Vector3(12.0f, .19f, 6.3f));
                b.Box(m.Wood, center + Vector3.up * .022f, new Vector3(11.53f, .07f, 5.9f));
            }
            for (int row = -1; row <= 1; row += 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var p = center + new Vector3(side * 5.13f, 1.72f, row * 2.37f);
                    if (!imported) b.Box(m.WoodDark, p, new Vector3(.22f, 3.42f, .22f));
                    CampusGeometry.Collider(root, "Lookout column", p, new Vector3(.25f, 3.45f, .25f));
                }
                if (!imported)
                    b.Box(m.WoodDark, center + new Vector3(0, 3.38f, row * 2.37f), new Vector3(11.42f, .25f, .27f));
            }
            if (!imported)
            {
                for (int i = -10; i <= 10; ++i)
                    b.Box(m.Wood, center + new Vector3(i * .55f, 3.54f, 0), new Vector3(.29f, .16f, 6.1f));
                b.Box(m.Ink, center + new Vector3(0, 3.05f, -2.99f), new Vector3(3.19f, .52f, .12f));
            }
            CampusArchitecture.Sign(root, "Lookout name", "励 人 湖 观 景 台", center + new Vector3(0, 3.06f, -3.07f), .66f,
                CampusMaterials.Paint("FFE3A6"), chinese: true);
            CampusGeometry.Collider(root, "Lookout deck", center + Vector3.up * .018f, new Vector3(11.5f, .10f, 5.9f));
            Bench(root, b, m, center + new Vector3(0, -.14f, 1.37f), 180);
        }

        private static void Grounds(Transform parent, CampusMaterials m, CampusStreetlights streetlights)
        {
            var root = CampusGeometry.Child(parent, "Northeast sports grounds and campus services").transform;
            var b = new CampusMeshBatch(root);
            CampusAthletics.Build(root);
            TeachingCourtyard(root, b, m);
            Kiosk(root, b, m);
            foreach (CampusRoute route in CampusSitePlan.Routes)
            {
                if (!route.Paved) continue;
                for (int i = 1; i < route.Points.Length; ++i)
                {
                    Vector3 a = CampusSitePlan.World(route.Points[i - 1]);
                    Vector3 c = CampusSitePlan.World(route.Points[i]);
                    Vector3 direction = (c - a).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, direction);
                    for (float d = 12f; d < Vector3.Distance(a, c) - 7f; d += 35f)
                    {
                        int side = (Mathf.FloorToInt(d / 35f) + i) % 2 == 0 ? 1 : -1;
                        var p = a + direction * d + right * (side * (route.Width * .5f + 2.3f));
                        if (CampusSitePlan.LakeDistance(p) < 4.1f || CampusLayout.InBuildingPlot(p, 1.2f)
                            || CampusSitePlan.OnRoute(p, -.09f, true) || CampusSitePlan.InSportsGround(p, .8f)
                            || Vector3.Distance(p, CampusSitePlan.Gate) < 28f || CampusSitePlan.InForecourt(p, 4.3f)) continue;
                        float yaw = Quaternion.LookRotation(-right * side).eulerAngles.y;
                        Lamp(root, b, m, streetlights, p, yaw);
                        if (side > 0 && i % 2 == 1 && !CampusSitePlan.OnRoute(p + direction * 2.6f, -.09f, true)
                            && !CampusSitePlan.OnRoute(p - direction * 2.6f, -.09f, true))
                        {
                            Bench(root, b, m, p + direction * 2.6f, yaw - 90);
                            Bin(root, b, m, p + direction * 4.25f, yaw);
                        }
                    }
                }
            }
            b.Flush("Twin running tracks, courts, kiosk and street lights");
        }

        private static void TeachingCourtyard(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            var center = CampusSitePlan.TeachingCourt;
            float radius = CampusSitePlan.TeachingCourtRadius;
            const int samples = 64;
            for (int i = 0; i < samples; i++)
            {
                float a = i * (2f * Mathf.PI / samples), next = (i + 1) * (2f * Mathf.PI / samples);
                Vector3 left = Radial(a), right = Radial(next);
                b.Triangle(m.Paving, center + Vector3.up * .065f, center + right * radius + Vector3.up * .065f,
                    center + left * radius + Vector3.up * .065f);
                b.Strip(m.Curbs, center + left * (radius - .36f), center + right * (radius - .36f), .16f, .076f);
                b.Strip(m.Path, center + left * 5.55f, center + right * 5.55f, .17f, .076f);
            }
            for (int i = 0; i < 4; i++)
            {
                float t = (i + .5f) * Mathf.PI * .5f;
                Vector3 direction = Radial(t);
                Vector3 bench = center + direction * 11.8f;
                Bench(root, b, m, bench + Vector3.up * .065f, Quaternion.LookRotation(direction).eulerAngles.y);
                Vector3 bed = center + direction * 14.25f;
                b.Rod(m.Curbs, bed + Vector3.up * .066f, bed + Vector3.up * .45f, 1.25f, 1.3f, 16);
                b.Rod(m.Shore, bed + Vector3.up * .44f, bed + Vector3.up * .47f, 1.17f, 1.16f, 16);
                b.Ball(m.Leaf, bed + Vector3.up * .66f, new Vector3(1.1f, .47f, 1.04f), 0, 12, 6);
                CampusGeometry.Collider(root, "Teaching court planter", bed + Vector3.up * .30f, new Vector3(1.66f, .56f, 1.66f));
            }

            Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        }

        private static void Kiosk(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Vector3 p = CampusLayout.EventDesk + new Vector3(2.4f, 0, 2);
            bool imported = CampusRebuiltSite.TryPlace("FestivalKiosk", root, p);
            if (!imported)
            {
                b.Box(m.Jade, p + new Vector3(0, .6f, 0), new Vector3(3.8f, 1.10f, 1.05f));
                b.Box(m.Floorwood, p + new Vector3(0, 1.17f, 0), new Vector3(4.04f, .11f, 1.24f));
                b.Box(m.Awning, p + new Vector3(0, 2.65f, 0), new Vector3(5.5f, .16f, 4.32f));
                for (int i = -4; i <= 4; ++i)
                    if (i % 2 == 0) b.Box(m.Jade, p + new Vector3(i * .6f, 2.75f, 0), new Vector3(.60f, .05f, 4.30f));
            }
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var post = p + new Vector3(x * 2.56f, 1.30f, z * 1.98f);
                    if (!imported) b.Box(m.Metal, post, new Vector3(.105f, 2.59f, .105f));
                    CampusGeometry.Collider(root, "Kiosk support", post, new Vector3(.14f, 2.59f, .14f));
                }
            if (!imported) b.Box(m.Ink, p + new Vector3(0, 2.46f, -2.22f), new Vector3(3.37f, .42f, .09f));
            CampusArchitecture.Sign(root, "Campus festival sign", "翡 翠 湖 校 园 节", p + new Vector3(0, 2.46f, -2.277f), .57f,
                CampusMaterials.Paint("FFDB9F"), chinese: true);
            CampusGeometry.Collider(root, "Festival counter", p + new Vector3(0, .61f, 0), new Vector3(3.8f, 1.15f, 1.08f));
        }

        private static void Lamp(Transform root, CampusMeshBatch b, CampusMaterials m, CampusStreetlights streetlights, Vector3 p, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            streetlights.Add(p + rotation * CampusRebuiltProps.LampLightOffset);
            if (CampusRebuiltProps.TryLamp(root, p, yaw)) return;
            Vector3 forward = rotation * Vector3.forward;
            b.Rod(m.Ink, p, p + Vector3.up * 4.25f, .12f, .074f, 7);
            b.Box(m.Curbs, p + Vector3.up * .105f, new Vector3(.32f, .21f, .32f));
            b.Beam(m.Ink, p + Vector3.up * 4.03f, p + Vector3.up * 4.45f + forward * 1.16f, .092f, .091f);
            b.Box(m.Ink, p + Vector3.up * 4.47f + forward * 1.07f, new Vector3(.35f, .12f, .70f), yaw);
            b.Box(m.Lamp, p + Vector3.up * 4.405f + forward * 1.07f, new Vector3(.255f, .021f, .56f), yaw);
        }

        private static void Bin(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw)
        {
            if (CampusRebuiltProps.TryBin(root, p, yaw)) return;
            b.Rod(m.Jade, p, p + Vector3.up * .94f, .27f, .27f, 9);
            b.Rod(m.DarkTrim, p + Vector3.up * .89f, p + Vector3.up * .99f, .295f, .295f, 9);
            b.Box(m.Ink, p + Vector3.up * .987f, new Vector3(.33f, .020f, .18f));
        }

        private static void Bench(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw)
        {
            if (CampusRebuiltProps.TryBench(root, p, yaw)) return;
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(m.Metal, p + rotation * new Vector3(side * .76f, .24f, 0), new Vector3(.13f, .48f, .46f), yaw);
                b.Box(m.Metal, p + rotation * new Vector3(side * .76f, .64f, .195f), new Vector3(.06f, .62f, .08f), yaw);
            }
            for (int i = 0; i < 4; ++i)
                b.Box(m.Wood, p + rotation * new Vector3(0, .49f, -.18f + i * .113f), new Vector3(2.13f, .075f, .089f), yaw);
            for (int i = 0; i < 3; ++i)
                b.Box(m.WoodDark, p + rotation * new Vector3(0, .65f + i * .112f, .22f), new Vector3(2.10f, .076f, .075f), yaw);
        }

        private static void Landscape(Transform parent, CampusMaterials m)
        {
            var landscaping = CampusGeometry.Child(parent, "Campus woodland, lakeshore willows and hedges").transform;
            var random = new System.Random(337211);
            const int tiles = 8;
            float width = CampusLayout.HalfWidth * 2f / tiles, depth = CampusLayout.HalfDepth * 2f / tiles;
            for (int iz = 0; iz < tiles; ++iz)
            for (int ix = 0; ix < tiles; ++ix)
            {
                var b = new CampusMeshBatch(landscaping);
                float minX = -CampusLayout.HalfWidth + ix * width, minZ = -CampusLayout.HalfDepth + iz * depth;
                for (int j = 0; j < 39; ++j)
                {
                    Vector3 p = new Vector3(minX + Next(random, width), 0, minZ + Next(random, depth));
                    if (!Plantable(p, 3.2f)) continue;
                    float height = 6.2f + Next(random, 5.2f);
                    Tree(landscaping, b, m, random, p, height);
                    // A sparse, shallow contact layer breaks the clean procedural ground plane
                    // without adding colliders or extra foliage instances.
                    if ((j + ix * 3 + iz * 5) % 4 == 0)
                        GroundContact(b, m, p, Mathf.Clamp(height * .12f, .65f, 1.25f), true);
                }
                for (int j = 0; j < 42; ++j)
                {
                    Vector3 p = new Vector3(minX + Next(random, width), 0, minZ + Next(random, depth));
                    if (!Plantable(p, 1.1f)) continue;
                    bool flowers = j % 3 == 0;
                    Plant(landscaping, b, m, random, p, flowers);
                    if ((j + ix * 5 + iz * 7) % 5 == 0)
                        GroundContact(b, m, p, flowers ? .54f : .46f, flowers);
                }
                b.Flush("Planting sector " + (iz * tiles + ix + 1));
            }
            // Street trees follow the surveyed road tangent. Leave sightlines open at junctions.
            foreach (var road in CampusSitePlan.Routes)
            {
                if (!road.Paved || road.Width < 7f) continue;
                float distance = 6.4f;
                for (int i = 1; i < road.Points.Length; i++)
                {
                    Vector3 a = CampusSitePlan.World(road.Points[i - 1]), end = CampusSitePlan.World(road.Points[i]);
                    var direction = (end - a).normalized;
                    Vector3 lateral = Vector3.Cross(Vector3.up, direction);
                    float length = Vector3.Distance(a, end);
                    for (; distance < length; distance += 10.5f + Next(random, 1.4f))
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 p = a + direction * distance + lateral * (side * (road.Width * .5f + 3.5f));
                        if (Plantable(p, 1.75f)) CampusRebuiltNature.TryAdd(landscaping,
                            CampusRebuiltNature.Kind.Broadleaf, p, 7.6f + Next(random, 3.4f));
                    }
                    distance -= length;
                }
            }
            // Smaller street trees line the principal walkways too, matching the wooded campus avenues.
            foreach (var walk in CampusSitePlan.Routes)
            {
                if (walk.Paved || walk.Width < 3.2f) continue;
                for (int i = 1; i < walk.Points.Length; i++)
                {
                    Vector3 a = CampusSitePlan.World(walk.Points[i - 1]), end = CampusSitePlan.World(walk.Points[i]);
                    var direction = (end - a).normalized;
                    Vector3 lateral = Vector3.Cross(Vector3.up, direction);
                    float length = Vector3.Distance(a, end);
                    for (float d = 5.5f; d < length - 2.5f; d += 15.5f + Next(random, 2.2f))
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 p = a + direction * d + lateral * (side * (walk.Width * .5f + 2.2f));
                        if (Plantable(p, 1.5f)) CampusRebuiltNature.TryAdd(landscaping,
                            CampusRebuiltNature.Kind.Broadleaf, p, 6.2f + Next(random, 2.6f));
                    }
                }
            }
            var lakeshore = new CampusMeshBatch(landscaping);
            Vector2[] path = CampusSitePlan.ShoreTrail;
            Vector2[] shore = CampusOsmShoreline.Bank;
            var ring = CampusSitePlan.LakeIsland;
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in ring) center += p;
            center /= ring.Length;
            for (int i = 0; i < ring.Length; i += 7)
            {
                Vector3 p = CampusSitePlan.World(Vector2.Lerp(center, ring[i], .62f));
                p.y = CampusLayout.GroundHeight(p);
                Willow(landscaping, lakeshore, m, random, p, 4.6f + Next(random, 2.5f));
                if (((i / 7) & 1) == 0) GroundContact(lakeshore, m, p, .82f, true);
            }
            float last = float.NegativeInfinity;
            float travel = 0;
            for (int i = 0; i < shore.Length; ++i)
            {
                if (i > 0) travel += Vector2.Distance(shore[i], shore[i - 1]);
                if (travel - last < 9.5f) continue;
                Vector3 p = CampusSitePlan.World(Vector2.LerpUnclamped(shore[i], path[i], 1.65f));
                if (CampusPlaza.Contains(p, 3.1f) || Mathf.Abs(p.z - CampusLayout.BridgeZ) < 6.1f || NearLibraryBridge(p, 5f)
                    || CampusLayout.InBuildingPlot(p, 3.2f) || CampusSitePlan.OnRoute(p, .9f, false)
                    || Vector3.Distance(p, CampusLayout.PavilionView) < 9.4f) continue;
                Willow(landscaping, lakeshore, m, random, p, 7.3f + Next(random, 3.1f));
                if ((i & 1) == 0) GroundContact(lakeshore, m, p, .94f, true);
                last = travel;
            }
            lakeshore.Flush("Willow banks and the lake island");
            AddWoodlandGroves(landscaping, m, random);
            Boundary(landscaping, m);
        }

        private static void AddWoodlandGroves(Transform parent, CampusMaterials m, System.Random random)
        {
            // Denser canopy around the lake and the wooded southern end.
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-228, -405)), new Vector2(99, 72), 102);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-138, -492)), new Vector2(72, 69), 78);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(72, -453)), new Vector2(84, 45), 75);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(198, -339)), new Vector2(54, 63), 63);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-306, -48)), new Vector2(126, 51), 75);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-249, 90)), new Vector2(72, 54), 69);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-252, 255)), new Vector2(90, 72), 78);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(114, 117)), new Vector2(39, 72), 57);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(105, 306)), new Vector2(51, 63), 63);
            Grove(CampusSitePlan.Plan(CampusSitePlan.At(-159, 327)), new Vector2(45, 63), 48);

            Grove(new Vector2(-95, 228), new Vector2(51, 41), 68);
            Grove(new Vector2(11, 290), new Vector2(107, 32), 74);
            Grove(new Vector2(-110, 58), new Vector2(58, 63), 67);
            Grove(new Vector2(-120, 182), new Vector2(51, 37), 51);
            Grove(new Vector2(-62, -53), new Vector2(40, 44), 43);
            Grove(new Vector2(-136, -240), new Vector2(70, 32), 61);
            Grove(new Vector2(52, -206), new Vector2(43, 66), 48);
            Grove(new Vector2(163, 305), new Vector2(92, 54), 54);
            Grove(new Vector2(-66, 327), new Vector2(93, 30), 55);
            void Grove(Vector2 center, Vector2 radii, int count)
            {
                var batch = new CampusMeshBatch(parent);
                var occupied = new List<Vector2>();
                for (int pick = 0; pick < count * 8 && occupied.Count < count; ++pick)
                {
                    float angle = Next(random, Mathf.PI * 2f), radius = Mathf.Sqrt(Next(random, 1f));
                    var point = center + new Vector2(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y) * radius;
                    var position = CampusSitePlan.World(point);
                    if (!Plantable(position, 2.4f) || occupied.Exists(previous => (previous - point).sqrMagnitude < 16.0f)) continue;
                    float height = 6.25f + Next(random, 5.0f);
                    occupied.Add(point);
                    bool rebuilt = CampusRebuiltNature.TryAdd(parent, CampusRebuiltNature.Kind.Broadleaf, position, height);
                    if (!rebuilt)
                    {
                        batch.Rod(m.Trunk, position, position + Vector3.up * height * .86f, .18f, .045f, 7);
                        batch.Ball(m.LeafDark, position + Vector3.up * (height * .68f), new Vector3(height * .29f, height * .27f, height * .25f), 0, 12, 8);
                        for (int branch = 0; branch < 5; ++branch)
                        {
                            float azimuth = branch * Mathf.PI * .4f + angle;
                            Vector3 side = new Vector3(Mathf.Cos(azimuth), 0, Mathf.Sin(azimuth)) * (height * (.12f + Next(random, .10f)));
                            float regrowth = height * (.69f + Next(random, .26f));
                            float spread = height * (.15f + Next(random, .085f));
                            batch.Ball(branch % 3 == 0 ? m.LeafLight : m.Leaf, position + Vector3.up * regrowth + side,
                                new Vector3(spread * 1.17f, spread * .92f, spread), azimuth * Mathf.Rad2Deg, 9, 6);
                        }
                    }
                    if ((pick & 3) == 0) GroundContact(batch, m, position, .88f, true);
                }
                batch.Flush("Mixed campus grove");
            }
        }

        private static bool Plantable(Vector3 p, float clear)
        {
            if (!CampusSitePlan.ContainsCampus(p) || CampusSitePlan.OnRoute(p, clear * .6f, false)
                || CampusLayout.InBuildingPlot(p, clear) || CampusSitePlan.LakeDistance(p) < 6.0f + clear
                || CampusSitePlan.InSportsGround(p, 1f + clear) || CampusPlaza.Contains(p, clear)
                || (p - CampusSitePlan.TeachingCourt).sqrMagnitude < Mathf.Pow(CampusSitePlan.TeachingCourtRadius + clear, 2f)
                || Vector3.Distance(p, CampusLayout.EventDesk) < 12f
                || Vector3.Distance(p, CampusSitePlan.Gate) < 33f || CampusSitePlan.InForecourt(p, clear)
                || CampusPrecincts.Protected(p, clear)
                || NearLibraryBridge(p, clear)
                || Vector3.Distance(p, CampusLayout.PavilionView) < 8.5f) return false;
            return true;
        }

        // Planted beds stay off the surveyed three-arch crossing east of the library and its landings.
        private static bool NearLibraryBridge(Vector3 p, float margin) =>
            CampusLakeLandmarks.Near(p, CampusLakeLandmarks.LibraryWest, CampusLakeLandmarks.LibraryEast, margin + 5f);

        private static void Willow(Transform root, CampusMeshBatch b, CampusMaterials m, System.Random random, Vector3 p, float height)
        {
            if (CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Willow, p, height)) return;
            Vector3 fork = p + new Vector3(.18f, height * .50f, -.11f);
            b.Rod(m.Trunk, p, fork, .24f, .14f, 8);
            for (int wing = 0; wing < 6; ++wing)
            {
                float angle = (wing + Next(random, .5f)) * Mathf.PI / 3f;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 bud = p + radial * (height * (.21f + Next(random, .11f))) + Vector3.up * (height * (.77f + Next(random, .15f)));
                b.Rod(m.Trunk, fork, bud, .105f, .028f, 6);
                b.Ball(wing % 2 == 0 ? m.Leaf : m.LeafLight, bud, new Vector3(height * .21f, height * .19f, height * .17f), wing * 43, 10, 6);
                for (int strand = 0; strand < 5; ++strand)
                {
                    float length = height * (.23f + Next(random, .23f));
                    Vector3 anchor = bud + radial * (.35f + Next(random, .85f)) + Vector3.Cross(Vector3.up, radial) * (Next(random, 1.1f) - .55f);
                    Vector3 tip = anchor - Vector3.up * length + radial * .30f;
                    b.Rod(strand % 2 == 0 ? m.LeafDark : m.Leaf, tip, anchor, .013f, .11f, 4);
                    b.Ball(m.Leaf, anchor - Vector3.up * (length * .43f), new Vector3(.29f, length * .58f, .25f), wing * 42, 5, 5);
                }
            }
        }

        private static float Next(System.Random random, float scale) => (float)random.NextDouble() * scale;

        private static void GroundContact(CampusMeshBatch batch, CampusMaterials m, Vector3 p, float radius, bool leafLitter)
        {
            if (batch == null || radius <= .01f) return;
            uint hash = ContactHash(p);
            float yaw = (hash & 1023u) / 1023f * 360f;
            float x = radius * (.82f + ((hash >> 10) & 31u) / 31f * .34f);
            float z = radius * (.74f + ((hash >> 15) & 31u) / 31f * .42f);
            float y = CampusLayout.GroundHeight(p) + .014f;
            var center = new Vector3(p.x, y, p.z);
            batch.Ball(m.GrassShade, center, new Vector3(x, .018f, z), yaw, 9, 2);
            if (!leafLitter || (hash & 3u) != 0) return;
            float ox = (((hash >> 20) & 15u) / 15f - .5f) * radius * .65f;
            float oz = (((hash >> 24) & 15u) / 15f - .5f) * radius * .65f;
            batch.Ball(m.LeafDark, new Vector3(p.x + ox, y + .025f, p.z + oz),
                new Vector3(x * .58f, .014f, z * .37f), yaw + 47f, 7, 2);
        }

        private static uint ContactHash(Vector3 p)
        {
            unchecked
            {
                uint x = (uint)Mathf.RoundToInt(p.x * 8f);
                uint z = (uint)Mathf.RoundToInt(p.z * 8f);
                uint hash = x * 0x9E3779B9u ^ z * 0x85EBCA6Bu;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                return hash ^ (hash >> 15);
            }
        }

        private static void Tree(Transform root, CampusMeshBatch b, CampusMaterials m, System.Random r, Vector3 p, float h)
        {
            if (CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, p, h)) return;
            float sway = Next(r, .68f) - .34f;
            var fork = p + new Vector3(sway, h * .60f, .04f);
            b.Rod(m.Trunk, p, fork, h * .036f, h * .017f, 7);
            b.Rod(m.Trunk, fork, p + new Vector3(sway * 1.32f, h * .87f, .12f), h * .017f, .033f, 6);
            float spread = h * (.26f + Next(r, .10f));
            for (int branch = 0; branch < 5; ++branch)
            {
                float bearing = branch * 2 * Mathf.PI / 5 + Next(r, .65f);
                Vector3 radial = new Vector3(Mathf.Cos(bearing), 0, Mathf.Sin(bearing));
                Vector3 crown = p + radial * (spread * (0.35f + Next(r, .54f))) + Vector3.up * (h * (.67f + Next(r, .18f)));
                b.Rod(m.Trunk, fork, crown, h * .014f, .043f, 5);
                float radius = spread * (.52f + Next(r, .24f));
                b.Ball(branch % 3 == 0 ? m.LeafDark : m.Leaf, crown, new Vector3(radius * 1.19f, radius * .70f, radius), bearing * Mathf.Rad2Deg, 12, 7);
                Vector3 tangent = Vector3.Cross(Vector3.up, radial);
                b.Ball(m.Leaf, crown + tangent * (radius * .65f) - Vector3.up * (radius * .15f),
                    new Vector3(radius * .51f, radius * .37f, radius * .60f), 90 + bearing * Mathf.Rad2Deg, 9, 6);
                b.Ball(branch % 4 == 0 ? m.LeafLight : m.Leaf, crown + radial * (radius * .42f) + Vector3.up * (radius * .34f),
                    new Vector3(radius * .69f, radius * .56f, radius * .69f), bearing * Mathf.Rad2Deg, 9, 6);
            }
            b.Ball(m.LeafLight, p + new Vector3(sway, h * .91f, 0), new Vector3(spread * .68f, spread * .53f, spread * .66f), Next(r, 360), 13, 7);
        }

        private static void Plant(Transform root, CampusMeshBatch b, CampusMaterials m, System.Random r, Vector3 p, bool flowers)
        {
            float radius = .36f + Next(r, .59f);
            if (!CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Shrub, p, .64f + radius * .24f))
                b.Ball(flowers ? m.LeafLight : m.Leaf, p + Vector3.up * .27f, new Vector3(radius, .38f, radius * .73f), Next(r, 360), 7, 4);
            if (!flowers) return;
            for (int i = 0; i < 4; ++i)
            {
                Vector3 flower = p + new Vector3((Next(r, 2) - 1) * radius * .66f, .48f + Next(r, .14f), (Next(r, 2) - 1) * radius * .53f);
                b.Ball(i % 2 == 0 ? m.BookGold : m.Orange, flower, new Vector3(.075f, .066f, .075f), 0, 5, 3);
            }
        }

        private static void Boundary(Transform parent, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Campus woodland edge").transform;
            var b = new CampusMeshBatch(root);
            void Rail(Vector3 a, Vector3 c)
            {
                Vector3 delta = c - a;
                if (delta.sqrMagnitude < .01f) return;
                if (!CampusRebuiltCivil.TryPerimeterFence(root, a, c)) Fence(b, m, a, c);
                CampusGeometry.Collider(root, "Perimeter hedge and rail", (a + c) * .5f + Vector3.up * .68f,
                    new Vector3(.40f, 1.42f, delta.magnitude + .09f), Quaternion.LookRotation(delta).eulerAngles.y);
            }
            System.Action<Vector3, Vector3> addRail = Rail;
            Vector2[] outline = CampusSitePlan.Boundary;
            for (int i = 0; i < outline.Length; ++i)
            {
                Vector3 from = CampusSitePlan.World(outline[i]);
                Vector3 to = CampusSitePlan.World(outline[(i + 1) % outline.Length]);
                float length = Vector3.Distance(from, to);
                if (length < .15f) continue;
                Vector3 direction = (to - from) / length;
                for (float d = 0; d < length; d += 6f)
                    CampusGateModels.PerimeterPanel(from + direction * d, from + direction * Mathf.Min(d + 6f, length), addRail);
            }
            b.Flush("Low rails and curved planted perimeter");
        }

        private static void Fence(CampusMeshBatch b, CampusMaterials m, Vector3 from, Vector3 to)
        {
            b.Beam(m.Curbs, from + Vector3.up * .33f, to + Vector3.up * .33f, .52f, .67f);
            b.Beam(m.Metal, from + Vector3.up * 1.37f, to + Vector3.up * 1.37f, .065f, .075f);
            b.Beam(m.Metal, from + Vector3.up * .81f, to + Vector3.up * .81f, .06f, .061f);
            float length = Vector3.Distance(from, to);
            Vector3 direction = (to - from).normalized;
            for (float i = 0; i < length; i += .73f)
            {
                var post = from + direction * i;
                b.Box(m.Metal, post + Vector3.up * 1.046f, new Vector3(.065f, .685f, .065f));
                if (Mathf.RoundToInt(i / .73f) % 3 == 0)
                    b.Ball(m.LeafDark, post + Vector3.up * .46f, new Vector3(.92f, .68f, .79f), 0, 7, 5);
            }
            for (float i = 0; i < length; i += 7.3f)
            {
                var post = from + direction * i;
                b.Box(m.Limestone, post + Vector3.up * .71f, new Vector3(.58f, 1.42f, .56f));
                b.Box(m.Curbs, post + Vector3.up * 1.46f, new Vector3(.68f, .14f, .67f));
            }
        }
    }
}
