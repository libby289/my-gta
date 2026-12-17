using UnityEngine;

namespace FeicuiCampus
{
    // Generated from Art/Rebuild/Colleges/CampusColleges.cs.in and OSM geometry.
    // Use the campus root (X east, Z north, Y up). No legacy site scaling.
    public sealed class CampusColleges : MonoBehaviour
    {
        // OSM © OpenStreetMap contributors (ODbL). Metres relative to fit_site.ORIGIN.
        internal static readonly Vector2[][] Footprints =
        {
            // way/324908686
            new[] { new Vector2(-245.6912f, 111.2172f), new Vector2(-184.5567f, 110.8503f), new Vector2(-185.0672f, 25.4303f), new Vector2(-246.2111f, 25.7972f) },
            // way/330067524
            new[] { new Vector2(339.4301f, 62.9253f), new Vector2(344.3647f, 63.0253f), new Vector2(354.9997f, 63.0476f), new Vector2(379.4364f, 63.1921f), new Vector2(390.0998f, 63.0476f), new Vector2(397.5868f, 63.0698f), new Vector2(397.3221f, 75.8572f), new Vector2(339.1749f, 75.8239f) },
            // way/330067525
            new[] { new Vector2(344.3647f, 63.0253f), new Vector2(354.9997f, 63.0476f), new Vector2(355.0280f, 44.6559f), new Vector2(344.3836f, 44.6448f) },
            // way/330067526
            new[] { new Vector2(340.2053f, 44.4780f), new Vector2(344.3836f, 44.6448f), new Vector2(355.0280f, 44.6559f), new Vector2(379.6539f, 44.6559f), new Vector2(381.4973f, 44.6337f), new Vector2(381.3271f, 32.4801f), new Vector2(340.2336f, 32.5468f) },
            // way/330067527
            new[] { new Vector2(379.4364f, 63.1921f), new Vector2(379.3986f, 59.8340f), new Vector2(369.6050f, 59.9675f), new Vector2(369.5010f, 52.3395f), new Vector2(379.7579f, 52.2061f), new Vector2(379.6539f, 44.6559f), new Vector2(381.4973f, 44.6337f), new Vector2(381.3271f, 32.4801f), new Vector2(388.8141f, 32.3800f), new Vector2(388.8425f, 34.4927f), new Vector2(387.7743f, 34.5149f), new Vector2(387.9350f, 44.7226f), new Vector2(386.2428f, 44.7449f), new Vector2(386.3374f, 51.5945f), new Vector2(389.9391f, 51.5389f), new Vector2(390.0998f, 63.0476f) },
            // way/330067528
            new[] { new Vector2(387.9822f, 47.3913f), new Vector2(387.9350f, 44.7226f), new Vector2(387.7743f, 34.5149f), new Vector2(388.8425f, 34.4927f), new Vector2(400.3944f, 34.3148f), new Vector2(400.6024f, 47.1800f) },
            // way/330067529
            new[] { new Vector2(339.3261f, 125.3279f), new Vector2(344.2513f, 125.4280f), new Vector2(354.8957f, 125.4502f), new Vector2(379.3325f, 125.6059f), new Vector2(389.9863f, 125.4502f), new Vector2(397.4828f, 125.4724f), new Vector2(397.2086f, 138.2599f), new Vector2(339.0614f, 138.2265f) },
            // way/330067530
            new[] { new Vector2(344.2513f, 125.4280f), new Vector2(354.8957f, 125.4502f), new Vector2(354.9240f, 107.0697f), new Vector2(344.2702f, 107.0585f) },
            // way/330067531
            new[] { new Vector2(340.0918f, 106.8806f), new Vector2(344.2702f, 107.0585f), new Vector2(354.9240f, 107.0697f), new Vector2(379.5404f, 107.0697f), new Vector2(381.3838f, 107.0363f), new Vector2(381.2137f, 94.8938f), new Vector2(340.1202f, 94.9494f) },
            // way/330067532
            new[] { new Vector2(379.3325f, 125.6059f), new Vector2(379.2852f, 122.2367f), new Vector2(369.4916f, 122.3701f), new Vector2(369.3876f, 114.7532f), new Vector2(379.6444f, 114.6087f), new Vector2(379.5404f, 107.0697f), new Vector2(381.3838f, 107.0363f), new Vector2(381.2137f, 94.8938f), new Vector2(388.7101f, 94.7826f), new Vector2(388.7385f, 96.9064f), new Vector2(387.6608f, 96.9287f), new Vector2(387.8215f, 107.1253f), new Vector2(386.1294f, 107.1475f), new Vector2(386.2239f, 113.9971f), new Vector2(389.8256f, 113.9526f), new Vector2(389.9863f, 125.4502f) },
            // way/330067533
            new[] { new Vector2(387.8688f, 109.7939f), new Vector2(387.8215f, 107.1253f), new Vector2(387.6608f, 96.9287f), new Vector2(388.7385f, 96.9064f), new Vector2(400.2810f, 96.7174f), new Vector2(400.4984f, 109.5938f) },
            // way/330067534
            new[] { new Vector2(428.7165f, 223.2128f), new Vector2(511.4801f, 223.5798f), new Vector2(511.8110f, 247.2310f), new Vector2(428.3762f, 247.2532f) },
            // way/1487843459
            new[] { new Vector2(341.7556f, -39.6744f), new Vector2(341.5193f, -74.5785f), new Vector2(393.2194f, -74.9121f), new Vector2(393.2666f, -67.0728f), new Vector2(402.5876f, -67.1395f), new Vector2(402.7294f, -46.3794f), new Vector2(394.4766f, -46.3238f), new Vector2(394.5145f, -40.0191f) },
            // way/1488748974
            new[] { new Vector2(237.0320f, -262.9317f), new Vector2(273.9944f, -263.6433f), new Vector2(274.6845f, -236.0114f), new Vector2(291.0292f, -236.4228f), new Vector2(292.0502f, -209.7027f), new Vector2(307.4874f, -209.5803f), new Vector2(308.8959f, -182.1596f), new Vector2(324.2765f, -182.4821f), new Vector2(325.8079f, -143.0301f), new Vector2(287.8245f, -142.8967f), new Vector2(286.8036f, -170.7622f), new Vector2(270.5912f, -170.6954f), new Vector2(270.0807f, -197.5379f), new Vector2(254.3882f, -197.5379f), new Vector2(254.0101f, -224.8252f), new Vector2(237.4196f, -224.5694f) },
            // way/1488748975
            new[] { new Vector2(302.5150f, -127.6296f), new Vector2(356.0490f, -128.5192f), new Vector2(356.5122f, -100.8650f), new Vector2(305.5211f, -100.0088f), new Vector2(305.2848f, -114.3863f), new Vector2(302.7418f, -114.3418f) },
            // way/325191848
            new[] { new Vector2(471.5210f, 359.9049f), new Vector2(471.3887f, 346.0166f), new Vector2(526.1138f, 345.4940f), new Vector2(526.2462f, 359.3822f) },
            // way/330067522
            new[] { new Vector2(396.1499f, 195.1583f), new Vector2(395.8001f, 154.9614f), new Vector2(336.9628f, 155.4840f), new Vector2(337.3126f, 195.6698f) },
            // way/330067520
            new[] { new Vector2(397.8893f, 216.2187f), new Vector2(397.8704f, 259.5625f), new Vector2(330.0146f, 260.0629f), new Vector2(329.8066f, 217.9644f) },
        };

        private const int FirstCourtRing = 16;
        private const float LinkX = 369.5f, LinkHalfWidth = 3.0f;
        internal static readonly Vector2[][] Courtyards =
        {
            // relation/4625669 inner way/330067523
            new[] { new Vector2(387.3772f, 186.0737f), new Vector2(386.9424f, 164.1016f), new Vector2(357.8168f, 164.6798f), new Vector2(358.2611f, 186.6519f) },
            // relation/4625668 inner way/330067521
            new[] { new Vector2(387.6230f, 248.8544f), new Vector2(387.9444f, 228.7726f), new Vector2(349.4600f, 230.2404f), new Vector2(349.4128f, 248.9767f) },
        };

        internal static readonly Vector2[] Entrances =
        {
            new Vector2(-184.5809f, 76.6812f), // 建艺馆
            new Vector2(344.1942f, 53.8349f), // 1号实验楼
            new Vector2(344.0807f, 116.2431f), // 2号实验楼
            new Vector2(428.3663f, 235.2305f), // 5号实验楼
            new Vector2(368.1362f, -39.6667f), // 食品与生物工程学院
            new Vector2(270.1560f, -184.1133f), // 新工训大楼 A 座
            new Vector2(331.0197f, -100.2569f), // 新工训大楼 B 座
            new Vector2(498.7495f, 345.5753f), // 体测中心
            new Vector2(336.9577f, 175.5785f), // 3号实验楼
            new Vector2(329.7306f, 239.0145f), // 4号实验楼
        };

        internal static readonly Vector2[] Approaches =
        {
            new Vector2(-178.7010f, 76.6461f), // 建艺馆
            new Vector2(340.0642f, 53.8306f), // 1号实验楼
            new Vector2(339.9507f, 116.2388f), // 2号实验楼
            new Vector2(424.2368f, 235.1720f), // 5号实验楼
            new Vector2(368.1632f, -35.5368f), // 食品与生物工程学院
            new Vector2(266.0267f, -184.0347f), // 新工训大楼 A 座
            new Vector2(331.0890f, -96.1275f), // 新工训大楼 B 座
            new Vector2(498.7101f, 341.4455f), // 体测中心
            new Vector2(332.8278f, 175.6144f), // 3号实验楼
            new Vector2(325.6007f, 239.0349f), // 4号实验楼
        };

        private static readonly Vector2[] Pivots =
        {
            new Vector2(-215.3840f, 68.3240f), // 建艺馆
            new Vector2(369.8890f, 54.1190f), // 1号实验楼
            new Vector2(369.7800f, 116.5210f), // 2号实验楼
            new Vector2(470.0940f, 235.2330f), // 5号实验楼
            new Vector2(372.1240f, -57.2930f), // 食品与生物工程学院
            new Vector2(281.4200f, -203.2700f), // 新工训大楼 A 座
            new Vector2(329.5140f, -114.2640f), // 新工训大楼 B 座
            new Vector2(498.8170f, 352.6990f), // 体测中心
            new Vector2(366.5560f, 175.3160f), // 3号实验楼
            new Vector2(363.8480f, 238.1410f), // 4号实验楼
        };

        private static readonly string[] Models = { "Design", "Lab01", "Lab02", "Lab05", "Food", "CollegeA", "CollegeB", "Fitness", "Lab03", "Lab04" };

        // The last vertex is implicitly connected to the first. Distance to the actual
        // edge (including the end caps) keeps courtyards and stair-step setbacks free.
        public static bool Contains(Vector3 p, float margin)
        {
            Vector2 q = new Vector2(p.x, p.z);
            float radius = Mathf.Max(0f, margin);
            // At grade the two facing wings are open under the bridge. A positive
            // setback reserves the walkway, landings and courtyard seats for planting.
            float lateral = Mathf.Abs(q.x - LinkX);
            if (q.y > 172f - radius && q.y < 243f + radius)
            {
                if (radius == 0f && lateral < LinkHalfWidth - .18f) return false;
                if (radius > 0f && lateral <= LinkHalfWidth + radius) return true;
                if (radius > 0f && Mathf.Abs(lateral - 7.45f) <= .56f + radius &&
                    (Mathf.Abs(q.y - 175.377f) <= 2.95f + radius || Mathf.Abs(q.y - 239.211f) <= 2.95f + radius))
                    return true;
            }
            if (radius > 0f)
                for (int i = 0; i < Models.Length; i++)
                    if (CampusCollegeDetails.OnApproach(Models[i], Entrances[i], Approaches[i], q, radius))
                        return true;
            for (int i = 0; i < Footprints.Length; ++i)
            {
                if (!InRing(Footprints[i], q, radius, true)) continue;
                int court = i - FirstCourtRing;
                if (court < 0 || court >= Courtyards.Length || !InRing(Courtyards[court], q, radius, false))
                    return true;
            }
            return false;
        }

        // A wall setback expands a solid outer ring and contracts a courtyard.
        private static bool InRing(Vector2[] ring, Vector2 q, float radius, bool solid)
        {
            bool inside = false;
            Vector2 a = ring[ring.Length - 1];
            foreach (Vector2 b in ring)
            {
                Vector2 edge = b - a;
                Vector2 delta = q - a;
                float t = Mathf.Clamp01(Vector2.Dot(delta, edge) / edge.sqrMagnitude);
                if ((delta - edge * t).sqrMagnitude <= radius * radius + 1e-8f) return solid;
                if ((a.y > q.y) != (b.y > q.y) && delta.x < edge.x * delta.y / edge.y)
                    inside = !inside;
                a = b;
            }
            return inside;
        }

        private const string Root = "Rebuild/Colleges/";
        private readonly GameObject[] instances = new GameObject[Models.Length];
        private readonly bool[] missing = new bool[Models.Length];
        private float nextCheck;

        public static void Build(Transform parent)
        {
            if (parent && parent.GetComponentInChildren<CampusColleges>(true)) return;
            Transform root = new GameObject("Colleges · 翡翠湖").transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<CampusColleges>().Refresh();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextCheck) Refresh();
        }

        private void Refresh()
        {
            nextCheck = Time.unscaledTime + .35f;
            Camera view = Camera.main;
            Vector3 eye = view ? transform.InverseTransformPoint(view.transform.position) : Vector3.zero;
            float reach = view ? Mathf.Clamp(view.farClipPlane + 100f, 375f, 700f) : float.PositiveInfinity;
            for (int i = 0; i < Models.Length; i++)
            {
                float distance = (Pivots[i] - new Vector2(eye.x, eye.z)).sqrMagnitude;
                if (instances[i])
                {
                    // Keep loaded shells and physics in place even when the camera moves away.
                    continue;
                }
                if (missing[i] || distance > reach * reach) continue;
                GameObject model = Resources.Load<GameObject>(Root + Models[i]);
                if (!model)
                {
                    missing[i] = true;
                    Debug.LogError("Missing college model " + Models[i], this);
                    continue;
                }
                var instance = Instantiate(model, transform, false);
                instances[i] = instance;
                instance.name = Models[i];
                var tr = instance.transform;
                tr.localPosition = new Vector3(Pivots[i].x, 0, Pivots[i].y);
                // Correct for the imported FBX root basis using two one-metre Blender markers.
                Transform north = null, up = null;
                foreach (var child in instance.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "North") north = child;
                    if (child.name == "Up") up = child;
                }
                if (north && up)
                {
                    var basis = Quaternion.LookRotation(transform.InverseTransformVector(north.position - tr.position),
                        transform.InverseTransformVector(up.position - tr.position));
                    tr.localRotation = Quaternion.Inverse(basis) * tr.localRotation;
                }
                MeshRenderer envelope = null, fittings = null;
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name.EndsWith("_Collision"))
                    {
                        renderer.enabled = false;
                        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                        renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                    }
                    else if (renderer.name.EndsWith("_Fittings")) fittings = renderer;
                    else envelope = renderer;
                }
                if (envelope && fittings)
                {
                    var near = CampusCollegeDetails.Attach(transform, Models[i], Entrances[i], Approaches[i],
                        envelope, fittings);
                    var group = instance.AddComponent<LODGroup>();
                    group.SetLODs(new[] {
                        new LOD(.15f, near),
                        new LOD(.012f, new Renderer[] { envelope })
                    });
                    group.RecalculateBounds();
                }
            }
        }
    }
}
