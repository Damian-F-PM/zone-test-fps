using System;
using System.Collections.Generic;
using Strefa.Player;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Otwarte menu kołowe po stronie gracza: zabiera ruch myszy (kamera stoi), blokuje strzał i celowanie,
    /// LPM albo E zatwierdza, PPM albo Esc zamyka bez wyboru. Jeden obiekt na system (kieszenie, zbrojownia).
    /// </summary>
    public sealed class RadialSession
    {
        public readonly RadialMenu Menu = new RadialMenu();
        public bool IsOpen { get; private set; }
        public string Title { get; private set; }
        /// <summary>Mnożnik ruchu myszy (piksele) przy przesuwaniu wskaźnika.</summary>
        public float Sensitivity = 1f;

        private Action<int> _onConfirm;
        private PlayerInputReader _input;
        private LookController _look;
        private bool _setHandsBusy;

        public void Open(PlayerInputReader input, LookController look, string title, IEnumerable<RadialEntry> entries, Action<int> onConfirm)
        {
            if (IsOpen) Close();
            Menu.SetEntries(entries);
            if (Menu.Count == 0) return;
            Title = title;
            _onConfirm = onConfirm;
            _input = input; _look = look;
            IsOpen = true;
            if (_look != null) _look.MouseCaptured = true;
            if (_input != null && !_input.HandsBusy) { _input.HandsBusy = true; _setHandsBusy = true; }
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _onConfirm = null;
            if (_look != null) _look.MouseCaptured = false;
            if (_setHandsBusy && _input != null) _input.HandsBusy = false;
            _setHandsBusy = false;
        }

        /// <summary>
        /// Co klatkę, gdy otwarte (po odczycie wejścia): wskaźnik z myszy, zatwierdzenie albo zamknięcie.
        /// <paramref name="confirmPressed"/>: dodatkowy klawisz zatwierdzenia (E). Zwraca true, gdy menu przejęło wejście w tej klatce.
        /// </summary>
        public bool Tick(bool confirmPressed)
        {
            if (!IsOpen || _input == null) return false;
            Menu.Move(_input.LookDelta * Sensitivity);
            if (_input.RightClickPressedThisFrame || _input.CancelPressedThisFrame) { Close(); return true; }
            if (_input.LeftClickPressedThisFrame || confirmPressed)
            {
                int pick = Menu.Confirm();
                if (pick < 0) return true; // martwa strefa albo puste miejsce: zostaje otwarte
                var action = _onConfirm;
                Close();
                action?.Invoke(pick);
            }
            return true;
        }

        public void Draw(string hint = "LPM / E: wybierz   PPM / Esc: zamknij")
        {
            if (IsOpen) RadialMenuView.Draw(Menu, Title, hint);
        }
    }
}
