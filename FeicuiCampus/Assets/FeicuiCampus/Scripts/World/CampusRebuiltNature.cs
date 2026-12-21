using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    internal static class CampusRebuiltNature
    {
        internal enum Kind { Willow, Broadleaf, Shrub, Reed }

        private const string ResourceRoot = "Rebuild/Nature/";
        private const uint MeshSignature = 0x314D4346; // FCM1

        // Asset meshes and materials are shared among all instances, including across scene reloads.
        private static readonly Dictionary<string, Mesh[]> MeshSets = new Dictionary<string, Mesh[]>();
        private static Material _foliage, _plumage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAssets()
        {
            foreach (var meshes in MeshSets.Values)
            {
                if (meshes == null) continue;
                foreach (var mesh in meshes)
                    if (mesh) Object.Destroy(mesh);
            }
            MeshSets.Clear();
            _foliage = null;
            _plumage = null;
        }

        // Returns false before adding any children when the caller should draw its existing fallback.
        // The position is in world space and height is the requested size in Unity metres.
        internal static bool TryAdd(Transform parent, Kind kind, Vector3 worldPosition, float height)
        {
            if (!parent || !float.IsFinite(height) || height <= 0f) return false;
            uint variant = PlacementHash(worldPosition, kind);
            string shape;
            bool tree;
            switch (kind)
            {
                case Kind.Willow:
                    shape = (variant & 1) == 0 ? "WillowA" : "WillowB";
                    tree = true;
                    break;
                case Kind.Broadleaf:
                    shape = (variant & 1) == 0 ? "BroadleafA" : "BroadleafB";
                    tree = true;
                    break;
                case Kind.Shrub:
                    shape = "Shrub";
                    tree = false;
                    break;
                case Kind.Reed:
                    shape = "Reed";
                    tree = false;
                    break;
                default:
                    return false;
            }

            if (!_foliage) _foliage = Resources.Load<Material>(ResourceRoot + "CampusFoliageLit");
            if (!_foliage) return false;
            Mesh[] meshes = GetMeshes(shape, 3);
            if (meshes == null) return false;

            var root = CampusGeometry.Child(parent, shape + " · rebuilt").transform;
            // Keep placement deterministic, but give repeated species a small range of age,
            // crown width and resting wind lean. This changes silhouette only; it does not
            // add renderers, colliders or new assets, so the existing LOD/budget path remains intact.
            float yaw = (variant >> 8) / 16777216f * 360f;
            float windX = ((variant >> 16) & 255u) / 255f * 2f - 1f;
            float windZ = ((variant >> 24) & 255u) / 255f * 2f - 1f;
            float lean = tree ? 1.35f + ((variant >> 5) & 7u) * .18f : .35f + ((variant >> 5) & 7u) * .08f;
            root.SetPositionAndRotation(worldPosition, Quaternion.Euler(windX * lean, yaw, windZ * lean * .78f));
            float heightVariation = .95f + ((variant >> 18) & 31u) / 31f * .10f;
            float scale = height * heightVariation / meshes[0].bounds.max.y;
            float width = .84f + ((variant >> 3) & 31u) / 31f * .30f;
            float depth = .84f + ((variant >> 13) & 31u) / 31f * .28f;
            root.localScale = new Vector3(scale * width, scale, scale * depth);

            // PC's 2.35 LOD bias kept full trees down to 11% of the screen and mid trees to 3%.
            // Keep the original thresholds on low-bias tiers. Let each camera's native LODGroup
            // select detail; only undergrowth, never the distant canopy, drops out earlier.
            float bias = Mathf.Clamp(QualitySettings.lodBias, 1f, 2.5f);
            float near = Mathf.Max(.26f, .18f * bias);
            float mid = Mathf.Max(.073f, .06f * bias);
            float cull = tree ? .002f : .009f * bias;
            var levels = new[]
            {
                new LOD(near, new Renderer[] { AddMesh(root, "LOD 0", meshes[0], _foliage, true) }),
                new LOD(mid, new Renderer[] { AddMesh(root, "LOD 1", meshes[1], _foliage, tree) }),
                new LOD(cull, new Renderer[] { AddMesh(root, "LOD 2", meshes[2], _foliage, false) })
            };
            SetLevels(root, levels);
            return true;
        }

        // Body stays at waterline. The caller supplies the existing animated neck transform.
        internal static bool TryBuildSwan(Transform body, Transform neck)
        {
            if (!_plumage) _plumage = Resources.Load<Material>(ResourceRoot + "SwanPlumageLit");
            if (!_plumage) return false;
            Mesh[] bodyMeshes = GetMeshes("SwanBody", 2);
            Mesh[] neckMeshes = GetMeshes("SwanNeck", 2);
            if (bodyMeshes == null || neckMeshes == null) return false;

            var levels = new LOD[2];
            for (int i = 0; i < levels.Length; ++i)
            {
                var geometry = new Renderer[]
                {
                    AddMesh(body, "Hull and feathers LOD " + i, bodyMeshes[i], _plumage, true),
                    AddMesh(neck, "Neck, head and banded bill LOD " + i, neckMeshes[i], _plumage, true)
                };
                levels[i] = new LOD(i == 0 ? .115f : .002f, geometry);
            }
            SetLevels(body, levels);
            return true;
        }

        private static uint PlacementHash(Vector3 position, Kind kind)
        {
            unchecked
            {
                uint x = (uint)Mathf.RoundToInt(position.x * 32f);
                uint z = (uint)Mathf.RoundToInt(position.z * 32f);
                uint hash = x * 0x8DA6B343u ^ z * 0xD8163841u ^ ((uint)kind + 1) * 0xCB1AB31Fu;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                return hash;
            }
        }

        private static MeshRenderer AddMesh(Transform parent, string name, Mesh source, Material material, bool shadows)
        {
            var child = CampusGeometry.Child(parent, name);
            child.AddComponent<MeshFilter>().sharedMesh = source;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        private static void SetLevels(Transform root, LOD[] levels)
        {
            var group = root.gameObject.AddComponent<LODGroup>();
            group.SetLODs(levels);
            group.RecalculateBounds();
        }

        private static Mesh[] GetMeshes(string name, int count)
        {
            if (MeshSets.TryGetValue(name, out var cached) && (cached == null || cached[0])) return cached;
            var meshes = new Mesh[count];
            for (int i = 0; i < count; ++i)
            {
                meshes[i] = ReadMesh(name + "LOD" + i);
                if (meshes[i]) continue;
                for (int j = 0; j < i; ++j) Object.Destroy(meshes[j]);
                MeshSets[name] = null;
                return null;
            }
            MeshSets[name] = meshes;
            return meshes;
        }

        private static Mesh ReadMesh(string name)
        {
            var asset = Resources.Load<TextAsset>(ResourceRoot + name);
            if (!asset) return null;
            var bytes = asset.bytes;
            if (bytes.Length < 12) return null;
            using var data = new BinaryReader(new MemoryStream(bytes, false));
            if (data.ReadUInt32() != MeshSignature) return null;
            int vertexCount = data.ReadInt32(), indexCount = data.ReadInt32();
            if (vertexCount < 3 || vertexCount > 65535 || indexCount < 3 || indexCount % 3 != 0
                || 12L + vertexCount * 32L + indexCount * 2L != bytes.Length) return null;

            var positions = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var uv = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; ++i)
            {
                positions[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
                normals[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
                uv[i] = new Vector2(data.ReadSingle(), data.ReadSingle());
            }
            var indices = new ushort[indexCount];
            for (int i = 0; i < indexCount; ++i)
            {
                ushort index = data.ReadUInt16();
                if (index >= vertexCount) return null;
                indices[i] = index;
            }

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, true);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
