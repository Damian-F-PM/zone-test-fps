using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Ruch WSAD względem kierunku celowania, bieg, kucanie (wysokość kapsuły) i grawitacja.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private MotorSettings settings = new MotorSettings();
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _height;
        private readonly Collider[] _overlap = new Collider[8];

        public bool Crouched { get; private set; }
        public float Speed => _horizontalVelocity.magnitude;
        public bool IsMoving => Speed > 0.1f;
        public MotorSettings Settings => settings;
        /// <summary>0 = stoi, 1 = pełny przysiad.</summary>
        public float CrouchAmount => Mathf.InverseLerp(settings.StandHeight, settings.CrouchHeight, _height);
        /// <summary>Mnożnik prędkości (np. plecak niesiony w rękach).</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Mnożnik prędkości ze stanu postaci (rany, utrata krwi); ustawia go <c>PlayerVitals</c>.</summary>
        public float ConditionSpeedScale { get; set; } = 1f;
        /// <summary>Postać stoi w miejscu (np. przegląda ciężki plecak na ziemi). Wejście ruchu dalej jest czytane przez inne systemy.</summary>
        public bool MovementLocked { get; set; }
        /// <summary>Sprint taktyczny w toku (broń w górze, szybszy bieg).</summary>
        public bool TacticalSprint { get; private set; }
        /// <summary>Bieg w toku (Shift, ruch do przodu, bez kucania; także sprint taktyczny).</summary>
        public bool Running { get; private set; }
        /// <summary>Czy wolno zacząć lub ciągnąć sprint taktyczny (np. tętno poniżej limitu; ustawiają statusy gracza).</summary>
        public bool TacticalSprintAllowed { get; set; } = true;
        /// <summary>Pozycją steruje inny system (np. lina): bez ruchu WSAD i grawitacji; pozycję ustawia <see cref="Teleport"/>.</summary>
        public bool ExternalControl { get; set; }
        public bool Grounded => _controller != null && _controller.isGrounded;

        /// <summary>Przenosi postać (stopy) w punkt, z wyzerowaną prędkością.</summary>
        public void Teleport(Vector3 feet)
        {
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            if (_controller != null) _controller.enabled = false;
            transform.position = feet;
            if (_controller != null) _controller.enabled = true;
        }

        /// <summary>Kucnięcie / wstanie z kodu (wstanie tylko, gdy jest miejsce). Zwraca stan po zmianie.</summary>
        public bool SetCrouched(bool crouched)
        {
            if (crouched) Crouched = true;
            else if (CanStand()) Crouched = false;
            return Crouched;
        }

        public void Configure(PlayerInputReader reader, LookController lookController)
        {
            input = reader; look = lookController;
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

            TacticalSprint = input != null && MotorMath.TacticalSprint(TacticalSprint, input.SprintDoubleTappedThisFrame, input.Sprint, Crouched, move.y,
                input.Aim, MovementLocked, TacticalSprintAllowed);
            if (MovementLocked || ExternalControl) move = Vector2.zero;
            float baseSpeed = MotorMath.TargetSpeed(move.magnitude, input != null && input.Sprint, Crouched, move.y, settings, TacticalSprint);
            Running = MotorMath.IsRunning(baseSpeed, settings);
            float targetSpeed = baseSpeed * Mathf.Max(0f, SpeedScale) * Mathf.Max(0f, ConditionSpeedScale);
            float aimYaw = look != null ? look.State.AimYaw : transform.eulerAngles.y;
            Vector3 dir = Quaternion.Euler(0f, aimYaw, 0f) * new Vector3(move.x, 0f, move.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            Vector3 targetVelocity = dir.sqrMagnitude > 0f ? dir.normalized * targetSpeed : Vector3.zero;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, settings.Acceleration * dt);

            if (ExternalControl)
            {
                _horizontalVelocity = Vector3.zero;
                _verticalVelocity = 0f;
            }
            else
            {
                if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
                _verticalVelocity += settings.Gravity * dt;
                _controller.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * dt);
            }

            float targetHeight = Crouched ? settings.CrouchHeight : settings.StandHeight;
            _height = Mathf.MoveTowards(_height, targetHeight, settings.CrouchTransitionSpeed * dt * (settings.StandHeight - settings.CrouchHeight));
            ApplyHeight();

            DebugOverlay.SetLine("Prędkość", $"{Speed:0.00} m/s{(Crouched ? " (kucanie)" : "")}{(TacticalSprint ? " (sprint taktyczny)" : "")}");
            DebugOverlay.SetLine("Na ziemi", _controller.isGrounded ? "tak" : "nie");
        }

        private void ApplyHeight()
        {
            _controller.height = _height;
            _controller.center = new Vector3(0f, _height * 0.5f, 0f);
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
