using UnityEditor;

namespace Piso13.Editor
{
    // Strictly scoped to the supplied cabinet, leaving every existing importer untouched.
    public sealed class ElectricalBoxImport : AssetPostprocessor
    {
        const string Folder = "Assets/Piso13/Resources/Models/ElectricalBox/";
        // The general project importer disables animation on non-character models.
        // Apply the cabinet-specific settings after that importer, without changing other assets.
        public override int GetPostprocessOrder() => 1000;
        void OnPreprocessModel()
        {
            if (assetPath != Folder + "ElectricalBox.fbx") return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath == Folder + "Texture_2.png") importer.textureType = TextureImporterType.NormalMap;
            if (assetPath == Folder + "MetallicSmoothness.png") importer.sRGBTexture = false;
        }
    }
}
