using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // The imported prefab supplies exterior art. CampusArchitecture owns entry physics and travel.
    internal static class CampusAuthoredExteriors
    {
        private const string ResourceRoot = "Rebuild/Architecture/FCX_";

        internal static bool TryAttach(Transform buildingRoot, CampusBuilding building)
        {
            var model = Resources.Load<GameObject>(ResourceRoot + building.Id);
            if (!model) return false;

            var source = PartsRoot(model.transform, model.name);
            if (!FindRenderer(source, "Shell") || !FindRenderer(source, "Fittings"))
            {
                Debug.LogWarning($"Facade model {model.name} is missing its Shell or Fittings mesh.");
                return false;
            }

            var exterior = Object.Instantiate(model, buildingRoot, false);
            exterior.name = "Exterior · " + model.name;
            var parts = PartsRoot(exterior.transform, model.name);
            var shell = FindRenderer(parts, "Shell");
            var fittings = FindRenderer(parts, "Fittings");
            var panes = FindRenderer(parts, "Canopy");
            if (panes) panes.shadowCastingMode = ShadowCastingMode.Off;

            var nearby = panes ? new Renderer[] { shell, fittings, panes } : new Renderer[] { shell, fittings };
            var distant = panes ? new Renderer[] { shell, panes } : new Renderer[] { shell };
            var lod = exterior.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.085f, nearby), new LOD(0f, distant) });
            lod.RecalculateBounds();
            return true;
        }

        // Preserve Hierarchy can insert an extra FCX_<id> node for the FBX axis conversion.
        private static Transform PartsRoot(Transform importedRoot, string modelName)
        {
            var wrapper = importedRoot.Find(modelName);
            return wrapper ? wrapper : importedRoot;
        }

        private static MeshRenderer FindRenderer(Transform parent, string name)
        {
            var child = parent.Find(name);
            return child ? child.GetComponent<MeshRenderer>() : null;
        }
    }
}
