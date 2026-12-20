using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FeicuiCampus.Combat
{
    /// <summary>Original jade-enamel shoulder prop. One mesh per silhouette, not a hierarchy of primitives.</summary>
    internal sealed class RocketFXLauncherMesh
    {
        private enum Finish { Rubber, Graphite, Jade, Aluminium, Ceramic, Saffron, Gauge }
        internal const int GaugeIndex = (int)Finish.Gauge;
        internal const float Lip = .86f;
        internal const float Vent = -.485f;
        internal static readonly Color Ready = new Color32(96, 244, 201, 255);
        private static Mesh shoulder, view, round;
        private static Material[] surfaces;
        private static Texture2D grain;
        private static int owners;

        internal static void Attach(MeshFilter filter, bool firstPerson, MeshRenderer renderer)
        {
            owners++;
            if (surfaces == null) surfaces = MakeSurfaces();
            if (firstPerson && !view) view = new RocketFXLauncherMesh().Build(true);
            if (!firstPerson && !shoulder) shoulder = new RocketFXLauncherMesh().Build(false);
            filter.sharedMesh = firstPerson ? view : shoulder;
            if (surfaces != null) renderer.sharedMaterials = surfaces;
            else renderer.enabled = false;
        }

        internal static void Detach()
        {
            if (--owners != 0) return;
            if (surfaces != null)
                foreach (Material m in surfaces) if (m) Object.Destroy(m);
            if (grain) Object.Destroy(grain);
            if (view) Object.Destroy(view);
            if (shoulder) Object.Destroy(shoulder);
            surfaces = null;
            grain = null;
            if (round) Object.Destroy(round);
            round = view = shoulder = null;
        }

        private static Material[] MakeSurfaces()
        {
            var lit = Resources.Load<Material>("FeicuiLit");
            var lamp = Resources.Load<Material>("FeicuiLitEmissive");
            if (!lit || !lit.shader || !lit.shader.isSupported)
            {
                Debug.LogError("Rocket enamel requires the project's Resources/FeicuiLit material.");
                return null;
            }
            grain = BrushedFinish();
            var result = new Material[GaugeIndex + 1];
            Paint(Finish.Rubber,    new Color32( 26,  33,  39, 255), .03f, .21f);
            Paint(Finish.Graphite,  new Color32( 64,  77,  88, 255), .66f, .44f);
            Paint(Finish.Jade,      new Color32( 40, 105,  95, 255), .29f, .56f);
            Paint(Finish.Aluminium, new Color32(171, 187, 190, 255), .84f, .64f);
            Paint(Finish.Ceramic,   new Color32(226, 223, 199, 255), .14f, .49f);
            Paint(Finish.Saffron,   new Color32(249, 163,  47, 255), .22f, .45f);
            Paint(Finish.Gauge, Ready, .12f, .81f);
            return result;

            void Paint(Finish finish, Color tint, float metal, float gloss)
            {
                bool light = finish == Finish.Gauge;
                var template = light && lamp && lamp.shader && lamp.shader.isSupported ? lamp : lit;
                var m = new Material(template) { name = "Rocket · " + finish, hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", gloss);
                if (finish == Finish.Aluminium || finish == Finish.Graphite) m.SetTexture("_BaseMap", grain);
                if (light)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Ready.linear * .85f);
                }
                result[(int)finish] = m;
            }
        }

        private static Texture2D BrushedFinish()
        {
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                name = "Rocket · satin machining", hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; ++y)
            for (int x = 0; x < n; ++x)
            {
                int line = (y * 241 + y * y * 13) & 31;
                byte value = (byte)(210 + line + ((x * 47 ^ y * 89) & 13));
                pixels[y * n + x] = new Color32(value, value, value, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private readonly List<Vector3> vertices = new(24000);
        private readonly List<Vector3> normals = new(24000);
        private readonly List<Vector2> uv = new(24000);
        private readonly List<int>[] triangles = new List<int>[GaugeIndex + 1];
        private readonly Vector3[] corners = new Vector3[8];

        private Mesh Build(bool firstPerson)
        {
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>(4096);
            Sleeve(Finish.Rubber, firstPerson ? -.12f : -.464f, .842f, .074f, .074f, .055f);
            if (!firstPerson) Shoulder();
            Receiver();
            ForeEnd();
            Optic();
            Handles(firstPerson);

            return FinishMesh(firstPerson ? "Rocket · view housing" : "Rocket · shoulder housing");
        }

        internal static void AttachRound(GameObject host)
        {
            owners++;
            surfaces ??= MakeSurfaces();
            if (!round) round = new RocketFXLauncherMesh().BuildRound();
            host.AddComponent<MeshFilter>().sharedMesh = round;
            host.AddComponent<MeshRenderer>().sharedMaterials = surfaces;
        }

        private Mesh BuildRound()
        {
            for (int i = 0; i < triangles.Length; ++i) triangles[i] = new List<int>(640);
            Sleeve(Finish.Graphite, -.32f, -.244f, .062f, .053f, .038f);
            Sleeve(Finish.Gauge, -.315f, -.306f, .038f, .038f, 0);
            Sleeve(Finish.Aluminium, -.292f, -.267f, .063f, .061f, .052f);
            Sleeve(Finish.Jade, -.245f, .103f, .058f, .066f, 0);
            Sleeve(Finish.Rubber, -.113f, -.088f, .064f, .064f, .056f);
            Sleeve(Finish.Saffron, .014f, .048f, .067f, .069f, .061f);
            Sleeve(Finish.Aluminium, .102f, .141f, .068f, .067f, 0);
            Sleeve(Finish.Ceramic, .14f, .239f, .067f, .048f, 0);
            Sleeve(Finish.Graphite, .238f, .31f, .048f, .008f, 0);
            for (int i = 0; i < 4; ++i)
            {
                Rail(Finish.Aluminium, 45 + i * 90, .077f, -.211f, .009f, .047f, .115f, 17f);
                Rail(Finish.Gauge, 45 + i * 90, .062f, -.032f, .009f, .009f, .061f);
            }
            return FinishMesh("Rocket · enamel capsule");
        }

        private Mesh FinishMesh(string label)
        {
            var mesh = new Mesh
            {
                name = label,
                hideFlags = HideFlags.DontSave
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void Shoulder()
        {
            // Bell, insulating rings and a ribbed saddle read from the normal chase camera.
            Sleeve(Finish.Graphite, Vent, -.348f, .117f, .084f, .069f);
            Sleeve(Finish.Aluminium, Vent - .001f, -.468f, .119f, .118f, .066f);
            Sleeve(Finish.Rubber, -.467f, -.454f, .116f, .113f, .071f);
            Sleeve(Finish.Saffron, -.449f, -.428f, .112f, .106f, .081f);
            Sleeve(Finish.Jade, -.35f, -.065f, .083f, .086f);
            for (int i = 0; i < 10; i++) Rail(Finish.Graphite, i * 36f, .094f, -.37f, .025f, .015f, .14f, 12f);
            for (int i = 0; i < 4; i++)
            {
                float z = -.326f + i * .024f;
                Sleeve(Finish.Rubber, z, z + .013f, .09f, .09f);
            }
            Block(Finish.Graphite, new(0, -.085f, -.174f), new(.171f, .067f, .309f));
            Block(Finish.Rubber, new(0, -.126f, -.194f), new(.181f, .051f, .248f));
            Block(Finish.Jade, new(0, -.156f, -.304f), new(.174f, .092f, .052f), new(-14, 0, 0));
            for (int i = 0; i < 7; ++i)
                Block(Finish.Graphite, new(0, -.148f, -.25f + i * .026f), new(.18f, .012f, .013f));
            for (int side = -1; side <= 1; side += 2)
            {
                Rail(Finish.Ceramic, side * 76, .084f, -.145f, .062f, .015f, .156f);
                for (int i = 0; i < 3; i++)
                    Rail(Finish.Graphite, side * 76, .093f, -.18f + .032f * i, .045f, .005f, .013f, 0, -24f);
            }
        }

        private void Receiver()
        {
            Sleeve(Finish.Graphite, -.066f, .092f, .091f, .086f);
            Sleeve(Finish.Aluminium, .084f, .095f, .094f, .094f);
            Sleeve(Finish.Jade, .097f, .385f, .092f, .083f);
            Sleeve(Finish.Graphite, .379f, .427f, .094f, .094f);
            Sleeve(Finish.Aluminium, .391f, .399f, .096f, .096f);
            Sleeve(Finish.Saffron, .402f, .419f, .096f, .096f);
            for (int side = -1; side <= 1; side += 2)
            {
                float angle = side * 66f;
                Rail(Finish.Graphite, angle, .088f, .236f, .096f, .022f, .251f);
                Rail(Finish.Ceramic, angle, .1f, .24f, .078f, .013f, .223f);
                Rail(Finish.Rubber, angle, .107f, .241f, .044f, .006f, .135f);
                for (int i = 0; i < 5; i++)
                    Rail(i < 4 ? Finish.Gauge : Finish.Saffron, angle, .111f, .199f + .021f * i,
                        .027f, .004f, .011f, 0, -18f);
                for (int i = 0; i < 2; ++i) Rivet(angle, .109f, .153f + .172f * i);
            }
            // Dorsal spine with a recessed amber index, silver edges and a segmented charge bar.
            Rail(Finish.Rubber, 0, .09f, .255f, .065f, .015f, .227f);
            Rail(Finish.Aluminium, 0, .097f, .254f, .051f, .006f, .21f);
            Rail(Finish.Graphite, 0, .1f, .25f, .044f, .006f, .207f);
            Rail(Finish.Saffron, 0, .104f, .189f, .008f, .003f, .065f);
            for (int i = 0; i < 4; i++)
                Rail(Finish.Gauge, 0, .104f, .251f + .022f * i, .023f - i * .003f, .003f, .009f);
        }

        private void ForeEnd()
        {
            Sleeve(Finish.Graphite, .425f, .704f, .079f, .076f);
            Sleeve(Finish.Jade, .44f, .668f, .085f, .081f);
            for (int i = 0; i < 8; ++i)
            {
                float a = 22.5f + i * 45f;
                Rail(Finish.Rubber, a, .083f, .552f, .047f, .011f, .185f);
                Rail(Finish.Graphite, a, .089f, .551f, .038f, .007f, .162f);
                for (int j = 0; j < 4; j++)
                    Rail(Finish.Rubber, a, .093f, .495f + j * .036f, .029f, .006f, .018f, 0, 19f);
            }
            Sleeve(Finish.Aluminium, .662f, .679f, .087f, .086f);
            Sleeve(Finish.Rubber, .682f, .728f, .083f, .084f);
            Sleeve(Finish.Gauge, .691f, .7f, .085f, .085f);
            Sleeve(Finish.Graphite, .715f, .823f, .084f, .104f, .07f);
            Sleeve(Finish.Ceramic, .739f, .786f, .094f, .102f, .074f);
            Sleeve(Finish.Saffron, .788f, .807f, .103f, .105f, .074f);
            Sleeve(Finish.Rubber, .809f, .847f, .106f, .107f, .062f);
            Sleeve(Finish.Aluminium, .841f, Lip, .108f, .105f, .069f);
            // A recessed dark throat and inner hot rim, never a flat cap at the muzzle.
            Sleeve(Finish.Rubber, .724f, .73f, .063f, .063f, 0f);
            Sleeve(Finish.Graphite, .773f, .841f, .061f, .068f, .053f);
            Sleeve(Finish.Gauge, .798f, .806f, .055f, .055f, .051f);
        }

        private void Optic()
        {
            // Offset to the right so the shoulder sight does not cover the game's central reticle.
            Block(Finish.Graphite, new(.073f, .066f, .445f), new(.049f, .072f, .127f), new(0, 0, -32));
            Vector3 mount = new(.093f, .092f, 0);
            Sleeve(Finish.Graphite, .325f, .519f, .037f, .029f, .022f, mount);
            Sleeve(Finish.Rubber, .312f, .369f, .042f, .041f, .025f, mount);
            Sleeve(Finish.Aluminium, .322f, .333f, .043f, .043f, .033f, mount);
            Sleeve(Finish.Jade, .341f, .345f, .026f, .026f, 0f, mount);
            Sleeve(Finish.Gauge, .319f, .322f, .026f, .026f, .021f, mount);
            Sleeve(Finish.Ceramic, .471f, .526f, .037f, .043f, .026f, mount);
            Sleeve(Finish.Saffron, .501f, .51f, .043f, .044f, .036f, mount);
            Block(Finish.Rubber, new(.093f, .131f, .414f), new(.041f, .026f, .041f));
            Block(Finish.Aluminium, new(.093f, .145f, .414f), new(.033f, .006f, .036f));
            Block(Finish.Gauge, new(.093f, .092f, .336f), new(.006f, .006f, .004f));
        }

        private void Handles(bool firstPerson)
        {
            // In view space the existing paws have fixed symmetric sockets, unlike the off-centre tube.
            float left = firstPerson ? -.25f : -.151f;
            float right = firstPerson ? .101f : .131f;
            Block(Finish.Graphite, new((right + left) * .5f, -.106f, .244f), new(right-left+.054f, .038f, .074f));
            Block(Finish.Jade, new(0, -.082f, .244f), new(.143f, .08f, .111f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side < 0 ? left : right;
                Block(Finish.Rubber, new(x, -.028f, .244f), new(.049f, .151f, .052f), new(-8, 0, 0));
                Block(Finish.Jade, new(x, .045f, .234f), new(.062f, .031f, .069f));
                Block(Finish.Saffron, new(x, .059f, .24f), new(.037f, .013f, .028f));
                for (int j = 0; j < 5; j++)
                    Block(Finish.Graphite, new(x, -.077f + j * .022f, .251f - j * .003f), new(.053f, .009f, .055f));
            }
            if (firstPerson) return;
            Block(Finish.Graphite, new(0, -.142f, .037f), new(.084f, .157f, .103f), new(-14, 0, 0));
            Block(Finish.Rubber, new(0, -.197f, .045f), new(.074f, .14f, .092f), new(-14, 0, 0));
            Block(Finish.Aluminium, new(0, -.256f, .061f), new(.081f, .016f, .096f), new(-14, 0, 0));
        }

        // Turned, hollow sections with bevels, smooth around the axis and hard across profile breaks.
        private void Sleeve(Finish finish, float z0, float z1, float r0, float r1, float bore = .07f,
            Vector3 offset = default)
        {
            const int sides = 32;
            float b = Mathf.Min(.0035f, .26f * Mathf.Min(z1 - z0, Mathf.Min(r0, r1) - bore));
            Edge(z0, bore, z0, r0 - b);
            Edge(z0, r0 - b, z0 + b, r0);
            Edge(z0 + b, r0, z1 - b, r1);
            Edge(z1 - b, r1, z1, r1 - b);
            Edge(z1, r1 - b, z1, bore);
            if (bore > 0) Edge(z1, bore, z0, bore);

            void Edge(float a, float ra, float c, float rc)
            {
                Vector2 n = new Vector2(c - a, ra - rc).normalized;
                for (int i = 0; i <= sides; ++i)
                {
                    float u = i / (float)sides;
                    float angle = u * (2f * Mathf.PI);
                    Vector3 radial = new(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                    Vector3 normal = radial * n.x + Vector3.forward * n.y;
                    int v = vertices.Count;
                    Vertex(offset + radial * ra + Vector3.forward * a, normal, new(u * 3f, (a + ra) * 2f));
                    Vertex(offset + radial * rc + Vector3.forward * c, normal, new(u * 3f, (c + rc) * 2f));
                    if (i == 0) continue;
                    if (ra > 0f) Triangle(finish, v - 2, v, v + 1);
                    if (rc > 0f) Triangle(finish, v - 2, v + 1, v - 1);
                }
            }
        }

        private void Rail(Finish finish, float angle, float r, float z, float w, float h, float length,
            float pitch = 0f, float slant = 0f)
        {
            Vector3 centre = Quaternion.Euler(0, 0, angle) * new Vector3(0, r, z);
            Prism(finish, centre, new(w, h, length), Quaternion.Euler(0, 0, angle) * Quaternion.Euler(pitch, slant, 0));
        }

        private void Rivet(float angle, float r, float z)
        {
            Rail(Finish.Graphite, angle, r, z, .019f, .006f, .019f, 0, 45);
            Rail(Finish.Aluminium, angle, r + .004f, z, .013f, .005f, .013f);
            Rail(Finish.Rubber, angle, r + .007f, z, .009f, .0015f, .002f, 0, 27);
        }

        private void Block(Finish finish, Vector3 centre, Vector3 size, Vector3 euler = default)
            => Prism(finish, centre, size, Quaternion.Euler(euler));

        private void Prism(Finish finish, Vector3 centre, Vector3 size, Quaternion q)
        {
            Vector3 h = size * .5f;
            float bevel = Mathf.Min(.012f, .48f * Mathf.Min(h.x, h.y));
            for (int i = 0; i < 8; i++)
            {
                float x = i == 0 || i == 1 || i >= 6 ? h.x : -h.x;
                float y = i < 4 ? h.y : -h.y;
                if (i % 4 == 0 || i % 4 == 3) y -= Mathf.Sign(y) * bevel;
                else x -= Mathf.Sign(x) * bevel;
                corners[i] = centre + q * new Vector3(x, y, 0);
            }
            Vector3 forward = q * Vector3.forward;
            Vector3 depth = forward * h.z;
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 8];
                Vector3 n = Vector3.Cross(b - a, forward).normalized;
                int v = vertices.Count;
                Vertex(a - depth, n, new(0, 0));
                Vertex(b - depth, n, new(1, 0));
                Vertex(b + depth, n, new(1, size.z * 2));
                Vertex(a + depth, n, new(0, size.z * 2));
                Triangle(finish, v, v + 1, v + 2);
                Triangle(finish, v, v + 2, v + 3);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                int v = vertices.Count;
                for (int i = 0; i < 8; ++i)
                {
                    Vector3 p = corners[side > 0 ? i : 7 - i];
                    Vertex(p + side * depth, forward * side, new(p.x * 4, p.y * 4));
                    if (i > 1) Triangle(finish, v, v + i - 1, v + i);
                }
            }
        }

        private void Vertex(Vector3 point, Vector3 normal, Vector2 texCoord)
        {
            vertices.Add(point);
            normals.Add(normal);
            uv.Add(texCoord);
        }

        private void Triangle(Finish finish, int a, int b, int c)
        {
            List<int> indices = triangles[(int)finish];
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }
    }
}
