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

            Section("Odrzut", () =>
            {
                def.RecoilPitch = Slider("W górę (°)", def.RecoilPitch, 0f, 8f);
                def.RecoilBack = Slider("Do tyłu (m)", def.RecoilBack, 0f, 0.08f, "0.000");
                def.RecoilYawJitter = Slider("W bok losowo (°)", def.RecoilYawJitter, 0f, 3f);
                def.RecoilRiseTime = Slider("Narastanie impulsu (s)", def.RecoilRiseTime, 0f, 0.1f, "0.000");
                def.RecoilRecoverTime = Slider("Powrót (s)", def.RecoilRecoverTime, 0.02f, 0.4f, "0.000");
                def.FireInterval = Slider("Odstęp strzałów (s)", def.FireInterval, 0.04f, 0.5f, "0.000");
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
                def.RestedRecoilScale = Slider("Odrzut (×)", def.RestedRecoilScale, 0.3f, 1.5f);
                def.RestedRecoilRiseTime = Slider("Narastanie impulsu (s)", def.RestedRecoilRiseTime, 0f, 0.1f, "0.000");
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
                def.TiredRecoilScale = Slider("Odrzut (×)", def.TiredRecoilScale, 0.5f, 2f);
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
