using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    internal static class CampusRebuiltProps
    {
        private const string ResourcePath = "Rebuild/Props/";
        private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();

        // Ground-centered pivots. Unity +Z is the bench back and the lamp cantilever direction.
        // The waste openings face local -Z. The caller continues to manage the road lamp's light.
        internal static readonly Vector3 LampLightOffset = new Vector3(0f, 4.26f, 1.07f);

        internal static bool TryBench(Transform parent, Vector3 position, float yaw) =>
            TryPlace("Bench", parent, position, yaw);

        internal static bool TryLamp(Transform parent, Vector3 position, float yaw) =>
            TryPlace("StreetLamp", parent, position, yaw);

        internal static bool TryBin(Transform parent, Vector3 position, float yaw = 0f) =>
            TryPlace("WastePair", parent, position, yaw);

        internal static bool TryLantern(Transform parent, Vector3 position, float yaw = 0f) =>
            TryPlace("BridgeLantern", parent, position, yaw);

        private static GameObject Load(string model)
        {
            if (Prefabs.TryGetValue(model, out GameObject prefab) && prefab) return prefab;
            prefab = Resources.Load<GameObject>(ResourcePath + model);
            if (prefab) Prefabs[model] = prefab;
            return prefab;
        }

        internal static bool TryPlace(string model, Transform parent, Vector3 position, float yaw)
        {
            GameObject prefab = Load(model);
            if (!prefab) return false;
            GameObject instance = Object.Instantiate(prefab, parent, false);
            instance.name = model;
            instance.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return true;
        }

        // Road hardware uses the same atlas and is merged in spatial tiles for coarse culling.
        internal sealed class SurfaceBatch
        {
            private const float TileSize = 120f;
            private readonly Transform _parent;
            private readonly Material _atlas;
            private readonly Dictionary<Vector2Int, List<CombineInstance>> _tiles =
                new Dictionary<Vector2Int, List<CombineInstance>>();

            internal SurfaceBatch(Transform parent)
            {
                _parent = parent;
                _atlas = Resources.Load<Material>(ResourcePath + "FurnishingAtlas");
            }

            internal bool TryAdd(string name, Vector3 position, float yaw)
            {
                if (!_atlas) return false;
                GameObject prefab = Load(name);
                if (!prefab || !prefab.TryGetComponent(out MeshFilter filter)) return false;
                Mesh mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1) return false;

                var tile = new Vector2Int(Mathf.FloorToInt(position.x / TileSize), Mathf.FloorToInt(position.z / TileSize));
                if (!_tiles.TryGetValue(tile, out List<CombineInstance> pieces))
                    _tiles.Add(tile, pieces = new List<CombineInstance>());
                pieces.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = Matrix4x4.TRS(position - TileOrigin(tile), Quaternion.Euler(0f, yaw, 0f), Vector3.one)
                });
                return true;
            }

            internal void Flush()
            {
                foreach (var tile in _tiles)
                {
                    var mesh = new Mesh { name = "Campus road hardware", indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(tile.Value.ToArray());
                    mesh.UploadMeshData(true);
                    var chunk = CampusGeometry.Child(_parent, "Road hardware " + tile.Key);
                    chunk.transform.localPosition = TileOrigin(tile.Key);
                    chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = chunk.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = _atlas;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                _tiles.Clear();
            }

            private static Vector3 TileOrigin(Vector2Int tile) => new Vector3(tile.x * TileSize, 0f, tile.y * TileSize);
        }
    }
}
