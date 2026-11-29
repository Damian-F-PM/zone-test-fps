using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Player
{
    /// <summary>
    /// Akcje wejścia zdefiniowane w kodzie. WSAD ruch, mysz obrót, lewy Alt freelook (przytrzymany),
    /// lewy Shift bieg, C kucanie (przełącznik), kółko myszy pozycja broni. LPM blokuje kursor, Escape go zwalnia.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private InputAction _move, _look, _freelook, _sprint, _crouch, _lockCursor, _unlockCursor, _stance;

        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool Freelook { get; private set; }
        public bool Sprint { get; private set; }
        public bool CrouchToggledThisFrame { get; private set; }
        /// <summary>+1 kółko w górę (podnieś broń), -1 w dół (opuść), 0 brak.</summary>
        public int StanceSteps { get; private set; }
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
        }

        private void OnEnable() { foreach (var a in All()) a.Enable(); }
        private void OnDisable() { foreach (var a in All()) a.Disable(); }
        private void OnDestroy() { foreach (var a in All()) a.Dispose(); }

        private InputAction[] All() => new[] { _move, _look, _freelook, _sprint, _crouch, _lockCursor, _unlockCursor, _stance };

        private void Update()
        {
            if (_lockCursor.WasPressedThisFrame()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (_unlockCursor.WasPressedThisFrame()) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            Move = _move.ReadValue<Vector2>();
            LookDelta = CursorLocked ? _look.ReadValue<Vector2>() : Vector2.zero;
            Freelook = _freelook.IsPressed();
            Sprint = _sprint.IsPressed();
            CrouchToggledThisFrame = _crouch.WasPressedThisFrame();
            float scroll = _stance.ReadValue<float>();
            StanceSteps = scroll > 0.01f ? 1 : scroll < -0.01f ? -1 : 0;
        }
    }
}
