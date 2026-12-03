using System;
using System.Collections.Generic;
using Strefa.Player;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Otwarty pierścień wyboru po stronie gracza: kamera stoi (mysz zabrana), strzał i celowanie zablokowane.
    /// Póki pierścień jest otwarty, trzyma menu w <see cref="PlayerInputReader.SetMenu"/>: E / Q obracają do następnej / poprzedniej pozycji,
    /// kółko myszy też obraca, gdy <see cref="Wheel"/>; F albo LPM zatwierdza; R, PPM albo Esc cofa (organizer: poziom wyżej, lustro: kategoria)
    /// albo zamyka. F, R i ruch myszy nie trafiają wtedy do świata (bez przeładowania, bez obrotu kamery).
    /// Wygląd: <see cref="RingView"/> (pierścień 3D przed kamerą). Jeden obiekt na system (kieszenie, zbrojownia, lustro).
    /// </summary>
    public sealed class RingSession
    {
        public readonly RingMenu Menu = new RingMenu();
        public bool IsOpen { get; private set; }
        public string Title { get; private set; }
        /// <summary>Czas obrotu o jedną pozycję (s): kieszenie ~1 s, stanowiska debug krótko.</summary>
        public float StepTime = 1f;
        /// <summary>Kółko myszy obraca pierścień (stanowiska debug, lustro).</summary>
        public bool Wheel;
        /// <summary>Materiał modeli przedmiotów (greybox z kolorami slotów).</summary>
        public Material ModelMaterial;
        /// <summary>Kamera, przed którą stoi pierścień (domyślnie kamera gracza z <see cref="LookController"/>).</summary>
        public Camera ViewCamera;
        /// <summary>Szerokość pierścienia jako część ekranu (lustro węższe, bo po bokach są opisy kieszeni).</summary>
        public float Width = 0.6f;
        /// <summary>Wysokość środka elipsy nad środkiem ekranu (część połowy wysokości).</summary>
        public float Height = 0.32f;
        /// <summary>Dopisek przy pozycji, której nie da się wybrać (lustro: „(założone)”).</summary>
        public string DisabledSuffix = "(niedostępne)";
        public string Hint = "E / Q: obróć   F / LPM: wybierz   R / PPM: zamknij";

        private Action<int> _onConfirm;
        private Action _onCancel;
        private PlayerInputReader _input;
        private LookController _look;
        private bool _setHandsBusy;
        private int _openedFrame = -1;
        private RingView _view;

        public RingView View => _view;

        public void Open(PlayerInputReader input, LookController look, string title, IEnumerable<RadialEntry> entries, Action<int> onConfirm,
            float freeWeight = 0f, int select = 0, Action onCancel = null)
        {
            if (IsOpen) Close();
            Menu.StepTime = StepTime;
            Menu.SetEntries(entries, freeWeight);
            if (Menu.Count == 0) return;
            if (select != 0) Menu.Select(select);
            Title = title;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            _input = input; _look = look;
            IsOpen = true;
            _openedFrame = Time.frameCount;
            if (_look != null) _look.MouseCaptured = true;
            if (_input != null && !_input.HandsBusy) { _input.HandsBusy = true; _setHandsBusy = true; }
            _input?.SetMenu(this, true);
            var cam = ViewCamera != null ? ViewCamera : _look != null && _look.CameraTransform != null ? _look.CameraTransform.GetComponent<Camera>() : Camera.main;
            _view ??= new RingView();
            _view.ScreenWidth = Width;
            _view.CenterHeight = Height;
            _view.DisabledSuffix = DisabledSuffix;
            _view.Show(cam, Menu, Title, Hint, ModelMaterial);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _onConfirm = null;
            _onCancel = null;
            if (_look != null) _look.MouseCaptured = false;
            if (_setHandsBusy && _input != null) _input.HandsBusy = false;
            _input?.SetMenu(this, false);
            _setHandsBusy = false;
            _view?.Hide();
        }

        /// <summary>
        /// Co klatkę, gdy otwarte (po odczycie wejścia). Zwraca true, gdy pierścień przejął wejście w tej klatce.
        /// W klatce otwarcia wejście jest pomijane (F, które otworzyło pierścień, nie zatwierdza od razu).
        /// </summary>
        public bool Tick()
        {
            if (!IsOpen) return false;
            if (_input != null && Time.frameCount != _openedFrame)
            {
                if (_input.RightClickPressedThisFrame || _input.CancelPressedThisFrame || _input.MenuBackPressedThisFrame)
                {
                    // Zagnieżdżony pierścień (organizer): R / PPM / Esc wraca poziom wyżej.
                    var back = _onCancel;
                    Close();
                    back?.Invoke();
                    return true;
                }
                if (_input.MenuNextPressedThisFrame) Menu.Step(1);
                if (_input.RingPrevPressedThisFrame) Menu.Step(-1);
                if (Wheel && _input.ScrollSteps != 0) Menu.Step(-_input.ScrollSteps);
                if (_input.LeftClickPressedThisFrame || _input.MenuConfirmPressedThisFrame)
                {
                    int now = Menu.Confirm();
                    if (now >= 0) { Fire(now); return true; }
                }
            }
            int queued = Menu.Tick(Time.deltaTime);
            if (queued >= 0) { Fire(queued); return true; }
            _view?.Update(Menu);
            return true;
        }

        /// <summary>Zatwierdzenie wybranej pozycji (jak LPM): od razu albo po końcu obrotu.</summary>
        public void ConfirmSelected()
        {
            if (!IsOpen) return;
            int now = Menu.Confirm();
            if (now >= 0) Fire(now);
        }

        private void Fire(int index)
        {
            var action = _onConfirm;
            Close();
            action?.Invoke(index);
        }
    }
}
