using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Weapons;
using Strefa.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Strefa.Editor.Testing
{
    /// <summary>
    /// Uprząż testów interakcji w grze (tryb batch, bez okna). Uruchomienie:
    /// <c>Unity.exe -batchmode -projectPath C:\claude\test_fps -executeMethod Strefa.Editor.Testing.ZzInteractionHarness.Run -logFile log.txt</c> (bez -quit).
    /// Otwiera TestGym, wchodzi w Play Mode, prowadzi scenariusz (ekwipunek i podwójne F, rusznikarz, strzelanie) na wirtualnej
    /// klawiaturze i myszy (Input System), sprawdza stan i kończy edytor kodem 0 (wszystko OK) albo 1.
    /// Celowanie: wprost przez stan LookController (w batch kursor się nie blokuje, delty myszy nie dochodzą).
    /// Każdy krok: linia „[ZzTest] OK …” albo „[ZzTest] BŁĄD …”, na końcu podsumowanie.
    /// </summary>
    [InitializeOnLoad]
    public static class ZzInteractionHarness
    {
        private const string ScenePath = "Assets/Strefa/Scenes/TestGym.unity";
        private const string KeyActive = "ZzInteractionHarness.Active";
        private const string KeyStart = "ZzInteractionHarness.StartTicks";
        private const double TimeoutSeconds = 300.0;

        static ZzInteractionHarness()
        {
            if (!SessionState.GetBool(KeyActive, false)) return;
            Hook();
        }

        /// <summary>Wejście z linii poleceń (-executeMethod).</summary>
        public static void Run()
        {
            SessionState.SetBool(KeyActive, true);
            SessionState.SetString(KeyStart, DateTime.UtcNow.Ticks.ToString());
            Log("Start uprzęży: otwieram " + ScenePath);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Hook();
            EditorApplication.EnterPlaymode();
        }

        // ---------------- Pętla ----------------

        private static bool _hooked, _finished;
        private static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        private static object _wait;
        private static int _lastFrame = -1;
        private static bool _started;
        private static System.Threading.Thread _watchdog;

        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            EditorApplication.update += Tick;
            var start = new DateTime(long.Parse(SessionState.GetString(KeyStart, DateTime.UtcNow.Ticks.ToString())), DateTimeKind.Utc);
            var deadline = start.AddSeconds(TimeoutSeconds + 30.0);
            _watchdog = new System.Threading.Thread(() =>
            {
                while (DateTime.UtcNow < deadline) System.Threading.Thread.Sleep(1000);
                Debug.LogError("[ZzTest] BŁĄD twardy limit czasu (wątek nadzorczy): zabijam proces");
                System.Threading.Thread.Sleep(500);
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }) { IsBackground = true };
            _watchdog.Start();
        }

        private static double Elapsed()
        {
            long ticks = long.Parse(SessionState.GetString(KeyStart, DateTime.UtcNow.Ticks.ToString()));
            return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds;
        }

        private static void Tick()
        {
            if (_finished) return;
            if (Elapsed() > TimeoutSeconds)
            {
                Fail("Uprząż", "limit czasu", "-", $"przekroczono {TimeoutSeconds} s");
                Finish();
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (!_started)
            {
                if (Time.frameCount < 10) return;
                _started = true;
                _stack.Push(Scenario());
            }
            if (Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;
            Monitor();
            if (_wait is WaitSeconds ws && Time.realtimeSinceStartup < ws.Until) return;
            if (_wait is WaitFrames wf && Time.frameCount < wf.Until) return;
            if (_wait is WaitUntil wu && !wu.Check()) return;
            _wait = null;
            try
            {
                while (_stack.Count > 0)
                {
                    var top = _stack.Peek();
                    if (!top.MoveNext()) { _stack.Pop(); continue; }
                    var cur = top.Current;
                    if (cur is IEnumerator nested) { _stack.Push(nested); continue; }
                    _wait = cur;
                    return;
                }
                Finish();
            }
            catch (Exception e)
            {
                Fail("Uprząż", "wyjątek w scenariuszu", "-", e.ToString());
                Finish();
            }
        }

        private sealed class WaitSeconds { public float Until; }
        private sealed class WaitFrames { public int Until; }
        private sealed class WaitUntil
        {
            public Func<bool> Cond; public float Deadline; public bool TimedOut;
            public bool Check()
            {
                if (Cond()) return true;
                if (Time.realtimeSinceStartup > Deadline) { TimedOut = true; return true; }
                return false;
            }
        }

        private static WaitSeconds Sec(float s) => new WaitSeconds { Until = Time.realtimeSinceStartup + s };
        private static WaitFrames Frames(int n) => new WaitFrames { Until = Time.frameCount + n };
        private static WaitUntil Until(Func<bool> cond, float timeout) => new WaitUntil { Cond = cond, Deadline = Time.realtimeSinceStartup + timeout };

        // ---------------- Wyniki ----------------

        private readonly struct Result
        {
            public readonly string Area, Step, How, Detail; public readonly bool Ok;
            public Result(string area, string step, string how, bool ok, string detail) { Area = area; Step = step; How = how; Ok = ok; Detail = detail; }
        }
        private static readonly List<Result> _results = new List<Result>();

        private static void Log(string msg) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[ZzTest] " + msg);
        private static void Ok(string area, string step, string how, string detail = "")
        {
            _results.Add(new Result(area, step, how, true, detail));
            Log($"OK [{area}] {step} ({how}){(string.IsNullOrEmpty(detail) ? "" : ": " + detail)}");
        }
        private static void Fail(string area, string step, string how, string detail = "")
        {
            _results.Add(new Result(area, step, how, false, detail));
            Log($"BŁĄD [{area}] {step} ({how}){(string.IsNullOrEmpty(detail) ? "" : ": " + detail)}");
        }
        private static bool Check(bool cond, string area, string step, string how, string detail)
        {
            if (cond) Ok(area, step, how, detail); else Fail(area, step, how, detail);
            return cond;
        }

        private static void Finish()
        {
            if (_finished) return;
            _finished = true;
            SessionState.SetBool(KeyActive, false);
            try { ReleaseAll(); } catch { }
            int ok = _results.Count(r => r.Ok), bad = _results.Count(r => !r.Ok);
            Log("================ PODSUMOWANIE ================");
            foreach (var r in _results) Log($"{(r.Ok ? "OK  " : "BŁĄD")} | {r.Area} | {r.Step} | {r.How}");
            Log($"Kroki OK: {ok}, BŁĘDY: {bad}, czas {Elapsed():0} s");
            Log($"Monitor: F wciśnięte (interakcja) w {_interactFrames} klatkach, podwójne F w {_doubleFrames} klatkach");
            int code = bad == 0 && ok > 0 ? 0 : 1;
            Log($"Kod wyjścia: {code}");
            EditorApplication.Exit(code);
        }

        // ---------------- Wejście ----------------

        private static Keyboard _kb;
        private static Mouse _mouse;
        private static readonly HashSet<Key> _keys = new HashSet<Key>();
        private static bool _lmb, _rmb;

        private static void SetupInput()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _kb = InputSystem.AddDevice<Keyboard>("ZzKlawiatura");
            _mouse = InputSystem.AddDevice<Mouse>("ZzMysz");
            _kb.MakeCurrent();
            _mouse.MakeCurrent();
        }

        private static void QueueKeyboard() => InputSystem.QueueStateEvent(_kb, new KeyboardState(_keys.ToArray()));
        private static void QueueMouse()
        {
            var s = new MouseState { position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) };
            if (_lmb) s = s.WithButton(MouseButton.Left, true);
            if (_rmb) s = s.WithButton(MouseButton.Right, true);
            InputSystem.QueueStateEvent(_mouse, s);
        }
        private static void Down(Key k) { _keys.Add(k); QueueKeyboard(); }
        private static void Up(Key k) { _keys.Remove(k); QueueKeyboard(); }
        private static void ReleaseAll() { _keys.Clear(); _lmb = _rmb = false; if (_kb != null) QueueKeyboard(); if (_mouse != null) QueueMouse(); }

        private const float HoldTime = 0.12f;

        private static IEnumerator Tap(Key k, float hold = HoldTime)
        {
            Down(k);
            yield return Sec(hold);
            Up(k);
            yield return Frames(2);
        }

        /// <summary>Dwa naciśnięcia F w oknie PlayerInputReader.DoubleTapWindow (0,12 s + 0,05 s przerwy + 0,12 s).</summary>
        private static IEnumerator DoubleF()
        {
            if (_verbose || _pockets.ModeActive) Log($"(diag) przed podwójnym F: tryb kieszeni={_pockets.ModeActive}, pochylenie {_look.State.CameraPitch:0.0}°");
            Down(Key.F);
            yield return Sec(HoldTime);
            Up(Key.F);
            yield return Sec(0.05f);
            Down(Key.F);
            yield return Sec(HoldTime);
            Up(Key.F);
            yield return Frames(2);
        }

        private static IEnumerator Click(bool left, float hold = HoldTime)
        {
            if (left) _lmb = true; else _rmb = true;
            QueueMouse();
            yield return Sec(hold);
            if (left) _lmb = false; else _rmb = false;
            QueueMouse();
            yield return Frames(2);
        }

        // ---------------- Monitor wejścia ----------------

        private static int _interactFrames, _doubleFrames;
        private static bool _verbose;
        private static ItemInstance _lastHeld;
        private static void Monitor()
        {
            if (_input == null) return;
            if (_input.InteractPressedThisFrame) _interactFrames++;
            if (_verbose && (_input.InteractPressedThisFrame || _input.MenuConfirmPressedThisFrame || (_pockets != null && _pockets.Held != _lastHeld)))
            {
                var claim = typeof(PocketInteraction).GetField("_interactClaimFrame", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_pockets);
                var campOpen = typeof(CampInteraction).GetField("_open", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_camp);
                Log($"(diag) klatka {Time.frameCount} t={Time.unscaledTime:0.000}: F={_input.InteractPressedThisFrame} FF={_input.InteractDoubleTappedThisFrame} potw={_input.MenuConfirmPressedThisFrame} menu={_input.MenuOpen} ext={_pockets.ExternalBusy} claim={claim} obóz={(campOpen != null)} cel obozu={(_camp.Focus != null)} trybKieszeni={_pockets.ModeActive} busy={_pockets.Busy} pitch={_look.State.CameraPitch:0.0} w ręce={(_pockets.Held != null ? _pockets.Held.ToString() : "nic")}");
            }
            if (_pockets != null) _lastHeld = _pockets.Held;
            if (_input.InteractDoubleTappedThisFrame) { _doubleFrames++; Log($"(monitor) podwójne F w klatce {Time.frameCount}, t={Time.unscaledTime:0.000}"); }
        }

        // ---------------- Gracz i świat ----------------

        private static PlayerInputReader _input;
        private static PocketInteraction _pockets;
        private static LookController _look;
        private static PlayerMotor _motor;
        private static Equipment _eq;
        private static WeaponHandler _handler;
        private static WeaponShooter _shooter;
        private static ReloadController _reload;
        private static GunsmithBench _bench;
        private static ArmoryInteraction _armory;
        private static DoorInteraction _doors;
        private static CampInteraction _camp;
        private static RopeInteraction _rope;
        private static ModularWeapon _weapon;
        private static FieldInfo _lookState;

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();

        private static bool FindPlayer()
        {
            _input = Find<PlayerInputReader>();
            _pockets = Find<PocketInteraction>();
            _look = Find<LookController>();
            _motor = Find<PlayerMotor>();
            _eq = Find<Equipment>();
            _handler = Find<WeaponHandler>();
            _shooter = Find<WeaponShooter>();
            _reload = Find<ReloadController>();
            _bench = Find<GunsmithBench>();
            _armory = Find<ArmoryInteraction>();
            _doors = Find<DoorInteraction>();
            _camp = Find<CampInteraction>();
            _rope = Find<RopeInteraction>();
            _weapon = _handler != null && _handler.Weapon != null ? _handler.Weapon.GetComponent<ModularWeapon>() : Find<ModularWeapon>();
            _lookState = typeof(LookController).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
            var missing = new List<string>();
            if (_input == null) missing.Add("PlayerInputReader");
            if (_pockets == null) missing.Add("PocketInteraction");
            if (_look == null) missing.Add("LookController");
            if (_motor == null) missing.Add("PlayerMotor");
            if (_eq == null) missing.Add("Equipment");
            if (_handler == null) missing.Add("WeaponHandler");
            if (_shooter == null) missing.Add("WeaponShooter");
            if (_reload == null) missing.Add("ReloadController");
            if (_bench == null) missing.Add("GunsmithBench");
            if (_armory == null) missing.Add("ArmoryInteraction");
            if (_doors == null) missing.Add("DoorInteraction");
            if (_camp == null) missing.Add("CampInteraction");
            if (_rope == null) missing.Add("RopeInteraction");
            if (_weapon == null) missing.Add("ModularWeapon");
            if (_lookState == null) missing.Add("LookController._state");
            return Check(missing.Count == 0, "Uprząż", "komponenty gracza w scenie", "API", missing.Count == 0 ? "wszystkie" : "brak: " + string.Join(", ", missing));
        }

        private static Vector3 CamPos => _look.CameraTransform != null ? _look.CameraTransform.position : _motor.transform.position + Vector3.up * 1.6f;

        /// <summary>Ustawia kierunek patrzenia wprost w stanie LookController (zamiast ruchu myszy).</summary>
        private static void SetLook(float yaw, float pitch)
        {
            var s = (LookState)_lookState.GetValue(_look);
            s.BodyYaw = yaw; s.AimYaw = yaw; s.AimPitch = pitch; s.FreeYaw = 0f; s.FreePitch = 0f; s.Freelook = false;
            _lookState.SetValue(_look, s);
        }

        private static (float yaw, float pitch) AnglesTo(Vector3 point)
        {
            var d = point - CamPos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return (yaw, pitch);
        }

        /// <summary>Kilka klatek celowania w punkt (kamera przesuwa się z ciałem, więc poprawiamy).</summary>
        private static IEnumerator AimAt(Vector3 point, int frames = 6)
        {
            for (int i = 0; i < frames; i++)
            {
                var (yaw, pitch) = AnglesTo(point);
                SetLook(yaw, pitch);
                yield return Frames(1);
            }
        }

        private static IEnumerator LookLevel(float yaw)
        {
            for (int i = 0; i < 4; i++) { SetLook(yaw, 0f); yield return Frames(1); }
        }

        private static IEnumerator TeleportTo(Vector3 feet, float yaw)
        {
            _motor.Teleport(feet);
            SetLook(yaw, 0f);
            yield return Frames(3);
            _motor.Teleport(feet);
            yield return Sec(0.25f);
        }

        private static float YawTo(Vector3 from, Vector3 to) { var d = to - from; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        /// <summary>Wolne miejsce do stania w odległości <paramref name="radius"/> od punktu (podłoga z promienia w dół, kapsuła bez kolizji).</summary>
        private static List<Vector3> StandSpots(Vector3 target, float radius, float maxDrop = 2.5f)
        {
            var spots = new List<Vector3>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                var p = target + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                if (!Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out var hit, maxDrop + 1.0f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var feet = hit.point;
                if (feet.y > target.y + 0.6f) continue;
                var bottom = feet + Vector3.up * 0.35f; var top = feet + Vector3.up * 1.5f;
                if (Physics.CheckCapsule(bottom, top, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    // Kapsuła może dotykać samego gracza: sprawdź tylko obce collidery.
                    bool blocked = false;
                    foreach (var c in Physics.OverlapCapsule(bottom, top, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(_motor.transform)) { blocked = true; break; }
                    if (blocked) continue;
                }
                spots.Add(feet + Vector3.up * 0.02f);
            }
            return spots;
        }

        /// <summary>Szuka miejsca, z którego system świata ma cel (predykat), patrząc na punkt.</summary>
        private static IEnumerator ApproachUntil(Vector3 point, float[] radii, Func<bool> focused, Action<bool> done, float maxDrop = 2.5f)
        {
            foreach (float r in radii)
            {
                foreach (var spot in StandSpots(point, r, maxDrop))
                {
                    yield return TeleportTo(spot, YawTo(spot, point));
                    yield return AimAt(point, 8);
                    if (focused()) { done(true); yield break; }
                }
            }
            done(false);
        }

        private static string Where() => $"poz. {_motor.transform.position:F2}";

        // ---------------- Ekwipunek: pomocnicze ----------------

        private static List<(ItemInstance owner, Pocket pocket)> BodyPockets() => _eq.Worn.Pockets().ToList();

        private static Pocket PocketOf(ItemInstance item)
        {
            foreach (var (_, p) in _eq.Worn.Pockets(true, true)) if (p.Contains(item)) return p;
            return null;
        }

        private static List<StowCandidate> Candidates() => StowPriority.Candidates(_eq.Worn, p => _eq.AnchorOf(p) != null);

        private static string KindOf(Pocket p)
        {
            foreach (var c in Candidates()) if (c.Pocket == p) return c.Kind.ToString();
            return "?";
        }

        private static MagazineDefinition _magDef;

        private static MagazineDefinition FindMagazineDefinition()
        {
            var ammo = _handler.Ammo;
            foreach (var s in UnityEngine.Object.FindObjectsByType<ArmoryStation>(FindObjectsSortMode.None))
                foreach (var d in s.Items)
                    if (d is MagazineDefinition m && MagazineRules.Compatible(m.CreateItem(), ammo.Capacity, ammo.Caliber)) return m;
            // Magazynek z ładownic na ciele.
            foreach (var (_, p) in BodyPockets())
                foreach (var it in p.Items)
                    if (it.Definition is MagazineDefinition m2 && MagazineRules.Compatible(it, ammo.Capacity, ammo.Caliber)) return m2;
            return null;
        }

        private static string Describe(Pocket p) => p == null ? "(brak)" : $"{p.Spec.DisplayName}[{KindOf(p)}]";

        /// <summary>Kładzie przedmiot na ziemi przed graczem (przygotowanie testu, przez API) i podnosi go do ręki przez wejście: spojrzenie w dół, F (pierścień), F (wybór).</summary>
        private static IEnumerator PickUpFromGround(ItemInstance item, string label, Action<bool> done)
        {
            const string A = "Ekwipunek";
            if (_pockets.Held != null)
            {
                // F przy przedmiocie w świecie z zajętą ręką wkłada trzymany do „kieszeni na ziemi” – nie o to tu chodzi.
                Fail(A, $"{label}: ręka wolna przed podniesieniem", "API (stan)", $"w ręce już: {_pockets.Held}");
                done(false); yield break;
            }
            var body = _motor.transform;
            float yaw = body.eulerAngles.y;
            var dir = Quaternion.Euler(0f, yaw - 35f, 0f) * Vector3.forward;
            var pos = body.position + dir * 0.85f + Vector3.up * 0.15f;
            var w = WorldItem.Spawn(item, pos, Quaternion.identity, _eq.GreyboxMaterial);
            if (w == null) { Fail(A, $"{label}: położenie na ziemi", "API", "WorldItem.Spawn zwrócił null"); done(false); yield break; }
            yield return Sec(0.6f); // przedmiot spada na podłogę
            for (int i = 0; i < 30 && _pockets.Focus != w; i++) yield return AimAt(w.Center, 1);
            if (_pockets.Focus != w)
            {
                Fail(A, $"{label}: przedmiot na ziemi przed oczami (tryb kieszeni)", "API (celowanie)", $"ModeActive={_pockets.ModeActive}, Focus={(_pockets.Focus != null ? _pockets.Focus.DisplayName : "null")}");
                done(false); yield break;
            }
            yield return Tap(Key.F);
            var w1 = Until(() => _pockets.RadialOpen, 2f); yield return w1;
            if (!_pockets.RadialOpen) { Fail(A, $"{label}: F otwiera pierścień przedmiotu na ziemi", "wejście", $"GazePocket={(_pockets.GazePocket != null)}"); done(false); yield break; }
            yield return Sec(0.3f);
            yield return Tap(Key.F);
            var w2 = Until(() => _pockets.Held == item && !_pockets.Busy, 4f); yield return w2;
            bool ok = _pockets.Held == item;
            Check(ok, A, $"{label}: podniesienie z ziemi do ręki (F, F w pierścieniu)", "wejście",
                ok ? $"w ręce: {item}, ręka {_pockets.HeldHand}" : $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, Busy={_pockets.Busy}, RadialOpen={_pockets.RadialOpen}");
            for (int i = 0; i < 6; i++) { SetLook(yaw, 0f); yield return Frames(1); }
            yield return Until(() => !_pockets.ModeActive, 2f);
            done(ok);
        }

        // ---------------- Scenariusz ----------------

        private static IEnumerator Scenario()
        {
            Log($"Play Mode, klatka {Time.frameCount}, batch={Application.isBatchMode}");
            if (!FindPlayer()) yield break;
            SetupInput();
            yield return Frames(5);

            // Sprawdzenie, czy wirtualna klawiatura dochodzi do gry.
            int before = _interactFrames;
            Down(Key.V); yield return Sec(HoldTime); Up(Key.V); yield return Frames(3);
            bool wheel = _pockets.LineWheelOpen;
            if (wheel) { yield return Tap(Key.R); yield return Until(() => !_pockets.LineWheelOpen, 1f); }
            Log($"Test wejścia: V otworzyło koło linii 1: {wheel} (przy pustej linii 1 koło się nie otwiera)");

            // Kursor: LPM go blokuje (pierwsze kliknięcie nie strzela).
            yield return Click(true);
            yield return Frames(3);
            Log($"Kursor po LPM: {Cursor.lockState} (CursorLocked={_input.CursorLocked})");

            DumpState();
            _magDef = FindMagazineDefinition();
            if (!Check(_magDef != null, "Uprząż", "definicja magazynka zgodnego z bronią", "API", _magDef != null ? _magDef.DisplayName : "brak")) yield break;

            yield return Inventory();
            yield return Armory();
            yield return Gunsmith();
            yield return Shooting();
            yield return DoubleFAtWorld();
        }

        private static void DumpState()
        {
            Log($"Gracz {Where()}, broń: {(_handler.Weapon != null ? _handler.Weapon.name : "brak")}, konfiguracja: {_weapon.PresetName}, amunicja {_handler.Ammo}, kaliber {_handler.Ammo.Caliber}, poj. {_handler.Ammo.Capacity}");
            foreach (var w in _eq.Items) Log($"Noszone: {w.Definition.DisplayName} (linia {InventoryLines.LineOf(WornSet.WearableOf(w))})");
            foreach (var c in Candidates())
                Log($"Kieszeń: {c.Pocket.Spec.DisplayName} [{c.Kind}] wolne kratki {c.Pocket.FreeCells}: {string.Join(", ", c.Pocket.Items.Select(i => i.ToString()))}");
            foreach (var s in UnityEngine.Object.FindObjectsByType<ArmoryStation>(FindObjectsSortMode.None))
                Log($"Stanowisko zbrojowni: {s.Label} [{s.Kind}] {s.transform.position:F1}");
            foreach (var s in UnityEngine.Object.FindObjectsByType<GunsmithStation>(FindObjectsSortMode.None))
                Log($"Stół rusznikarza: {s.Label} {s.transform.position:F1}, części w zapasie {s.Stash.Count}");
        }

        // ---------- 1. Ekwipunek ----------

        private static IEnumerator Inventory()
        {
            const string A = "Ekwipunek";
            var home = _motor.transform.position;
            float yaw = _motor.transform.eulerAngles.y;

            // 1a. Podniesienie do ręki.
            var m1 = _magDef.CreateItem();
            bool picked = false;
            yield return PickUpFromGround(m1, "M1", r => picked = r);
            if (!picked) yield break;

            // 1b. Pojedyncze F (patrząc przed siebie, bez celu): przedmiot zostaje w ręce.
            yield return LookLevel(yaw);
            yield return Sec(0.5f);
            yield return Tap(Key.F);
            yield return Sec(0.6f);
            Check(_pockets.Held == m1 && PocketOf(m1) == null, A, "pojedyncze F bez celu nie chowa przedmiotu", "wejście",
                $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}");

            // 1c. Podwójne F: do ładownicy wg priorytetu.
            // Wyposażenie startowe ma pełne ładownice: zwalniamy miejsce (przygotowanie przez API) – po jednym magazynku
            // z każdej ładownicy karabinowej i zawartość jednej zwykłej ładownicy (żeby było widać, że karabinowa wygrywa).
            bool generalFreed = false;
            foreach (var c in Candidates())
            {
                if (c.Kind == StowSlotKind.RifleMagazinePouch)
                {
                    var mag = c.Pocket.Items.FirstOrDefault(i => i.Definition is MagazineDefinition);
                    if (mag != null && c.Pocket.Remove(mag)) Log($"Zwolniono miejsce (API): {mag} z {Describe(c.Pocket)}");
                }
                else if (c.Kind == StowSlotKind.GeneralPouch && !generalFreed)
                {
                    foreach (var it in c.Pocket.Items.ToList()) c.Pocket.Remove(it);
                    generalFreed = true;
                    Log($"Zwolniono miejsce (API): {Describe(c.Pocket)} pusta, mieści magazynek: {c.Pocket.CanAdd(m1)}");
                }
            }
            _pockets.RefreshHotkeys();
            yield return Sec(0.5f);
            yield return StowAndCheck(m1, "M1");

            // 1d. Drugi magazynek: losowe miejsce w tym samym rodzaju.
            var m2 = _magDef.CreateItem();
            picked = false;
            yield return PickUpFromGround(m2, "M2", r => picked = r);
            if (picked) { yield return Sec(0.5f); yield return StowAndCheck(m2, "M2"); }

            // 1e. Brak miejsca: wypełnienie wszystkich kieszeni (przygotowanie przez API), podwójne F zostawia przedmiot w ręce.
            var fillers = new List<(Pocket, ItemInstance)>();
            foreach (var c in Candidates())
            {
                for (int guard = 0; guard < 50; guard++)
                {
                    var f = _magDef.CreateItem();
                    if (!c.Pocket.CanAdd(f) || !c.Pocket.TryAdd(f)) break;
                    fillers.Add((c.Pocket, f));
                }
            }
            var m3 = _magDef.CreateItem();
            Log($"Wypełniono kieszenie {fillers.Count} magazynkami (API); miejsce na M3: {Candidates().Any(c => c.Pocket.CanAdd(m3))}");
            // Uwaga: przedmiot leży na ziemi, jego „kieszeń na ziemi” nie jest kandydatem.
            picked = false;
            yield return PickUpFromGround(m3, "M3", r => picked = r);
            if (picked)
            {
                yield return Sec(0.5f);
                yield return DoubleF();
                yield return Sec(1.0f);
                Check(_pockets.Held == m3 && PocketOf(m3) == null, A, "podwójne F bez miejsca: przedmiot zostaje w ręce", "wejście",
                    $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, kieszeń={Describe(PocketOf(m3))}, komunikat: {LastMessage()}");
            }
            foreach (var (p, f) in fillers) p.Remove(f);

            _pockets.RefreshHotkeys();
            Log($"Usunięto {fillers.Count} magazynków-wypełniaczy (API)");

            // 1f. Pojedyncze F w trybie kieszeni, wzrok na kieszeni na ciele: chowa do wskazanej (jak przed zmianą).
            if (_pockets.Held == m3)
            {
                yield return SingleFIntoGazedPocket(m3);
            }
            if (_pockets.Held != null)
            {
                Log($"Ręka dalej zajęta ({_pockets.Held}): podwójne F, żeby ją zwolnić przed dalszymi testami");
                yield return LookLevel(yaw);
                yield return Sec(0.4f);
                yield return DoubleF();
                yield return Until(() => _pockets.Held == null && !_pockets.Busy, 4f);
                Log($"Po podwójnym F: w ręce {(_pockets.Held != null ? _pockets.Held.ToString() : "nic")}, M3 w {Describe(PocketOf(m3))}");
            }
            _motor.Teleport(home);
            yield return LookLevel(yaw);
        }

        private static RopeAnchor RopeFocus() =>
            typeof(RopeInteraction).GetField("_focus", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_rope) as RopeAnchor;

        private static string LastMessage()
        {
            var f = typeof(PocketInteraction).GetField("_lastMessage", BindingFlags.NonPublic | BindingFlags.Instance);
            return f != null ? (string)f.GetValue(_pockets) : "";
        }

        private static IEnumerator StowAndCheck(ItemInstance item, string label)
        {
            const string A = "Ekwipunek";
            var cands = Candidates();
            var order = StowPriority.OrderFor(item.Definition);
            StowSlotKind? first = null;
            foreach (var k in order) if (cands.Any(c => c.Kind == k && c.Pocket.CanAdd(item))) { first = k; break; }
            var expected = first.HasValue
                ? cands.Where(c => c.Kind == first.Value && c.Pocket.CanAdd(item)).Select(c => c.Pocket).Distinct().ToList()
                : cands.Where(c => c.Pocket.CanAdd(item)).Select(c => c.Pocket).Distinct().ToList();
            Log($"{label}: kolejność [{string.Join(" → ", order)}], pierwszy rodzaj z miejscem: {(first.HasValue ? first.Value.ToString() : "brak (losowa dowolna)")}, kandydaci: {string.Join(", ", expected.Select(Describe))}");
            yield return DoubleF();
            yield return Until(() => _pockets.Held == null && !_pockets.Busy, 4f);
            var into = PocketOf(item);
            bool ok = _pockets.Held == null && into != null && expected.Contains(into);
            Check(ok, A, $"{label}: podwójne F chowa do pasującej ładownicy wg priorytetu", "wejście",
                $"trafił do: {Describe(into)}; oczekiwane: {string.Join(", ", expected.Select(Describe))}; Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}; komunikat: {LastMessage()}");
            if (ok && item.Definition.Tags.Has("Magazine") && cands.Any(c => c.Kind == StowSlotKind.RifleMagazinePouch))
                Check(KindOf(into) == StowSlotKind.RifleMagazinePouch.ToString() || first != StowSlotKind.RifleMagazinePouch, A,
                    $"{label}: magazynek w ładownicy karabinowej (gdy jest w niej miejsce)", "wejście", Describe(into));
        }

        private static Pocket BodyGaze() =>
            typeof(PocketInteraction).GetField("_bodyGaze", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_pockets) as Pocket;

        private static IEnumerator SingleFIntoGazedPocket(ItemInstance item)
        {
            const string A = "Ekwipunek";
            Pocket target = null;
            // Linia 1 (ubranie: biodra, uda) leży poniżej zakresu pochylenia głowy i jest pod V, więc wskazujemy ładownicę
            // linii 2 (oporządzenie): lewy Alt przytrzymany przełącza linię wskazywaną wzrokiem.
            Down(Key.LeftAlt);
            yield return Frames(3);
            var map = _pockets.HotkeysOf(InventoryLine.Combat);
            var diag = new List<string>();
            // Kieszeń, którą da się wskazać wzrokiem (celowanie wprost w punkt kieszeni).
            for (int i = 0; i < PocketHotkeyMap.SlotCount && target == null; i++)
            {
                var p = map[i];
                var a = p != null ? _eq.AnchorOf(p) : null;
                if (a == null || !p.Accepts(item)) continue;
                for (int k = 0; k < 30 && !(_pockets.ModeActive && BodyGaze() == p); k++) yield return AimAt(a.position, 1);
                var cam = _look.CameraTransform;
                diag.Add($"{Describe(p)}: wskazana={Describe(BodyGaze())}, kąt {Vector3.Angle(cam.forward, a.position - cam.position):0.0}°, pitch {_look.State.CameraPitch:0}");
                if (_pockets.ModeActive && BodyGaze() == p) target = p;
            }
            if (target == null)
            {
                Up(Key.LeftAlt);
                Fail(A, "pojedyncze F w trybie kieszeni: wzrok na kieszeni na ciele", "API (celowanie)", $"ModeActive={_pockets.ModeActive}, linia {_pockets.ActiveLine}; {string.Join("; ", diag)}");
                yield break;
            }
            if (!target.CanAdd(item))
            {
                var removed = target.Items.ToList();
                foreach (var it in removed) target.Remove(it);
                Log($"Opróżniono (API) {Describe(target)} pod test pojedynczego F: {string.Join(", ", removed)}; mieści: {target.CanAdd(item)}");
            }
            var anchor = _eq.AnchorOf(target);
            for (int k = 0; k < 10 && BodyGaze() != target; k++) yield return AimAt(anchor.position, 1);
            yield return Tap(Key.F);
            yield return Until(() => _pockets.Held == null && !_pockets.Busy, 4f);
            Up(Key.LeftAlt);
            yield return Frames(2);
            var into = PocketOf(item);
            Check(into == target, A, "pojedyncze F w trybie kieszeni chowa do wskazanej kieszeni (jak wcześniej)", "wejście (celowanie API)",
                $"cel {Describe(target)}, trafił do {Describe(into)}");
        }

        // ---------- 2. Zbrojownia: broń ze stojaka ----------

        private static ArmoryStation Station(ArmoryStationKind kind) =>
            UnityEngine.Object.FindObjectsByType<ArmoryStation>(FindObjectsSortMode.None).FirstOrDefault(s => s.Kind == kind);

        private static Vector3 CenterOf(Component c)
        {
            var cols = c.GetComponentsInChildren<Collider>().Where(x => x.enabled && !x.isTrigger).ToArray();
            if (cols.Length == 0) return c.transform.position;
            var b = cols[0].bounds;
            foreach (var x in cols) b.Encapsulate(x.bounds);
            return b.center;
        }

        private static IEnumerator Armory()
        {
            const string A = "Strzelanie";
            var st = Station(ArmoryStationKind.Weapons);
            if (st == null) { Fail(A, "stojak z bronią w zbrojowni", "API", "brak stanowiska"); yield break; }
            var center = CenterOf(st);
            bool found = false;
            yield return ApproachUntil(new Vector3(center.x, st.transform.position.y, center.z), new[] { 0.9f, 1.1f, 1.3f, 1.6f }, () => _armory.Focus == st, r => found = r);
            if (!Check(found, A, "podejście do stojaka z bronią (strefa stanowiska)", "API (teleport)", Where())) yield break;
            int count = _weapon.Presets.Count;
            int target = -1;
            // Następna konfiguracja o tym samym kalibrze (magazynki z ładownic pasują).
            string caliber = _handler.Ammo.Caliber;
            int cap = _handler.Ammo.Capacity;
            Log($"Broń przed: {_weapon.PresetName} (indeks {_weapon.PresetIndex}), konfiguracji {count}, amunicja {_handler.Ammo}");
            yield return Tap(Key.F);
            yield return Until(() => _armory.Open == st && _input.MenuOpen, 2f);
            if (!Check(_armory.Open == st && _input.MenuOpen, A, "F otwiera pierścień stojaka z bronią", "wejście", $"MenuOpen={_input.MenuOpen}, opcji {_armory.OptionLabels.Count}")) yield break;
            var labels = _armory.OptionLabels;
            int now = _armory.Menu.Selected;
            target = (Mathf.Max(0, _weapon.PresetIndex) + 1) % labels.Count;
            string want = labels[target].Replace("● ", "").Replace("Broń: ", "");
            Log($"Wybór: '{want}' (pozycja {target}), zaznaczona {now}");
            for (int i = 0; i < labels.Count + 2 && _armory.Menu.Selected != target; i++)
            {
                yield return Tap(Key.E);
                yield return Until(() => !_armory.Menu.IsTurning, 1f);
            }
            if (!Check(_armory.Menu.Selected == target, A, "E obraca pierścień do wybranej broni", "wejście", $"zaznaczona {_armory.Menu.Selected}")) yield break;
            yield return Tap(Key.F);
            yield return Until(() => _armory.Open == null, 2f);
            yield return Sec(0.5f);
            _weapon = _handler.Weapon != null ? _handler.Weapon.GetComponent<ModularWeapon>() : _weapon;
            Check(_weapon.PresetName == want && !_input.MenuOpen, A, "F bierze broń ze stojaka (konfiguracja w rękach)", "wejście",
                $"w rękach: {_weapon.PresetName}, amunicja {_handler.Ammo}, kaliber {_handler.Ammo.Caliber}, komunikat: {_armory.Message}");
            if (_handler.Ammo.Caliber != caliber || _handler.Ammo.Capacity != cap)
                Log($"Uwaga: zmienił się kaliber/pojemność ({caliber}/{cap} → {_handler.Ammo.Caliber}/{_handler.Ammo.Capacity})");
        }

        // ---------- 3. Rusznikarz ----------

        private static FieldInfo BenchField(string name) => typeof(GunsmithBench).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        private static string HighlightedPath()
        {
            var marks = BenchField("_marks").GetValue(_bench) as System.Collections.IList;
            int h = (int)BenchField("_highlight").GetValue(_bench);
            if (marks == null || h < 0 || h >= marks.Count) return null;
            var mark = marks[h];
            var point = (Strefa.Devices.BenchPoint)mark.GetType().GetField("Point").GetValue(mark);
            return point.Path;
        }

        private static IEnumerator HighlightPath(string path, Action<bool> done)
        {
            int n = _bench.MarkCount;
            for (int i = 0; i <= n + 1; i++)
            {
                if (HighlightedPath() == path) { done(true); yield break; }
                yield return Tap(Key.S);
            }
            done(HighlightedPath() == path);
        }

        private static IEnumerator Gunsmith()
        {
            const string A = "Rusznikarz";
            var st = UnityEngine.Object.FindFirstObjectByType<GunsmithStation>();
            if (st == null) { Fail(A, "stół rusznikarza w scenie", "API", "brak"); yield break; }
            var aim = st.Top != null ? st.Top.position : CenterOf(st);
            bool found = false;
            yield return ApproachUntil(new Vector3(aim.x, st.transform.position.y, aim.z), new[] { 1.0f, 1.3f, 1.6f, 2.0f }, () => _bench.Focus == st, r => found = r);
            // ApproachUntil celuje w punkt na wysokości podłogi stołu: poprawka na blat.
            if (!found)
                yield return ApproachUntil(aim, new[] { 1.0f, 1.3f, 1.6f, 2.0f }, () => _bench.Focus == st, r => found = r);
            if (!Check(found, A, "stół w zasięgu wzroku", "API (teleport, celowanie)", Where())) yield break;

            yield return Tap(Key.F);
            yield return Until(() => _bench.IsOpen, 2f);
            if (!Check(_bench.IsOpen, A, "F otwiera stół rusznikarza (siadanie)", "wejście", $"znaczników {_bench.MarkCount}")) yield break;
            yield return Sec(0.7f);
            Check(_pockets.ExternalBusy && _input.HandsBusy, A, "przy stole ręce zajęte (kieszenie i strzał zablokowane)", "API (stan)", $"ExternalBusy={_pockets.ExternalBusy}, HandsBusy={_input.HandsBusy}");

            var bench = _bench.Session.Bench;
            Strefa.Devices.BenchPoint pick = default; Strefa.Inventory.ItemInstance alt = null;
            foreach (var p in bench.Points())
            {
                if (p.Current == null || p.Slot.Required) continue;
                var fits = bench.Options(p).Where(o => o.Fits && o.Item != p.Current).ToList();
                if (fits.Count == 0) continue;
                var other = fits.FirstOrDefault(o => o.Item.Definition != p.Current.Definition);
                if (other.Item == null && pick.Valid) continue;
                pick = p; alt = (other.Item ?? fits[0].Item);
                if (other.Item != null) break;
            }
            if (!Check(pick.Valid, A, "punkt montażu z częścią do zdjęcia i zamiennikiem", "API (odczyt)", pick.Valid ? $"{pick.Label} ({pick.Path}): {Strefa.Devices.DeviceAssembly.PartOf(pick.Current)?.DisplayName} → zamiennik {Strefa.Devices.DeviceAssembly.PartOf(alt)?.DisplayName}" : "brak"))
            { yield return Tap(Key.Backspace); yield break; }
            var original = pick.Current;
            string path = pick.Path;

            // Zdjęcie: punkt (S + F), wariant „nic” (D), F zostawia.
            bool hl = false;
            yield return HighlightPath(path, r => hl = r);
            if (!Check(hl, A, "S przesuwa podświetlenie na punkt montażu", "wejście", HighlightedPath())) { yield return Tap(Key.Backspace); yield break; }
            yield return Tap(Key.F);
            yield return Frames(3);
            if (!Check(_bench.Session.Path == path, A, "F otwiera punkt montażu (warianty)", "wejście", $"Path={_bench.Session.Path}, wariantów {_bench.Session.Choices.Count}")) { yield return Tap(Key.Backspace); yield break; }
            for (int i = 0; i < _bench.Session.Choices.Count + 1 && !_bench.Session.Choice.IsEmpty; i++) yield return Tap(Key.D);
            yield return Tap(Key.F);
            yield return Frames(3);
            var afterRemove = bench.Point(path);
            Check(afterRemove.Valid && afterRemove.Current == null && bench.Stash.Contains(original) && _bench.Session.Path == null, A,
                "zdjęcie części (D do „nic”, F zostaw)", "wejście",
                $"w punkcie: {(afterRemove.Current != null ? afterRemove.Current.ToString() : "pusto")}, część w zapasie stołu: {bench.Stash.Contains(original)}, komunikat: {_bench.Session.Message}");

            // Założenie zamiennika.
            yield return HighlightPath(path, r => hl = r);
            yield return Tap(Key.F);
            yield return Frames(3);
            for (int i = 0; i < _bench.Session.Choices.Count + 1 && _bench.Session.Choice.Item != alt; i++) yield return Tap(Key.D);
            yield return Tap(Key.F);
            yield return Frames(3);
            var afterInstall = bench.Point(path);
            Check(afterInstall.Current == alt, A, "założenie części (D do zamiennika, F zostaw)", "wejście",
                $"w punkcie: {(afterInstall.Current != null ? Strefa.Devices.DeviceAssembly.PartOf(afterInstall.Current)?.DisplayName : "pusto")}, komunikat: {_bench.Session.Message}");

            // Zamknięcie (Backspace w widoku broni).
            yield return Tap(Key.Backspace);
            yield return Until(() => !_bench.IsOpen, 2f);
            yield return Sec(0.4f);
            Check(!_bench.IsOpen && !_pockets.ExternalBusy && !_input.HandsBusy && !_input.UiCursor, A, "Backspace zamyka stół (wstanie)", "wejście",
                $"IsOpen={_bench.IsOpen}, wynik: {_bench.LastResult}");
            Check(_weapon.IsComplete && _weapon.PresetName == "własna", A, "broń po montażu kompletna (konfiguracja „własna”)", "API (stan)",
                $"kompletna={_weapon.IsComplete}, konfiguracja={_weapon.PresetName}, brak: {string.Join(", ", _weapon.Assembly.MissingRequired())}");
        }

        // ---------- 4. Strzelanie ----------

        private static bool _apiTrigger;
        private static string TriggerHow => _apiTrigger ? "API (spust), celowanie API" : "wejście (LPM), celowanie API";

        /// <summary>LPM; gdy kursor w batch się nie blokuje – jednorazowe wciśnięcie spustu przez pole WeaponShooter._pressed.</summary>
        private static IEnumerator PullTrigger()
        {
            if (!_apiTrigger) { yield return Click(true); yield break; }
            var f = typeof(WeaponShooter).GetField("_pressed", BindingFlags.NonPublic | BindingFlags.Instance);
            f.SetValue(_shooter, true);
            yield return Frames(2);
        }

        private static IEnumerator Shooting()
        {
            const string A = "Strzelanie";
            var targets = UnityEngine.Object.FindObjectsByType<RangeTarget>(FindObjectsSortMode.None);
            RangeTarget target = null; Vector3 plate = default, stand = default;
            foreach (var t in targets.OrderBy(t => t.transform.position.z))
            {
                var c = t.Plate != null ? t.Plate.bounds.center : t.transform.position + Vector3.up * 1.5f;
                foreach (var sign in new[] { -1f, 1f })
                {
                    var n = t.Plate != null ? t.Plate.transform.forward : t.transform.forward;
                    n.y = 0f; n.Normalize();
                    var s = c + n * sign * 8f; s.y = 0f;
                    if (!Physics.Raycast(s + Vector3.up * 1.6f, (c - (s + Vector3.up * 1.6f)).normalized, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (t.Plate != null && hit.collider.transform != t.Plate.transform) continue;
                    target = t; plate = c; stand = s; break;
                }
                if (target != null) break;
            }
            if (!Check(target != null, A, "tarcza na strzelnicy z wolną linią strzału", "API", target != null ? $"{target.Label} {plate:F1}, stanowisko {stand:F1}" : "brak")) yield break;
            yield return TeleportTo(stand, YawTo(stand, plate));
            yield return AimAt(plate, 10);

            if (!_input.CursorLocked) { yield return Click(true); yield return Frames(3); }
            Log($"Kursor po LPM: {Cursor.lockState}");
            if (!_input.CursorLocked)
            {
                // W batch brak okna: LPM nie blokuje kursora. Próba ustawienia wprost (środowisko, nie logika gry).
                Cursor.lockState = CursorLockMode.Locked;
                yield return Frames(3);
                Log($"Kursor po ustawieniu wprost: {Cursor.lockState}");
            }
            _apiTrigger = !_input.CursorLocked;
            if (_apiTrigger)
                Log("UWAGA: kursor w batch się nie blokuje (Cursor.lockState=None), więc LPM nie daje FirePressedThisFrame; spust przez API (WeaponShooter._pressed), reszta ścieżki strzału bez zmian");
            else Ok(A, "kursor zablokowany (warunek strzału LPM)", "wejście", Cursor.lockState.ToString());

            if (!_handler.Ammo.Chambered || !_handler.Ammo.MagazineInserted)
            {
                Log($"Broń nie gotowa ({_handler.Ammo}): R przed strzałem");
                yield return Tap(Key.R);
                yield return Until(() => _reload.IsReloading, 1f);
                yield return Until(() => !_reload.IsReloading, 8f);
            }
            yield return Until(() => _handler.CanFire, 3f);
            yield return AimAt(plate, 4);
            int shots0 = _shooter.ShotsFired, hits0 = target.Hits, ammo0 = _handler.Ammo.Total;
            Log($"Przed strzałem: amunicja {_handler.Ammo} ({ammo0}), tryb {(_handler.Weapon != null ? _handler.Weapon.Selector.CurrentName : "?")}, CanFire={_handler.CanFire}");
            yield return PullTrigger();
            yield return Sec(0.4f);
            int fired = _shooter.ShotsFired - shots0;
            Check(fired >= 1 && _handler.Ammo.Total == ammo0 - fired, A, "LPM: strzał, amunicja maleje", TriggerHow,
                $"strzałów {fired}, amunicja {ammo0} → {_handler.Ammo.Total} ({_handler.Ammo}), zacięcie: {_shooter.ActiveMalfunction}");
            Check(target.Hits > hits0, A, "trafienie w tarczę", TriggerHow, $"trafienia {hits0} → {target.Hits}, odchyłka {target.LastOffset}");

            // Przeładowanie z ładownicy.
            var inserted = _handler.Ammo.InsertedMagazine as ItemMagazine;
            var oldItem = inserted != null ? inserted.Item : null;
            int oldRounds = inserted != null ? inserted.Rounds : -1;
            var (cntBefore, roundsBefore) = MagazineRules.Count(BodyPockets().Select(x => x.pocket), _handler.Ammo.Capacity, _handler.Ammo.Caliber);
            Log($"Przed R: w broni {(oldItem != null ? oldItem.ToString() : "brak/nie przedmiot")}, w ładownicach {cntBefore} mag. / {roundsBefore} nab.");
            yield return Tap(Key.R);
            yield return Until(() => _reload.IsReloading, 1f);
            bool began = _reload.IsReloading;
            yield return Until(() => !_reload.IsReloading, 10f);
            yield return Sec(0.3f);
            var now = _handler.Ammo.InsertedMagazine as ItemMagazine;
            var oldPocket = oldItem != null ? PocketOf(oldItem) : null;
            Check(began && now != null && now.Item != oldItem && _handler.Ammo.MagazineInserted, A, "R: przeładowanie magazynkiem z ładownicy", "wejście",
                $"nowy w broni: {(now != null ? now.Item.ToString() : "brak")}, amunicja {_handler.Ammo}, stary {(oldItem != null ? oldItem.ToString() : "-")} wrócił do: {Describe(oldPocket)}");
            if (oldItem != null && oldRounds > 0)
                Check(oldPocket != null, A, "częściowy magazynek wraca do ładownicy", "wejście", Describe(oldPocket));

            // Strzał po przeładowaniu (broń po montażu u rusznikarza dalej działa).
            yield return AimAt(plate, 4);
            yield return Until(() => _handler.CanFire, 3f);
            shots0 = _shooter.ShotsFired; hits0 = target.Hits; ammo0 = _handler.Ammo.Total;
            yield return PullTrigger();
            yield return Sec(0.4f);
            fired = _shooter.ShotsFired - shots0;
            Check(fired >= 1 && _handler.Ammo.Total == ammo0 - fired && target.Hits > hits0, A, "strzał po przeładowaniu (broń złożona u rusznikarza)", TriggerHow,
                $"strzałów {fired}, amunicja {ammo0} → {_handler.Ammo.Total}, trafienia {hits0} → {target.Hits}");
        }

        // ---------- 5. Podwójne F przy systemach świata ----------

        private static IEnumerator DoubleFAtWorld()
        {
            const string A = "Ekwipunek";
            var start = _motor.transform.position;
            // Przedmiot do ręki: na wolnej podłodze przy strzelnicy.
            var item = _magDef.CreateItem();
            bool picked = false;
            yield return LookLevel(_motor.transform.eulerAngles.y);
            yield return PickUpFromGround(item, "M4", r => picked = r);
            if (!picked) yield break;

            // Drzwi (niezamknięte).
            var door = UnityEngine.Object.FindObjectsByType<Door>(FindObjectsSortMode.None).FirstOrDefault(d => d.Model.CanOpen) ??
                       UnityEngine.Object.FindObjectsByType<Door>(FindObjectsSortMode.None).FirstOrDefault();
            if (door != null)
            {
                var c = CenterOf(door);
                bool ok = false;
                yield return ApproachUntil(c, new[] { 1.0f, 1.2f }, () => _doors.Focus == door, r => ok = r);
                if (ok)
                {
                    bool open0 = door.Model.IsOpen;
                    yield return DoubleF();
                    yield return Sec(0.8f);
                    Check(_pockets.Held == item, A, $"podwójne F przy drzwiach ({door.Label}) nie chowa przedmiotu", "wejście",
                        $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, drzwi otwarte: {open0} → {door.Model.IsOpen} (każde F to otwórz/zamknij)");
                }
                else Fail(A, "podejście do drzwi", "API (teleport)", door.Label);
            }
            else Fail(A, "drzwi w scenie", "API", "brak");

            // Punkt kotwiczny liny.
            var anchor = RopeAnchor.All.FirstOrDefault(a => a != null && !a.Deployed);
            if (anchor != null)
            {
                var col = anchor.GetComponentInChildren<Collider>();
                var p = col != null ? col.bounds.center : anchor.transform.position;
                bool ok = false;
                yield return ApproachUntil(p, new[] { 0.8f, 1.1f, 1.4f }, () => RopeFocus() == anchor, r => ok = r);
                if (ok)
                {
                    yield return DoubleF();
                    yield return Sec(0.8f);
                    Check(_pockets.Held == item, A, $"podwójne F przy punkcie kotwicznym ({anchor.Label}) nie chowa przedmiotu", "wejście",
                        $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}");
                }
                else Fail(A, "podejście do punktu kotwicznego", "API (teleport)", anchor.Label);
            }
            else Fail(A, "punkt kotwiczny w scenie", "API", "brak");

            // Obóz (ognisko).
            _verbose = true;
            var fire = UnityEngine.Object.FindObjectsByType<CampSpot>(FindObjectsSortMode.None).FirstOrDefault(s => s.Kind == CampSpotKind.Fire);
            if (fire != null)
            {
                var c = CenterOf(fire);
                bool ok = false;
                yield return ApproachUntil(c, new[] { 2.5f, 2.0f }, () => _camp.Focus == fire && !_pockets.ModeActive, r => ok = r);
                if (ok)
                {
                    yield return DoubleF();
                    yield return Sec(0.8f);
                    Check(_pockets.Held == item, A, "podwójne F przy ognisku nie chowa przedmiotu", "wejście",
                        $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, menu otwarte: {_input.MenuOpen}");
                    if (_input.MenuOpen) { yield return Tap(Key.R); yield return Sec(0.3f); }
                }
                else Fail(A, "podejście do ogniska", "API (teleport)", fire.Label);
            }
            else Fail(A, "ognisko w scenie", "API", "brak");

            _verbose = false;
            // Zbrojownia (skrzynka z przedmiotami).
            var sup = Station(ArmoryStationKind.Supplies) ?? Station(ArmoryStationKind.Wardrobe);
            if (sup != null)
            {
                var c = CenterOf(sup);
                bool ok = false;
                yield return ApproachUntil(new Vector3(c.x, sup.transform.position.y, c.z), new[] { 0.9f, 1.1f, 1.3f }, () => _armory.Focus == sup, r => ok = r);
                if (ok)
                {
                    yield return DoubleF();
                    yield return Sec(0.8f);
                    Check(_pockets.Held == item, A, $"podwójne F przy stanowisku zbrojowni ({sup.Label}) nie chowa przedmiotu", "wejście",
                        $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, menu: {_input.MenuOpen}, komunikat: {_armory.Message}");
                    if (_input.MenuOpen) { yield return Tap(Key.R); yield return Sec(0.3f); }
                }
                else Fail(A, "podejście do stanowiska zbrojowni", "API (teleport)", sup.Label);
            }

            // Stół rusznikarza.
            var gs = UnityEngine.Object.FindFirstObjectByType<GunsmithStation>();
            if (gs != null)
            {
                var aim = gs.Top != null ? gs.Top.position : CenterOf(gs);
                bool ok = false;
                yield return ApproachUntil(aim, new[] { 1.0f, 1.3f, 1.6f, 2.0f }, () => _bench.Focus == gs, r => ok = r);
                if (ok)
                {
                    yield return DoubleF();
                    yield return Sec(0.8f);
                    Check(_pockets.Held == item, A, "podwójne F przy stole rusznikarza nie chowa przedmiotu", "wejście",
                        $"Held={(_pockets.Held != null ? _pockets.Held.ToString() : "null")}, stół otwarty: {_bench.IsOpen}");
                    if (_bench.IsOpen)
                    {
                        if (_bench.Session.Path != null) { yield return Tap(Key.Backspace); yield return Frames(2); }
                        yield return Tap(Key.Backspace);
                        yield return Until(() => !_bench.IsOpen, 2f);
                    }
                }
                else Fail(A, "podejście do stołu rusznikarza", "API (teleport)", "");
            }

            // Kontrola: z dala od wszystkiego podwójne F chowa.
            yield return TeleportTo(start, _motor.transform.eulerAngles.y);
            yield return Sec(0.5f);
            if (_pockets.Held == item)
            {
                // Ładownice karabinowe znów pełne (magazynki z testów): jedno miejsce zwalniamy przez API.
                var rifle = Candidates().FirstOrDefault(c => c.Kind == StowSlotKind.RifleMagazinePouch && !c.Pocket.CanAdd(item)).Pocket;
                var freed = rifle?.Items.FirstOrDefault(i => i.Definition is MagazineDefinition && !ReferenceEquals(i, item));
                if (!Candidates().Any(c => c.Pocket.CanAdd(item)) && freed != null) { rifle.Remove(freed); Log($"Zwolniono miejsce (API) w {Describe(rifle)}"); }
                yield return DoubleF();
                yield return Until(() => _pockets.Held == null && !_pockets.Busy, 4f);
                Check(_pockets.Held == null && PocketOf(item) != null, A, "kontrola: z dala od celów podwójne F chowa", "wejście", Describe(PocketOf(item)));
            }
        }
    }
}
