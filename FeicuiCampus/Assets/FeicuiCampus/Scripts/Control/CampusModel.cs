using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // A model owns its generated Unity objects. Each rigid group bakes to one mesh per material.
    internal sealed class CampusModel
    {
        private readonly Dictionary<PrimitiveType, Mesh> primitives = new();
        private readonly List<Object> resources = new();

        internal static Color Tone(uint rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        internal Material Surface(string name, Color color, float smoothness = 0.35f,
            float metallic = 0f, float emission = 0f)
        {
            Material material = CampusMaterials.NewLitMaterial();
            material.name = name;
            material.color = color;
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", color * emission);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            resources.Add(material);
            return material;
        }

        internal static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        internal Batch Parts(Transform parent) => new Batch(this, parent);

        internal void Release()
        {
            foreach (Object resource in resources)
            {
                if (resource != null)
                    Object.Destroy(resource);
            }
            resources.Clear();
        }

        private Mesh Primitive(PrimitiveType shape)
        {
            if (primitives.TryGetValue(shape, out Mesh mesh))
                return mesh;

            // Generate readable source meshes so runtime batching does not depend on built-in assets.
            mesh = shape == PrimitiveType.Cube
                ? Loft("Unit chamfered box", new Section(-0.5f, 0.5f, -0.5f, 0.5f, 0.024f),
                    new Section(0.5f, 0.5f, -0.5f, 0.5f, 0.024f))
                : RoundPrimitive(shape == PrimitiveType.Sphere);
            primitives.Add(shape, mesh);
            return mesh;
        }

        private Mesh RoundPrimitive(bool sphere)
        {
            const int Sides = 24;
            int rows = sphere ? 12 : 1;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
            {
                float latitude = Mathf.PI * row / rows;
                for (int side = 0; side < Sides; side++)
                {
                    float angle = 2f * Mathf.PI * side / Sides;
                    var horizontal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 normal = sphere
                        ? horizontal * Mathf.Sin(latitude) + Vector3.up * Mathf.Cos(latitude)
                        : horizontal;
                    vertices.Add(sphere ? normal * 0.5f : horizontal * 0.5f + Vector3.up * (1f - 2f * row));
                    normals.Add(normal);
                }
            }

            for (int row = 0; row < rows; row++)
            {
                for (int side = 0; side < Sides; side++)
                {
                    int a = row * Sides + side;
                    int b = row * Sides + (side + 1) % Sides;
                    if (!sphere || row > 0)
                        AddTriangle(a, b, b + Sides);
                    if (!sphere || row < rows - 1)
                        AddTriangle(a, b + Sides, a + Sides);
                }
            }

            if (!sphere)
            {
                for (int row = 0; row <= 1; row++)
                {
                    Vector3 normal = row == 0 ? Vector3.up : Vector3.down;
                    int center = vertices.Count;
                    vertices.Add(normal);
                    normals.Add(normal);
                    for (int side = 0; side < Sides; side++)
                    {
                        vertices.Add(vertices[row * Sides + side]);
                        normals.Add(normal);
                    }
                    for (int side = 0; side < Sides; side++)
                    {
                        int a = center + 1 + side;
                        int b = center + 1 + (side + 1) % Sides;
                        AddTriangle(center, row == 0 ? b : a, row == 0 ? a : b);
                    }
                }
            }

            Mesh mesh = NewMesh(sphere ? "Unit oval source" : "Unit cylinder source");
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return mesh;

            void AddTriangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
        }

        private Mesh NewMesh(string name)
        {
            var mesh = new Mesh { name = name };
            resources.Add(mesh);
            return mesh;
        }

        internal readonly struct Section
        {
            internal readonly float Y;
            internal readonly float HalfWidth;
            internal readonly float Rear;
            internal readonly float Front;
            internal readonly float Bevel;

            internal Section(float y, float halfWidth, float rear, float front, float bevel)
            {
                Y = y;
                HalfWidth = halfWidth;
                Rear = rear;
                Front = front;
                Bevel = bevel;
            }

            internal Vector3[] Corners()
            {
                float w = HalfWidth;
                float b = Bevel;
                return new[]
                {
                    new Vector3(-w + b, Y, Front), new Vector3(w - b, Y, Front),
                    new Vector3(w, Y, Front - b), new Vector3(w, Y, Rear + b),
                    new Vector3(w - b, Y, Rear), new Vector3(-w + b, Y, Rear),
                    new Vector3(-w, Y, Rear + b), new Vector3(-w, Y, Front - b)
                };
            }
        }

        // Stacked chamfered sections give the shuttle clean sloping panels and highlights.
        internal Mesh Loft(string name, params Section[] sections)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3[] bottom = sections[0].Corners();
            Vector3[] lower = bottom;
            for (int s = 1; s < sections.Length; s++)
            {
                Vector3[] upper = sections[s].Corners();
                for (int i = 0; i < lower.Length; i++)
                {
                    int next = (i + 1) % lower.Length;
                    int index = vertices.Count;
                    vertices.Add(lower[i]);
                    vertices.Add(lower[next]);
                    vertices.Add(upper[next]);
                    vertices.Add(upper[i]);
                    triangles.Add(index);
                    triangles.Add(index + 1);
                    triangles.Add(index + 2);
                    triangles.Add(index);
                    triangles.Add(index + 2);
                    triangles.Add(index + 3);
                }
                lower = upper;
            }

            AddCap(bottom, false);
            AddCap(lower, true);
            Mesh mesh = NewMesh(name);
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;

            void AddCap(Vector3[] corners, bool top)
            {
                int index = vertices.Count;
                vertices.AddRange(corners);
                for (int i = 1; i < corners.Length - 1; i++)
                {
                    triangles.Add(index);
                    triangles.Add(index + (top ? i : i + 1));
                    triangles.Add(index + (top ? i + 1 : i));
                }
            }
        }

        internal sealed class Batch
        {
            private readonly CampusModel model;
            private readonly Transform parent;
            private readonly Dictionary<Material, List<CombineInstance>> parts = new();

            internal Batch(CampusModel model, Transform parent)
            {
                this.model = model;
                this.parent = parent;
            }

            internal void Box(Material material, Vector3 position, Vector3 size, Vector3 euler = default)
                => Add(model.Primitive(PrimitiveType.Cube), material, position, size, euler);

            internal void Oval(Material material, Vector3 position, Vector3 size, Vector3 euler = default)
                => Add(model.Primitive(PrimitiveType.Sphere), material, position, size, euler);

            internal void Cylinder(Material material, Vector3 position, float diameter, float width, Vector3 euler)
                => Add(model.Primitive(PrimitiveType.Cylinder), material, position,
                    new Vector3(diameter, width * 0.5f, diameter), euler);

            internal void Shell(Mesh mesh, Material material)
                => Add(mesh, material, Vector3.zero, Vector3.one, Vector3.zero);

            private void Add(Mesh mesh, Material material, Vector3 position, Vector3 size, Vector3 euler)
            {
                if (!parts.TryGetValue(material, out List<CombineInstance> group))
                {
                    group = new List<CombineInstance>();
                    parts.Add(material, group);
                }
                group.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = Matrix4x4.TRS(position, Quaternion.Euler(euler), size)
                });
            }

            internal void Bake()
            {
                foreach (KeyValuePair<Material, List<CombineInstance>> group in parts)
                {
                    string name = parent.name + " - " + group.Key.name;
                    Mesh mesh = model.NewMesh(name);
                    mesh.CombineMeshes(group.Value.ToArray());
                    GameObject visual = Pivot(parent, group.Key.name, Vector3.zero).gameObject;
                    visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                    visual.AddComponent<MeshRenderer>().sharedMaterial = group.Key;
                }
                parts.Clear();
            }
        }
    }
}

