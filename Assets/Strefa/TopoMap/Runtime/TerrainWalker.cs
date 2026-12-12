using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.TopoMap
{
    /// <summary>
    /// Prosty obserwator sceny „Teren” (bez postaci gry): chodzenie po terenie albo lot.
    /// WASD ruch, Shift bieg, Spacja skok, mysz rozglądanie, F chodzenie/lot, w locie E/Q góra/dół, kółko prędkość lotu,
    /// klik łapie kursor, Esc go puszcza.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class TerrainWalker : MonoBehaviour
    {
        public Transform Eye;
        public float WalkSpeed = 4.5f;
        public float RunSpeed = 9f;
        public float FlySpeed = 40f;
        public float LookSensitivity = 0.12f;
        public float JumpSpeed = 5f;
        public bool Flying;

        private CharacterController _controller;
        private float _yaw, _pitch, _vertical;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _yaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (kb.fKey.wasPressedThisFrame) { Flying = !Flying; _vertical = 0f; }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = mouse.delta.ReadValue() * LookSensitivity;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -89f, 89f);
            }
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (Eye != null) Eye.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            float scroll = mouse.scroll.ReadValue().y;
            if (Flying && Mathf.Abs(scroll) > 0.01f) FlySpeed = Mathf.Clamp(FlySpeed * (scroll > 0 ? 1.2f : 1f / 1.2f), 2f, 400f);

            Vector3 input = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), 0f,
                (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            input = Vector3.ClampMagnitude(input, 1f);

            if (Flying)
            {
                Transform view = Eye != null ? Eye : transform;
                Vector3 move = view.TransformDirection(input) + Vector3.up * ((kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0));
                float speed = FlySpeed * (kb.leftShiftKey.isPressed ? 3f : 1f);
                _controller.enabled = false; // lot bez kolizji
                transform.position += move * speed * Time.deltaTime;
                _controller.enabled = true;
                return;
            }

            float walk = kb.leftShiftKey.isPressed ? RunSpeed : WalkSpeed;
            Vector3 horizontal = transform.TransformDirection(input) * walk;
            if (_controller.isGrounded)
            {
                _vertical = -1f;
                if (kb.spaceKey.wasPressedThisFrame) _vertical = JumpSpeed;
            }
            else _vertical += Physics.gravity.y * Time.deltaTime;
            _controller.Move((horizontal + Vector3.up * _vertical) * Time.deltaTime);
        }
    }
}
