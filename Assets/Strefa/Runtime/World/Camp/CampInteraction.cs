using System;
using System.Collections.Generic;
using System.IO;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Obóz jako scenka: patrzysz na namiot, ognisko albo wejście, F otwiera pierścień czynności tego miejsca
    /// (<see cref="CampNight"/>). Czynności zjadają czas nocy, sen trwa do świtu i zapisuje grę. Śmierć wraca do ostatniego
    /// noclegu (<see cref="PlayerWounds.DeathHandler"/>). Zapis: plik JSON w <see cref="Application.persistentDataPath"/>.
    /// </summary>
    [DefaultExecutionOrder(8)]
    public sealed class CampInteraction : MonoBehaviour
    {
        public const string SaveFileName = "strefa_nocleg.json";

        public CampSettings Settings;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private PlayerWounds wounds;
        [SerializeField] private PlayerMotor motor;
        [Tooltip("Zasięg wzroku do miejsca w obozie (m).")]
        public float Reach = 3f;

        private readonly RingSession _radial = new RingSession();
        private readonly List<CampActivity> _options = new List<CampActivity>();
        private CampSpot _focus, _open;
        private LookController _look;
        private ModularWeapon _weapon;
        private bool _setBusy;
        private GUIStyle _hint;

        public static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        public bool HasSave => File.Exists(SavePath);
        public CampSpot Focus => _focus;

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, PlayerVitals playerVitals,
            PlayerWounds playerWounds, PlayerMotor playerMotor, CampSettings settings)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; vitals = playerVitals; wounds = playerWounds; motor = playerMotor; Settings = settings;
        }

        private void Start()
        {
            _look = GetComponent<LookController>();
            _weapon = GetComponentInChildren<ModularWeapon>(true);
            if (wounds != null) wounds.DeathHandler = OnDeath;
        }

        private void OnDisable() => Close();

        private void Update()
        {
            if (input == null || eye == null || Settings == null) return;
            if (_open != null)
            {
                _radial.Tick();
                if (!_radial.IsOpen) Close();
                return;
            }
            bool pocketsMode = pockets != null && (pockets.ModeActive || pockets.Busy || pockets.ExternalBusy);
            _focus = pocketsMode ? null : FindSpot();
            if (_focus != null && pockets != null) pockets.ClaimInteract();
            if (_focus != null && input.InteractPressedThisFrame) OpenMenu(_focus);
        }

        private CampSpot FindSpot()
        {
            var hits = Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            CampSpot best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<CampSpot>();
            }
            return best;
        }

        private float Hour => GameClock.Current.Hours;
        private WoundsStatus Status => vitals != null ? vitals.Get<WoundsStatus>() : null;

        private void OpenMenu(CampSpot spot)
        {
            _options.Clear();
            var entries = new List<RadialEntry>();
            foreach (var a in Settings.At(spot.Kind))
            {
                _options.Add(a);
                bool can = CampNight.Refusal(Settings, a, Hour, Status, _weapon != null, HasSave) == null;
                float h = CampNight.HoursOf(Settings, a, Hour);
                string time = a.Kind == CampActivityKind.LoadSave ? "" : $" ({h:0.#} h)";
                string warn = a.Kind == CampActivityKind.Sleep && Status != null && Status.TotalBleed > 0f ? " – krwawisz!" : "";
                entries.Add(new RadialEntry(a.Label + time + warn, IconOf(a.Kind), can));
            }
            if (_options.Count == 0) { Show($"{spot.Label}: nic tu do zrobienia."); return; }
            _open = spot;
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
            string title = CampNight.IsNight(Settings, Hour)
                ? $"{spot.Label}   {GameClock.Current}, do świtu {CampNight.HoursUntilDawn(Settings, Hour):0.#} h"
                : $"{spot.Label}   {GameClock.Current}, zmrok o {CampNight.Clock(Settings.DuskHour)}";
            _radial.Wheel = true;
            _radial.StepTime = 0.12f;
            _radial.Hint = "E / Q / kółko: obróć   F / LPM: wybierz   R / PPM: zamknij";
            _radial.Open(input, _look, title, entries, Apply);
            if (!_radial.IsOpen) Close();
        }

        private static RadialIcon IconOf(CampActivityKind kind) => kind switch
        {
            CampActivityKind.TreatWounds or CampActivityKind.RemoveTourniquet => RadialIcon.Medical,
            CampActivityKind.ServiceWeapon => RadialIcon.Weapon,
            CampActivityKind.LoadSave => RadialIcon.Document,
            _ => RadialIcon.Survival,
        };

        private void Close()
        {
            _radial.Close();
            _open = null;
            _options.Clear();
            if (_setBusy && pockets != null) pockets.ExternalBusy = false;
            _setBusy = false;
        }

        private void Apply(int index)
        {
            if (index < 0 || index >= _options.Count || vitals == null) return;
            var a = _options[index];
            string refusal = CampNight.Refusal(Settings, a, Hour, Status, _weapon != null, HasSave);
            if (refusal != null) { Show(refusal); return; }
            try
            {
                if (a.Kind == CampActivityKind.LoadSave) { Show(Load() ? "Wczytano ostatni nocleg." : "Nie udało się wczytać zapisu."); return; }
                string message = CampNight.Apply(Settings, a, vitals.Model, GameClock.Current);
                if (a.Kind == CampActivityKind.ServiceWeapon && _weapon != null) _weapon.Clean();
                if (a.Kind == CampActivityKind.Sleep && Status != null && !Status.Dead) message += Save() ? " Gra zapisana." : " Zapis się nie udał.";
                Show($"{GameClock.Current}  {message}");
            }
            catch (Exception e) { Show($"Błąd: {e.Message}"); Debug.LogException(e); }
        }

        public bool Save()
        {
            try
            {
                float yaw = _look != null ? _look.State.BodyYaw : transform.eulerAngles.y;
                File.WriteAllText(SavePath, CampSave.Capture(vitals.Model, GameClock.Current, transform.position, yaw).ToJson());
                return true;
            }
            catch (Exception e) { Debug.LogWarning($"[Strefa] Zapis noclegu: {e.Message}"); return false; }
        }

        public bool Load()
        {
            try
            {
                var save = HasSave ? CampSave.FromJson(File.ReadAllText(SavePath)) : null;
                if (save == null || vitals == null) return false;
                int missing = save.Restore(vitals.Model, GameClock.Current, id => wounds != null && wounds.Catalog != null ? wounds.Catalog.Get(id) : null);
                if (missing > 0) Debug.LogWarning($"[Strefa] Zapis: {missing} nieznanych ran pominięto.");
                if (motor != null) motor.Teleport(save.Position);
                if (_look != null) _look.SetBodyYaw(save.Yaw);
                return true;
            }
            catch (Exception e) { Debug.LogWarning($"[Strefa] Wczytanie noclegu: {e.Message}"); return false; }
        }

        private bool OnDeath()
        {
            if (!HasSave || !Load()) return false;
            Show("Wykrwawiłeś się. Wracasz do ostatniego noclegu.", 6f);
            return true;
        }

        private void Show(string text, float seconds = 4f)
        {
            if (wounds != null) wounds.Show(text, seconds);
            else Debug.Log($"[Strefa] {text}");
        }

        private void OnGUI()
        {
            if (_focus == null || _open != null) return;
            _hint ??= new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            var content = new GUIContent($"{_focus.Label}   F: czynności   ({GameClock.Current})");
            var size = _hint.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.5f + 40f, size.x, size.y), content, _hint);
        }
    }
}
