using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Player
{
    /// <summary>
    /// Akcje wejścia zdefiniowane w kodzie. WSAD ruch, mysz obrót, lewy Alt freelook (przytrzymany),
    /// lewy Shift bieg (dwa razy: sprint taktyczny), C kucanie (przełącznik), kółko myszy pozycja broni, PPM celowanie (przytrzymane), LPM strzał, R przeładowanie,
    /// cyfry 1–9 i 0 wybór kieszeni (przy spojrzeniu w dół),
    /// B zdjęcie / założenie plecaka, G upuszczenie przedmiotu z lewej dłoni, E interakcja (przytrzymane: wytrych, łom, lina), F kopniak, spacja odbicie od ściany na linie, Tab (przytrzymany) przedramię przed oczy.
    /// Gdy ręce są zajęte (<see cref="HandsBusy"/>, np. lina), LPM i PPM nie strzelają ani nie celują, tylko trafiają do LeftClick/RightClick.
    /// Gdy kursor jest wolny, LPM tylko go blokuje (bez strzału). Escape zwalnia kursor.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private InputAction _move, _look, _freelook, _sprint, _crouch, _lockCursor, _unlockCursor, _stance, _aim, _fire, _reload, _backpack, _drop, _interact, _kick, _jump, _quick, _ringPrev, _lineRing, _schematic, _forearm;
        private readonly InputAction[] _digits = new InputAction[10];

        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool Freelook { get; private set; }
        public bool Sprint { get; private set; }
        /// <summary>Drugie wciśnięcie Shift w krótkim odstępie (sprint taktyczny).</summary>
        public bool SprintDoubleTappedThisFrame { get; private set; }
        /// <summary>Maksymalny odstęp dwóch wciśnięć Shift (s).</summary>
        public float DoubleTapWindow = 0.3f;
        private float _lastSprintPress = -10f;
        public bool CrouchToggledThisFrame { get; private set; }
        /// <summary>+1 kółko w górę (podnieś broń), -1 w dół (opuść), 0 brak.</summary>
        public int StanceSteps { get; private set; }
        public bool Aim { get; private set; }
        public bool AimPressedThisFrame { get; private set; }
        /// <summary>LPM wciśnięty w tej klatce przy zablokowanym kursorze.</summary>
        public bool FirePressedThisFrame { get; private set; }
        public bool ReloadPressedThisFrame { get; private set; }
        public bool BackpackPressedThisFrame { get; private set; }
        public bool DropPressedThisFrame { get; private set; }
        /// <summary>Interakcja (E): potwierdzenie kieszeni, na którą się patrzy.</summary>
        public bool InteractPressedThisFrame { get; private set; }
        /// <summary>E przytrzymane (czynności przy drzwiach: wytrych, łom).</summary>
        public bool InteractHeld { get; private set; }
        /// <summary>Kopniak (F).</summary>
        public bool KickPressedThisFrame { get; private set; }
        /// <summary>Szybki dostęp (X): broń ↔ wybrane narzędzie.</summary>
        public bool QuickAccessPressedThisFrame { get; private set; }
        /// <summary>Esc w tej klatce (zamyka menu kołowe; zwalnia też kursor).</summary>
        public bool CancelPressedThisFrame { get; private set; }
        /// <summary>Spacja (na linie: odbicie od ściany, puszczenie końca liny).</summary>
        public bool JumpPressedThisFrame { get; private set; }
        /// <summary>LPM / PPM wciśnięte w tej klatce przy zablokowanym kursorze, niezależnie od broni (QTE wspinania).</summary>
        public bool LeftClickPressedThisFrame { get; private set; }
        /// <summary>Q: obrót pierścienia wyboru wstecz (Q nie ma innej akcji; gdyby miało, przy otwartym pierścieniu pierścień ma pierwszeństwo).</summary>
        public bool RingPrevPressedThisFrame { get; private set; }
        /// <summary>Kółko myszy w tej klatce (+1 w górę, −1 w dół), także gdy ręce zajęte (pierścień stanowisk debug).</summary>
        public int ScrollSteps { get; private set; }
        /// <summary>V: pierścień z całą linią 1 (wszystkie kieszenie ubrania jako jedna ładownica), bez patrzenia w dół.</summary>
        public bool LineRingPressedThisFrame { get; private set; }
        /// <summary>H przytrzymane: schemat ciała z kieszeniami linii 1 i 2 (cyfra w trakcie sięga do kieszeni).</summary>
        public bool SchematicHeld { get; private set; }
        /// <summary>Tab przytrzymany: lewe przedramię uniesione przed oczy (zegarek, kompas).</summary>
        public bool ForearmHeld { get; private set; }
        public bool RightClickPressedThisFrame { get; private set; }
        /// <summary>Ręce zajęte (np. lina): strzał, celowanie i zmiana pozycji broni wyłączone.</summary>
        public bool HandsBusy { get; set; }
        /// <summary>
        /// Ekran z kursorem (np. stół MOLLE): kursor wolny i widoczny, LPM go nie blokuje, ruch i obrót wyłączone.
        /// Po wyłączeniu kursor wraca do blokady.
        /// </summary>
        public bool UiCursor
        {
            get => _uiCursor;
            set
            {
                if (_uiCursor == value) return;
                _uiCursor = value;
                Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = value;
            }
        }
        private bool _uiCursor;
        /// <summary>Klawisz cyfry wciśnięty w tej klatce: 0 = klawisz 1, ..., 8 = klawisz 9, 9 = klawisz 0; -1 = żaden.</summary>
        public int DigitPressedThisFrame { get; private set; } = -1;
        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        private void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            _freelook = new InputAction("Freelook", InputActionType.Button, "<Keyboard>/leftAlt");
            _sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            _crouch = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/c");
            _lockCursor = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");
            _unlockCursor = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
            _stance = new InputAction("Stance", InputActionType.Value, "<Mouse>/scroll/y");
            _aim = new InputAction("Aim", InputActionType.Button, "<Mouse>/rightButton");
            _fire = new InputAction("Fire", InputActionType.Button, "<Mouse>/leftButton");
            _reload = new InputAction("Reload", InputActionType.Button, "<Keyboard>/r");
            _backpack = new InputAction("Backpack", InputActionType.Button, "<Keyboard>/b");
            _drop = new InputAction("Drop", InputActionType.Button, "<Keyboard>/g");
            _interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _kick = new InputAction("Kick", InputActionType.Button, "<Keyboard>/f");
            _jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _quick = new InputAction("QuickAccess", InputActionType.Button, "<Keyboard>/x");
            _ringPrev = new InputAction("RingPrev", InputActionType.Button, "<Keyboard>/q");
            _lineRing = new InputAction("LineRing", InputActionType.Button, "<Keyboard>/v");
            _schematic = new InputAction("Schematic", InputActionType.Button, "<Keyboard>/h");
            _forearm = new InputAction("Forearm", InputActionType.Button, "<Keyboard>/tab");
            for (int i = 0; i < _digits.Length; i++)
                _digits[i] = new InputAction($"Digit{(i + 1) % 10}", InputActionType.Button, $"<Keyboard>/{(i + 1) % 10}");
        }

        private void OnEnable() { foreach (var a in All()) a.Enable(); }
        private void OnDisable() { foreach (var a in All()) a.Disable(); }
        private void OnDestroy() { foreach (var a in All()) a.Dispose(); }

        private InputAction[] All()
        {
            var list = new System.Collections.Generic.List<InputAction> { _move, _look, _freelook, _sprint, _crouch, _lockCursor, _unlockCursor, _stance, _aim, _fire, _reload, _backpack, _drop, _interact, _kick, _jump, _quick, _ringPrev, _lineRing, _schematic, _forearm };
            list.AddRange(_digits);
            return list.ToArray();
        }

        private void Update()
        {
            bool wasLocked = CursorLocked;
            if (_uiCursor) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else
            {
                if (_lockCursor.WasPressedThisFrame()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
                if (_unlockCursor.WasPressedThisFrame()) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            }

            CancelPressedThisFrame = _unlockCursor.WasPressedThisFrame();
            LeftClickPressedThisFrame = wasLocked && CursorLocked && _fire.WasPressedThisFrame();
            RightClickPressedThisFrame = CursorLocked && _aim.WasPressedThisFrame();
            FirePressedThisFrame = !HandsBusy && LeftClickPressedThisFrame;
            Aim = !HandsBusy && CursorLocked && _aim.IsPressed();
            AimPressedThisFrame = !HandsBusy && RightClickPressedThisFrame;
            ReloadPressedThisFrame = _reload.WasPressedThisFrame();
            BackpackPressedThisFrame = _backpack.WasPressedThisFrame();
            DropPressedThisFrame = _drop.WasPressedThisFrame();
            InteractPressedThisFrame = _interact.WasPressedThisFrame();
            InteractHeld = _interact.IsPressed();
            KickPressedThisFrame = CursorLocked && _kick.WasPressedThisFrame();
            JumpPressedThisFrame = CursorLocked && _jump.WasPressedThisFrame();
            QuickAccessPressedThisFrame = _quick.WasPressedThisFrame();
            RingPrevPressedThisFrame = _ringPrev.WasPressedThisFrame();
            LineRingPressedThisFrame = _lineRing.WasPressedThisFrame();
            SchematicHeld = _schematic.IsPressed();
            ForearmHeld = !_uiCursor && _forearm.IsPressed();
            DigitPressedThisFrame = -1;
            for (int i = 0; i < _digits.Length; i++)
                if (_digits[i].WasPressedThisFrame()) { DigitPressedThisFrame = i; break; }
            Move = _uiCursor ? Vector2.zero : _move.ReadValue<Vector2>();
            LookDelta = CursorLocked ? _look.ReadValue<Vector2>() : Vector2.zero;
            Freelook = _freelook.IsPressed();
            Sprint = _sprint.IsPressed();
            SprintDoubleTappedThisFrame = false;
            if (_sprint.WasPressedThisFrame())
            {
                float now = Time.unscaledTime;
                SprintDoubleTappedThisFrame = now - _lastSprintPress <= DoubleTapWindow;
                _lastSprintPress = SprintDoubleTappedThisFrame ? -10f : now;
            }
            CrouchToggledThisFrame = _crouch.WasPressedThisFrame();
            float scroll = _stance.ReadValue<float>();
            ScrollSteps = scroll > 0.01f ? 1 : scroll < -0.01f ? -1 : 0;
            StanceSteps = HandsBusy ? 0 : ScrollSteps;
        }
    }
}
