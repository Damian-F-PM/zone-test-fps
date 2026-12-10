using System;
using System.Collections.Generic;
using System.IO;
using Strefa.Body;
using Strefa.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Editor.Testing
{
    /// <summary>
    /// Zrzuty trzymania każdej broni (tryb batch albo menu). Uruchomienie bez okna:
    /// <c>Unity.exe -batchmode -projectPath C:\claude\test_fps -executeMethod Strefa.Editor.Testing.GripCaptureHarness.Run -zrzuty C:\claude\zrzuty_chwyt -logFile log.txt</c>
    /// (bez -quit; opcjonalnie <c>-bronie ak74,glock17</c> = tylko konfiguracje, których nazwa zawiera te teksty).
    /// Otwiera Strzelnicę, wchodzi w Play Mode, dla każdej konfiguracji broni gracza zapisuje jeden PNG z sześcioma widokami:
    /// FPP od biodra, FPP w celowaniu, bok prawy, 3/4 z przodu z lewej, zbliżenie prawej dłoni i lewej dłoni (z trzeciej osoby głowa
    /// jest widoczna). W logu: „[Chwyt] nazwa: prawa X cm, lewa Y cm” = odległość nadgarstka od celu (dłoń nie sięga, gdy &gt; 1 cm).
    /// </summary>
    [InitializeOnLoad]
    public static class GripCaptureHarness
    {
        private const string ScenePath = "Assets/Strefa/Scenes/Strzelnica.unity";
        private const string KeyActive = "GripCaptureHarness.Active";
        private const string KeyOut = "GripCaptureHarness.Out";
        private const string KeyFilter = "GripCaptureHarness.Filter";
        private const string KeyBatch = "GripCaptureHarness.Batch";
        private const int W = 640, H = 420;

        static GripCaptureHarness()
        {
            if (SessionState.GetBool(KeyActive, false)) Hook();
        }

        /// <summary>Wejście z linii poleceń (-executeMethod).</summary>
        public static void Run()
        {
            string outDir = Arg("-zrzuty") ?? Path.GetFullPath("Zrzuty/Chwyty");
            Start(outDir, Arg("-bronie") ?? "", batch: true);
        }

        [MenuItem("Strefa/Narzędzia/Zrzuty trzymania wszystkich broni")]
        public static void RunFromMenu() => Start(Path.GetFullPath("Zrzuty/Chwyty"), "", batch: false);

        private static void Start(string outDir, string filter, bool batch)
        {
            Directory.CreateDirectory(outDir);
            SessionState.SetBool(KeyActive, true);
            SessionState.SetString(KeyOut, outDir);
            SessionState.SetString(KeyFilter, filter);
            SessionState.SetBool(KeyBatch, batch);
            Log($"Start: {ScenePath} → {outDir}");
            if (!EditorApplication.isPlaying)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Hook();
                EditorApplication.EnterPlaymode();
            }
            else Hook();
        }

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private static void Log(string msg) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[Chwyt] " + msg);

        // ---------- Pętla ----------

        private static bool _hooked;
        private static IEnumerator<int> _run;
        private static int _waitUntilFrame;
        private static readonly DateTime Deadline = DateTime.UtcNow.AddMinutes(20);

        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (DateTime.UtcNow > Deadline) { Log("BŁĄD limit czasu"); Finish(1); return; }
            if (!EditorApplication.isPlaying) return;
            if (Time.frameCount < 15 || Time.frameCount < _waitUntilFrame) return;
            try
            {
                _run ??= Scenario();
                if (_run.MoveNext()) _waitUntilFrame = Time.frameCount + _run.Current;
                else Finish(0);
            }
            catch (Exception e)
            {
                Log("BŁĄD " + e);
                Finish(1);
            }
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(KeyActive, false);
            EditorApplication.update -= Tick;
            _hooked = false;
            _run = null;
            Log($"Koniec, kod {code}");
            if (SessionState.GetBool(KeyBatch, false)) EditorApplication.Exit(code);
            else EditorApplication.ExitPlaymode();
        }

        // ---------- Scenariusz ----------

        private static IEnumerator<int> Scenario()
        {
            var solver = UnityEngine.Object.FindAnyObjectByType<FirstPersonBodySolver>();
            var handler = solver != null ? solver.GetComponent<WeaponHandler>() : null;
            var modular = handler != null && handler.Weapon != null ? handler.Weapon.GetComponent<ModularWeapon>() : null;
            if (modular == null) { Log("BŁĄD brak gracza z bronią z podzespołów"); yield break; }
            string outDir = SessionState.GetString(KeyOut, "Zrzuty/Chwyty");
            string[] filter = SessionState.GetString(KeyFilter, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

            var cam = new GameObject("ZrzutKamera").AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = 0.01f;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            var aimSheet = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            var head = FindHeadRenderers(solver.transform);
            var report = new List<string>();

            for (int i = 0; i < modular.Presets.Count; i++)
            {
                var preset = modular.Presets[i];
                string name = preset != null ? preset.DisplayName : $"konfiguracja {i}";
                if (filter.Length > 0 && !Array.Exists(filter, f => (preset != null && (preset.name.Contains(f) || name.Contains(f))))) continue;
                if (!modular.BuildPreset(i)) { Log($"BŁĄD {name}: nie składa się"); continue; }
                handler.ForceAim = false;
                yield return 45;
                // Czas, nie klatki: w trybie batch klatki są krótkie, więc wagi rąk i barku dochodzą wolniej w klatkach.
                for (int k = 0; k < 900 && (handler.ShoulderWeight < 0.99f || handler.LeftHandWeight < 0.99f || handler.RightHandWeight < 0.99f); k++)
                    yield return 1;

                var rig = handler.Weapon;
                var markers = Markers(solver, rig);
                Render(cam, solver, rig, View.FirstPerson, rt, sheet, 0, 1, head);
                Render(cam, solver, rig, View.Side, rt, sheet, 1, 1, head);
                Render(cam, solver, rig, View.FrontLeft, rt, sheet, 2, 1, head);
                Render(cam, solver, rig, View.RightHand, rt, sheet, 1, 0, head);
                Render(cam, solver, rig, View.LeftHand, rt, sheet, 2, 0, head);
                string reach = Reach(solver) + "; " + Fit(solver, rig);
                foreach (var m in markers) UnityEngine.Object.Destroy(m);
                handler.ForceAim = true;
                yield return 10;
                for (int k = 0; k < 900 && handler.AdsWeight < 0.995f; k++) yield return 1;
                yield return 10;
                float ads = handler.AdsWeight;
                Vector3 eyeCam = solver.EyeFromCamera * 100f;
                string aimLine = $"celowanie: łokieć L {solver.LeftElbowAboveWrist * 100f:0.0} cm nad nadgarstkiem, przedramię L do lufy {solver.LeftForearmToBarrel:0}° (wznios {solver.LeftForearmRise:0}°), "
                                 + $"nadgarstek L odchylenie {solver.LeftWristAngles.x:0}° zgięcie {solver.LeftWristAngles.y:0}°, ukos {solver.LeftDiagonalUsed:0}° obrót {solver.LeftCantUsed:0}°, łokieć P {solver.RightElbowBelowShoulder * 100f:0.0} cm pod barkiem, "
                                 + $"oko głowy względem kamery ({eyeCam.x:0.0}; {eyeCam.y:0.0}; {eyeCam.z:0.0}) cm";
                Render(cam, solver, rig, View.FirstPerson, rt, sheet, 0, 0, head);
                // Przy celowaniu dodatkowo z boku (jak zdjęcie strzelca) i z przodu, do osobnego pliku.
                Render(cam, solver, rig, View.SideAim, rt, aimSheet, 0, 0, head);
                Render(cam, solver, rig, View.FrontLeft, rt, aimSheet, 1, 0, head);
                aimSheet.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"{i:00}_{Safe(preset != null ? preset.name : name)}_celowanie.png"), aimSheet.EncodeToPNG());
                handler.ForceAim = false;

                sheet.Apply();
                string file = Path.Combine(outDir, $"{i:00}_{Safe(preset != null ? preset.name : name)}.png");
                File.WriteAllBytes(file, sheet.EncodeToPNG());
                string line = $"{name}: {reach}, promień P {rig.RightGripRadius * 1000f:0} mm, L {rig.SupportGripRadius * 1000f:0} mm{(rig.Stockless ? ", bez kolby" : "")}, celowanie {ads:0.00}; {aimLine}";
                report.Add(line);
                Log(line);
            }
            File.WriteAllLines(Path.Combine(outDir, "raport.txt"), report);
            UnityEngine.Object.Destroy(cam.gameObject);
            rt.Release();
        }

        private static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        private static string Reach(FirstPersonBodySolver solver)
        {
            float r = solver.RightHand != null ? Vector3.Distance(solver.RightHand.position, solver.RightWristTarget) : -1f;
            float l = solver.LeftHand != null ? Vector3.Distance(solver.LeftHand.position, solver.LeftWristTarget) : -1f;
            Vector2 lw = solver.LeftWristAngles, rw = solver.RightWristAngles;
            return $"prawa {r * 100f:0.0} cm, lewa {l * 100f:0.0} cm (zasięg lewej na zwykłym chwycie: brak {solver.LeftReachDeficit * 100f:0.0} cm), "
                   + $"nadgarstek L odchylenie {lw.x:0}° zgięcie {lw.y:0}°, P odchylenie {rw.x:0}° zgięcie {rw.y:0}° (+ łokciowe / + dłoniowe), "
                   + $"łokieć L {solver.LeftElbowAboveWrist * 100f:0.0} cm nad nadgarstkiem, {solver.LeftElbowOut * 100f:0.0} cm w lewo od niego, "
                   + $"dłoń L {solver.LeftGripAhead * 100f:0.0} cm przed punktem chwytu, ukos L {solver.LeftDiagonalUsed:0}°, obrót L {solver.LeftCantUsed:0}°";
        }

        /// <summary>
        /// Dopasowanie dłoni do walców w układzie punktu chwytu (cm): knykieć wskazującego (x, y = wzdłuż osi, z = od dłoni do osi),
        /// odległość środka walca dłoni od osi chwytu i kąt osi knykci do osi chwytu.
        /// </summary>
        private static string Fit(FirstPersonBodySolver solver, WeaponRig rig)
        {
            string One(string label, FingerRig fingers, Transform hand, Transform grip, float radius)
            {
                if (fingers == null || hand == null || grip == null) return label + " -";
                var cyl = HandGripMath.PalmCylinder(fingers, hand, radius, out _);
                Vector3 idx = grip.InverseTransformPoint(fingers.Bones[3].position) * 100f;
                Vector3 d = cyl.Center - grip.position;
                float off = (d - Vector3.Dot(d, grip.up) * grip.up).magnitude * 100f;
                float ang = Vector3.Angle(cyl.Axis, grip.up);
                // Opuszki palców (kciuk … mały) nad powierzchnią walca chwytu broni (cm; ok. promień opuszki = dotyka) i ich kąt wokół osi
                // od strony dłoni (0° = przy wnętrzu dłoni, 180° = naprzeciw: palce owinięte do połowy obwodu).
                var gaps = new System.Text.StringBuilder();
                for (int f = 0; f <= 4; f++)
                {
                    Vector3 tip = grip.InverseTransformPoint(fingers.Tip(f));
                    var radial = new Vector2(tip.x, tip.z);
                    float gap = (radial.magnitude - radius) * 100f;
                    float around = Vector2.Angle(new Vector2(0f, -1f), radial);
                    gaps.Append($"{(f > 0 ? " " : "")}{gap:0.0}/{around:0}°");
                }
                return $"{label} knykieć ({idx.x:0.0}; {idx.y:0.0}; {idx.z:0.0}) walec od osi {off:0.0} cm, kąt {ang:0}°, zgięcie {fingers.LastWrap[2]:0.00}/{fingers.LastWrap[4]:0.00}, opuszki 1–5 {gaps}";
            }
            return One("P:", solver.RightFingers, solver.RightHand, rig.RightGrip, rig.RightGripRadius) + " | "
                   + One("L:", solver.LeftFingers, solver.LeftHand, rig.LeftGrip, rig.SupportGripRadius);
        }

        /// <summary>Znaczniki na zrzutach z trzeciej osoby: punkt i oś chwytu (czerwony prawy, niebieski lewy), knykcie wskazujących (żółte).</summary>
        private static List<GameObject> Markers(FirstPersonBodySolver solver, WeaponRig rig)
        {
            var list = new List<GameObject>();
            void Add(PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Color color)
            {
                var go = GameObject.CreatePrimitive(type);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name = "ZrzutZnacznik";
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos, rot);
                go.transform.localScale = scale;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                var mat = new Material(shader != null ? shader : Shader.Find("Unlit/Color"));
                mat.SetColor("_BaseColor", color); mat.color = color;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                go.SetActive(false);
                list.Add(go);
            }
            foreach (var (grip, color) in new[] { (rig.RightGrip, Color.red), (rig.LeftGrip, Color.blue) })
            {
                if (grip == null) continue;
                Add(PrimitiveType.Sphere, grip, grip.position, grip.rotation, Vector3.one * 0.008f, color);
                Add(PrimitiveType.Cylinder, grip, grip.position + grip.up * 0.045f, grip.rotation, new Vector3(0.003f, 0.045f, 0.003f), color);
            }
            foreach (var fingers in new[] { solver.RightFingers, solver.LeftFingers })
                if (fingers?.Bones != null && fingers.Bones[3] != null)
                    Add(PrimitiveType.Sphere, fingers.Bones[3], fingers.Bones[3].position, Quaternion.identity, Vector3.one * 0.008f, Color.yellow);
            return list;
        }

        private enum View { FirstPerson, Side, FrontLeft, RightHand, LeftHand, SideAim }

        private static List<Renderer> FindHeadRenderers(Transform player)
        {
            var list = new List<Renderer>();
            foreach (var r in player.GetComponentsInChildren<Renderer>(true))
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) list.Add(r);
            return list;
        }

        private static void Render(Camera cam, FirstPersonBodySolver solver, WeaponRig rig, View view, RenderTexture rt, Texture2D sheet,
            int col, int row, List<Renderer> head)
        {
            var player = solver.transform;
            var main = Camera.main;
            Vector3 fwd = player.forward, right = player.right, up = Vector3.up;
            Vector3 weaponMid = rig.transform.TransformPoint(new Vector3(0f, 0f, rig.Length * 0.45f));
            Vector3 rGrip = rig.RightGrip != null ? rig.RightGrip.position : weaponMid;
            Vector3 lGrip = rig.LeftGrip != null ? rig.LeftGrip.position : weaponMid;
            bool thirdPerson = view != View.FirstPerson;
            foreach (var r in head) r.shadowCastingMode = thirdPerson ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            // Napisy w świecie schowane (zasłaniają dłonie i broń); z trzeciej osoby widać znaczniki chwytów.
            var texts = new List<MeshRenderer>();
            foreach (var tm in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            {
                var mr = tm.GetComponent<MeshRenderer>();
                if (mr != null && mr.enabled) { mr.enabled = false; texts.Add(mr); }
            }
            foreach (var m in GameObject.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m.name == "ZrzutZnacznik") m.gameObject.SetActive(thirdPerson);

            switch (view)
            {
                case View.FirstPerson:
                    cam.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                    cam.fieldOfView = main.fieldOfView;
                    break;
                case View.Side:
                    Look(cam, weaponMid + right * 1.5f + up * 0.15f - fwd * 0.2f, weaponMid - fwd * 0.15f, 38f);
                    break;
                case View.FrontLeft:
                    Look(cam, weaponMid + fwd * 1.3f - right * 0.9f + up * 0.25f, weaponMid - fwd * 0.25f + up * 0.05f, 40f);
                    break;
                case View.RightHand:
                    Look(cam, rGrip + right * 0.30f - fwd * 0.10f + up * 0.05f, rGrip, 40f);
                    break;
                case View.SideAim:
                    // Jak zdjęcie strzelca z boku: z prawej strony, trochę z przodu, na wysokości broni.
                    Look(cam, weaponMid + right * 1.6f + fwd * 0.35f + up * 0.05f, weaponMid - fwd * 0.35f - up * 0.1f, 40f);
                    break;
                case View.LeftHand:
                    Look(cam, lGrip - right * 0.30f - up * 0.14f + fwd * 0.05f, lGrip, 40f);
                    break;
            }
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, W, H), col * W, row * H);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            foreach (var r in head) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            foreach (var mr in texts) mr.enabled = true;
        }

        private static void Look(Camera cam, Vector3 from, Vector3 at, float fov)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            cam.fieldOfView = fov;
        }
    }
}
