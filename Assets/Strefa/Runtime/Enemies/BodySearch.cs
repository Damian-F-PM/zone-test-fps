using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Przeszukanie ciała przez gracza. Kucnij przy martwym przeciwniku, spójrz na niego i naciśnij F: krótkie mrugnięcie
    /// (ekran gaśnie na <see cref="BlinkTime"/>), w nim ciało układa się na plecach (<see cref="EnemyBody.LayOut"/>), a plecak
    /// ląduje obok jako zwykły plecak (przeszukuje się go jak każdy plecak w świecie). Potem pierścień kieszeni ciała:
    /// wybór kieszeni (szybki obrót), a w niej ten sam pierścień co w kieszeniach gracza (1 s na krok; kieszeń pod ciałem
    /// albo zakryta 3× wolniej, <see cref="CorpseSearch"/>). Wybrany przedmiot trafia do ręki (V chowa, G upuszcza).
    /// R / PPM / Esc w kieszeni wraca do listy kieszeni.
    /// </summary>
    [DefaultExecutionOrder(31)]
    public sealed class BodySearch : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;

        [Tooltip("Zasięg od gracza do bioder ciała (m, w poziomie).")]
        public float Reach = 1.6f;
        [Tooltip("Największy kąt od kierunku patrzenia do ciała (°).")]
        public float LookAngle = 40f;
        [Tooltip("Czas zgaszenia i rozjaśnienia ekranu przy mrugnięciu (s, każdy).")]
        public float BlinkTime = 0.15f;
        [Tooltip("Krok pierścienia w kieszeni ciała (s), jak w kieszeniach gracza; ukryta kieszeń 3× dłużej.")]
        public float PocketStepTime = 1f;
        [Tooltip("Krok pierścienia z listą kieszeni (s): wybór, gdzie sięgnąć, jest szybki.")]
        public float ListStepTime = 0.25f;

        private readonly RingSession _ring = new RingSession();
        private readonly List<SearchSpot> _spots = new List<SearchSpot>();
        private EnemyBody _focus, _open;
        private float _blink = -1f;
        private bool _laidDuringBlink, _setBusy;
        private string _message;
        private float _messageTimer;
        private GUIStyle _style;

        public EnemyBody Focus => _focus;
        public RingSession Ring => _ring;
        public bool Blinking => _blink >= 0f;

        public void Configure(PlayerInputReader reader, LookController lookController, PlayerMotor playerMotor, Transform eyePoint,
            PocketInteraction pocketInteraction, Equipment playerEquipment)
        {
            input = reader; look = lookController; motor = playerMotor; eye = eyePoint; pockets = pocketInteraction; equipment = playerEquipment;
        }

        private void OnDisable() => Close();

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            if (input == null || eye == null) return;

            if (_blink >= 0f) { TickBlink(); return; }
            if (_ring.IsOpen) { _ring.Tick(); if (!_ring.IsOpen && _open != null && !_reopening) Close(); _reopening = false; return; }

            _focus = FindBody();
            if (pockets != null) pockets.ExternalInteractTarget = _focus != null && _focus.Dead;
            if (_focus == null || !input.InteractPressedThisFrame) return;
            if (pockets != null && (pockets.Busy || pockets.ExternalBusy || pockets.RadialOpen || pockets.Focus != null)) return;
            if (motor != null && !motor.Low) { Show("Kucnij (C) albo połóż się, żeby przeszukać ciało."); return; }
            Begin(_focus);
        }

        private bool _reopening;

        /// <summary>Martwe ciało w zasięgu, na które patrzy gracz (najbliżej kierunku patrzenia).</summary>
        private EnemyBody FindBody()
        {
            EnemyBody best = null;
            float bestAngle = LookAngle;
            foreach (var body in EnemyBody.All)
            {
                if (body == null || !body.Dead || body.Hips == null) continue;
                var flat = body.Hips.position - transform.position;
                flat.y = 0f;
                if (flat.magnitude > Reach) continue;
                float angle = Vector3.Angle(eye.forward, body.Hips.position - eye.position);
                if (angle <= bestAngle) { bestAngle = angle; best = body; }
            }
            return best;
        }

        private void Begin(EnemyBody body)
        {
            _open = body;
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
            if (body.LaidOut) { OpenList(0); return; }
            _blink = 0f;
            _laidDuringBlink = false;
        }

        /// <summary>Mrugnięcie: ekran gaśnie, w ciemności ciało się układa, ekran wraca i otwiera się lista kieszeni.</summary>
        private void TickBlink()
        {
            _blink += Time.deltaTime;
            if (!_laidDuringBlink && _blink >= BlinkTime)
            {
                _laidDuringBlink = true;
                if (_open != null) _open.LayOut();
            }
            if (_blink < BlinkTime * 2f) return;
            _blink = -1f;
            OpenList(0);
        }

        private void OpenList(int select)
        {
            if (_open == null || _open.Equipment == null) { Close(); return; }
            _spots.Clear();
            _spots.AddRange(CorpseSearch.Spots(_open.Equipment.Worn));
            if (_spots.Count == 0) { Show($"{_open.DisplayName}: nie ma kieszeni."); Close(); return; }
            var entries = new List<RadialEntry>();
            foreach (var s in _spots)
                entries.Add(new RadialEntry(s.Label, RadialIcon.Gear, true, Mathf.Max(1, s.Pocket.Spec.Grid.x * s.Pocket.Spec.Grid.y)));
            _ring.StepTime = ListStepTime;
            _ring.Wheel = true;
            _ring.Width = 0.6f;
            _ring.ModelMaterial = equipment != null ? equipment.GreyboxMaterial : null;
            _ring.Open(input, look, $"Ciało: {_open.DisplayName}", entries, OnSpot, 0f, select);
            if (!_ring.IsOpen) Close();
        }

        private void OnSpot(int index)
        {
            if (index < 0 || index >= _spots.Count) { Close(); return; }
            var spot = _spots[index];
            if (spot.Pocket.IsEmpty) { Show($"{spot.Pocket.Spec.DisplayName}: pusta."); Reopen(() => OpenList(index)); return; }
            OpenPocket(spot, index);
        }

        /// <summary>Pierścień kieszeni ciała: ten sam układ co kieszenie gracza (warstwy od góry, łuki wg kratek, wolne miejsce).</summary>
        private void OpenPocket(SearchSpot spot, int listIndex, int select = 0)
        {
            var pocket = spot.Pocket;
            var items = PocketLayers.Order(pocket, EntrySide.Top);
            var entries = new List<RadialEntry>();
            foreach (var item in items)
                entries.Add(new RadialEntry(item.ToString(), RadialIcons.For(item.Definition), true, CombinedPockets.CellsOf(item), item));
            _ring.StepTime = CorpseSearch.StepTime(PocketStepTime, spot.Hidden);
            _ring.Wheel = false;
            _ring.Width = RingSizing.WidthFor(pocket.Spec.Grid.x * pocket.Spec.Grid.y);
            string title = spot.Hidden ? $"{spot.Label}: szukasz po omacku" : spot.Label;
            _ring.Open(input, look, title, entries, index =>
            {
                if (index < 0 || index >= items.Count || !pocket.Contains(items[index])) { Close(); return; }
                Take(pocket, items[index]);
            }, pocket.FreeCells, select, () => Reopen(() => OpenList(listIndex)));
            if (!_ring.IsOpen) Close();
        }

        /// <summary>Przedmiot z kieszeni ciała do prawej ręki (jak ze zbrojowni); bez wolnej ręki zostaje w kieszeni.</summary>
        private void Take(Pocket pocket, ItemInstance item)
        {
            Close();
            if (pockets == null) return;
            if (pockets.Held != null) { Show("Ręka zajęta: V chowa trzymany przedmiot, G upuszcza."); return; }
            if (!pocket.Remove(item)) return;
            if (pockets.TryGiveToHand(item)) { Show($"Wzięto: {item.Definition.DisplayName} (V: schowaj)"); return; }
            pocket.TryAdd(item);
            Show("Nie da się teraz wziąć (ręce zajęte).");
        }

        /// <summary>Wraca do poprzedniego pierścienia w tej samej klatce, bez zwalniania blokady kieszeni.</summary>
        private void Reopen(System.Action open)
        {
            _reopening = true;
            open();
        }

        private void Close()
        {
            _ring.Close();
            _open = null;
            _blink = -1f;
            if (_setBusy && pockets != null) pockets.ExternalBusy = false;
            _setBusy = false;
        }

        private void Show(string text, float seconds = 3f) { _message = text; _messageTimer = seconds; }

        private void OnGUI()
        {
            if (_blink >= 0f)
            {
                float a = _blink < BlinkTime ? _blink / BlinkTime : 1f - (_blink - BlinkTime) / BlinkTime;
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
                return;
            }
            string hint = !_ring.IsOpen && _focus != null && _focus.Dead
                ? (motor != null && !motor.Low ? $"{_focus.DisplayName} (martwy): C kucnij, F przeszukaj" : $"{_focus.DisplayName} (martwy): F przeszukaj")
                : null;
            string message = _messageTimer > 0f ? _message : null;
            if (hint == null && message == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            float y = Screen.height * 0.66f;
            if (hint != null) GUI.Label(new Rect(0, y, Screen.width, 24), hint, _style);
            if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style);
        }
    }
}
