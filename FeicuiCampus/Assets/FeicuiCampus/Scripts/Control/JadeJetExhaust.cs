using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // The two mouths, their refractive envelopes and both world-space wakes share one transparent draw.
    [DisallowMultipleComponent]
    public sealed class JadeJetExhaust : MonoBehaviour
    {
        private const int HistorySize = 72;
        private const float SampleSpacing = 1.15f;
        private const float Lifetime = 1.18f;
        private const int BoxVertices = 4 * 8;
        private const int BoxIndices = 4 * 36;
        private static readonly int Drive = Shader.PropertyToID("_Drive");
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4)
        };
        private static readonly ushort[] Indices = MakeIndices();

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 centre;
            public Vector4 shape, data;
        }

        private struct Wake
        {
            public Vector3 centre, span, aft, drift;
            public float time, distance, strength;
        }

        private readonly Vertex[] vertices = new Vertex[BoxVertices + (HistorySize + 1) * 4];
        private readonly Wake[] history = new Wake[HistorySize];
        private Transform leftNozzle, rightNozzle;
        private MeshRenderer draw;
        private Mesh mesh;
        private Material plume;
        private Texture2D flow;
        private float throttle, power, boostLevel, ignition, clock, residue;
        private bool boosting, occupied, tracking;
        private Wake previous;
        private int head, count;

        public static JadeJetExhaust Attach(Transform left, Transform right)
        {
            if (!left || !right) return null;
            var jet = left.GetComponentInParent<CampusFighterJet>(true);
            if (!jet || right.GetComponentInParent<CampusFighterJet>(true) != jet) return null;
            if (!jet.TryGetComponent(out JadeJetExhaust exhaust))
                exhaust = jet.gameObject.AddComponent<JadeJetExhaust>();
            if (!exhaust.mesh && exhaust.enabled) exhaust.CreateRenderer();
            if (exhaust.leftNozzle != left || exhaust.rightNozzle != right) exhaust.ClearWake();
            exhaust.leftNozzle = left;
            exhaust.rightNozzle = right;
            return exhaust;
        }

        public void SetPower(float throttle01, bool boost, bool piloted)
        {
            occupied = piloted;
            throttle = occupied ? Mathf.Clamp01(throttle01) : 0f;
            boosting = occupied && boost;
        }

        private void CreateRenderer()
        {
            Shader shader = Resources.Load<Shader>("JadeJetExhaust");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("JadeJetExhaust requires the URP exhaust shader.", this);
                enabled = false;
                return;
            }
            flow = MakeFlow();
            plume = new Material(shader) { name = "Jade · twin turbine", hideFlags = HideFlags.DontSave };
            plume.SetTexture("_Flow", flow);
            mesh = new Mesh { name = "Jade · plume volumes and wake", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length, Layout);
            mesh.SetIndexBufferParams(Indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(Indices, 0, 0, Indices.Length);
            mesh.subMeshCount = 1;
            var host = new GameObject("Twin exhaust · flow") { layer = gameObject.layer };
            host.transform.SetParent(transform, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            draw = host.AddComponent<MeshRenderer>();
            draw.enabled = false;
            draw.sharedMaterial = plume;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || (!occupied && ignition == 0f && count == 0) || !draw) return;
            if (!leftNozzle || !rightNozzle)
            {
                ClearWake();
                return;
            }

            clock += dt;
            ignition = Mathf.MoveTowards(ignition, occupied ? 1f : 0f, dt * (occupied ? 6.5f : 2.8f));
            power = Mathf.Lerp(power, boosting ? 1f : throttle, 1f - Mathf.Exp(-7.5f * dt));
            boostLevel = Mathf.Lerp(boostLevel, boosting ? 1f : 0f, 1f - Mathf.Exp(-13f * dt));
            Vector3 left = leftNozzle.position, right = rightNozzle.position;
            Vector3 aft = -transform.forward;
            Wake tip = new Wake
            {
                centre = (left + right) * .5f, span = (right - left) * .5f,
                aft = aft, time = clock
            };
            AdvanceWake(ref tip, dt);
            if (ignition == 0f && count < 3)
            {
                ClearWake();
                return;
            }

            var local = transform.worldToLocalMatrix;
            Vector3 a = local.MultiplyPoint3x4(left), b = local.MultiplyPoint3x4(right);
            var bounds = new Bounds(a, Vector3.zero);
            if (ignition > 0f)
            {
                float flame = (.34f + 1.19f * power + 1.46f * boostLevel) * (.46f + .54f * ignition);
                float heat = flame + .78f + power * .94f + boostLevel * .78f;
                Box(0, a, heat, .54f, .01f, .17f);
                Box(1, b, heat, .54f, .01f, .83f);
                Box(2, a, flame * Pulse(.21f), .37f, -.13f, .17f);
                Box(3, b, flame * Pulse(2.47f), .37f, -.13f, .83f);
                bounds.Encapsulate(b);
                bounds.Encapsulate(local.MultiplyPoint3x4(tip.centre + aft * heat));
            }
            int rows = BuildWake(tip, local, ref bounds);
            // Vertices expand in the shader. Account for the widest strip and the two nozzles.
            Vector3 scale = transform.lossyScale;
            float minScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            bounds.Expand(3.6f / Mathf.Max(.001f, minScale));
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            // After shutdown the detached vapour fades without paying for the volume shader.
            int firstVertex = ignition > 0f ? 0 : BoxVertices;
            int firstIndex = ignition > 0f ? 0 : BoxIndices;
            int used = BoxVertices + 4 * rows - firstVertex;
            mesh.SetVertexBufferData(vertices, firstVertex, firstVertex, used, 0, flags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(firstIndex, BoxIndices + 12 * Mathf.Max(0, rows - 1) - firstIndex)
            {
                bounds = bounds, firstVertex = firstVertex, vertexCount = used
            }, flags);
            mesh.bounds = bounds;
            plume.SetVector(Drive, new Vector4(power, boostLevel, ignition, clock));
            if (!draw.enabled) draw.enabled = true;
        }

        private float Pulse(float phase) => 1f + .042f * Mathf.Sin(clock * 31.7f + phase)
            + .025f * Mathf.Sin(clock * 46.2f + phase * 3.6f);

        // Integrated in the shader, not solid cones. The draw host has the aircraft's axes, not
        // the imported exhaust bones' bind axes. Front and rear rings are clockwise from outside.
        private void Box(int index, Vector3 centre, float length, float radius, float start, float phase)
        {
            Vector4 data = new Vector4(length, radius, start, phase);
            for (int i = 0; i < 8; ++i)
            {
                int corner = i & 3;
                vertices[index * 8 + i] = new Vertex
                {
                    centre = centre,
                    shape = new Vector4(corner == 0 || corner == 3 ? -radius : radius,
                        corner < 2 ? -radius : radius, i < 4 ? start : length, index < 2 ? 0f : 1f),
                    data = data
                };
            }
        }

        // Resample by metres, not frames: a fast fly-by can cross many samples in one rendered frame.
        private void AdvanceWake(ref Wake tip, float dt)
        {
            float travel = (tip.centre - previous.centre).magnitude;
            if (!tracking || dt > .24f || travel > 3f + dt * 320f)
            {
                tracking = true;
                head = count = 0;
                residue = 0f;
                previous = tip;
                return;
            }
            while (count > 0 && clock - history[(head + count - 1) % HistorySize].time >= Lifetime) count--;
            tip.distance = previous.distance + travel;
            float flight = Mathf.InverseLerp(7f, 42f, travel / dt);
            tip.strength = occupied ? ignition * flight * (.13f + power * .12f + boostLevel * .08f) : 0f;
            if (tip.strength > 0f)
            {
                if (count > 0 && clock - history[head].time > .25f) count = 0;
                float next = SampleSpacing - residue;
                while (next <= travel)
                {
                    float f = next / travel;
                    float distance = previous.distance + next;
                    Vector3 span = Vector3.Lerp(previous.span, tip.span, f);
                    Vector3 aft = Vector3.Lerp(previous.aft, tip.aft, f).normalized;
                    // Fix the eddy to the emitted section; banking later must not rotate old smoke.
                    Vector3 drift = span * (.64f * Mathf.Sin(distance * .37f))
                        + Vector3.Cross(span, aft) * (.44f * Mathf.Sin(distance * .59f));
                    head = (head + HistorySize - 1) % HistorySize;
                    count = Mathf.Min(count + 1, HistorySize);
                    history[head] = new Wake
                    {
                        centre = Vector3.Lerp(previous.centre, tip.centre, f),
                        span = span, aft = aft, drift = drift,
                        time = clock - (1f - f) * dt,
                        distance = distance,
                        strength = Mathf.Lerp(previous.strength, tip.strength, f)
                    };
                    next += SampleSpacing;
                }
                residue = Mathf.Max(0f, travel + SampleSpacing - next);
            }
            else residue = 0f;
            previous = tip;
        }

        private int BuildWake(Wake tip, Matrix4x4 local, ref Bounds bounds)
        {
            if (count == 0) return 0;
            bool connect = tip.strength > 0f && residue > .005f;
            int rows = count + (connect ? 1 : 0);
            if (rows < 2) return 0;
            Vector3 last = default;
            for (int row = 0; row < rows; row++)
            {
                int offset = row - (connect ? 1 : 0);
                Wake sample = offset < 0 ? tip : history[(head + offset) % HistorySize];
                float seconds = clock - sample.time;
                float age = Mathf.Max(seconds / Lifetime, row / (float)HistorySize);
                Vector3 centre = sample.centre + sample.aft * (1.05f + seconds * 4.1f)
                    + Vector3.up * (.43f * seconds * seconds) + sample.drift * age;
                Vector3 tangent = row == 0 ? sample.aft : (centre - last).normalized;
                last = centre;
                float alpha = sample.strength * Mathf.SmoothStep(0f, 1f, age * 7f) * (1f - age) * (1f - age);
                if (row == rows - 1 || row == 0) alpha = 0f;
                float width = .24f + age * 1.24f;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 point = local.MultiplyPoint3x4(centre + sample.span * (side == 0 ? -1f : 1f));
                    bounds.Encapsulate(point);
                    var v = new Vertex
                    {
                        centre = point,
                        shape = new Vector4(tangent.x, tangent.y, tangent.z, 2f),
                        data = new Vector4(-width, sample.distance + side * 7.3f, age, alpha)
                    };
                    int i = BoxVertices + 4 * row + 2 * side;
                    vertices[i] = v;
                    v.data.x = width;
                    vertices[i + 1] = v;
                }
            }
            return rows;
        }

        private static ushort[] MakeIndices()
        {
            var indices = new ushort[BoxIndices + 12 * HistorySize];
            int cursor = 0;
            void Quad(int a, int b, int c, int d)
            {
                indices[cursor++] = (ushort)a; indices[cursor++] = (ushort)b; indices[cursor++] = (ushort)c;
                indices[cursor++] = (ushort)a; indices[cursor++] = (ushort)c; indices[cursor++] = (ushort)d;
            }
            for (int j = 0; j < BoxVertices; j += 8)
            {
                Quad(j, j+1, j+2, j+3); Quad(j+4, j+7, j+6, j+5);
                Quad(j, j+3, j+7, j+4); Quad(j+1, j+5, j+6, j+2);
                Quad(j, j+4, j+5, j+1); Quad(j+3, j+2, j+6, j+7);
            }
            for (int row = 0; row < HistorySize; row++)
            {
                int j = BoxVertices + row * 4;
                Quad(j, j+1, j+5, j+4);
                Quad(j+2, j+3, j+7, j+6);
            }
            return indices;
        }

        // Small periodic vector field with independent channels for drift and density. One upload per jet.
        private static Texture2D MakeFlow()
        {
            const int size = 64;
            var texels = new Color32[size * size];
            var grid = new Color[32 * 32];
            uint state = 0x651d54b3;
            for (int i = 0; i < grid.Length; ++i)
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                grid[i] = new Color32((byte)state, (byte)(state >> 8), (byte)(state >> 16), 255);
            }
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                Color value = Color.clear;
                for (int cells = 4; cells <= 32; cells *= 2)
                {
                    float u = x * cells / (float)size, v = y * cells / (float)size;
                    int x0 = (int)u, y0 = (int)v, x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                    float fx = Mathf.SmoothStep(0, 1, u - x0), fy = Mathf.SmoothStep(0, 1, v - y0);
                    int first = cells * cells - 1;
                    int Id(int a, int b) => (a + b * cells + first) % grid.Length;
                    Color a = Color.LerpUnclamped(grid[Id(x0, y0)], grid[Id(x1, y0)], fx);
                    Color b = Color.LerpUnclamped(grid[Id(x0, y1)], grid[Id(x1, y1)], fx);
                    value += Color.LerpUnclamped(a, b, fy) * (32f / (15f * cells));
                }
                texels[y * size + x] = value;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Jade · shear field", hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(texels);
            texture.Apply(true, true);
            return texture;
        }

        private void ClearWake()
        {
            tracking = false;
            head = count = 0;
            clock = residue = ignition = power = boostLevel = 0f;
            if (draw) draw.enabled = false;
        }

        private void OnDisable()
        {
            SetPower(0f, false, false);
            ClearWake();
        }

        private void OnDestroy()
        {
            if (draw) Destroy(draw.gameObject);
            if (mesh) Destroy(mesh);
            if (plume) Destroy(plume);
            if (flow) Destroy(flow);
        }
    }
}
