using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Ruch WSAD względem kierunku celowania, bieg, kucanie, grawitacja i bujanie kamery.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private MotorSettings settings = new MotorSettings();
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private Transform cameraRoot;
        [SerializeField] private float eyeForward = 0.12f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _height;
        private float _bobPhase;
        private readonly Collider[] _overlap = new Collider[8];

        public bool Crouched { get; private set; }
        public float Speed => _horizontalVelocity.magnitude;
        public bool IsMoving => Speed > 0.1f;
        public MotorSettings Settings => settings;

        public void Configure(PlayerInputReader reader, LookController lookController, Transform camRoot, float forward)
        {
            input = reader; look = lookController; cameraRoot = camRoot; eyeForward = forward;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _height = settings.StandHeight;
            ApplyHeight();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector2 move = input != null ? input.Move : Vector2.zero;

            if (input != null && input.CrouchToggledThisFrame)
            {
                if (!Crouched) Crouched = true;
                else if (CanStand()) Crouched = false;
            }

            float targetSpeed = MotorMath.TargetSpeed(move.magnitude, input != null && input.Sprint, Crouched, move.y, settings);
            float aimYaw = look != null ? look.State.AimYaw : transform.eulerAngles.y;
            Vector3 dir = Quaternion.Euler(0f, aimYaw, 0f) * new Vector3(move.x, 0f, move.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            Vector3 targetVelocity = dir.sqrMagnitude > 0f ? dir.normalized * targetSpeed : Vector3.zero;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, settings.Acceleration * dt);

            if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += settings.Gravity * dt;

            _controller.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * dt);

            float targetHeight = Crouched ? settings.CrouchHeight : settings.StandHeight;
            _height = Mathf.MoveTowards(_height, targetHeight, settings.CrouchTransitionSpeed * dt * (settings.StandHeight - settings.CrouchHeight));
            ApplyHeight();
            UpdateCameraRoot(dt);

            DebugOverlay.SetLine("Prędkość", $"{Speed:0.00} m/s{(Crouched ? " (kucanie)" : "")}");
            DebugOverlay.SetLine("Na ziemi", _controller.isGrounded ? "tak" : "nie");
        }

        private void ApplyHeight()
        {
            _controller.height = _height;
            _controller.center = new Vector3(0f, _height * 0.5f, 0f);
        }

        private void UpdateCameraRoot(float dt)
        {
            if (cameraRoot == null) return;
            float t = Mathf.InverseLerp(settings.StandHeight, settings.CrouchHeight, _height);
            float eye = Mathf.Lerp(settings.StandEyeHeight, settings.CrouchEyeHeight, t);

            float bob = 0f;
            if (settings.BobEnabled && _controller.isGrounded && IsMoving)
            {
                _bobPhase += dt * settings.BobFrequency * Speed / settings.WalkSpeed * Mathf.PI * 2f;
                bob = Mathf.Sin(_bobPhase) * settings.BobAmplitude * Mathf.Clamp01(Speed / settings.WalkSpeed);
            }
            cameraRoot.localPosition = new Vector3(0f, eye + bob, eyeForward);
        }

        /// <summary>Czy nad postacią jest miejsce na wstanie z kucania.</summary>
        private bool CanStand()
        {
            float radius = _controller.radius * 0.95f;
            Vector3 bottom = transform.position + Vector3.up * (settings.CrouchHeight - radius);
            Vector3 top = transform.position + Vector3.up * (settings.StandHeight - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (_overlap[i] != _controller && !_overlap[i].transform.IsChildOf(transform)) return false;
            return true;
        }
    }
}
