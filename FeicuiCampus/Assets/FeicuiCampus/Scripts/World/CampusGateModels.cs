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
                Quaternion toLocal = Quaternion.Inverse(Quaternion.Euler(0, gate.Yaw, 0));
                Vector3 p = toLocal * (middle - gate.Position);
                Vector3 d = toLocal * (end - start) * .5f;
                if (gate.Position == CampusSitePlan.Gate)
                {
                    // The Danxia Road fence runs 20.6 m north of the recessed gate. Local -Z is outside.
                    if (p.z - Mathf.Abs(d.z) <= 5.5f && p.z + Mathf.Abs(d.z) >= -25f &&
                        Mathf.Abs(p.x) < gate.ClearWidth * .5f + Mathf.Abs(d.x)) return true;
                    continue;
                }
                float halfWidth = gate.ClearWidth * .5f + 1.2f;
                // The ceremonial south gate carries glazed wings that reach ~26 m either side of the opening.
                if (gate.Name == "南门") halfWidth = 26.7f;
                if (Mathf.Abs(p.z) <= 5.5f + Mathf.Abs(d.z) && Mathf.Abs(p.x) <= halfWidth + Mathf.Abs(d.x)) return true;
            }
            return false;
        }

        private static readonly string[] SideModels = { "NorthSideGate", "WestGate", "EastGate", "SouthEastGate" };

        internal static void BuildNorthGate(Transform parent, CampusMaterials materials)
        {
            var root = CampusGeometry.Child(parent, "North Gate · Blender").transform;
            root.SetLocalPositionAndRotation(CampusSitePlan.Gate, Quaternion.Euler(0, 180, 0));
            // As seen from Danxia Road, local +X is right and +Z points into campus.
            // Both road envelopes (5.2 <= |x| <= 13.8) stay entirely clear, including overhead.
            var gate = Resources.Load<GameObject>("Rebuild/Portal/DanxiaNorthGate");
            if (gate)
            {
                Object.Instantiate(gate, root, false);
                CampusGeometry.Collider(root, "Name wall footing", new Vector3(0, .18f, 0), new Vector3(9.8f, .36f, 2.3f));
                CampusGeometry.Collider(root, "Red granite name wall", new Vector3(0, 1.31f, 0), new Vector3(7.49f, 1.98f, 1.08f));
                for (int side = -1; side <= 1; side += 2)
                {
                    void Box(string name, float x, float y, float z, float width, float height, float depth) =>
                        CampusGeometry.Collider(root, name, new Vector3(side * x, y, z), new Vector3(width, height, depth));

                    Box("Stone return", 4.17f, 1.25f, 0, 1.1f, 1.9f, 1.26f);
                    Box("Porter lodge", 16, 1.5f, 0, 3.14f, 3, 3.9f);
                    Box("Lane bollard", 14.284f, .6f, -1.197f, .43f, 1.2f, .573f);
                    Box("Walkway canopy", 19.86f, 3.17f, 0, 11.28f, .48f, 4.47f);
                    Box("End jamb", 24.965f, 1.5f, 0, 1.07f, 3, 3.72f);
                    Box("Front stay", 17.807f, 1.5f, -1.667f, .24f, 3, .24f);
                    Box("Back stay", 17.807f, 1.5f, 1.667f, .24f, 3, .24f);
                    Box("Inner reader", 17.87f, .83f, 0, .446f, 1.66f, 1.85f);
                    Box("Outer reader", 24.045f, .83f, 0, .446f, 1.66f, 1.85f);
                }
            }
            else
            {
                Debug.LogWarning("Missing DanxiaNorthGate. Leaving the entrance clear.");
            }

            Vector3 sculpture = new(0, .032f, 28);
            var ribbon = Resources.Load<GameObject>("Rebuild/Portal/ETimes");
            if (ribbon)
            {
                Object.Instantiate(ribbon, root, false).transform.localPosition = sculpture;
                CampusGeometry.Collider(root, "e Times granite plinth", sculpture + Vector3.up * .565f, new Vector3(3.64f, 1.13f, 1.92f));
            }
            else if (CampusRebuiltSite.TryPlace("NorthGateRibbon", root, sculpture))
            {
                CampusGeometry.Collider(root, "Bronze ribbon stone plinth", sculpture + Vector3.up * .245f, new Vector3(2.33f, .49f, 1.09f));
                CampusArchitecture.Sign(root, "Bronze ribbon inscription", "e 时 代", sculpture + new Vector3(0, .27f, -.545f),
                    .265f, CampusMaterials.Paint("E8CC84"), chinese: true);
            }
        }

        // Ceremonial south gate on Jingxiu Avenue: a monumental "door" frame of two stone piers carrying a deep
        // ochre-panelled lintel, a white crown of cantilevered fins, glazed teal wings and a flagpole.
        private static void BuildSouthGate(Transform parent, CampusMaterials m, CampusGate gate)
        {
            var root = CampusGeometry.Child(parent, "South Gate · 礼仪门楼").transform;
            root.SetLocalPositionAndRotation(gate.Position, Quaternion.Euler(0, gate.Yaw, 0));
            var b = new CampusMeshBatch(root);
            Material stone = m.Limestone;
            Material ochre = m.Solid("South gate · ochre sandstone panel", "8C4C3C", .32f);
            Material fin = m.White;
            Material teal = m.Solid("South gate · teal curtain glass", "3D7682", .74f, .16f);
            Material flag = m.Solid("South gate · flag red", "BF3B32", .34f);

            const float openingHalf = 9f, pierW = 4.2f, pierD = 4.9f, pierH = 8.4f;
            float pierX = openingHalf + pierW * .5f;
            const float lintelW = 38f, lintelD = 5.3f, lintelBottom = 8.1f, lintelTop = 13.1f;
            float lintelH = lintelTop - lintelBottom, lintelY = (lintelTop + lintelBottom) * .5f;

            // Stone apron linking the avenue to the campus path.
            b.Strip(m.Paving, Vector3.back * 15f, Vector3.forward * 10f, 23f, .052f);

            // Two massive piers with projecting plinths and ashlar course joints.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * pierX;
                b.Box(m.Curbs, new Vector3(x, .32f, 0), new Vector3(pierW + .5f, .64f, pierD + .5f));
                b.Box(stone, new Vector3(x, .64f + (pierH - .64f) * .5f, 0), new Vector3(pierW, pierH - .64f, pierD));
                CampusGeometry.Collider(root, "South gate pier", new Vector3(x, pierH * .5f, 0), new Vector3(pierW, pierH, pierD));
                for (int k = 1; k <= 4; k++)
                    b.Box(m.Curbs, new Vector3(x, .64f + k * 1.7f, 0), new Vector3(pierW + .045f, .07f, pierD + .045f));
                for (int j = -1; j <= 1; j++)
                {
                    b.Box(m.Curbs, new Vector3(x + j * pierW * .28f, pierH * .54f, -pierD * .5f - .012f), new Vector3(.06f, pierH - 1.45f, .03f));
                    b.Box(m.Curbs, new Vector3(x + j * pierW * .28f, pierH * .54f, pierD * .5f + .012f), new Vector3(.06f, pierH - 1.45f, .03f));
                }
                b.Box(m.Curbs, new Vector3(x, pierH + .07f, 0), new Vector3(pierW + .38f, .24f, pierD + .38f));
            }

            // Deep lintel with dark soffit coffers and stone cornices.
            b.Box(stone, new Vector3(0, lintelY, 0), new Vector3(lintelW, lintelH, lintelD));
            b.Box(m.Curbs, new Vector3(0, lintelBottom - .08f, 0), new Vector3(lintelW + .55f, .27f, lintelD + .55f));
            b.Box(m.Plaster, new Vector3(0, lintelTop + .09f, 0), new Vector3(lintelW + .5f, .32f, lintelD + .46f));
            b.Box(m.Curbs, new Vector3(0, lintelTop + .26f, 0), new Vector3(lintelW + .34f, .07f, lintelD + .34f));
            for (int i = -4; i <= 4; i++)
                b.Box(m.DarkTrim, new Vector3(i * 4.15f, lintelBottom - .055f, 0), new Vector3(.17f, .13f, lintelD + .34f));
            for (int j = -1; j <= 1; j++)
                b.Box(m.DarkTrim, new Vector3(0, lintelBottom - .055f, j * 1.62f), new Vector3(lintelW + .34f, .13f, .17f));

            // Ochre sandstone panels on both faces, separated by reveals.
            const int slabs = 5;
            const float panelSpan = 35.4f, gap = .07f;
            float slabW = (panelSpan - (slabs - 1) * gap) / slabs;
            for (int i = 0; i < slabs; i++)
            {
                float cx = -panelSpan * .5f + slabW * .5f + i * (slabW + gap);
                for (int face = -1; face <= 1; face += 2)
                    b.Box(ochre, new Vector3(cx, lintelY, face * (lintelD * .5f + .05f)), new Vector3(slabW, 3.74f, .10f));
            }

            // Dark bronze inscription on the outer face; warm gilded lettering on the campus side.
            CampusArchitecture.Sign(root, "South gate · 校名（外立面）", "合肥工业大学",
                new Vector3(0, lintelY, -(lintelD * .5f + .112f)), 1.42f, CampusMaterials.Paint("2A1D18"), chinese: true);
            CampusArchitecture.Sign(root, "South gate · 校名（内侧）", "合肥工业大学",
                new Vector3(0, lintelY, lintelD * .5f + .112f), 1.42f, CampusMaterials.Paint("EAC67F"), yaw: 180f, chinese: true);

            // White crown of seventeen cantilevered fins standing on the roof band.
            for (int i = 0; i < 17; i++)
            {
                float x = (i - 8) * 2.12f;
                b.Box(fin, new Vector3(x, lintelTop + .25f + .72f, 0), new Vector3(.60f, 1.44f, lintelD - .12f));
            }

            // Low glazed wings with white structural grids on both faces.
            const float wingLen = 12.4f, wingH = 5.3f, wingD = 2.4f, wingZ = .65f;
            float wingInner = pierX + pierW * .5f + .18f, wingOuter = wingInner + wingLen, wingX = (wingInner + wingOuter) * .5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * wingX;
                b.Box(stone, new Vector3(x, .30f, wingZ), new Vector3(wingLen, .60f, wingD + .26f));
                b.Box(teal, new Vector3(x, 3.04f, wingZ), new Vector3(wingLen - .26f, 4.58f, wingD - .26f));
                b.Box(fin, new Vector3(x, wingH + .20f, wingZ), new Vector3(wingLen + .20f, .38f, wingD + .30f));
                b.Box(m.Curbs, new Vector3(side * wingOuter, 2.9f, wingZ), new Vector3(.62f, 5.78f, wingD + .12f));
                for (int face = -1; face <= 1; face += 2)
                {
                    float z = wingZ + face * (wingD * .5f - .075f);
                    for (int r = 1; r <= 3; r++)
                        b.Box(fin, new Vector3(x, .63f + r * 1.16f, z), new Vector3(wingLen - .22f, .155f, .10f));
                    for (int k = 0; k <= 5; k++)
                        b.Box(fin, new Vector3(side * (wingInner + k * wingLen / 5f), 3.0f, z), new Vector3(.155f, 4.82f, .10f));
                }
                CampusGeometry.Collider(root, "South gate wing", new Vector3(x, wingH * .5f, wingZ), new Vector3(wingLen, wingH, wingD));
            }

            // Flagpole on the eastern flank.
            Vector3 pole = new Vector3(wingOuter + 2.6f, 0, wingZ + 3.4f);
            b.Box(m.Curbs, pole + Vector3.up * .22f, new Vector3(.9f, .44f, .9f));
            b.Rod(m.Metal, pole + Vector3.up * .36f, pole + Vector3.up * 15.2f, .115f, .06f, 10);
            b.Ball(m.BookGold, pole + Vector3.up * 15.3f, Vector3.one * .14f);
            b.Box(flag, pole + new Vector3(-.98f, 13.6f, 0), new Vector3(1.86f, 1.28f, .045f));
            CampusGeometry.Collider(root, "South gate flagpole", pole + Vector3.up * 2.4f, new Vector3(.34f, 4.8f, .34f));

            b.Flush("South Gate · monumental frame, fins and glazed wings");
        }

        internal static void BuildSideGates(Transform parent, CampusMaterials m)
        {
            for (int i = 1; i < CampusSitePlan.Gates.Length; i++)
            {
                CampusGate gate = CampusSitePlan.Gates[i];
                if (gate.Name == "南门") { BuildSouthGate(parent, m, gate); continue; }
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
