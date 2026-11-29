using Strefa.Debugging;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Stan broni: pozycja ready (kółko myszy), płynne przejścia, sway, oraz wagi zaczepienia:
    /// kolba w dołku ↔ broń w prawej dłoni, i lewa dłoń na łożu ↔ wolna.
    /// Samo ustawienie broni i rąk robi FirstPersonBodySolver.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class WeaponHandler : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private Transform holder;
        [SerializeField] private WeaponRig weapon;
        [SerializeField] private ReadyStance stance = ReadyStance.Forward;

        [Header("Kolizja lufy")]
        [SerializeField] private WeaponCollisionSettings collision = new WeaponCollisionSettings();
        [SerializeField] private Transform shoulderPocket;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Zaczepienie (cel; wartości bieżące dochodzą płynnie)")]
        [Range(0f, 1f), Tooltip("1 = kolba w dołku strzeleckim, 0 = broń trzymana samą prawą dłonią.")]
        [SerializeField] private float shoulderTarget = 1f;
        [Range(0f, 1f), Tooltip("1 = lewa dłoń na łożu, 0 = lewa dłoń wolna.")]
        [SerializeField] private float leftHandTarget = 1f;

        private WeaponPoseSmoother _smoother;
        private Vector2 _sway, _swayVelocity;
        private bool _initialized;
        private float _retract;
        private ReadyStance? _forced;
        private float _penetration;

        /// <summary>Pozycja wybrana przez gracza (kółko myszy).</summary>
        public ReadyStance Stance => stance;
        /// <summary>Pozycja faktyczna: wymuszona przez przeszkodę albo wybrana przez gracza.</summary>
        public ReadyStance EffectiveStance => _forced ?? stance;
        public ReadyStance? ForcedStance => _forced;
        public float Retract => _retract;
        public bool CanFire => ReadyStanceLogic.CanFire(EffectiveStance) && _retract < 0.01f && ShoulderWeight > 0.95f && LeftHandWeight > 0.95f;
        public WeaponRig Weapon => weapon;
        public Transform Holder => holder;

        /// <summary>Bieżąca poza z kolbą w dołku (układ celowania), z swayem.</summary>
        public Vector3 ShoulderPosition => _smoother.Position + Vector3.back * _retract;
        public Quaternion ShoulderRotation => _smoother.Rotation * Quaternion.Euler(-_sway.y, _sway.x, 0f);
        public float ShoulderWeight { get; private set; } = 1f;
        public float LeftHandWeight { get; private set; } = 1f;

        /// <summary>Ustawia cele wag (np. sekwencja przeładowania w etapie 5).</summary>
        public void SetAnchorTargets(float shoulder, float leftHand)
        {
            shoulderTarget = Mathf.Clamp01(shoulder);
            leftHandTarget = Mathf.Clamp01(leftHand);
        }

        public void Configure(PlayerInputReader reader, LookController lookController, Transform weaponHolder, WeaponRig rig, Transform pocket)
        {
            input = reader; look = lookController; holder = weaponHolder; weapon = rig; shoulderPocket = pocket;
        }

        private void Update()
        {
            if (weapon == null || weapon.Definition == null) return;
            var def = weapon.Definition;
            float dt = Time.deltaTime;

            if (input != null && input.StanceSteps != 0) stance = ReadyStanceLogic.Apply(stance, input.StanceSteps);

            UpdateCollision(def, dt);

            var target = def.PoseFor(EffectiveStance);
            if (!_initialized) { _smoother.Snap(target); _initialized = true; }
            _smoother.Step(target, dt, def.PositionSmoothTime, def.RotationSharpness);

            float sensitivity = look != null ? look.Settings.Sensitivity : 0.1f;
            Vector2 lookDeg = input != null && !input.Freelook ? input.LookDelta * sensitivity : Vector2.zero;
            Vector2 swayTarget = Vector2.ClampMagnitude(-lookDeg * def.SwayPerDegree, def.MaxSwayDegrees);
            _sway = Vector2.SmoothDamp(_sway, swayTarget, ref _swayVelocity, def.SwaySmoothTime, Mathf.Infinity, dt);

            ShoulderWeight = Mathf.MoveTowards(ShoulderWeight, shoulderTarget, def.AnchorBlendSpeed * dt);
            LeftHandWeight = Mathf.MoveTowards(LeftHandWeight, leftHandTarget, def.AnchorBlendSpeed * dt);

            DebugOverlay.SetLine("Broń", $"{def.DisplayName}, {ReadyStanceLogic.DisplayName(EffectiveStance)}{(_forced.HasValue ? " (wymuszona przez przeszkodę)" : "")}{(CanFire ? "" : ", strzał zablokowany")}");
            DebugOverlay.SetLine("Lufa", $"długość {weapon.Length:0.00} m{(weapon.SuppressorAttached ? " z tłumikiem" : "")}, wnikanie {_penetration * 100f:0} cm, cofnięcie {_retract * 100f:0} cm");
            DebugOverlay.SetLine("Kolba w dołku / lewa dłoń", $"{ShoulderWeight:0.00} / {LeftHandWeight:0.00}");
        }
    
        /// <summary>Sprawdza drogę lufy w pozie „przed siebie” i decyduje o cofnięciu lub wymuszonej pozycji.</summary>
        private void UpdateCollision(WeaponDefinition def, float dt)
        {
            if (shoulderPocket == null || look == null) { _penetration = 0f; _forced = null; _retract = Mathf.MoveTowards(_retract, 0f, collision.RetractSpeed * dt); return; }

            Quaternion aim = look.State.AimRotation;
            Vector3 pocket = shoulderPocket.position;
            float length = weapon.Length;
            Transform ignore = transform;

            float free = WeaponCollision.Measure(pocket, aim * Vector3.forward, length, collision.ProbeRadius, collisionMask, ignore, collision.ProbeBackOffset);
            _penetration = length - free;

            bool PoseClear(WeaponPose pose)
            {
                Vector3 start = pocket + aim * pose.Position;
                Vector3 dir = aim * pose.Rotation * Vector3.forward;
                return WeaponCollision.Measure(start, dir, length, collision.ProbeRadius, collisionMask, ignore) >= length - 0.005f;
            }

            bool needsChoice = _penetration > collision.MaxRetract && !_forced.HasValue;
            bool lowClear = needsChoice && PoseClear(def.LowReadyPose);
            bool highClear = needsChoice && !lowClear && PoseClear(def.HighReadyPose);
            var (retract, forced) = WeaponCollision.Decide(_penetration, _forced, lowClear, highClear, collision);
            _forced = forced;
            _retract = Mathf.MoveTowards(_retract, retract, collision.RetractSpeed * dt);
        }
    }
}
