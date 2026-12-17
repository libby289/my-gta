using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusRebuiltSite
    {
        private const string Root = "Rebuild/Site/";
        private static readonly Dictionary<string, GameObject> Models = new();
        private static readonly Dictionary<string, Material> Materials = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Models.Clear();
            Materials.Clear();
        }

        private static GameObject Load(string model)
        {
            if (Models.TryGetValue(model, out GameObject found) && found) return found;
            found = Resources.Load<GameObject>(Root + model);
            if (found != null) Models[model] = found;
            return found;
        }

        internal static bool TryPlace(string model, Transform parent, Vector3 position, float yaw = 0f) =>
            Spawn(Load(model), parent, position, yaw) != null;

        internal static bool TryBuildGround(Transform parent, CampusMaterials materials)
        {
            var terrain = Load("CampusTerrain");
            var water = Load("CampusWaterline");
            if (!UsableSurface(terrain, requireReadableMesh: true) || !UsableSurface(water)) return false;

            GameObject land = Spawn(terrain, parent, Vector3.zero, 0f, false);
            var terrainFilter = land.GetComponent<MeshFilter>();
            land.GetComponent<MeshRenderer>().sharedMaterial = materials.Grass;
            land.AddComponent<MeshCollider>().sharedMesh = terrainFilter.sharedMesh;

            GameObject lake = Spawn(water, parent, Vector3.zero, 0f, false);
            lake.layer = 4; // Water layer, excluded from the reflection camera.
            var lakeRenderer = lake.GetComponent<MeshRenderer>();
            lakeRenderer.sharedMaterial = materials.Water;
            lakeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        private static bool UsableSurface(GameObject model, bool requireReadableMesh = false) => model &&
            model.TryGetComponent(out MeshFilter filter) && filter.sharedMesh &&
            (!requireReadableMesh || filter.sharedMesh.isReadable) && model.TryGetComponent<MeshRenderer>(out _);

        private static GameObject Spawn(GameObject source, Transform parent, Vector3 position, float yaw, bool assignSurfaces = true)
        {
            if (!source) return null;
            GameObject instance = Object.Instantiate(source, parent, false);
            instance.name = source.name + " · Blender";
            // A converted FBX can retain the mesh's baked coordinate basis on its root.
            instance.transform.SetLocalPositionAndRotation(position,
                Quaternion.Euler(0f, yaw, 0f) * source.transform.localRotation);
            if (!assignSurfaces) return instance;
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string name = mats[i].name;
                    if (!Materials.TryGetValue(name, out Material material))
                    {
                        material = Resources.Load<Material>(Root + "Materials/" + name);
                        Materials.Add(name, material);
                    }
                    if (material != null) mats[i] = material;
                }
                renderer.sharedMaterials = mats;
            }
            return instance;
        }
    }
}
