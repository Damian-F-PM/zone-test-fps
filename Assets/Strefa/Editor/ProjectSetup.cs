using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Strefa.Editor
{
    /// <summary>Jednorazowa konfiguracja projektu: URP jako potok renderowania i Input System jako obsługa wejścia.</summary>
    public static class ProjectSetup
    {
        private const string SettingsFolder = "Assets/Strefa/Settings";
        private const string PipelinePath = SettingsFolder + "/URP_Pipeline.asset";
        private const string RendererPath = SettingsFolder + "/URP_Renderer.asset";

        [MenuItem("Strefa/Konfiguruj projekt (URP i Input System)", priority = 0)]
        public static void ConfigureFromMenu()
        {
            EnsureRenderPipeline();
            bool restartNeeded = EnsureInputSystemHandling();
            AssetDatabase.SaveAssets();
            string msg = "URP i Input System skonfigurowane.";
            if (restartNeeded) msg += " Zmieniono obsługę wejścia: uruchom ponownie edytor.";
            Debug.Log("[Strefa] " + msg);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Strefa", msg, "OK");
        }

        public static void EnsureRenderPipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset) return;

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (asset == null)
            {
                Directory.CreateDirectory(SettingsFolder);
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
                asset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(asset, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = asset;
            Debug.Log("[Strefa] Ustawiono URP jako domyślny potok renderowania.");
        }

        /// <summary>Ustawia Active Input Handling na „Input System Package”. Zwraca true, jeśli trzeba zrestartować edytor.</summary>
        public static bool EnsureInputSystemHandling()
        {
            var playerSettings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            if (playerSettings == null) return false;
            var so = new SerializedObject(playerSettings);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue != 0) return false; // 0 = stary Input Manager; 1 = nowy; 2 = oba
            prop.intValue = 1;
            so.ApplyModifiedProperties();
            return true;
        }
    }
}
