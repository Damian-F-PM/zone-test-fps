using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Ubrania i kamizelki skórowane na szkielecie BaseBody (FBX z ArtSource/Tools/make_wearables.py w
    /// <see cref="SourceFolder"/>) przepięte na szkielet manekina tak samo jak ciało (<see cref="BodyMeshBinder"/>, ta sama
    /// konwersja osi co dla ciała) i zapisane jako prefab w <see cref="PrefabFolder"/>: szkielet manekina w T-pozie + skórowany
    /// mesh. Prefab trafia do <see cref="Strefa.Inventory.WearableDefinition.Model"/>; gra (Equipment) podpina mesh pod kości
    /// gracza po nazwach. Bez FBX albo modelu ciała: null (ubranie zostaje powłoką z kodu, ClothingShell).
    /// </summary>
    public static class WearableModelBinder
    {
        public const string SourceFolder = CharacterModelImport.Folder + "Wearables/";
        public const string PrefabFolder = "Assets/Strefa/Generated/Wearables";

        /// <summary>Gotowy prefab (bez przebudowy), np. dla katalogu w pamięci w testach. Null, gdy jeszcze go nie ma.</summary>
        public static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");

        /// <summary>Przepina <c>SourceFolder/name.fbx</c> na manekina i zapisuje prefab (nadpisuje, GUID zostaje). Null bez FBX.</summary>
        public static GameObject BuildPrefab(string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{SourceFolder}{name}.fbx");
            var body = BodyMeshBinder.LoadBaseBody();
            if (source == null || body == null)
            {
                Debug.LogWarning($"[Strefa] Brak {SourceFolder}{name}.fbx albo modelu ciała: {name} zostaje powłoką z kodu (ClothingShell).");
                return null;
            }
            var root = MannequinBuilder.Build(name, null, boxes: false);
            try
            {
                var orientation = BodyMeshBinder.FitOrientation(root, body);
                if (!orientation.HasValue)
                {
                    Debug.LogError($"[Strefa] {name}: nie da się ustalić osi modelu ciała, ubranie bez modelu.");
                    return null;
                }
                var result = BodyMeshBinder.Attach(root, source, null, true, orientation);
                if (result.Renderers.Count == 0)
                {
                    Debug.LogWarning($"[Strefa] {name}.fbx bez skórowanego meshu.");
                    return null;
                }
                Directory.CreateDirectory(PrefabFolder);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
