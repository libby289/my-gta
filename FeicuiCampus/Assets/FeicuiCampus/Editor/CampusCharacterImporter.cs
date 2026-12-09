using System;
using UnityEditor;
using UnityEngine;

namespace FeicuiCampus.Editor
{
    internal sealed class CampusCharacterImporter : AssetPostprocessor
    {
        internal const string Directory = "Assets/FeicuiCampus/Resources/Rebuild/Characters/";

        private bool IsCharacter => assetPath.StartsWith(Directory, StringComparison.Ordinal)
            && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (!IsCharacter) return;
            var model = (ModelImporter)assetImporter;
            model.animationType = ModelImporterAnimationType.Generic;
            model.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            model.importAnimation = false;
            model.importBlendShapes = false;
            model.importCameras = false;
            model.importLights = false;
            model.bakeAxisConversion = true;
            model.preserveHierarchy = false;
            model.optimizeGameObjects = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.None;
            model.generateSecondaryUV = false;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        private Material OnAssignMaterialModel(Material original, Renderer renderer) => IsCharacter
            ? AssetDatabase.LoadAssetAtPath<Material>(Directory + "CharacterSurface.mat") : null;
    }
}
