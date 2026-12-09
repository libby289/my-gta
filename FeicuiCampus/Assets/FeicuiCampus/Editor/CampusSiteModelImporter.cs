using System;
using UnityEditor;

namespace FeicuiCampus.Editor
{
    internal sealed class CampusSiteModelImporter : AssetPostprocessor
    {
        private const string SiteModels = "Assets/FeicuiCampus/Resources/Rebuild/Site/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(SiteModels, StringComparison.Ordinal) ||
                !assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            // The Windows player cooks the terrain MeshCollider from this mesh at runtime.
            if (string.Equals(assetPath, SiteModels + "CampusTerrain.fbx", StringComparison.OrdinalIgnoreCase))
                importer.isReadable = true;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = false;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }
}
