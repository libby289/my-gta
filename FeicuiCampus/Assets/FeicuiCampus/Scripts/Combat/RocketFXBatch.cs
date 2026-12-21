using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FeicuiCampus.Combat
{
    /// <summary>One dynamic mesh per pooled effect; no particle objects, per-shot textures or camera lookups.</summary>
    internal sealed class RocketFXBatch
    {
        // Matches Resources/RocketFX.shader. Draw in painter's order, with the hot layers last.
        internal enum Shape { Smoke, Fire, Flare, Ring, Spark, Jet, Wake }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 centre;
            public Color32 tint;
            public Vector4 uv;      // signed corner / ribbon coordinates, shape, normalized age
            public Vector4 data;    // direction (or cloud seed), half-width
        }

        private const int Capacity = 192;
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4)
        };
        private static readonly ushort[] Indices = QuadIndices();
        private static Material material;
        private static Texture2D turbulence;
        private static Texture2D smokeAtlas;
        private static int owners;

        private readonly Vertex[] vertices = new Vertex[Capacity * 4];
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private int count;
        private Vector3 origin;
        private Bounds bounds;
        private float padding;

        internal RocketFXBatch(GameObject root)
        {
            if (owners++ == 0)
            {
                // A direct Resources dependency, not a Shader.Find-only variant stripped in the player.
                Shader shader = Resources.Load<Shader>("RocketFX");
                if (shader == null || !shader.isSupported)
                {
                    Debug.LogError("Rocket visuals require Resources/RocketFX.shader (URP).");
                    return;
                }
                turbulence = MakeTurbulence();
                // Kenney smoke sprite (white RGB + luminance alpha) softens every smoke/fire puff.
                smokeAtlas = Resources.Load<Texture2D>("Vfx/smoke_puff");
                material = new Material(shader) { name = "Rocket · thermal plume", hideFlags = HideFlags.DontSave };
                material.SetTexture("_Turbulence", turbulence);
                if (smokeAtlas) material.SetTexture("_SmokeAtlas", smokeAtlas);
            }
            if (!material) return;

            mesh = new Mesh { name = "Rocket · transient layers", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length, Layout);
            mesh.SetIndexBufferParams(Indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(Indices, 0, 0, Indices.Length);
            mesh.subMeshCount = 1;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        internal void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (--owners != 0) return;
            if (material) Object.Destroy(material);
            if (turbulence) Object.Destroy(turbulence);
            material = null;
            turbulence = null;
            smokeAtlas = null; // Resources asset: never destroyed, only released
        }

        // The host is an unparented translation only. All callers supply world positions.
        internal void Begin(Vector3 pivot)
        {
            origin = pivot;
            count = 0;
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            padding = .01f;
        }

        internal void End()
        {
            if (!renderer) return;
            bool visible = count > 0;
            if (renderer.enabled != visible) renderer.enabled = visible;
            if (!visible) return;
            bounds.Expand(2f * padding);
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            mesh.SetVertexBufferData(vertices, 0, 0, count, 0, flags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, count / 4 * 6)
            {
                bounds = bounds, firstVertex = 0, vertexCount = count
            }, flags);
            mesh.bounds = bounds;
        }

        internal void Puff(Shape shape, Vector3 centre, float radius, float age, float seed, Color32 tint)
        {
            if (count >= vertices.Length || radius <= 0f || tint.a == 0) return;
            Vector3 p = centre - origin;
            bounds.Encapsulate(p);
            padding = Mathf.Max(padding, radius * 1.42f);
            Vector4 data = new Vector4(seed, 0, 0, radius);
            Corner(p, -1, -1, shape, age, tint, data);
            Corner(p,  1, -1, shape, age, tint, data);
            Corner(p,  1,  1, shape, age, tint, data);
            Corner(p, -1,  1, shape, age, tint, data);
        }

        // Unlike a camera-facing sprite, the shock front actually lies in the contact plane.
        internal void Ring(Vector3 centre, Vector3 right, Vector3 up, float radius, float age, Color32 tint)
        {
            if (count >= vertices.Length || radius <= 0f || tint.a == 0) return;
            Vector3 p = centre - origin;
            bounds.Encapsulate(p);
            padding = Mathf.Max(padding, radius * 1.42f);
            Vector3 x = right * radius, y = up * radius;
            Corner(p - x - y, -1, -1, Shape.Ring, age, tint, default);
            Corner(p + x - y,  1, -1, Shape.Ring, age, tint, default);
            Corner(p + x + y,  1,  1, Shape.Ring, age, tint, default);
            Corner(p - x + y, -1,  1, Shape.Ring, age, tint, default);
        }

        internal void Strip(Shape shape, Vector3 a, Vector3 b, float widthA, float widthB, float age,
            Color32 tint, float v0 = 0f, float v1 = 1f)
        {
            if (count >= vertices.Length || tint.a == 0) return;
            a -= origin;
            b -= origin;
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < .000001f) return;
            bounds.Encapsulate(a);
            bounds.Encapsulate(b);
            padding = Mathf.Max(padding, Mathf.Max(widthA, widthB));
            Vector4 data = new Vector4(axis.x, axis.y, axis.z, widthA);
            Corner(a, -1, v0, shape, age, tint, data);
            Corner(a,  1, v0, shape, age, tint, data);
            data.w = widthB;
            Corner(b,  1, v1, shape, age, tint, data);
            Corner(b, -1, v1, shape, age, tint, data);
        }

        private void Corner(Vector3 p, float u, float v, Shape shape, float age, Color32 tint, Vector4 data)
        {
            vertices[count++] = new Vertex
            {
                centre = p, tint = tint, uv = new Vector4(u, v, (float)shape, age), data = data
            };
        }

        private static ushort[] QuadIndices()
        {
            var indices = new ushort[Capacity * 6];
            for (int i = 0, k = 0; i < Capacity * 4; i += 4)
            {
                indices[k++] = (ushort)i;
                indices[k++] = (ushort)(i + 1);
                indices[k++] = (ushort)(i + 2);
                indices[k++] = (ushort)i;
                indices[k++] = (ushort)(i + 2);
                indices[k++] = (ushort)(i + 3);
            }
            return indices;
        }

        // Bake one seamless octave stack and its derivatives at warm-up. A moving second sample
        // gives the fire a rolling edge without evaluating a noise loop per transparent pixel.
        private static Texture2D MakeTurbulence()
        {
            const int n = 128;
            var heights = new float[n * n];
            var texels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float h = 0f;
                for (int cells = 4; cells <= 64; cells *= 2)
                {
                    float u = x * cells / (float)n, v = y * cells / (float)n;
                    int i = (int)u, j = (int)v;
                    u = Mathf.SmoothStep(0f, 1f, u - i);
                    v = Mathf.SmoothStep(0f, 1f, v - j);
                    float a = Mathf.Lerp(Hash(i, j, cells), Hash(i + 1, j, cells), u);
                    float b = Mathf.Lerp(Hash(i, j + 1, cells), Hash(i + 1, j + 1, cells), u);
                    h += Mathf.Lerp(a, b, v) * (2.0645f / cells);
                }
                heights[y * n + x] = h;
            }
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = heights[y*n + (x+1)%n] - heights[y*n + (x+n-1)%n];
                float dy = heights[((y+1)%n)*n + x] - heights[((y+n-1)%n)*n + x];
                texels[y*n + x] = new Color(heights[y*n + x], .5f + dx * 3f, .5f + dy * 3f, 1f);
            }
            var tile = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                name = "Rocket · billow field", hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            tile.SetPixels32(texels);
            tile.Apply(true, true);
            return tile;
        }

        private static float Hash(int x, int y, int cells)
        {
            unchecked
            {
                uint h = (uint)((x % cells) + (y % cells) * 127 + cells * 811);
                h = (h ^ (h >> 16)) * 0x7feb352dU;
                h = (h ^ (h >> 15)) * 0x846ca68bU;
                return (h & 65535U) / 65535f;
            }
        }
    }
}
