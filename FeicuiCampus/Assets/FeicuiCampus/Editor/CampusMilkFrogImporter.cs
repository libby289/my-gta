using System;
using UnityEditor;
using UnityEngine;

namespace FeicuiCampus.Editor
{
    internal sealed class CampusMilkFrogImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/FeicuiCampus/Resources/Rebuild/MilkFrog/";
        private const string ModelPath = Folder + "MilkFrog.fbx";

        private void OnPreprocessModel()
        {
            if (!string.Equals(assetPath, ModelPath, StringComparison.Ordinal)) return;

            var model = (ModelImporter)assetImporter;
            model.animationType = ModelImporterAnimationType.Generic;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.importAnimation = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.importCameras = false;
            model.importLights = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.bakeAxisConversion = true;
            model.preserveHierarchy = true;
            model.optimizeGameObjects = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;

            var texture = (TextureImporter)assetImporter;
            bool normal = assetPath.EndsWith("_Normal.jpg", StringComparison.Ordinal);
            bool mask = assetPath.EndsWith("_MetalSmooth.png", StringComparison.Ordinal);
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.textureShape = TextureImporterShape.Texture2D;
            texture.convertToNormalmap = false;
            texture.sRGBTexture = !normal && !mask;
            texture.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            texture.alphaIsTransparency = false;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.mipmapEnabled = true;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.maxTextureSize = 2048;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private Material OnAssignMaterialModel(Material original, Renderer renderer) =>
            string.Equals(assetPath, ModelPath, StringComparison.Ordinal)
                ? AssetDatabase.LoadAssetAtPath<Material>(Folder + "MilkFrog_Skin.mat")
                : null;
    }
}
