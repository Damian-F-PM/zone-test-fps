using UnityEditor;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Ustawienia importu modeli postaci (Assets/Strefa/Art/Characters): sam skórowany mesh z kośćmi,
    /// bez Avatara, animacji i materiałów. Szkielet gracza jest proceduralny (MannequinBuilder),
    /// a <see cref="BodyMeshBinder"/> przepina mesh na jego kości po nazwach.
    /// </summary>
    public sealed class CharacterModelImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Strefa/Art/Characters/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.importNormals = ModelImporterNormals.Import;
        }
    }
}
