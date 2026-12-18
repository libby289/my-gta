using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusDressing
    {
        internal static void Exteriors(Transform root, CampusMaterials materials)
        {
            var details = CampusGeometry.Child(root, "Surface furniture and road hardware").transform;
            var batch = new CampusMeshBatch(details);
            var roadHardware = new CampusRebuiltProps.SurfaceBatch(details);
            foreach (CampusRoute route in CampusSitePlan.Routes)
            {
                if (!route.Paved) continue;
                for (int i = 1; i < route.Points.Length; ++i)
                {
                    Vector3 start = CampusSitePlan.World(route.Points[i - 1]);
                    Vector3 end = CampusSitePlan.World(route.Points[i]);
                    Vector3 along = (end - start).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, along);
                    float yaw = Quaternion.LookRotation(along).eulerAngles.y + 90;
                    for (float d = 9f; d < Vector3.Distance(start, end) - 3f; d += 17f)
                    {
                        Vector3 at = start + along * d;
                        if (CampusLayout.LakeDistance(at) < 10f) continue;
                        PlaceRoadHardware(roadHardware, batch, materials, at, right, route.Width, yaw, d < 11f);
                    }
                }
            }
            BicycleStation(details, batch, materials, CampusSitePlan.At(-89, -156), 88, 5);
            BicycleStation(details, batch, materials, CampusSitePlan.At(-374, 233), 180, 6);
            BicycleStation(details, batch, materials, CampusSitePlan.At(58, 84), 90, 4);
            BicycleStation(details, batch, materials, CampusSitePlan.At(335, 394), 180, 3);
            // Keep the aprons' approach lanes and both sides of the pedestrian filters clear.
            void GateRack(CampusFrontage site, float x, float z, float yaw, int count) =>
                BicycleStation(details, batch, materials, site.Center + site.Rotation * new Vector3(x, .073f, z), site.Yaw + yaw, count);
            GateRack(CampusSitePlan.Dorms, -7.54f, -9.53f, -90, 6);
            GateRack(CampusSitePlan.Dorms, 7.48f, -20.12f, 90, 4);
            GateRack(CampusSitePlan.East, 32.24f, -10.62f, 90, 5);
            TransitStop(details, batch, materials, CampusSitePlan.At(146, 497));
            Wayfinding(details, batch, materials, CampusSitePlan.At(150, 544), 180, "励人湖 · 东风广场", "LIREN LAKE / DONGFENG PLAZA");
            Wayfinding(details, batch, materials, CampusSitePlan.At(-91, -120), 175, "翡翠湖图书馆", "FEICUI LIBRARY");
            Wayfinding(details, batch, materials, CampusSitePlan.At(-7, -10), 90, "白鹭桥", "WHITE EGRET BRIDGE");
            Wayfinding(details, batch, materials, CampusSitePlan.At(181, 136), 180, "翡翠科教楼", "SCIENCE CENTRE");
            Wayfinding(details, batch, materials, CampusSitePlan.At(328, 31), 90, "实验区 · 工程培训中心", "LABS / ENGINEERING");
            Wayfinding(details, batch, materials, CampusSitePlan.At(302, 13), -90, "香樟东路", "XIANGZHANG E. RD.");
            Wayfinding(details, batch, materials, CampusSitePlan.At(-287, 8), 180, "广玉兰路", "GUANGYULAN RD.");
            Wayfinding(details, batch, materials, CampusSitePlan.At(-151, 187), 120, "香樟西路", "XIANGZHANG W. RD.");
            Wayfinding(details, batch, materials, CampusSitePlan.At(37, 13), 180, "合欢路 · 教学区", "HEHUAN RD. / TEACHING");
            Wayfinding(details, batch, materials, CampusSitePlan.At(78, 440), 180, "教育超市 · 工大书店", "CAMPUS MARKET / BOOKSHOP");
            Wayfinding(details, batch, materials, CampusSitePlan.At(147, 398), -90, "校医院 · 综合服务", "CAMPUS CLINIC / SERVICES");
            Wayfinding(details, batch, materials, CampusSitePlan.At(-258, 243), 180, "南苑超市 · 学生公寓", "NANYUAN MARKET / RESIDENCES");
            roadHardware.Flush();
            batch.Flush("Street fixture fallback meshes");
        }

        private static void PlaceRoadHardware(CampusRebuiltProps.SurfaceBatch hardware, CampusMeshBatch batch,
            CampusMaterials materials, Vector3 at, Vector3 right, float width, float yaw, bool accessCover)
        {
            Vector3 drain = at + right * (width * .5f - .18f) + Vector3.up * .035f;
            if (!hardware.TryAdd("Drain", drain, yaw)) Drain(batch, materials, drain, yaw);
            if (!accessCover) return;
            Vector3 lid = at - right * 1.47f + Vector3.up * .036f;
            if (!hardware.TryAdd("Manhole", lid, 0f)) AccessCover(batch, materials, lid, .32f);
        }

        internal static void Facade(CampusMeshBatch batch, CampusBuilding data, CampusMaterials m)
        {
            float front = -data.Depth * .5f;
            bool academic = data.Kind == CampusBuildingKind.Lecture || data.Kind == CampusBuildingKind.Science;
            var coping = new Vector3(data.Width + .82f, .14f, data.Depth + .82f);
            batch.Box(m.Metal, new Vector3(0, data.Height + .24f, 0), new Vector3(coping.x, coping.y, .115f));
            batch.Box(m.Limestone, new Vector3(0, .42f, front - .091f), new Vector3(data.Width + .20f, .23f, .155f));
            for (int side = -1; side <= 1; side += 2)
            {
                float corner = data.Width * .5f * side;
                batch.Rod(m.DarkTrim, new Vector3(corner - side * .32f, .58f, front - .145f),
                    new Vector3(corner - side * .32f, data.Height - .28f, front - .145f), .064f, .064f, 9);
                if (data.Kind == CampusBuildingKind.Library)
                {
                    var position = new Vector3(side * 9.9f, 0, front - 3.36f);
                    batch.Box(m.Curbs, position + Vector3.up * .20f, new Vector3(3.35f, .40f, 1.42f));
                    batch.Box(m.Limestone, position + Vector3.up * .41f, new Vector3(3.49f, .09f, 1.55f));
                    for (int index = -2; index <= 2; ++index)
                        batch.Ball(index % 2 == 0 ? m.Leaf : m.LeafLight, position + new Vector3(index * .57f, .56f, 0),
                            new Vector3(.55f, .31f, .52f), 0, 11, 6);
                }
                if (data.Kind == CampusBuildingKind.Residence || academic)
                {
                    for (float offset = 3.8f; offset < data.Width * .5f - 3; offset += 4.25f)
                    {
                        float x = side * offset;
                        batch.Box(academic ? m.Limestone : m.Brick, new Vector3(x, data.Height * .555f, front - .175f),
                            new Vector3(academic ? .18f : .12f, data.Height - 4.45f, .26f));
                    }
                }
            }
            float rooftopZ = data.Depth * .22f;
            for (int i = 0; i < (academic ? 4 : 2); i++)
            {
                Vector3 cap = new Vector3((i - .65f) * 2.34f, data.Height + .44f, rooftopZ);
                batch.Box(m.Curbs, cap, new Vector3(1.65f, .75f, 1.03f));
                batch.Box(m.DarkTrim, cap + Vector3.up * .40f, new Vector3(1.72f, .09f, 1.10f));
                for (int slat = 0; slat < 4; slat++)
                    batch.Box(m.Metal, cap + new Vector3(0, -.23f + slat * .13f, -.53f), new Vector3(1.31f, .033f, .048f));
            }
            if (data.Kind == CampusBuildingKind.Sport)
                for (int i = -5; i <= 5; i++)
                    batch.Box(m.Jade, new Vector3(i * 3.95f, data.Height - .59f, front - .27f), new Vector3(3.71f, .43f, .57f));
        }

        private static void Drain(CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            b.Box(m.DarkTrim, p, new Vector3(.58f, .017f, .27f), yaw);
            for (int i = -4; i <= 4; ++i)
                b.Box(m.Metal, p + q * new Vector3(i * .054f, .011f, 0), new Vector3(.027f, .012f, .22f), yaw);
        }

        private static void AccessCover(CampusMeshBatch b, CampusMaterials m, Vector3 p, float radius)
        {
            b.Rod(m.DarkTrim, p - Vector3.up * .011f, p + Vector3.up * .012f, radius, radius, 28);
            for (int i = -4; i <= 4; i++)
            {
                float x = i * radius * .19f;
                float z = Mathf.Sqrt(radius * radius - x * x) * 1.72f;
                b.Box(m.Metal, p + new Vector3(x, .015f, 0), new Vector3(.015f, .007f, z));
            }
        }

        private static void TransitStop(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            bool hasShelter = CampusRebuiltProps.TryPlace("ShuttleShelter", root, p, 0f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 post = p + new Vector3(x * .95f, 1.33f, z * 2.78f);
                    if (!hasShelter) b.Box(m.Metal, post, new Vector3(.09f, 2.66f, .09f));
                    CampusGeometry.Collider(root, "Shuttle stop post", post, new Vector3(.11f, 2.66f, .11f));
                }
            if (!hasShelter)
            {
                b.Box(m.DarkTrim, p + new Vector3(0, 2.68f, 0), new Vector3(2.45f, .18f, 6.18f));
                b.Box(m.Jade, p + new Vector3(.96f, .84f, 0), new Vector3(.11f, 1.54f, 5.46f));
                b.Box(m.Wood, p + new Vector3(.58f, .48f, -.27f), new Vector3(.55f, .09f, 3.62f));
                b.Box(m.Lamp, p + new Vector3(0, 2.56f, 0), new Vector3(.062f, .022f, 4.95f));
                b.Box(m.Ink, p + new Vector3(0, 2.38f, -2.99f), new Vector3(2.36f, .36f, .10f));
            }
            CampusArchitecture.Sign(root, "Shuttle stop · south gate", "校 园 电 车 · 南 门 站", p + new Vector3(0, 2.40f, -3.05f), .41f,
                CampusMaterials.Paint("EADBB9"), chinese: true);
        }

        private static void Wayfinding(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw, string name, string english)
        {
            if (!CampusRebuiltProps.TryPlace("Wayfinding", root, p, yaw))
            {
                b.Box(m.Metal, p + Vector3.up * 1.12f, new Vector3(.095f, 2.24f, .095f), yaw);
                b.Box(m.Ink, p + Vector3.up * 1.72f, new Vector3(2.68f, .61f, .11f), yaw);
            }
            var facing = Quaternion.Euler(0, yaw, 0);
            CampusArchitecture.Sign(root, name, name, p + facing * new Vector3(0, 1.84f, -.061f), .44f,
                CampusMaterials.Paint("EEDDBB"), yaw, chinese: true);
            CampusArchitecture.Sign(root, name + " · English", english, p + facing * new Vector3(0, 1.61f, -.061f), .25f,
                CampusMaterials.Paint("B8D0C9"), yaw);
        }

        private static void BicycleStation(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw, int count)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Material[] framePaint = { m.Jade, m.Orange, m.Metal, m.Amber };
            string[] bikes = { "BicycleJade", "BicycleRust", "BicycleSlate", "BicycleOchre" };
            var station = CampusGeometry.Child(root, "Bicycle station").transform;
            station.localPosition = p;
            station.localRotation = q;
            for (int rack = 0; rack <= count; rack++)
            {
                // The new rack pivots at its center, half the width from the original left foot.
                Vector3 leftFoot = new Vector3((rack - count * .5f) * .79f, 0, .61f);
                if (CampusRebuiltProps.TryPlace("BikeRack", station, leftFoot + Vector3.right * .185f, 0f)) continue;

                Vector3 basePos = p + q * leftFoot;
                b.Beam(m.Metal, basePos, basePos + Vector3.up * .54f, .033f, .034f);
                b.Beam(m.Metal, basePos + Vector3.up * .54f, basePos + q * new Vector3(.18f, .71f, 0), .033f, .034f);
                b.Beam(m.Metal, basePos + q * new Vector3(.18f, .71f, 0), basePos + q * new Vector3(.37f, .54f, 0), .033f, .034f);
                b.Beam(m.Metal, basePos + q * new Vector3(.37f, .54f, 0), basePos + q * new Vector3(.37f, 0, 0), .033f, .034f);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 origin = new Vector3((i - (count - 1) * .5f) * .79f, .009f, .05f * (i % 3));
                float turn = -5 * (i % 3);
                if (!CampusRebuiltProps.TryPlace(bikes[i % bikes.Length], station, origin, turn))
                    Bike(b, m, framePaint[i % framePaint.Length], p + q * origin, yaw + turn);
            }
            CampusGeometry.Collider(root, "Bicycle rack", p, new Vector3(count * .80f + .30f, .80f, 1.95f), yaw).center = Vector3.up * .40f;
        }

        private static void Bike(CampusMeshBatch b, CampusMaterials m, Material frame, Vector3 origin, float yaw)
        {
            const float radius = .305f;
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            Vector3 P(float x, float y, float z) => origin + q * new Vector3(x, y, z);
            void Bar(Vector3 a, Vector3 c, Material skin, float size) => b.Beam(skin, a, c, size, size);
            for (int wheel = -1; wheel <= 1; wheel += 2)
            {
                const int segments = 20;
                float z = wheel * .54f;
                for (int a = 0; a < segments; a++)
                {
                    float t0 = a * Mathf.PI * 2 / segments;
                    float t1 = (a + 1) * Mathf.PI * 2 / segments;
                    Vector3 from = P(0, radius + Mathf.Cos(t0) * radius, z + Mathf.Sin(t0) * radius);
                    Vector3 to = P(0, radius + Mathf.Cos(t1) * radius, z + Mathf.Sin(t1) * radius);
                    Bar(from, to, m.Ink, .039f);
                    if (a % 2 == 0) Bar(P(0, radius, z), from, m.Metal, .018f);
                }
            }
            Vector3 rear = P(0, radius, -.54f), pedal = P(0, .32f, -.09f), head = P(0, .71f, .31f), saddle = P(0, .76f, -.29f);
            foreach (var pair in new[] { (rear, saddle), (rear, pedal), (pedal, saddle), (pedal, head), (saddle, head) })
                Bar(pair.Item1, pair.Item2, frame, .039f);
            Bar(head, P(0, radius, .54f), frame, .038f);
            Bar(head, P(0, .91f, .36f), m.Metal, .031f);
            Bar(P(-.22f, .90f, .34f), P(.22f, .90f, .34f), m.Ink, .042f);
            b.Box(m.Ink, saddle + Vector3.up * .05f, new Vector3(.14f, .045f, .25f), yaw);
        }
    }
}
