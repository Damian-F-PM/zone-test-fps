using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Strefa.Editor.Testing
{
    /// <summary>
    /// Zrzuty ubrań ze sceny Ubrania w trybie gry: trzy sylwetki w każdej pozie z przodu i z tyłu, a potem gracz w mundurze
    /// (z oczu i z boku). Bez okna: <c>Unity.exe -batchmode -projectPath … -executeMethod Strefa.Editor.Testing.OutfitCaptureHarness.Run
    /// -zrzuty folder -logFile log.txt</c> (bez -quit).
    /// </summary>
    [InitializeOnLoad]
    public static class OutfitCaptureHarness
    {
        private const string KeyActive = "OutfitCaptureHarness.Active", KeyOut = "OutfitCaptureHarness.Out", KeyBatch = "OutfitCaptureHarness.Batch";
        private const int W = 1500, H = 900;

        private static readonly DateTime Deadline = DateTime.UtcNow.AddMinutes(8);
        private static IEnumerator<int> _run;
        private static int _wait;

        static OutfitCaptureHarness()
        {
            if (SessionState.GetBool(KeyActive, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-zrzuty");
            Start(i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Zrzuty/Ubrania"), true);
        }

        [MenuItem("Strefa/Narzędzia/Zrzuty ubrań na trzech sylwetkach")]
        public static void RunFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Start(Path.GetFullPath("Zrzuty/Ubrania"), false);
        }

        private static void Start(string dir, bool batch)
        {
            Directory.CreateDirectory(dir);
            SessionState.SetBool(KeyActive, true);
            SessionState.SetString(KeyOut, dir);
            SessionState.SetBool(KeyBatch, batch);
            EditorSceneManager.OpenScene(ClothingSceneBuilder.ScenePath, OpenSceneMode.Single);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (DateTime.UtcNow > Deadline) { Finish(1, "limit czasu"); return; }
            if (!EditorApplication.isPlaying || Time.frameCount < 15 || Time.frameCount < _wait) return;
            try
            {
                _run ??= Scenario();
                if (_run.MoveNext()) _wait = Time.frameCount + _run.Current;
                else Finish(0, "gotowe");
            }
            catch (Exception e) { Finish(1, e.ToString()); }
        }

        private static void Finish(int code, string message)
        {
            SessionState.SetBool(KeyActive, false);
            EditorApplication.update -= Tick;
            _run = null;
            Debug.Log($"[Ubrania] Koniec {code}: {message}");
            if (SessionState.GetBool(KeyBatch, false)) EditorApplication.Exit(code);
            else EditorApplication.ExitPlaymode();
        }

        private static IEnumerator<int> Scenario()
        {
            string dir = SessionState.GetString(KeyOut, "Zrzuty/Ubrania");
            var figures = UnityEngine.Object.FindObjectsByType<OutfitPoses>(FindObjectsInactive.Exclude).OrderBy(f => f.transform.position.x).ToArray();
            var cam = new GameObject("ZrzutKamera").AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = 0.02f;
            foreach (var f in figures) Debug.Log($"[Ubrania] {f.name}: {f.GetComponent<Equipment>().LayerReport}");
            foreach (var t in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Exclude)) t.gameObject.SetActive(false);
            GameObject.Find("BackWall")?.SetActive(false);
            // Gracz stoi przed manekinami: poza kadrem, dopóki nie przyjdzie jego kolej.
            var player = UnityEngine.Object.FindObjectsByType<Equipment>(FindObjectsInactive.Exclude).First(e => e.GetComponent<OutfitPoses>() == null);
            var hidden = player.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (var r in hidden) r.enabled = false;
            var center = figures[1].transform.position;
            // Słońce sceny świeci od przodu manekinów: tył doświetlony tylko na zrzutach.
            var back = new GameObject("ZrzutSwiatlo").AddComponent<Light>();
            back.type = LightType.Directional;
            back.intensity = 0.9f;
            back.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
            back.enabled = false;
            for (int p = 0; p < OutfitPoses.All.Length; p++)
            {
                foreach (var f in figures) f.Freeze(p);
                yield return 4;
                Shot(cam, center + new Vector3(0f, 1.05f, -6.6f), center + Vector3.up * 0.98f, 24f, $"{dir}/{p}_przod.png");
                back.enabled = true;
                Shot(cam, center + new Vector3(0f, 1.25f, 6.6f), center + Vector3.up * 0.98f, 24f, $"{dir}/{p}_tyl.png");
                back.enabled = false;
                for (int i = 0; i < figures.Length; i++)
                {
                    var at = figures[i].transform.position;
                    Shot(cam, at + new Vector3(-1.5f, 1.75f, -1.9f), at + Vector3.up * 1.2f, 32f, $"{dir}/{p}_blisko_{i}.png");
                }
            }

            foreach (var r in hidden) if (r != null) r.enabled = true;
            foreach (var item in player.Items.ToArray()) player.TakeOff(item);
            var set = AssetDatabase.LoadAssetAtPath<LoadoutDefinition>($"{ItemCatalogBuilder.Folder}/{ItemCatalogBuilder.Outfits[1].Loadout}.asset");
            foreach (var item in set.CreateItems()) player.TryWear(item);
            yield return 60;
            Debug.Log($"[Ubrania] gracz: {player.LayerReport}");
            var main = Camera.main;
            Shot(cam, main.transform.position, main.transform.position + main.transform.forward, main.fieldOfView, $"{dir}/gracz_oczy.png");
            Shot(cam, main.transform.position, main.transform.position + main.transform.forward - Vector3.up * 1.1f, main.fieldOfView, $"{dir}/gracz_w_dol.png");
            var pos = player.transform.position;
            Shot(cam, pos + new Vector3(1.9f, 1.4f, 2.2f), pos + Vector3.up * 1.0f, 36f, $"{dir}/gracz_z_boku.png");
        }

        private static void Shot(Camera cam, Vector3 from, Vector3 at, float fov, string path)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            cam.fieldOfView = fov;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            cam.targetTexture = rt;
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = previous;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
