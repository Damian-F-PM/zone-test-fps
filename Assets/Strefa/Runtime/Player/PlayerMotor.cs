using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Filtr ruchu w poziomie przed przesunięciem kapsuły (np. obrys postaci ze sprzętem).</summary>
    public interface IMoveFilter
    {
        /// <summary>Zwraca przesunięcie w poziomie, które wolno wykonać z bieżącego miejsca.</summary>
        Vector3 Filter(Vector3 horizontalDelta);
    }

    /// <summary>
    /// Ruch WSAD względem kierunku celowania z inercją (rozpędzanie, hamowanie, skręt; wolniej z obciążeniem), bieg, postawa
    /// (stoi, kuca, leży: wysokość i promień kapsuły), skok i grawitacja.
    /// </summary>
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
        private float _standRadius = 0.3f;
        private float _prone;
        private bool _jumpRequested;
        private readonly Collider[] _overlap = new Collider[8];

        public Stance Stance { get; private set; } = Stance.Stand;
        public bool Crouched => Stance == Stance.Crouch;
        public bool Prone => Stance == Stance.Prone;
        /// <summary>Nisko (kuca albo leży): ciche kroki, mniejsza sylwetka.</summary>
        public bool Low => Stance != Stance.Stand;
        public float Speed => _horizontalVelocity.magnitude;
        public bool IsMoving => Speed > 0.1f;
        public MotorSettings Settings => settings;
        /// <summary>0 = stoi, 1 = pełny przysiad (z leżenia: 1).</summary>
        public float CrouchAmount => Mathf.Clamp01(Mathf.InverseLerp(settings.StandHeight, settings.CrouchHeight, _height));
        /// <summary>0 = nie leży, 1 = leży płasko (płynne przejście).</summary>
        public float ProneAmount => _prone;
        /// <summary>Mnożnik prędkości (np. plecak niesiony w rękach albo pchany przed sobą).</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Mnożnik prędkości ze stanu postaci (rany, utrata krwi); ustawia go <c>PlayerVitals</c>.</summary>
        public float ConditionSpeedScale { get; set; } = 1f;
        /// <summary>Obciążenie (masa niesiona / masa komfortowa); ustawia <c>PlayerVitals</c>. Spowalnia rozpędzanie, hamowanie, bieg i skok.</summary>
        public float LoadRatio { get; set; }
        /// <summary>Postać stoi w miejscu (np. przegląda ciężki plecak na ziemi). Wejście ruchu dalej jest czytane przez inne systemy.</summary>
        public bool MovementLocked { get; set; }
        /// <summary>Sprint taktyczny w toku (broń w górze, szybszy bieg).</summary>
        public bool TacticalSprint { get; private set; }
        /// <summary>Bieg w toku (Shift, ruch do przodu, na stojąco; także sprint taktyczny).</summary>
        public bool Running { get; private set; }
        /// <summary>Czy wolno zacząć lub ciągnąć sprint taktyczny (np. tętno poniżej limitu; ustawiają statusy gracza).</summary>
        public bool TacticalSprintAllowed { get; set; } = true;
        /// <summary>Pozycją steruje inny system (np. lina, przeskok): bez ruchu WSAD i grawitacji; pozycję ustawia <see cref="Teleport"/>.</summary>
        public bool ExternalControl { get; set; }
        /// <summary>Filtr ruchu (obrys postaci ze sprzętem). Null = tylko kapsuła.</summary>
        public IMoveFilter MoveFilter { get; set; }
        /// <summary>Klawisze postawy wyłączone (np. przeskok w toku); zmiany z kodu dalej działają.</summary>
        public bool StanceLocked { get; set; }
        public bool Grounded => _controller != null && _controller.isGrounded;
        /// <summary>Prędkość pozioma (świat).</summary>
        public Vector3 HorizontalVelocity => _horizontalVelocity;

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
            SetStance(crouched ? Stance.Crouch : Stance.Stand);
            return Crouched;
        }

        /// <summary>Zmiana postawy z kodu; podniesienie się tylko, gdy jest miejsce. Zwraca postawę po zmianie.</summary>
        public Stance SetStance(Stance stance)
        {
            if (MotorMath.Height(stance, settings) > MotorMath.Height(Stance, settings) && !HasRoom(stance)) return Stance;
            Stance = stance;
            return Stance;
        }

        /// <summary>Skok przy następnym kroku ruchu (tylko na stojąco, na ziemi, bez blokady).</summary>
        public void RequestJump() => _jumpRequested = true;

        public void Configure(PlayerInputReader reader, LookController lookController)
        {
            input = reader; look = lookController;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _standRadius = _controller.radius;
            _height = settings.StandHeight;
            ApplyHeight();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector2 move = input != null ? input.Move : Vector2.zero;

            if (input != null && !StanceLocked && !ExternalControl && (input.CrouchToggledThisFrame || input.ProneToggledThisFrame))
                SetStance(MotorMath.NextStance(Stance, input.CrouchToggledThisFrame, input.ProneToggledThisFrame, false));

            TacticalSprint = input != null && MotorMath.TacticalSprint(TacticalSprint, input.SprintDoubleTappedThisFrame, input.Sprint, Low, move.y,
                input.Aim, MovementLocked, TacticalSprintAllowed);
            if (MovementLocked || ExternalControl) move = Vector2.zero;
            float baseSpeed = MotorMath.TargetSpeed(move.magnitude, input != null && input.Sprint, Stance, move.y, settings, TacticalSprint);
            Running = MotorMath.IsRunning(baseSpeed, settings);
            float load = Mathf.Max(0f, LoadRatio);
            float targetSpeed = baseSpeed * Mathf.Max(0f, SpeedScale) * Mathf.Max(0f, ConditionSpeedScale) * (Running ? MotorMath.LoadSprintScale(load, settings) : 1f);
            float aimYaw = look != null ? look.State.AimYaw : transform.eulerAngles.y;
            Vector3 dir = Quaternion.Euler(0f, aimYaw, 0f) * new Vector3(move.x, 0f, move.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            Vector3 targetVelocity = dir.sqrMagnitude > 0f ? dir.normalized * targetSpeed : Vector3.zero;
            bool grounded = _controller.isGrounded;
            float inertia = MotorMath.LoadAccelerationScale(load, settings) * (grounded ? 1f : settings.AirControl);
            _horizontalVelocity = MotorMath.Accelerate(_horizontalVelocity, targetVelocity, settings.Acceleration * inertia, settings.Deceleration * inertia, dt);

            if (ExternalControl)
            {
                _horizontalVelocity = Vector3.zero;
                _verticalVelocity = 0f;
                _jumpRequested = false;
            }
            else
            {
                if (grounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
                if (_jumpRequested && grounded && Stance == Stance.Stand && !MovementLocked && _prone < 0.01f)
                    _verticalVelocity = MotorMath.JumpVelocity(settings.JumpHeight * MotorMath.LoadJumpScale(load, settings), settings.Gravity);
                _jumpRequested = false;
                _verticalVelocity += settings.Gravity * dt;
                Vector3 horizontal = _horizontalVelocity * dt;
                if (MoveFilter != null && horizontal.sqrMagnitude > 1e-10f)
                {
                    var allowed = MoveFilter.Filter(horizontal);
                    // Zablokowany kierunek traci prędkość, żeby po zwolnieniu przejścia postać nie wystrzeliła do przodu.
                    if ((allowed - horizontal).sqrMagnitude > 1e-10f) _horizontalVelocity = allowed / Mathf.Max(dt, 1e-5f);
                    horizontal = allowed;
                }
                _controller.Move(horizontal + Vector3.up * (_verticalVelocity * dt));
            }

            float transition = Mathf.Max(0.05f, settings.ProneTransitionTime);
            _prone = Mathf.MoveTowards(_prone, Prone ? 1f : 0f, dt / transition);
            float targetHeight = MotorMath.Height(Stance, settings);
            float heightSpeed = Prone || _prone > 0f
                ? (settings.StandHeight - settings.ProneHeight) / transition
                : settings.CrouchTransitionSpeed * (settings.StandHeight - settings.CrouchHeight);
            _height = Mathf.MoveTowards(_height, targetHeight, heightSpeed * dt);
            ApplyHeight();

            string stance = Prone ? " (leży)" : Crouched ? " (kucanie)" : "";
            DebugOverlay.SetLine("Prędkość", $"{Speed:0.00} m/s{stance}{(TacticalSprint ? " (sprint taktyczny)" : "")}, obciążenie {load:0.00}");
            DebugOverlay.SetLine("Na ziemi", _controller.isGrounded ? "tak" : "nie");
        }

        private float RadiusFor(float height) =>
            Mathf.Lerp(settings.ProneRadius, _standRadius, Mathf.InverseLerp(settings.ProneHeight, settings.CrouchHeight, height));

        private void ApplyHeight()
        {
            float radius = Mathf.Min(RadiusFor(_height), _height * 0.5f);
            _controller.radius = radius;
            _controller.height = _height;
            _controller.center = new Vector3(0f, _height * 0.5f, 0f);
            _controller.stepOffset = Mathf.Min(0.3f, _height - 0.01f);
        }

        /// <summary>Czy nad postacią jest miejsce na wyższą postawę (górna część kapsuły tej postawy).</summary>
        private bool HasRoom(Stance stance)
        {
            float height = MotorMath.Height(stance, settings);
            float radius = Mathf.Min(RadiusFor(height), height * 0.5f) * 0.95f;
            // Od wysokości obecnej postawy (nie od ziemi): stopień schodów albo rampa pod nogami nie blokuje wstawania.
            float from = Mathf.Max(MotorMath.Height(Stance, settings) - radius, radius + 0.3f);
            Vector3 bottom = transform.position + Vector3.up * Mathf.Min(from, height - radius);
            Vector3 top = transform.position + Vector3.up * Mathf.Max(radius + 0.06f, height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (_overlap[i] != _controller && !_overlap[i].transform.IsChildOf(transform)) return false;
            return true;
        }
    }
}
