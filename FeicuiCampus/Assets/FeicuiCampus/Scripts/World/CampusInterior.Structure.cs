using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        private static class StairStructure
        {
            private const string Path = "Rebuild/Interiors/CampusInteriorStructure";
            internal static readonly Dictionary<string, Mesh> Meshes = LoadMeshes();

            private static Dictionary<string, Mesh> LoadMeshes()
            {
                var meshes = new Dictionary<string, Mesh>(System.StringComparer.Ordinal);
                var model = Resources.Load<GameObject>(Path);
                if (model)
                    foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                        if (filter.sharedMesh)
                            meshes.Add(filter.name, filter.sharedMesh);
                return meshes;
            }
        }

        private static bool TryStairModule(Transform root, string asset, Vector3 position, float yaw = 0f,
            bool extendsForward = false)
        {
            Material material = InteriorKit.Finishes;
            if (!material || !StairStructure.Meshes.TryGetValue(asset, out var mesh))
                return false;

            // The two asymmetric modules start at Z=0. Their bounds identify the forward sign after FBX import.
            if (extendsForward && mesh.bounds.center.z < 0f)
                yaw += 180f;

            var visual = CampusGeometry.Child(root, asset);
            visual.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = material;
            return true;
        }
    }
}
