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

        /// <summary>Modele oporządzenia (plecaki itd.): sztywne, bez riga; kolory nadaje greybox (sloty: tkanina, taśmy, okucia).</summary>
        public const string GearFolder = "Assets/Strefa/Art/Gear/";

        /// <summary>Modele części broni (OBJ z rzutów, sztywne, w układzie części); import jak oporządzenie.</summary>
        public const string WeaponsFolder = "Assets/Strefa/Art/Weapons/";

        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith(GearFolder) || assetPath.StartsWith(WeaponsFolder))
            {
                var gear = (ModelImporter)assetImporter;
                // OBJ części broni są już w układzie Unity (Y góra, +Z wylot): bez konwersji osi (ta obracała je o 180°
                // wokół Y, lufą do tyłu); Unity odwraca tylko X, jak zakłada ar15_parts.py.
                gear.bakeAxisConversion = !assetPath.StartsWith(WeaponsFolder);
                gear.isReadable = gear.isReadable || assetPath.StartsWith(WeaponsFolder);
                gear.useFileScale = true;
                gear.globalScale = 1f;
                gear.importCameras = false;
                gear.importLights = false;
                gear.importBlendShapes = false;
                gear.importAnimation = false;
                gear.materialImportMode = ModelImporterMaterialImportMode.None;
                gear.animationType = ModelImporterAnimationType.None;
                gear.importNormals = ModelImporterNormals.Import;
                return;
            }
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.importCameras = false;
            importer.importLights = false;
            // Ubrania z generatora mają klucze kształtu (zapięta, rozwarcie, podwinięte rękawy): gra je przełącza.
            importer.importBlendShapes = assetPath.StartsWith(Folder + "Wearables/");
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.importNormals = ModelImporterNormals.Import;
        }
    }
}
