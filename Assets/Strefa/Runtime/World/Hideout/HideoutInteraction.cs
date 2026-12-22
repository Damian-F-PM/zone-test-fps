using Strefa.Inventory;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.World
{
    /// <summary>
    /// Gracz w hideoucie: F przy <see cref="HideoutSpot"/> otwiera ekran stacji, stacja czyszczenia otwiera matę.
    /// Spina modele (<see cref="HideoutScreen"/>, <see cref="CleaningSession"/>) z myszą, klawiszami i widokiem.
    /// </summary>
    public sealed class HideoutInteraction : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Zasięg wzroku do stołu (m).")]
        public float Reach = 2.5f;
        [Tooltip("Umiejętność: czyszczenie bez minigry (na ekranie jest przełącznik testowy).")]
        public bool CleaningSkill;

        private const float TestDirt = 0.35f;
        private const int ToolCount = 7;

        private HideoutSpot _focus, _spot;
        private HideoutScreen _screen;
        private CleaningSession _cleaning;
        private LookController _look;
        private string _message = "";
        private int _openedFrame;

        /// <summary>Wymienny widok (domyślnie placeholder IMGUI).</summary>
        public IHideoutView View { get; set; } = new HideoutGuiView();
        public bool IsOpen => _spot != null;
        public CleaningSession Cleaning => _cleaning;
        public HideoutScreen Screen => _screen;

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, ModularWeapon modularWeapon)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; weapon = modularWeapon;
        }

        private void OnDisable() => Close();

        // ---------- Wejście i wyjście ----------

        public void Open(HideoutSpot spot)
        {
            if (spot == null || IsOpen) return;
            if (_look == null) _look = GetComponent<LookController>();
            _spot = spot;
            _message = "";
            _openedFrame = Time.frameCount;
            if (input != null) { input.UiCursor = true; input.HandsBusy = true; }
            if (_look != null) _look.MouseCaptured = true;
            if (pockets != null) pockets.ExternalBusy = true;
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            FinishCleaning();
            _spot = null;
            _screen = null;
            if (_look != null) _look.MouseCaptured = false;
            if (input != null) { input.UiCursor = false; input.HandsBusy = false; }
            if (pockets != null) { pockets.ExternalBusy = false; pockets.RefreshHotkeys(); }
        }

        private HideoutWeapon CurrentWeapon() =>
            HideoutWeapon.Of(weapon != null ? weapon.PresetName : "", weapon != null ? weapon.Assembly : null, _spot.Procedures);

        private void Refresh() => _screen = HideoutScreen.Build(_spot.Label, CurrentWeapon(), CleaningSkill);

        // ---------- Akcje ----------

        public void Do(HideoutAction action)
        {
            if (!IsOpen || _cleaning != null) return;
            var row = _screen.Rows.Find(r => r.Action == action);
            if (row == null || !row.Enabled) return;
            var current = CurrentWeapon();
            switch (action)
            {
                case HideoutAction.CleanWeapon:
                    _message = "";
                    _cleaning = new CleaningSession(current.Procedure, current.Assembly);
                    return;
                case HideoutAction.QuickClean:
                    _message = new CleaningSession(current.Procedure, current.Assembly).CleanAll();
                    weapon.Rebuild();
                    break;
                case HideoutAction.SoilWeapon: weapon.AddCondition(TestDirt, 0f); break;
                case HideoutAction.ToggleSkill: CleaningSkill = !CleaningSkill; break;
                case HideoutAction.Leave: Close(); return;
            }
            Refresh();
        }

        private void FinishCleaning()
        {
            if (_cleaning == null) return;
            _message = _cleaning.Finish();
            _cleaning = null;
            if (weapon != null) weapon.Rebuild();
            Refresh();
        }

        private void ToggleDirection()
        {
            _cleaning.SelectTool(CleanTool.Hands);
            _cleaning.Assembling = !_cleaning.Assembling;
        }

        // ---------- Klatka ----------

        private void Update()
        {
            if (!IsOpen)
            {
                bool busy = input == null || eye == null || input.HandsBusy || (pockets != null && (pockets.ModeActive || pockets.Busy || pockets.ExternalBusy));
                _focus = busy ? null : FindSpot();
                if (_focus != null && input.InteractPressedThisFrame) Open(_focus);
                return;
            }
            if (Time.frameCount == _openedFrame) return;
            if (pockets != null) pockets.ExternalBusy = true;
            bool cancel = input != null && input.CancelPressedThisFrame;
            int digit = input != null ? input.DigitPressedThisFrame : -1;
            if (_cleaning == null)
            {
                if (cancel) Close();
                else if (digit >= 0 && digit < _screen.Rows.Count) Do(_screen.Rows[digit].Action);
                return;
            }
            if (cancel) { FinishCleaning(); return; }
            if (digit >= 0 && digit < ToolCount) _cleaning.SelectTool((CleanTool)digit);
            var k = Keyboard.current;
            if (k != null && k.rKey.wasPressedThisFrame) ToggleDirection();
            TickMouse(Mouse.current);
        }

        private void TickMouse(Mouse mouse)
        {
            if (mouse == null) return;
            bool onBoard = View.ToBoard(mouse.position.ReadValue(), out var at);
            if (mouse.leftButton.wasPressedThisFrame) { if (onBoard) _cleaning.Press(at); }
            else if (mouse.leftButton.isPressed) _cleaning.Drag(at, Time.unscaledDeltaTime);
            else _cleaning.Release();
        }

        private HideoutSpot FindSpot()
        {
            HideoutSpot best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<HideoutSpot>();
            }
            return best;
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                if (_focus != null) View.DrawPrompt($"{_focus.Label}: F – wejdź");
                return;
            }
            if (_cleaning == null)
            {
                if (View.DrawHub(_screen, _message, out var action)) Do(action);
                return;
            }
            switch (View.DrawCleaning(_cleaning, out var tool))
            {
                case CleaningCommand.SelectTool: _cleaning.SelectTool(tool); break;
                case CleaningCommand.ToggleDirection: ToggleDirection(); break;
                case CleaningCommand.Finish: FinishCleaning(); break;
            }
        }
    }
}
