using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    // Long, divided avenues use one planting row to the right of each surveyed
    // direction. Spacing is measured along the polyline, independent of its vertices.
    internal static class CampusAvenues
    {
        internal static void Build(Transform root, CampusMaterials m, CampusStreetlights lights)
        {
            var group = CampusGeometry.Child(root, "City avenues · verges").transform;
            var tiles = new Dictionary<Vector2Int, CampusMeshBatch>();
            var occupied = new List<Vector3>(600);
            var random = new System.Random(99217);
            foreach (var route in CampusSitePlan.CityRoutes)
            {
                if (route.Width < 6.1f) continue;
                float d = 8.6f;
                int sample = 0;
                for (int i = 1; i < route.Points.Length; ++i)
                {
                    Vector3 a = CampusSitePlan.World(route.Points[i-1]);
                    Vector3 b = CampusSitePlan.World(route.Points[i]);
                    Vector3 forward = (b-a).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, forward);
                    float length = Vector3.Distance(a, b);
                    for (; d < length; d += 12.7f, ++sample)
                    {
                        bool lamp = sample % 4 == 1;
                        Vector3 p = a + forward * d + side * (route.Width * .5f + (lamp ? 2.7f : 3.95f));
                        if (CampusSitePlan.ContainsCampus(p) || CampusSitePlan.OnRoute(p, lamp ? .25f : 1f, false)
                            || CampusSitePlan.NearStation(CampusSitePlan.Plan(p), 5f) || CampusSitePlan.InForecourt(p, 1.2f)
                            || (p-CampusMetro.Exit1).sqrMagnitude < 256 || (p-CampusMetro.Exit2).sqrMagnitude < 256
                            || (p-CampusMetro.Exit3).sqrMagnitude < 256 || (p-CampusSitePlan.Gate).sqrMagnitude < 1100f)
                            continue;
                        bool crowded = false;
                        foreach (var previous in occupied)
                            if ((p-previous).sqrMagnitude < 49f) { crowded = true; break; }
                        if (crowded) continue;
                        occupied.Add(p);
                        if (!lamp)
                        {
                            CampusRebuiltNature.TryAdd(group, CampusRebuiltNature.Kind.Broadleaf, p,
                                7.6f + (float)random.NextDouble() * 2.75f);
                            continue;
                        }

                        var tile = new Vector2Int(Mathf.FloorToInt(p.x / 120f), Mathf.FloorToInt(p.z / 120f));
                        if (!tiles.TryGetValue(tile, out var batch))
                            tiles.Add(tile, batch = new CampusMeshBatch(group));
                        StreetLight(batch, lights, m, p, -side);
                    }
                    d -= length;
                }
            }
            foreach (var pair in tiles) pair.Value.Flush("Avenue lamps " + pair.Key);
        }

        // Shared light pool limits simultaneous lights at night, including at metro exits.
        private static void StreetLight(CampusMeshBatch b, CampusStreetlights lights, CampusMaterials m,
            Vector3 foot, Vector3 overRoad)
        {
            var up = Vector3.up;
            var neck = foot + up*7.7f;
            var tip = neck + up*.57f + overRoad*2.5f;
            float yaw = Quaternion.LookRotation(overRoad).eulerAngles.y;
            b.Rod(m.Curbs, foot, foot + up*.16f, .29f, .26f, 8);
            b.Rod(m.DarkTrim, foot + up*.16f, foot + up*1.05f, .184f, .139f, 8);
            b.Rod(m.Metal, foot + up*1.05f, neck + up*.18f, .128f, .059f, 9);
            b.Rod(m.White, foot + up*1.08f, foot + up*1.14f, .136f, .136f, 8);
            b.Beam(m.Metal, neck, tip, .102f, .102f);
            b.Beam(m.Metal, neck - up*.66f, Vector3.Lerp(neck, tip, .62f), .054f, .054f);
            b.Box(m.DarkTrim, tip, new(.39f, .13f, .91f), yaw);
            b.Box(m.Lamp, tip - up*.075f, new(.32f, .024f, .77f), yaw);
            lights.Add(tip - up*.16f);
        }
    }
}
