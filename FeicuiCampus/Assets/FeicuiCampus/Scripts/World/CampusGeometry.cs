using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    public sealed class CampusMeshBatch
    {
        private sealed class Bucket
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
            public readonly bool Tiled;

            public Bucket(Material material) => Tiled = material.HasProperty("_BaseMap")
                && material.GetTexture("_BaseMap") != null;
        }

        private readonly Dictionary<Material, Bucket> _buckets = new Dictionary<Material, Bucket>();
        private readonly Transform _parent;
        private static readonly Vector2 U0 = new Vector2(0, 0), U1 = new Vector2(1, 0), U2 = new Vector2(1, 1), U3 = new Vector2(0, 1);

        public CampusMeshBatch(Transform parent) { _parent = parent; }

        private Bucket For(Material material)
        {
            if (!_buckets.TryGetValue(material, out var bucket)) _buckets[material] = bucket = new Bucket(material);
            return bucket;
        }

        public void Quad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var bucket = For(mat);
            int n = bucket.Vertices.Count;
            bucket.Vertices.Add(a); bucket.Vertices.Add(b); bucket.Vertices.Add(c); bucket.Vertices.Add(d);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            bucket.Normals.Add(normal); bucket.Normals.Add(normal); bucket.Normals.Add(normal); bucket.Normals.Add(normal);
            if (bucket.Tiled)
            {
                bucket.UV.Add(Project(a, normal)); bucket.UV.Add(Project(b, normal));
                bucket.UV.Add(Project(c, normal)); bucket.UV.Add(Project(d, normal));
            }
            else
            {
                bucket.UV.Add(U0); bucket.UV.Add(U1); bucket.UV.Add(U2); bucket.UV.Add(U3);
            }
            bucket.Triangles.Add(n); bucket.Triangles.Add(n + 1); bucket.Triangles.Add(n + 2);
            bucket.Triangles.Add(n); bucket.Triangles.Add(n + 2); bucket.Triangles.Add(n + 3);
        }

        public void Triangle(Material mat, Vector3 a, Vector3 b, Vector3 c)
        {
            var bucket = For(mat);
            int n = bucket.Vertices.Count;
            bucket.Vertices.Add(a); bucket.Vertices.Add(b); bucket.Vertices.Add(c);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            bucket.Normals.Add(normal); bucket.Normals.Add(normal); bucket.Normals.Add(normal);
            if (bucket.Tiled)
            {
                bucket.UV.Add(Project(a, normal)); bucket.UV.Add(Project(b, normal)); bucket.UV.Add(Project(c, normal));
            }
            else
            {
                bucket.UV.Add(U0); bucket.UV.Add(U1); bucket.UV.Add(U2);
            }
            bucket.Triangles.Add(n); bucket.Triangles.Add(n + 1); bucket.Triangles.Add(n + 2);
        }

        private static Vector2 Project(Vector3 point, Vector3 normal)
        {
            float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
            if (y >= x && y >= z) return new Vector2(point.x, point.z);
            return z >= x ? new Vector2(point.x, point.y) : new Vector2(point.z, point.y);
        }

        public void Box(Material mat, Vector3 center, Vector3 size, float yaw = 0)
        {
            Vector3 h = size * 0.5f;
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            Vector3 Point(float x, float y, float z) => center + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 lbf = Point(-1, -1, -1), rbf = Point(1, -1, -1), rtf = Point(1, 1, -1), ltf = Point(-1, 1, -1);
            Vector3 lbb = Point(-1, -1, 1), rbb = Point(1, -1, 1), rtb = Point(1, 1, 1), ltb = Point(-1, 1, 1);
            Quad(mat, rbf, lbf, ltf, rtf);
            Quad(mat, lbb, rbb, rtb, ltb);
            Quad(mat, lbf, lbb, ltb, ltf);
            Quad(mat, rbb, rbf, rtf, rtb);
            Quad(mat, ltf, ltb, rtb, rtf);
            Quad(mat, lbb, lbf, rbf, rbb);
        }

        public void Beam(Material mat, Vector3 from, Vector3 to, float width, float thickness)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.01f) return;
            Quaternion q = Quaternion.FromToRotation(Vector3.up, d / length);
            Vector3 m = (to + from) * 0.5f;
            Vector3 x = q * (Vector3.right * width * 0.5f), y = d * 0.5f, z = q * (Vector3.forward * thickness * 0.5f);
            Quad(mat, m+x-y-z, m-x-y-z, m-x+y-z, m+x+y-z);
            Quad(mat, m-x-y+z, m+x-y+z, m+x+y+z, m-x+y+z);
            Quad(mat, m-x-y-z, m-x-y+z, m-x+y+z, m-x+y-z);
            Quad(mat, m+x-y+z, m+x-y-z, m+x+y-z, m+x+y+z);
            Quad(mat, m-x+y-z, m-x+y+z, m+x+y+z, m+x+y-z);
            Quad(mat, m-x-y+z, m-x-y-z, m+x-y-z, m+x-y+z);
        }

        public void Rod(Material mat, Vector3 from, Vector3 to, float bottom, float top, int sides = 9)
        {
            Vector3 up = (to - from).normalized;
            Vector3 east = Vector3.Cross(up, Mathf.Abs(up.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 north = Vector3.Cross(up, east);
            for (int i = 0; i < sides; ++i)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 va = east * Mathf.Cos(a) + north * Mathf.Sin(a);
                Vector3 vb = east * Mathf.Cos(b) + north * Mathf.Sin(b);
                Quad(mat, from + va * bottom, from + vb * bottom, to + vb * top, to + va * top);
                if (top > 0.03f) Triangle(mat, to, to + va * top, to + vb * top);
            }
        }

        public void Ball(Material mat, Vector3 center, Vector3 radii, float yaw = 0, int slices = 9, int rings = 5)
        {
            var bucket = For(mat);
            int offset = bucket.Vertices.Count;
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            Vector3 inverseRadii = new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z);
            for (int row = 0; row <= rings; row++)
            {
                float pitch = row * Mathf.PI / rings;
                float slope = Mathf.Sin(pitch);
                for (int col = 0; col <= slices; col++)
                {
                    float angle = col * Mathf.PI * 2 / slices;
                    var sphere = new Vector3(slope * Mathf.Cos(angle), Mathf.Cos(pitch), slope * Mathf.Sin(angle));
                    Vector3 point = center + rotation * Vector3.Scale(radii, sphere);
                    Vector3 normal = (rotation * Vector3.Scale(inverseRadii, sphere)).normalized;
                    bucket.Vertices.Add(point);
                    bucket.Normals.Add(normal);
                    bucket.UV.Add(bucket.Tiled ? Project(point, normal) : new Vector2(col / (float)slices, row / (float)rings));
                    if (row == rings || col == slices) continue;
                    int a = offset + row * (slices + 1) + col;
                    int b = a + 1;
                    int d = a + slices + 1;
                    int c = d + 1;
                    if (row != rings - 1)
                    {
                        bucket.Triangles.Add(a); bucket.Triangles.Add(c); bucket.Triangles.Add(d);
                    }
                    if (row != 0)
                    {
                        bucket.Triangles.Add(a); bucket.Triangles.Add(b); bucket.Triangles.Add(c);
                    }
                }
            }
        }
        public void Strip(Material mat, Vector3 a, Vector3 b, float width, float y)
        {
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (width * 0.5f);
            a.y = y;
            b.y = y;
            Quad(mat, a + side, a - side, b - side, b + side);
        }

        public void Flush(string name)
        {
            if (_buckets.Count == 0) return;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var normals = new List<Vector3>();
            bool textured = false;
            var submeshes = new List<int[]>();
            var materials = new List<Material>();
            foreach (var pair in _buckets)
            {
                int offset = vertices.Count;
                vertices.AddRange(pair.Value.Vertices);
                uv.AddRange(pair.Value.UV);
                normals.AddRange(pair.Value.Normals);
                textured |= pair.Value.Tiled;
                var indices = pair.Value.Triangles.ToArray();
                for (int i = 0; i < indices.Length; i++) indices[i] += offset;
                submeshes.Add(indices);
                materials.Add(pair.Key);
            }
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; ++i) mesh.SetTriangles(submeshes[i], i, false);
            mesh.SetNormals(normals);
            if (textured) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var group = CampusGeometry.Child(_parent, name);
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
        }
    }

    public static class CampusGeometry
    {
        public static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            return go;
        }

        public static BoxCollider Collider(Transform parent, string name, Vector3 center, Vector3 size, float yaw = 0)
        {
            var go = Child(parent, name);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            return col;
        }

        public static Color Html(string hex)
        {
            if (!ColorUtility.TryParseHtmlString("#" + hex, out var color)) throw new ArgumentException(hex);
            return color;
        }
    }
}




