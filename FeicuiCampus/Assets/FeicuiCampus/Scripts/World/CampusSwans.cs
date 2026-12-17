using System;
using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusSwans : MonoBehaviour
    {
        private const int RouteSegments = 96;
        private const float BankClearance = 3.35f;
        private static readonly Vector3 NeckPivot = new Vector3(0, .25f, .54f);

        // Centre (x, z) and radii as fractions of the lake bounds, ordered north to south.
        private static readonly Vector4[] Pockets =
        {
            new Vector4(.44f, .905f, .102f, .034f),
            new Vector4(.179f, .852f, .087f, .027f),
            new Vector4(.306f, .717f, .089f, .030f),
            new Vector4(.61f, .340f, .086f, .058f),
            new Vector4(.485f, .194f, .067f, .039f),
            new Vector4(.891f, .147f, .058f, .036f)
        };

        private sealed class Route
        {
            internal readonly Vector3[] Points = new Vector3[RouteSegments + 1];
            internal readonly float[] Distances = new float[RouteSegments + 1];
            internal float Length => Distances[RouteSegments];

            internal Vector3 At(float distance)
            {
                distance = Mathf.Repeat(distance, Length);
                int next = Array.BinarySearch(Distances, distance);
                if (next >= 0) return Points[next];

                next = ~next;
                float blend = Mathf.InverseLerp(Distances[next - 1], Distances[next], distance);
                return Vector3.Lerp(Points[next - 1], Points[next], blend);
            }
        }

        private sealed class Bird
        {
            internal Transform Body, Neck;
            internal Route Loop;
            internal float Distance, Speed, Phase, NextWake, Turn;
        }

        private readonly List<Bird> _birds = new List<Bird>(Pockets.Length);
        private CampusWater _water;
        private Mesh _bodyMesh, _headMesh;

        internal static void Build(Transform parent, CampusMaterials materials, CampusWater water)
        {
            var flock = CampusGeometry.Child(parent, "Liren Lake · black swans").AddComponent<CampusSwans>();
            flock._water = water;
            Rect bounds = CampusSitePlan.LakeBounds;
            float now = Time.time;
            for (int i = 0; i < Pockets.Length; i++)
            {
                float turn = i % 2 == 0 ? 1 : -1;
                Route route = FindRoute(bounds, Pockets[i], turn);
                if (route != null) flock.AddBird(materials, route, i, now, turn);
            }
        }

        private static Route FindRoute(Rect bounds, Vector4 pocket, float turn)
        {
            Vector2 center = new Vector2(bounds.xMin + pocket.x * bounds.width, bounds.yMin + pocket.y * bounds.height);
            Vector2 radius = new Vector2(Mathf.Min(pocket.z * bounds.width, 13.5f), Mathf.Min(pocket.w * bounds.height, 15f));
            if (radius.x < 2.5f || radius.y < 2.5f) return null;

            // Use full-width exclusion strips, including clearance for the bird at the deck edges.
            float whiteEgretClearance = Mathf.Max(5.2f, bounds.height * .021f);
            float gardenCrossingClearance = Mathf.Max(8.8f, bounds.height * .040f);
            var route = new Route();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float shrink = 1f - attempt * .20f;
                bool safe = true;
                for (int i = 0; i < RouteSegments; i++)
                {
                    float angle = turn * i * (2f * Mathf.PI / RouteSegments);
                    Vector2 point = center + new Vector2(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y) * shrink;
                    Vector3 world = CampusSitePlan.World(point);
                    if (Mathf.Abs(world.z - CampusLayout.BridgeZ) < whiteEgretClearance
                        || Mathf.Abs(world.z - CampusLayout.MainRoad) < gardenCrossingClearance
                        || CampusPrecincts.OnCrossing(world, 2.2f) || CampusLayout.LakeDistance(world) > -BankClearance)
                    {
                        safe = false;
                        break;
                    }
                    route.Points[i] = world;
                    if (i > 0) route.Distances[i] = route.Distances[i - 1] + Vector3.Distance(world, route.Points[i - 1]);
                }
                if (!safe) continue;

                // Chords are under one metre, leaving room for the hull between checked samples.
                route.Points[RouteSegments] = route.Points[0];
                route.Distances[RouteSegments] = route.Distances[RouteSegments - 1]
                    + Vector3.Distance(route.Points[RouteSegments - 1], route.Points[0]);
                return route;
            }
            return null;
        }

        private void AddBird(CampusMaterials materials, Route route, int index, float now, float turn)
        {
            Transform body, neck;
            if (_birds.Count == 0)
            {
                body = CampusGeometry.Child(transform, "Black swan").transform;
                neck = CampusGeometry.Child(body, "Neck pivot").transform;
                neck.localPosition = NeckPivot;
                if (!CampusRebuiltNature.TryBuildSwan(body, neck))
                {
                    _bodyMesh = BuildBody(body, materials);
                    _headMesh = BuildHead(neck, materials);
                }
            }
            else
            {
                Bird prototype = _birds[0];
                body = Instantiate(prototype.Body, transform, false);
                neck = body.GetChild(prototype.Neck.GetSiblingIndex());
            }
            body.name = "Black swan " + (index + 1);
            body.localScale = Vector3.one * (.95f + (index % 3) * .065f);
            var bird = new Bird
            {
                Body = body, Neck = neck, Loop = route, Turn = turn,
                Distance = route.Length * Mathf.Repeat(.57f + index * .183f, 1f),
                Phase = 1.93f * index,
                Speed = 1.03f + (index % 4) * .105f,
                NextWake = now + .16f + .11f * index
            };
            _birds.Add(bird);
            Pose(bird, now);
        }

        private void Update()
        {
            float now = Time.time;
            foreach (Bird bird in _birds)
            {
                float glide = 1 + Mathf.Sin(now * 3.35f + bird.Phase) * .11f;
                bird.Distance = Mathf.Repeat(bird.Distance + bird.Speed * glide * Time.deltaTime, bird.Loop.Length);
                Vector3 forward = Pose(bird, now);
                if (now < bird.NextWake) continue;

                bird.NextWake = now + .70f + .09f * Mathf.Cos(now * 2.2f + bird.Phase);
                _water.SwanWake(bird.Body.position + forward * .23f, forward);
            }
        }

        private static Vector3 Pose(Bird bird, float now)
        {
            Vector3 position = bird.Loop.At(bird.Distance);
            Vector3 forward = (bird.Loop.At(bird.Distance + .64f) - bird.Loop.At(bird.Distance - .64f)).normalized;
            float paddle = now * 3.35f + bird.Phase;
            float swell = now * 1.46f + bird.Phase;
            position.y = CampusLayout.WaterHeight + Mathf.Sin(swell) * .034f + Mathf.Sin(paddle) * .014f;
            bird.Body.SetPositionAndRotation(position, Quaternion.LookRotation(forward) * Quaternion.Euler(
                Mathf.Cos(paddle) * 1.55f, 0, bird.Turn * 1.2f + Mathf.Sin(swell + .6f) * 2.25f));
            bird.Neck.localRotation = Quaternion.Euler(Mathf.Sin(paddle - .65f) * 3.1f,
                Mathf.Sin(now * .69f + bird.Phase) * 8.2f, Mathf.Sin(swell + .9f) * 2.1f);
            return forward;
        }

        private static Mesh BuildBody(Transform body, CampusMaterials materials)
        {
            int meshChildIndex = body.childCount;
            Material plumage = materials.Solid("Black swan · plumage", "202731", .39f);
            Material wing = materials.Solid("Black swan · folded wings", "2D3742", .49f);
            Material feather = materials.Solid("Black swan · curled feathers", "3B4652", .46f);
            var batch = new CampusMeshBatch(body);
            batch.Ball(plumage, new Vector3(0, .18f, -.14f), new Vector3(.475f, .36f, .92f), 0, 20, 12);
            batch.Ball(plumage, new Vector3(0, .225f, .43f), new Vector3(.355f, .305f, .46f), 0, 16, 9);
            batch.Ball(wing, new Vector3(0, .22f, -.83f), new Vector3(.31f, .19f, .42f), 0, 12, 8);
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Ball(wing, new Vector3(side * .286f, .36f, -.23f), new Vector3(.214f, .218f, .656f), side * 8, 16, 9);
                var raised = new Vector3(side * .55f, 1, 0).normalized;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 start = new Vector3(side * (.175f + .060f * i), .549f - .047f * i, .15f - i * .086f);
                    Vector3 tip = new Vector3(side * (.116f + .064f * i), .535f - .035f * i, -.91f - .065f * i);
                    Feather(batch, i % 2 == 0 ? feather : wing, start, tip, raised, .16f - .014f * i);
                }
            }
            batch.Flush("Black swan · hull and folded feathers");
            return body.GetChild(meshChildIndex).GetComponent<MeshFilter>().sharedMesh;
        }

        private static void Feather(CampusMeshBatch batch, Material paint, Vector3 start, Vector3 tip, Vector3 up, float width)
        {
            Vector3 middle = Vector3.Lerp(start, tip, .46f);
            Vector3 across = Vector3.Cross(tip - start, up).normalized * (width * .5f);
            Vector3 ridge = middle + up * .066f;
            batch.Triangle(paint, start, middle + across, ridge);
            batch.Triangle(paint, start, ridge, middle - across);
            batch.Triangle(paint, middle + across, tip, ridge);
            batch.Triangle(paint, ridge, tip, middle - across);
            batch.Triangle(paint, start, middle - across, middle + across);
            batch.Triangle(paint, middle + across, middle - across, tip);
        }

        private static Mesh BuildHead(Transform neck, CampusMaterials materials)
        {
            Material plumage = materials.Solid("Black swan · plumage", "202731", .39f);
            Material bill = materials.Solid("Black swan · coral bill", "CC534E", .48f);
            Material band = materials.Solid("Black swan · pale bill band", "E9D9C4", .42f);
            Material iris = materials.Solid("Black swan · russet eyes", "92554B", .54f);
            Material eye = materials.Solid("Black swan · pupil", "10171D", .58f);
            var batch = new CampusMeshBatch(neck);
            AddNeck(batch, plumage);
            batch.Ball(plumage, new Vector3(0, 1.362f, .847f) - NeckPivot, new Vector3(.145f, .126f, .19f), 0, 16, 9);
            batch.Ball(bill, new Vector3(0, 1.326f, 1.033f) - NeckPivot, new Vector3(.102f, .059f, .169f), 0, 14, 8);
            batch.Ball(band, new Vector3(0, 1.311f, 1.153f) - NeckPivot, new Vector3(.077f, .044f, .048f), 0, 12, 6);
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Ball(iris, new Vector3(side * .124f, 1.394f, .903f) - NeckPivot, new Vector3(.023f, .029f, .031f), 0, 10, 6);
                batch.Ball(eye, new Vector3(side * .143f, 1.396f, .905f) - NeckPivot, new Vector3(.010f, .019f, .021f), 0, 10, 6);
            }
            batch.Flush("Black swan · curved neck and head");
            return neck.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
        }

        private static void AddNeck(CampusMeshBatch batch, Material plumage)
        {
            // x and y are the centreline height and forward distance. z is the radius.
            Vector3[] sections =
            {
                new Vector3(.23f, .50f, .235f), new Vector3(.42f, .701f, .186f),
                new Vector3(.64f, .762f, .130f), new Vector3(.86f, .691f, .105f),
                new Vector3(1.07f, .594f, .094f), new Vector3(1.248f, .612f, .104f),
                new Vector3(1.366f, .729f, .113f), new Vector3(1.359f, .857f, .108f)
            };
            const int sides = 16, stepsPerSection = 3;
            Vector3[] lower = new Vector3[sides], upper = new Vector3[sides];
            int steps = (sections.Length - 1) * stepsPerSection;
            for (int i = 0; i <= steps; i++)
            {
                int section = Mathf.Min(i / stepsPerSection, sections.Length - 2);
                float t = (i - section * stepsPerSection) / (float)stepsPerSection;
                Vector3 a = sections[Mathf.Max(0, section - 1)], b = sections[section];
                Vector3 c = sections[section + 1], d = sections[Mathf.Min(sections.Length - 1, section + 2)];
                Vector3 cubic = -a + 3 * b - 3 * c + d;
                Vector3 quadratic = 2 * a - 5 * b + 4 * c - d;
                Vector3 sectionPoint = b + .5f * t * ((c - a) + t * (quadratic + t * cubic));
                Vector3 derivative = (c - a) + t * (2 * quadratic + 3 * t * cubic);
                Vector3 center = new Vector3(0, sectionPoint.x, sectionPoint.y) - NeckPivot;
                var tangent = new Vector3(0, derivative.x, derivative.y).normalized;
                Vector3 other = Vector3.Cross(tangent, Vector3.right);
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * (2f * Mathf.PI / sides);
                    upper[side] = center + (Vector3.right * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * sectionPoint.z;
                }
                if (i > 0)
                    for (int side = 0; side < sides; side++)
                    {
                        int next = (side + 1) % sides;
                        batch.Quad(plumage, lower[side], lower[next], upper[next], upper[side]);
                    }
                (lower, upper) = (upper, lower);
            }
        }

        private void OnDestroy()
        {
            if (_bodyMesh) Destroy(_bodyMesh);
            if (_headMesh) Destroy(_headMesh);
        }
    }
}
