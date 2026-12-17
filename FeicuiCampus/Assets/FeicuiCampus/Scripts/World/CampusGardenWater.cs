using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // See Art/Rebuild/GardenWater for the OSM inputs, plaza cut and clearance checks.
    internal sealed class CampusGardenWater : MonoBehaviour
    {
        private const string Group = "Garden water · library court and south lake";
        private const string ResourcesPath = "Rebuild/GardenWater/";
        private readonly List<Object> owned = new();

        // Map anchors in campus space. Way 325190005 is a pond. Only node 3318501503 is a fountain POI.
        internal static readonly Vector3 LibraryPondCenter = new(-218.2901f, .115f, -95.6860f);
        internal static readonly Vector3 FountainCenter = new(37.59576f, CampusLayout.WaterHeight, -323.05484f);

        internal static void Build(Transform root, CampusMaterials m)
        {
            if (!root || m == null || root.Find(Group)) return;
            var garden = CampusGeometry.Child(root, Group).AddComponent<CampusGardenWater>();
            garden.LibraryCourt(m);
            garden.SouthFountain();
        }

        private T Own<T>(T item) where T : Object
        {
            owned.Add(item);
            return item;
        }

        private void OnDestroy()
        {
            foreach (Object item in owned)
                if (item) Destroy(item);
        }

        private static void Draw(Transform parent, Mesh mesh, Material mat, bool water)
        {
            var go = CampusGeometry.Child(parent, mesh.name);
            if (water) go.layer = 4; // Exclude the effect from the main lake's planar reflection camera.
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = water ? ShadowCastingMode.Off : ShadowCastingMode.On;
            mesh.UploadMeshData(true);
        }

        private void LibraryCourt(CampusMaterials m)
        {
            var source = Resources.Load<TextAsset>(ResourcesPath + "LibraryCourt");
            var shader = Resources.Load<Shader>(ResourcesPath + "GardenPool");
            if (!source || !shader)
            {
                Debug.LogWarning("Library court needs LibraryCourt.bytes and GardenPool.shader.");
                return;
            }

            // +Z walks into the library. The paving geometry leaves the entire NW approach untouched.
            var library = CampusLayout.Building("library");
            using var data = new BinaryReader(new MemoryStream(source.bytes, false));
            if (data.ReadUInt32() != 0x31435747) throw new InvalidDataException("Expected GWC1");
            var paving = ReadMesh(data, "Library · granite paving");
            var inlay = ReadMesh(data, "Library · rose stone inlay");
            var edge = ReadMesh(data, "Library · stone borders");
            var water = ReadMesh(data, "Library · reflection pool and water lilies", colored: true);
            var surface = ReadMesh(data, "Library · walkable plaza and coping", collision: true);

            var court = CampusGeometry.Child(transform, "图书馆广场 · 西北园池").transform;
            court.SetLocalPositionAndRotation(CampusLibrarySide.Origin(library), CampusLibrarySide.Rotation(library));
            var rose = Own(new Material(m.Paving) { name = "Library · rose granite", color = CampusMaterials.Paint("C47F68") });
            Draw(court, paving, m.Paving, false);
            Draw(court, inlay, rose, false);
            Draw(court, edge, m.Curbs, false);
            Draw(court, water, Own(new Material(shader) { name = "Library · sheltered pool" }), true);
            // The water itself is open. The existing terrain forms the shallow bed.
            court.gameObject.AddComponent<MeshCollider>().sharedMesh = surface;
        }

        // Five GWC1 blocks. Float positions and UV0, four tint bytes per vertex, then 16-bit indices.
        private Mesh ReadMesh(BinaryReader data, string label, bool colored = false, bool collision = false)
        {
            int count = data.ReadInt32(), size = data.ReadInt32();
            if (count < 3 || count > 65535 || size < 3 || size % 3 != 0 ||
                24L * count + 2L * size > data.BaseStream.Length - data.BaseStream.Position)
                throw new InvalidDataException(label);

            var positions = new Vector3[count];
            var uv = collision ? null : new Vector2[count];
            var tint = colored ? new Color32[count] : null;
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
                var tex = new Vector2(data.ReadSingle(), data.ReadSingle());
                var color = new Color32(data.ReadByte(), data.ReadByte(), data.ReadByte(), data.ReadByte());
                if (uv != null) uv[i] = tex;
                if (tint != null) tint[i] = color;
            }
            var indices = new ushort[size];
            for (int i = 0; i < size; i++)
            {
                indices[i] = data.ReadUInt16();
                if (indices[i] >= count) throw new InvalidDataException(label);
            }
            var mesh = Own(new Mesh { name = label });
            mesh.SetVertices(positions);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, true);
            if (collision) return mesh;
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            if (colored) mesh.SetColors(tint);
            else mesh.RecalculateTangents();
            return mesh;
        }

        private void SouthFountain()
        {
            var shader = Resources.Load<Shader>(ResourcesPath + "LakeFountain");
            if (!shader)
            {
                Debug.LogWarning("South lake fountain needs LakeFountain.shader.");
                return;
            }
            // The surveyed node is 7.49 m inside the lake. Leave the swim route open.
            var jet = CampusGeometry.Child(transform, "励人湖 · 南部喷泉").transform;
            jet.localPosition = FountainCenter;
            var random = new System.Random(33185015);
            float Pick(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
            const int vertexCapacity = 3750;
            var points = new List<Vector3>(vertexCapacity);
            var corners = new List<Vector4>(vertexCapacity);
            var launches = new List<Vector4>(vertexCapacity);
            var triangles = new List<int>(6600);
            const float gravity = 9.81f;

            // Each pair of vertices forms one section of a ribbon, or one edge of a billboard.
            void Pair(Vector3 at, Vector3 velocity, float size, float kind, float phase, float age, bool connect)
            {
                int n = points.Count;
                var speed = new Vector4(velocity.x, velocity.y, velocity.z, size);
                for (int side = -1; side <= 1; side += 2)
                {
                    points.Add(at);
                    corners.Add(new Vector4(side, age, kind, phase));
                    launches.Add(speed);
                }
                if (!connect) return;
                triangles.Add(n - 2); triangles.Add(n); triangles.Add(n + 1);
                triangles.Add(n - 2); triangles.Add(n + 1); triangles.Add(n - 1);
            }
            void Sprite(Vector3 at, Vector3 velocity, float size, float kind)
            {
                float phase = Pick(0, 1);
                Pair(at, velocity, size, kind, phase, -1, false);
                Pair(at, velocity, size, kind, phase, 1, true);
            }
            void Spray(Vector3 at, Vector3 initial, int count, float spread)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = Pick(0, Mathf.PI * 2);
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Pick(.04f, spread);
                    Sprite(at, initial * Pick(.81f, 1.045f) + offset, Pick(.009f, .029f), 1);
                }
            }
            void Stream(float angle, float radius, float reach, float height, float size, bool center)
            {
                Vector3 direction = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 source = direction * radius, impact = direction * (radius + reach);
                float speed = Mathf.Sqrt(2 * gravity * height);
                Vector3 velocity = Vector3.up * speed + direction * (reach * gravity / (2 * speed));
                float phase = Pick(0, 1);
                const int segments = 28;
                for (int i = 0; i <= segments; i++)
                    Pair(source, velocity, size, 0, phase, i / (float)segments, i > 0);
                Spray(source, velocity, center ? 74 : 24, center ? .44f : .22f);
                Spray(impact, Vector3.up * Pick(1.42f, 2.19f), 16, 1.08f);
                Sprite(impact, Vector3.zero, center ? 1.21f : 1.03f, 2);
                // Larger, very soft droplets become visible near the top of the central plume.
                if (!center) return;
                for (int i = 0; i < 16; ++i)
                {
                    float a = Pick(0, Mathf.PI * 2);
                    Vector3 drift = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Pick(.09f, .68f);
                    Sprite(source, velocity * Pick(.94f, 1.033f) + drift, Pick(.09f, .205f), 3);
                }
            }

            // Estimated spray pattern. Travel time is shared by the arcs and airborne droplets.
            for (int i = 0; i < 4; ++i)
                Stream(i * Mathf.PI * .5f, .047f, .39f, 3.92f - i * .21f, .086f, true);
            for (int i = 0; i < 8; ++i)
                Stream(i * Mathf.PI * .25f + .17f, .29f, 2.24f, i % 2 == 0 ? 1.63f : 1.27f, .047f, false);

            var mesh = Own(new Mesh { name = "Liren · aerated jets, splash and rings" });
            mesh.SetVertices(points);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, launches);
            mesh.SetTriangles(triangles, 0);
            // Vertices move analytically in the shader. The source points alone would understate the bounds.
            mesh.bounds = new Bounds(new Vector3(0, 2.2f, 0), new Vector3(8.2f, 4.8f, 8.2f));
            Draw(jet, mesh, Own(new Material(shader) { name = "Liren · fountain spray" }), true);
        }
    }
}
