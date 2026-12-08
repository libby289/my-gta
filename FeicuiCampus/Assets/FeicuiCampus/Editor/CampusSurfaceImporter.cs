using System;
using UnityEditor;
using UnityEngine;

namespace FeicuiCampus.Editor
{
    internal sealed class CampusSurfaceImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/FeicuiCampus/Resources/Surfaces/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            bool panoramic = assetPath.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase);
            bool normal = assetPath.EndsWith("_Normal.jpg", StringComparison.Ordinal);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.convertToNormalmap = false;
            importer.sRGBTexture = !normal && !panoramic;
            importer.isReadable = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = panoramic ? 2 : 8;
            importer.wrapMode = TextureWrapMode.Repeat;
            if (panoramic) importer.wrapModeV = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = panoramic ? 2048 : 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
