using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusGateModels
    {
        internal static bool InOpening(Vector3 start, Vector3 end)
        {
            Vector3 middle = (start + end) * .5f;
            foreach (CampusGate gate in CampusSitePlan.Gates)
            {
                float halfWidth = gate.ClearWidth * .5f + 1.2f;
                Quaternion toLocal = Quaternion.Inverse(Quaternion.Euler(0, gate.Yaw, 0));
                Vector3 p = toLocal * (middle - gate.Position);
                Vector3 d = toLocal * (end - start) * .5f;
                if (Mathf.Abs(p.z) <= 5.5f + Mathf.Abs(d.z) && Mathf.Abs(p.x) <= halfWidth + Mathf.Abs(d.x)) return true;
            }
            return false;
        }

        private static readonly string[] SideModels = { "NorthSideGate", "WestGate", "EastGate", "SouthEastGate" };

        internal static void BuildNorthGate(Transform parent, CampusMaterials materials)
        {
            var root = CampusGeometry.Child(parent, "North Gate · Blender").transform;
            root.SetLocalPositionAndRotation(CampusSitePlan.Gate, Quaternion.Euler(0, 180, 0));
            if (!CampusRebuiltSite.TryPlace("NorthGateway", root, Vector3.zero))
            {
                Object.Destroy(root.gameObject);
                CampusArchitecture.Gate(parent, materials);
                return;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                CampusGeometry.Collider(root, "Entrance stone pier", new Vector3(side * 7.83f, 3.45f, 0f), new Vector3(2.43f, 6.9f, 5.6f));
                CampusGeometry.Collider(root, "Entrance glass wing", new Vector3(side * 13.05f, 3.4f, 0f), new Vector3(7.15f, 6.8f, 5.6f));
            }
            CampusArchitecture.Sign(root, "Stone lintel lettering", "合 肥 工 业 大 学", new Vector3(0, 7.50f, -2.838f), .93f,
                CampusMaterials.Paint("E8CC84"), chinese: true);
            CampusArchitecture.Sign(root, "Stone lintel inscription", "HEFEI UNIVERSITY OF TECHNOLOGY", new Vector3(0, 7.13f, -2.84f), .25f,
                CampusMaterials.Paint("F3E5C3"));

            Vector3 sculpture = new(0f, .032f, 28f);
            if (CampusRebuiltSite.TryPlace("NorthGateRibbon", root, sculpture))
            {
                CampusGeometry.Collider(root, "Bronze ribbon stone plinth", sculpture + Vector3.up * .245f, new Vector3(2.33f, .49f, 1.09f));
                CampusArchitecture.Sign(root, "Bronze ribbon inscription", "e 时 代", sculpture + new Vector3(0, .27f, -.545f),
                    .265f, CampusMaterials.Paint("E8CC84"), chinese: true);
            }
        }

        internal static void BuildSideGates(Transform parent, CampusMaterials m)
        {
            for (int i = 1; i < CampusSitePlan.Gates.Length; i++)
            {
                CampusGate gate = CampusSitePlan.Gates[i];
                var root = CampusGeometry.Child(parent, "Campus gate · " + gate.Name).transform;
                root.SetPositionAndRotation(gate.Position, Quaternion.Euler(0, gate.Yaw, 0));
                bool imported = CampusRebuiltSite.TryPlace(SideModels[i - 1], root, Vector3.zero);
                CampusMeshBatch b = imported ? null : new CampusMeshBatch(root);
                float half = gate.ClearWidth * .5f;
                bool serviceGate = i is 2 or 4;
                float postHeight = serviceGate ? 3.15f : 4.20f;
                float depth = serviceGate ? .78f : 1.28f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = Vector3.right * (side * (half + .44f));
                    b?.Box(m.Limestone, at + Vector3.up * (postHeight * .5f), new Vector3(.88f, postHeight, depth));
                    b?.Box(m.Curbs, at + Vector3.up * .15f, new Vector3(1.04f, .30f, depth + .19f));
                    b?.Box(m.DarkTrim, at + Vector3.up * (postHeight + .11f), new Vector3(1.33f, .22f, depth + .32f));
                    CampusGeometry.Collider(root, "Entrance column", at + Vector3.up * (postHeight * .5f), new Vector3(.9f, postHeight, depth));
                    b?.Box(m.Glass, at + new Vector3(side * .88f, 1.32f, 1.08f), new Vector3(.83f, 2.05f, 1.75f));
                    for (int rail = 0; rail < 4; rail++)
                        b?.Box(m.Metal, at + new Vector3(side * (.96f + rail * .42f), .66f, .08f), new Vector3(.052f, 1.25f, .069f));
                }
                if (serviceGate)
                {
                    b?.Box(m.Ink, new Vector3(half + .75f, 2.7f, -depth * .56f), new Vector3(2.42f, .60f, .15f));
                    CampusArchitecture.Sign(root, "Gate plaque", gate.Name, new Vector3(half + .75f, 2.7f, -depth * .56f - .084f), .54f,
                        CampusMaterials.Paint("F1DFAB"), chinese: true);
                }
                else
                {
                    b?.Box(m.Limestone, new Vector3(0, postHeight, 0), new Vector3(gate.ClearWidth + 1.88f, .74f, 1.45f));
                    b?.Box(m.Metal, new Vector3(0, postHeight + .43f, 0), new Vector3(gate.ClearWidth + 2.15f, .15f, 1.65f));
                    CampusArchitecture.Sign(root, "Gate plaque", "合肥工业大学 · " + gate.Name, new Vector3(0, postHeight, -.742f), .55f,
                        CampusMaterials.Paint("FFE3A1"), chinese: true);
                }
                b?.Strip(m.Path, Vector3.back * 10.5f, Vector3.forward * 11.0f, gate.ClearWidth, .058f);
                b?.Flush("Gate masonry, glazing and sign");
            }
        }
    }
}
