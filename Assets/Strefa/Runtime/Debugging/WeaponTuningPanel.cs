using System;
using System.Collections.Generic;
using Strefa.Player;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Debugging
{
    /// <summary>
    /// Strzelnica do strojenia broni: wybór konfiguracji, suwaki odrzutu, kołysania, celowania i obu chwytów (wypoczęty / zmęczony),
    /// statusy gracza do sprawdzenia różnicy i rozrzut ostatniej serii na tarczy. Zmiany działają od razu na definicji broni;
    /// „Zapisz” utrwala je w assecie (w edytorze), „Cofnij” wraca do ostatnio zapisanych. „Osobne strojenie” robi kopię definicji
    /// tylko dla tej broni (<see cref="WeaponDefinition.HandlingOverrides"/>). F1 pokazuje i chowa panel; Esc zwalnia kursor.
    /// </summary>
    public sealed class WeaponTuningPanel : MonoBehaviour
    {
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private ModularWeapon modular;
        [SerializeField] private PlayerVitals vitals;
        [Tooltip("Tarcza, której rozrzut pokazuje panel.")]
        [SerializeField] private RangeTarget target;
        [SerializeField] private bool open;
        [SerializeField] private Key toggleKey = Key.F1;

        private Rect _rect = new Rect(12f, 12f, 420f, 0f);
        private Vector2 _scroll;
        private string _snapshot;
        private WeaponDefinition _snapshotOf;
        private bool _pinHeart, _pinFatigue, _pinArms;
        private float _heart = 65f, _fatigue, _arms;
        private string _status = "";
        private readonly HashSet<string> _folded = new HashSet<string> { "Chwyt zmęczony", "Kołysanie od myszy" };

        public bool Open { get => open; set => open = value; }

        public void Configure(WeaponHandler weaponHandler, ModularWeapon weapon, PlayerVitals playerVitals, RangeTarget rangeTarget, bool startOpen)
        {
            handler = weaponHandler; modular = weapon; vitals = playerVitals; target = rangeTarget; open = startOpen;
        }

        private WeaponDefinition Def => handler != null && handler.Weapon != null ? handler.Weapon.Definition : null;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[toggleKey].wasPressedThisFrame) open = !open;
            if (!open) { PlayerInputReader.UiCapturesMouse = false; return; }

            var def = Def;
            if (def != _snapshotOf) TakeSnapshot(def);

            if (vitals != null)
            {
                if (_pinHeart && vitals.Get<HeartRateStatus>() is { } heart) heart.Value = _heart;
                if (_pinFatigue && vitals.Get<LongFatigueStatus>() is { } fatigue) fatigue.Value = _fatigue;
                if (_pinArms && vitals.Get<ArmFatigueStatus>() is { } arms) arms.Value = _arms;
            }
        }

        private void OnDisable() => PlayerInputReader.UiCapturesMouse = false;

        private void TakeSnapshot(WeaponDefinition def)
        {
            _snapshotOf = def;
            _snapshot = def != null ? JsonUtility.ToJson(def) : null;
        }

        private void OnGUI()
        {
            if (!open) return;
            _rect.height = Screen.height - 24f;
            Vector2 mouse = Event.current.mousePosition;
            PlayerInputReader.UiCapturesMouse = _rect.Contains(mouse) && Cursor.lockState != CursorLockMode.Locked;
            GUILayout.BeginArea(_rect, GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("<b>Strzelnica: strojenie broni</b>  (F1 chowa, Esc zwalnia kursor)", Rich());
            DrawWeaponPicker();
            var def = Def;
            if (def == null) { GUILayout.Label("Brak broni."); End(); return; }
            DrawButtons(def);
            DrawVitals();
            DrawSpread();

            Section("Odrzut: wymuszenie (strzał)", () =>
            {
                var f = def.Forcing;
                GUILayout.Label($"Pęd strzału: {handler.ShotMomentum:0.00} N·s (kaliber {(handler.Weapon.CaliberName.Length > 0 ? handler.Weapon.CaliberName : "z definicji")}, części ×{handler.Weapon.RecoilScale:0.00})");
                f.BulletMass = Slider("Pocisk (g), gdy kaliber spoza tabeli", f.BulletMass, 1f, 35f);
                f.MuzzleVelocity = Slider("Prędkość wylotowa (m/s)", f.MuzzleVelocity, 200f, 1100f, "0");
                f.PowderMass = Slider("Proch (g)", f.PowderMass, 0.1f, 4f);
                f.GasVelocityFactor = Slider("Prędkość gazów (× pocisku)", f.GasVelocityFactor, 1f, 2.2f);
                f.PrimaryDuration = Slider("Impuls główny (s)", f.PrimaryDuration, 0.001f, 0.03f, "0.000");
                f.SecondaryShare = Slider("Część wtórna (zamek w bufor)", f.SecondaryShare, 0f, 0.9f);
                f.SecondaryDelay = Slider("Opóźnienie wtórnego (s)", f.SecondaryDelay, 0f, 0.08f, "0.000");
                f.SecondaryDuration = Slider("Czas wtórnego (s)", f.SecondaryDuration, 0.002f, 0.08f, "0.000");
                var rig = handler.Weapon;
                GUILayout.Label($"Tryby ognia (X): {string.Join(", ", System.Linq.Enumerable.Select(rig.Selector.Modes, m => FireSelector.DisplayName(m, rig.Selector.BurstLength)))}; teraz {rig.Selector.CurrentName}");
                if (rig.CyclicRate > 0f)
                    rig.CyclicRate = Slider("Szybkostrzelność (strz./min, z konfiguracji; do próby, nie zapisuje się)", rig.CyclicRate, 20f, 1200f, "0");
                else
                    def.FireInterval = Slider("Odstęp strzałów (s)", def.FireInterval, 0.04f, 0.5f, "0.000");
            });
            Section("Odrzut: broń i regulatory PID", () =>
            {
                def.BoreHeight = Slider("Oś lufy nad kolbą (m)", def.BoreHeight, 0f, 0.12f, "0.000");
                def.GyrationRadius = Slider("Promień bezwładności (m)", def.GyrationRadius, 0.1f, 0.6f, "0.00");
                def.YawTorqueRatio = Slider("Moment w bok (×)", def.YawTorqueRatio, 0f, 1f);
                Pid("Tył", def.LinearPid, 6000f, 100f, 300f);
                Pid("Podrzut", def.PitchPid, 200f, 150f, 15f);
                Pid("Bok", def.YawPid, 200f, 150f, 15f);
                DrawResponse();
            });
            Section("Celowanie", () =>
            {
                def.AdsSpeed = Slider("Szybkość ADS (1/s)", def.AdsSpeed, 1f, 12f);
                def.AdsFov = Slider("Pole widzenia ADS (°)", def.AdsFov, 20f, 75f, "0");
                def.AdsSwayScale = Slider("Kołysanie w ADS (×)", def.AdsSwayScale, 0f, 1f);
            });
            Section("Kołysanie od myszy", () =>
            {
                def.SwayPerDegree = Slider("Na stopień obrotu", def.SwayPerDegree, 0f, 2f);
                def.MaxSwayDegrees = Slider("Maksimum (°)", def.MaxSwayDegrees, 0f, 15f);
                def.SwaySmoothTime = Slider("Wygładzenie (s)", def.SwaySmoothTime, 0.01f, 0.3f, "0.000");
            });
            Section("Chwyt wypoczęty", () =>
            {
                def.RestedHandReach = Slider("Dłoń dalej po łożu (m)", def.RestedHandReach, 0f, 0.15f, "0.000");
                def.RestedLean = Slider("Pochylenie (°)", def.RestedLean, 0f, 15f);
                def.RestedSwayScale = Slider("Kołysanie (×)", def.RestedSwayScale, 0.3f, 1.5f);
                def.RestedGripGain = Slider("Wzmocnienie PID (×)", def.RestedGripGain, 0.3f, 2f);
                def.RestedAdsSpeedScale = Slider("ADS (×)", def.RestedAdsSpeedScale, 0.5f, 1.5f);
            });
            Section("Chwyt zmęczony", () =>
            {
                def.TiredHandBack = Slider("Dłoń bliżej (bez punktu magazynka)", def.TiredHandBack, 0f, 1f);
                def.TiredHandOffset.y = Slider("Dłoń przy gnieździe: wysokość (m)", def.TiredHandOffset.y, -0.1f, 0.1f, "0.000");
                def.TiredHandOffset.z = Slider("Dłoń przy gnieździe: przód (m)", def.TiredHandOffset.z, -0.1f, 0.1f, "0.000");
                def.TiredStockOffset.y = Slider("Kolba nad dołkiem (m)", def.TiredStockOffset.y, -0.05f, 0.06f, "0.000");
                def.TiredStockOffset.z = Slider("Broń bliżej ciała (m)", def.TiredStockOffset.z, -0.1f, 0.02f, "0.000");
                def.TiredSwayScale = Slider("Kołysanie (×)", def.TiredSwayScale, 0.5f, 2f);
                def.TiredGripGain = Slider("Wzmocnienie PID (×)", def.TiredGripGain, 0.3f, 2f);
                def.TiredAdsSpeedScale = Slider("ADS (×)", def.TiredAdsSpeedScale, 0.5f, 1.5f);
            });
            Section("Masa (bez części modułowych)", () =>
            {
                def.Mass = Slider("Masa (kg)", def.Mass, 0.5f, 12f);
                def.CenterOfMass = Slider("Środek masy od kolby (m)", def.CenterOfMass, 0.1f, 0.8f, "0.00");
                if (handler.Weapon != null) GUILayout.Label($"Bieżąca broń: {handler.Weapon.Mass:0.00} kg, moment {handler.Weapon.HoldMoment:0.00} kg·m");
            });
            End();
        }

        private static void Pid(string axis, PidGains g, float kpMax, float kiMax, float kdMax)
        {
            g.Kp = Slider($"{axis}: Kp", g.Kp, 0f, kpMax, "0.0");
            g.Ki = Slider($"{axis}: Ki", g.Ki, 0f, kiMax, "0.0");
            g.Kd = Slider($"{axis}: Kd", g.Kd, 0f, kdMax, "0.00");
        }

        // Odpowiedź na ostatni strzał: podrzut lufy (°) przez 0,6 s.
        private const int ResponseSamples = 120;
        private readonly float[] _response = new float[ResponseSamples];
        private float _responseShot = -1f;

        private void LateUpdate()
        {
            if (handler == null) return;
            float since = Time.time - handler.LastShotTime;
            if (since < 0f || since > 0.6f) return;
            if (!Mathf.Approximately(_responseShot, handler.LastShotTime)) { System.Array.Clear(_response, 0, _response.Length); _responseShot = handler.LastShotTime; }
            int i = Mathf.Clamp((int)(since / 0.6f * ResponseSamples), 0, ResponseSamples - 1);
            _response[i] = -handler.Recoil.Angles.x;
        }

        private void DrawResponse()
        {
            float peak = 0.5f;
            foreach (var v in _response) peak = Mathf.Max(peak, Mathf.Abs(v));
            GUILayout.Label($"Podrzut po ostatnim strzale (0–0,6 s), szczyt {peak:0.00}°");
            Rect r = GUILayoutUtility.GetRect(360f, 80f, GUILayout.ExpandWidth(false));
            GUI.Box(r, GUIContent.none);
            float zero = r.y + r.height * 0.75f;
            GUI.DrawTexture(new Rect(r.x, zero, r.width, 1f), Texture2D.whiteTexture);
            float w = r.width / ResponseSamples;
            var old = GUI.color;
            GUI.color = new Color(1f, 0.8f, 0.2f);
            for (int i = 0; i < ResponseSamples; i++)
            {
                float y = zero - _response[i] / peak * r.height * 0.7f;
                GUI.DrawTexture(new Rect(r.x + i * w, Mathf.Min(y, zero), Mathf.Max(1f, w), Mathf.Max(1f, Mathf.Abs(zero - y))), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private void End()
        {
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawWeaponPicker()
        {
            if (modular == null || modular.Presets.Count == 0) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀", GUILayout.Width(30f))) modular.BuildPreset(modular.PresetIndex - 1);
            GUILayout.Label($"<b>{modular.PresetName}</b> ({modular.PresetIndex + 1}/{modular.Presets.Count})", Rich());
            if (GUILayout.Button("▶", GUILayout.Width(30f))) modular.BuildPreset(modular.PresetIndex + 1);
            GUILayout.EndHorizontal();
        }

        private void DrawButtons(WeaponDefinition def)
        {
            var baseDef = modular != null ? modular.BaseDefinition : def;
            bool own = baseDef != null && def != baseDef;
            GUILayout.Label(own ? "Strojenie: osobne dla tej broni" : "Strojenie: wspólne (zmiany działają na wszystkie bronie bez osobnego)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Zapisz")) { Save(def); TakeSnapshot(def); _status = "Zapisano."; }
            if (GUILayout.Button("Cofnij") && _snapshot != null) { JsonUtility.FromJsonOverwrite(_snapshot, def); _status = "Cofnięto do zapisanych."; }
#if UNITY_EDITOR
            if (!own && modular != null && modular.CurrentPreset != null && GUILayout.Button("Osobne strojenie"))
            {
                var copy = WeaponTuningStore.CreateOverride(baseDef, modular.CurrentPreset.DisplayName);
                if (copy != null) { modular.ApplyHandling(modular.CurrentPreset); _status = $"Osobne strojenie: {copy.name}"; }
            }
            if (own && GUILayout.Button("Wróć do wspólnego"))
            {
                WeaponTuningStore.RemoveOverride(baseDef, modular.CurrentPreset != null ? modular.CurrentPreset.DisplayName : null);
                modular.ApplyHandling(modular.CurrentPreset);
                _status = "Broń używa wspólnego strojenia (kopia zostaje w projekcie).";
            }
#endif
            GUILayout.EndHorizontal();
            if (_status.Length > 0) GUILayout.Label(_status);
        }

        private static void Save(WeaponDefinition def)
        {
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(def);
            UnityEditor.AssetDatabase.SaveAssets();
#endif
        }

        private void DrawVitals()
        {
            if (vitals == null) return;
            Section("Statusy gracza", () =>
            {
                var heart = vitals.Get<HeartRateStatus>();
                var fatigue = vitals.Get<LongFatigueStatus>();
                var arms = vitals.Get<ArmFatigueStatus>();
                if (heart != null) Pinned("Tętno (BPM)", ref _heart, ref _pinHeart, heart.Value, 55f, 190f, "0");
                if (fatigue != null) Pinned("Zmęczenie długie", ref _fatigue, ref _pinFatigue, fatigue.Value, 0f, 1f, "0.00");
                if (arms != null) Pinned("Zmęczenie rąk", ref _arms, ref _pinArms, arms.Value, 0f, 1f, "0.00");
                GUILayout.Label($"Chwyt: {(handler.GripFatigue < 0.5f ? "wypoczęty" : "zmęczony")} ({handler.GripFatigue:0.00}), pochylenie {handler.ShootingLean:0.0}°");
            });
        }

        private void Pinned(string label, ref float value, ref bool pin, float live, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            pin = GUILayout.Toggle(pin, "trzymaj", GUILayout.Width(70f));
            if (!pin) value = live;
            GUILayout.Label($"{label}: {value.ToString(format)}", GUILayout.Width(170f));
            float v = GUILayout.HorizontalSlider(value, min, max);
            if (!Mathf.Approximately(v, value)) { value = v; pin = true; }
            GUILayout.EndHorizontal();
        }

        private void DrawSpread()
        {
            if (target == null) return;
            Section($"Rozrzut: tarcza {target.Label}", () =>
            {
                var hits = target.Recent;
                float spread = RangeTarget.ExtremeSpread(hits);
                Vector2 mean = Vector2.zero;
                foreach (var h in hits) mean += h;
                if (hits.Count > 0) mean /= hits.Count;
                float distance = Mathf.Max(1f, Vector3.Distance(target.transform.position, handler.transform.position));
                GUILayout.Label($"Trafień w serii: {hits.Count}, rozrzut {spread * 100f:0.0} cm ({spread / distance * 3437.75f:0.0} MOA), środek serii {mean.x * 100f:0} / {mean.y * 100f:0} cm");
                Rect r = GUILayoutUtility.GetRect(180f, 180f, GUILayout.ExpandWidth(false));
                GUI.Box(r, GUIContent.none);
                const float scale = 400f; // px na metr (pole 45 × 45 cm)
                Vector2 c = r.center;
                GUI.DrawTexture(new Rect(c.x - 0.5f, r.y, 1f, r.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, c.y - 0.5f, r.width, 1f), Texture2D.whiteTexture);
                for (int i = 0; i < hits.Count; i++)
                {
                    Vector2 p = c + new Vector2(hits[i].x, -hits[i].y) * scale;
                    if (!r.Contains(p)) continue;
                    var old = GUI.color;
                    GUI.color = i == hits.Count - 1 ? Color.yellow : Color.red;
                    GUI.DrawTexture(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), Texture2D.whiteTexture);
                    GUI.color = old;
                }
                if (GUILayout.Button("Wyczyść tarczę")) target.ClearRecent();
            });
        }

        private void Section(string title, Action body)
        {
            bool folded = _folded.Contains(title);
            if (GUILayout.Button($"{(folded ? "▸" : "▾")} {title}", GUI.skin.label)) { if (folded) _folded.Remove(title); else _folded.Add(title); }
            if (_folded.Contains(title)) return;
            GUILayout.BeginVertical(GUI.skin.box);
            body();
            GUILayout.EndVertical();
        }

        private static float Slider(string label, float value, float min, float max, string format = "0.00")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value.ToString(format)}", GUILayout.Width(230f));
            float v = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return v;
        }

        private static GUIStyle _rich;
        private static GUIStyle Rich() => _rich ??= new GUIStyle(GUI.skin.label) { richText = true };
    }
}
