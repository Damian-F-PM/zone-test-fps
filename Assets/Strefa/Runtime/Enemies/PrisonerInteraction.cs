using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Jeniec: spójrz z bliska na poddanego przeciwnika i naciśnij F. Plansza tekstowa (pierścień wyboru jak przy ciele) z 2–3
    /// opcjami (<see cref="PrisonerChoices"/>: rozbrój i puść, zwiąż, zostaw); po wyborze krótki tekst. Zaślepka pod przyszłe
    /// zdarzenia fabularne. Strzelać do poddanego wolno (bez systemu moralnego).
    /// </summary>
    [DefaultExecutionOrder(32)]
    public sealed class PrisonerInteraction : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;

        [Tooltip("Zasięg od gracza do jeńca (m, w poziomie).")]
        public float Reach = 2.5f;
        [Tooltip("Największy kąt od kierunku patrzenia do jeńca (°).")]
        public float LookAngle = 30f;
        [Tooltip("Jak długo widać tekst po wyborze (s).")]
        public float OutcomeSeconds = 5f;

        private readonly RingSession _ring = new RingSession();
        private List<PrisonerOption> _options;
        private EnemySoldier _focus, _open;
        private string _message;
        private float _messageTimer;
        private bool _setBusy;
        private GUIStyle _style;

        public EnemySoldier Focus => _focus;

        public void Configure(PlayerInputReader reader, LookController lookController, Transform eyePoint, PocketInteraction pocketInteraction)
        {
            input = reader; look = lookController; eye = eyePoint; pockets = pocketInteraction;
        }

        private void OnDisable() => Close();

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            if (input == null || eye == null) return;
            if (_ring.IsOpen) { _ring.Tick(); if (!_ring.IsOpen) Close(); return; }

            _focus = Find();
            // Ciało (BodySearch, kolejność 31) ustawia flagę co klatkę; tu tylko ją dokładamy.
            if (pockets != null && _focus != null) pockets.ExternalInteractTarget = true;
            if (_focus == null || !input.InteractPressedThisFrame) return;
            if (pockets != null && (pockets.Busy || pockets.ExternalBusy || pockets.RadialOpen || pockets.Focus != null)) return;
            Open(_focus);
        }

        private EnemySoldier Find()
        {
            EnemySoldier best = null;
            float bestAngle = LookAngle;
            foreach (var s in EnemySoldier.Active)
            {
                if (s == null || !s.IsSurrendered || s.Fate == PrisonerFate.Released) continue;
                Vector3 flat = s.transform.position - transform.position;
                flat.y = 0f;
                if (flat.magnitude > Reach) continue;
                float angle = Vector3.Angle(eye.forward, s.transform.position + Vector3.up * 1.0f - eye.position);
                if (angle <= bestAngle) { bestAngle = angle; best = s; }
            }
            return best;
        }

        private void Open(EnemySoldier prisoner)
        {
            _open = prisoner;
            _options = PrisonerChoices.For(prisoner.DisplayName, prisoner.Fate);
            var entries = new List<RadialEntry>();
            foreach (var o in _options) entries.Add(new RadialEntry(o.Label, RadialIcon.Document));
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
            _ring.StepTime = 0.25f;
            _ring.Wheel = true;
            _ring.Width = 0.5f;
            _ring.Open(input, look, PrisonerChoices.Title(prisoner.DisplayName, prisoner.Fate), entries, Pick);
            if (!_ring.IsOpen) Close();
        }

        private void Pick(int index)
        {
            var prisoner = _open;
            var options = _options;
            Close();
            if (prisoner == null || options == null || index < 0 || index >= options.Count) return;
            var option = options[index];
            if (option.Fate != PrisonerFate.None) prisoner.SetFate(option.Fate, transform.position);
            _message = option.Outcome;
            _messageTimer = OutcomeSeconds;
        }

        private void Close()
        {
            _ring.Close();
            _open = null;
            if (_setBusy && pockets != null) pockets.ExternalBusy = false;
            _setBusy = false;
        }

        private void OnGUI()
        {
            string hint = !_ring.IsOpen && _focus != null ? $"{_focus.DisplayName} (poddał się): F" : null;
            string message = _messageTimer > 0f ? _message : null;
            if (hint == null && message == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, wordWrap = true, normal = { textColor = Color.white } };
            float y = Screen.height * 0.62f;
            if (hint != null) GUI.Label(new Rect(0, y, Screen.width, 24), hint, _style);
            if (message != null) GUI.Label(new Rect(Screen.width * 0.2f, y + 26, Screen.width * 0.6f, 48), message, _style);
        }
    }
}
