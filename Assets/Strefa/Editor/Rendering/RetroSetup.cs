using System.IO;
using System.Linq;
using Strefa.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Strefa.Editor.Rendering
{
    /// <summary>
    /// Obraz retro w projekcie: ustawienia i materiał w <see cref="Folder"/>, osobny renderer URP (kopia głównego
    /// z pełnoekranowym przebiegiem <c>Strefa/RetroScreen</c>) dopisany do listy rendererów potoku. Kamera gracza używa
    /// tego renderera, pozostałe kamery (pierścień 3D, lustro, widok sceny) zostają na głównym, bez efektu.
    /// Wszystko idempotentne: istniejące assety są aktualizowane, GUID-y zostają.
    /// </summary>
    public static class RetroSetup
    {
        public const string Folder = "Assets/Strefa/Generated/Rendering";
        public const string ShaderName = "Strefa/RetroScreen";
        private const string BaseRendererPath = "Assets/Strefa/Settings/URP_Renderer.asset";
        public const string RetroRendererPath = "Assets/Strefa/Settings/URP_Renderer_Retro.asset";

        /// <summary>Ustawienia obrazu (asset); wartości domyślne z klasy, istniejący asset zostaje jak jest.</summary>
        public static RetroSettings Settings()
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/RetroSettings.asset";
            var s = AssetDatabase.LoadAssetAtPath<RetroSettings>(path);
            if (s != null) return s;
            s = ScriptableObject.CreateInstance<RetroSettings>();
            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        public static Material Material()
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/RetroScreen.mat";
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError($"[Strefa] Brak shadera {ShaderName}."); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = "RetroScreen" }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) { m.shader = shader; EditorUtility.SetDirty(m); }
            return m;
        }

        /// <summary>Renderer z efektem retro na liście potoku; zwraca jego indeks (−1, gdy potok to nie URP).</summary>
        public static int EnsureRenderer(Material material)
        {
            if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset pipeline) || material == null) return -1;

            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RetroRendererPath);
            if (data == null)
            {
                if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(BaseRendererPath) != null && AssetDatabase.CopyAsset(BaseRendererPath, RetroRendererPath))
                    data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RetroRendererPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(data, RetroRendererPath);
                }
            }

            var feature = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "RetroScreen";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            SyncFeatureMap(data);

            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) return i;
            int index = list.arraySize;
            list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            return index;
        }

        /// <summary>Mapa identyfikatorów cech renderera musi odpowiadać liście (URP sprawdza to przy wczytaniu).</summary>
        private static void SyncFeatureMap(ScriptableRendererData data)
        {
            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            if (map == null) return;
            map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                var f = data.rendererFeatures[i];
                long id = f != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long local) ? local : 0;
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Kamera gracza na rendererze retro + komponent sterujący obrazem.</summary>
        public static void Attach(Camera camera, Strefa.Vitals.PlayerVitals vitals)
        {
            if (camera == null) return;
            int index = EnsureRenderer(Material());
            if (index >= 0) camera.GetUniversalAdditionalCameraData().SetRenderer(index);
            if (!camera.TryGetComponent<RetroScreen>(out var screen)) screen = camera.gameObject.AddComponent<RetroScreen>();
            screen.Configure(vitals, Settings());
        }
    }
}
