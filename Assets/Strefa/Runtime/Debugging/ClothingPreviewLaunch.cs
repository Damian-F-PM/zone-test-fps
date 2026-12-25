using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strefa.Debugging
{
    internal static class ClothingPreviewLaunch
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Open()
        {
            if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-ubrania") < 0) return;
            if (SceneManager.GetActiveScene().name == "Ubrania" || !Application.CanStreamedLevelBeLoaded("Ubrania")) return;
            SceneManager.sceneLoaded += Loaded;
            SceneManager.LoadSceneAsync("Ubrania");
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= Loaded;
            Debug.Log("Strefa preview: " + scene.name);
        }
    }
}
