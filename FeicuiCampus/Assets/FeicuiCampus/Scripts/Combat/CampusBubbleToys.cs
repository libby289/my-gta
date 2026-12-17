using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    // Millimetres in the mould, metres in the finished meshes. No primitive GameObjects or colliders.
    internal sealed class CampusBubbleToys
    {
        internal const float LipDepth = .012f;
        internal static readonly Color32 Mint = Paint(0x73ebbc);
        internal static readonly Color32 Honey = Paint(0xffdb66);
        private static readonly Color32 Milk = Paint(0xfff5dc);
        private static readonly Color32 Ink = Paint(0x233356);
        private static readonly Color32 Leaf = Paint(0x179c80);
        private static readonly Color32 Rose = Paint(0xff8197);
        private static readonly Color32 Ice = Paint(0xb1f9ff);

        private readonly Mesh[] shells = new Mesh[4];
        private readonly Mesh[] wands = new Mesh[4];

        private static Color32 Paint(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        internal static Color32 Fizz(int slot) => slot switch
        {
            1 => Paint(0xacf65f),
            2 => Paint(0xff9a39),
            3 => Paint(0x80baff),
            _ => Rose
        };

        internal static Vector3 Centre(int slot) =>
            new Vector3(0, .098f, slot == 1 ? .15f : slot == 2 ? .144f : .172f);

        internal Mesh Shell(int slot) => shells[slot];
        internal Mesh Wand(int slot) => wands[slot];

        internal CampusBubbleToys()
        {
            var mould = new Mould();
            for (int slot = 1; slot <= 3; slot++)
            {
                string name = slot == 1 ? "Pomelo sprout" : slot == 2 ? "Orange blossom" : "Berry carousel";
                mould.Body(slot);
                shells[slot] = mould.Bake(name);
                mould.Garland(slot);
                wands[slot] = mould.Bake(name + " • wand");
            }
        }

        internal void Release()
        {
            for (int slot = 1; slot <= 3; slot++)
            {
                Object.Destroy(shells[slot]);
                Object.Destroy(wands[slot]);
            }
        }

        private sealed class Mould
        {
            private readonly List<Vector3> points = new List<Vector3>(8192);
            private readonly List<Vector3> normals = new List<Vector3>(8192);
            private readonly List<Color32> colours = new List<Color32>(8192);
            private readonly List<Vector2> details = new List<Vector2>(8192);
            private readonly List<int> indices = new List<int>(48000);

            private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            private static Vector3 Radial(float angle) => P(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            private static Quaternion Roll(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

            internal Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetUVs(0, details);
                mesh.SetTriangles(indices, 0);
                mesh.UploadMeshData(true);
                points.Clear();
                normals.Clear();
                colours.Clear();
                details.Clear();
                indices.Clear();
                return mesh;
            }

            private void Vertex(Vector3 point, Vector3 normal, Color32 colour, float lamp, bool lid)
            {
                points.Add(point * .001f);
                normals.Add(normal);
                colours.Add(colour);
                // UV.x is a lamp's place in the chase or -1 for soap. UV.y marks eyelids.
                details.Add(new Vector2(lamp, lid ? 1f : 0f));
            }

            private void Join(int a, int b, int sides, bool atStart = false, bool atEnd = false)
            {
                for (int j = 0; j < sides; j++)
                {
                    int k = (j + 1) % sides;
                    if (!atStart)
                    {
                        indices.Add(a + j); indices.Add(b + j); indices.Add(a + k);
                    }
                    if (!atEnd)
                    {
                        indices.Add(a + k); indices.Add(b + j); indices.Add(b + k);
                    }
                }
            }

            private void Oval(Vector3 centre, Vector3 r, Color32 colour, Quaternion rotation = default,
                float lamp = 0, bool lid = false, int sides = 12)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                int rows = sides / 2;
                for (int i = 0; i <= rows; i++)
                {
                    float angle = i * Mathf.PI / rows;
                    float z = Mathf.Cos(angle);
                    float radius = i == 0 || i == rows ? 0f : Mathf.Sin(angle);
                    int start = points.Count;
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 unit = Radial(2f * Mathf.PI * j / sides) * radius + Vector3.forward * z;
                        Vector3 normal = P(unit.x / r.x, unit.y / r.y, unit.z / r.z).normalized;
                        Vertex(centre + rotation * Vector3.Scale(unit, r), rotation * normal, colour, lamp, lid);
                    }
                    if (i != 0) Join(start - sides, start, sides, i == 1, i == rows);
                }
            }

            private void Loop(Vector3 centre, float radius, float tube, Color32 colour,
                Quaternion rotation = default, float lamp = 0)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                const int sides = 24;
                const int rows = 8;
                int first = points.Count;
                for (int i = 0; i < rows; i++)
                {
                    float angle = -2f * Mathf.PI * i / rows;
                    int start = points.Count;
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 spoke = Radial(2f * Mathf.PI * j / sides);
                        Vector3 normal = spoke * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                        Vertex(centre + rotation * (spoke * radius + normal * tube),
                            rotation * normal, colour, lamp, false);
                    }
                    if (i != 0) Join(start - sides, start, sides);
                }
                Join(points.Count - sides, first, sides);
            }

            private void Stroke(Vector3 a, Vector3 b, float width, Color32 colour)
            {
                Vector3 delta = b - a;
                Oval((a + b) * .5f, P(width, width, delta.magnitude * .5f + width), colour,
                    Quaternion.FromToRotation(Vector3.forward, delta), sides: 8);
            }

            internal void Body(int slot)
            {
                Color32 fruit = Fizz(slot);
                Color32 rind = slot == 1 ? Leaf : slot == 2 ? Paint(0xf45a43) : Paint(0x5354bb);
                float z = Centre(slot).z * 1000f;
                Quaternion flat = Quaternion.Euler(90f, 0, 0);

                // Soft mochi grip, contrasting cuff and sugar-bead foot.
                Oval(P(0, 4, 0), P(24, 79, 26), Milk, sides: 20);
                Oval(P(0, -54, 0), P(27, 21, 29), rind, sides: 16);
                Loop(P(0, -47, 0), 23, 4, fruit, flat);
                Loop(P(0, 37, 0), 28, 6, Honey, flat);
                Oval(P(0, 97, 68), P(slot == 2 ? 80 : 69, 58, 69), fruit, sides: 24);
                Oval(P(0, 98, z - 29), P(54, 52, 35), rind, sides: 20);
                Loop(P(0, 98, z - 14), 42, 7, Milk);
                Oval(P(0, 98, z - 8), P(39, 39, 12), Ink, sides: 20);

                Frog();
                for (int side = -1; side <= 1; side += 2)
                {
                    // A sliced fruit badge and three little fingers hugging the rind.
                    Badge(slot, side, rind, fruit);
                    Oval(P(side * 65, 66, 17), P(14, 18, 31), Mint, Quaternion.Euler(25, 0, 0));
                    for (int i = -1; i <= 1; i++)
                        Oval(P(side * (69 + i * 5), 56 + i * 6, 41 - i * 4), P(6, 6, 9), Milk, sides: 10);
                }

                if (slot == 1)
                {
                    // Asymmetric sprout with a raised vein and a dewdrop.
                    Oval(P(-14, 163, 45), P(17, 32, 10), Leaf, Roll(49), sides: 16);
                    Oval(P(14, 161, 55), P(13, 27, 9), Mint, Roll(-56), sides: 16);
                    Stroke(P(0, 151, 36), P(-29, 175, 38), 2, fruit);
                    Oval(P(-29, 180, 41), P(6, 7, 6), Ice, lamp: .7f);
                }
                else if (slot == 2)
                {
                    // A mandarin blossom set into the crown like a festival hair clip.
                    for (int i = 0; i < 5; i++)
                    {
                        Quaternion q = Roll(72f * i);
                        Oval(P(0, 160, 45) + q * P(0, 12, 0), P(9, 14, 8), Milk, q);
                    }
                    Oval(P(0, 160, 39), P(11, 11, 8), Honey, lamp: .6f);
                }
                else
                {
                    Berry(P(0, 161, 76), 24, rind);
                    Berry(P(-23, 152, 44), 20, rind);
                    Berry(P(21, 153, 38), 18, rind);
                }
            }

            private void Frog()
            {
                Oval(P(0, 100, 16), P(73, 61, 80), Mint, sides: 24);
                Oval(P(0, 85, -39), P(58, 33, 31), Milk, sides: 20);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 33 * side;
                    Oval(P(x, 139, -25), P(27, 28, 27), Mint, sides: 20);
                    Oval(P(x, 142, -43), P(19, 21, 12), Milk, lid: true, sides: 16);
                    Oval(P(x, 142, -50), P(13, 16, 8), Ink, lid: true, sides: 16);
                    Oval(P(x - 4, 148, -57), P(4.4f, 5, 2), Milk, lid: true, sides: 10);
                    Oval(P(x + 4, 137, -57), P(2.2f, 2.2f, 1.5f), Ice, lid: true, sides: 8);
                    Oval(P(side * 42, 98, -55), P(10, 5, 3), Rose,
                        Quaternion.Euler(0, -side * 28, 0));
                    Stroke(P(0, 89, -70), P(side * 8, 85, -70), 2, Ink);
                    Stroke(P(side * 8, 85, -70), P(side * 16, 90, -69), 2, Ink);
                    Oval(P(side * 7, 104, -65), P(1.7f, 2.4f, 1.6f), Leaf, sides: 8);
                }
            }

            private void Badge(int slot, int side, Color32 rind, Color32 fruit)
            {
                Quaternion facing = Quaternion.Euler(0, side * 90f, 0);
                Vector3 centre = P(side * (slot == 2 ? 76 : 65), 98, 66);
                Oval(centre, P(34, 34, 10), rind, facing, sides: 16);
                Vector3 face = centre + facing * P(0, 0, 8);
                Oval(face, P(30, 30, 4), Milk, facing, sides: 16);
                int count = slot == 3 ? 5 : 8;
                for (int i = 0; i < count; i++)
                {
                    Quaternion q = facing * Roll(i * 360f / count);
                    Oval(face + q * P(0, 16, 3), P(slot == 3 ? 8 : 5.5f, 11, 3),
                        slot == 3 ? rind : fruit, q, sides: 10);
                }
                Oval(face + facing * P(0, 0, 5), P(6, 6, 4), Honey, facing, .4f);
            }

            private void Berry(Vector3 centre, float radius, Color32 colour)
            {
                Oval(centre, Vector3.one * radius, colour, sides: 16);
                Loop(centre + P(0, radius - 2, 0), 6, 3, Ink, Quaternion.Euler(90, 0, 0));
                Oval(centre + P(-.36f, .54f, -.72f) * radius, P(4, 3, 3), Ice);
            }

            internal void Garland(int slot)
            {
                Color32 fruit = Fizz(slot);
                if (slot == 2)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 at = P(side * 57, 10, -14);
                        Quaternion fan = Quaternion.Euler(0, side * 25f, 0);
                        Loop(at, 24, 9, fruit, fan);
                        Loop(at + fan * P(0, 0, 6), 18, 5, Milk, fan, .3f);
                        Oval(at + fan * P(0, 0, 1), P(15, 15, 6), Honey, fan, .75f);
                        Oval(at + fan * P(side * 17, 22, 0), P(9, 14, 7), Rose, Roll(-side * 35));
                    }
                }

                float radius = slot == 1 ? 39 : slot == 2 ? 30 : 32;
                Loop(Vector3.zero, radius, 10, slot == 3 ? Ice : fruit);
                Loop(P(0, 0, 6), radius - 7, 5, Milk);
                Loop(P(0, 0, 8), radius - 12, 4, slot == 2 ? Honey : Ice, lamp: .5f);
                // The crown of the soap lens and the inner ring meet at LipDepth.
                Oval(P(0, 0, 1), P(radius - 13, radius - 13, 11), fruit, lamp: -1, sides: 20);
                int beads = slot == 1 ? 6 : slot == 2 ? 5 : 8;
                for (int i = 0; i < beads; i++)
                {
                    Vector3 spoke = Radial(2f * Mathf.PI * i / beads);
                    Vector3 at = spoke * (radius + (slot == 3 ? 7 : 2));
                    if (slot == 3)
                        Oval(at, P(12, 12, 11), i % 2 == 0 ? Paint(0x5354bb) : fruit);
                    Oval(at + P(0, 0, 9), P(4, 4, 3), i % 2 == 0 ? Honey : Milk,
                        lamp: (i + 1f) / beads, sides: 10);
                }
            }
        }
    }
}
