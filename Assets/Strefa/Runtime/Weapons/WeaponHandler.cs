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

        [Header("Zaczepienie (cel; wartości bieżące dochodzą płynnie)")]
        [Range(0f, 1f), Tooltip("1 = kolba w dołku strzeleckim, 0 = broń trzymana samą prawą dłonią.")]
        [SerializeField] private float shoulderTarget = 1f;
        [Range(0f, 1f), Tooltip("1 = lewa dłoń na łożu, 0 = lewa dłoń wolna.")]
        [SerializeField] private float leftHandTarget = 1f;

        private WeaponPoseSmoother _smoother;
        private Vector2 _sway, _swayVelocity;
        private bool _initialized;

        public ReadyStance Stance => stance;
        public bool CanFire => ReadyStanceLogic.CanFire(stance) && ShoulderWeight > 0.95f && LeftHandWeight > 0.95f;
        public WeaponRig Weapon => weapon;
        public Transform Holder => holder;

        /// <summary>Bieżąca poza z kolbą w dołku (układ celowania), z swayem.</summary>
        public Vector3 ShoulderPosition => _smoother.Position;
        public Quaternion ShoulderRotation => _smoother.Rotation * Quaternion.Euler(-_sway.y, _sway.x, 0f);
        public float ShoulderWeight { get; private set; } = 1f;
        public float LeftHandWeight { get; private set; } = 1f;

        /// <summary>Ustawia cele wag (np. sekwencja przeładowania w etapie 5).</summary>
        public void SetAnchorTargets(float shoulder, float leftHand)
        {
            shoulderTarget = Mathf.Clamp01(shoulder);
            leftHandTarget = Mathf.Clamp01(leftHand);
        }

        public void Configure(PlayerInputReader reader, LookController lookController, Transform weaponHolder, WeaponRig rig)
        {
            input = reader; look = lookController; holder = weaponHolder; weapon = rig;
        }

        private void Update()
        {
            if (weapon == null || weapon.Definition == null) return;
            var def = weapon.Definition;
            float dt = Time.deltaTime;

            if (input != null && input.StanceSteps != 0) stance = ReadyStanceLogic.Apply(stance, input.StanceSteps);

            var target = def.PoseFor(stance);
            if (!_initialized) { _smoother.Snap(target); _initialized = true; }
            _smoother.Step(target, dt, def.PositionSmoothTime, def.RotationSharpness);

            float sensitivity = look != null ? look.Settings.Sensitivity : 0.1f;
            Vector2 lookDeg = input != null && !input.Freelook ? input.LookDelta * sensitivity : Vector2.zero;
            Vector2 swayTarget = Vector2.ClampMagnitude(-lookDeg * def.SwayPerDegree, def.MaxSwayDegrees);
            _sway = Vector2.SmoothDamp(_sway, swayTarget, ref _swayVelocity, def.SwaySmoothTime, Mathf.Infinity, dt);

            ShoulderWeight = Mathf.MoveTowards(ShoulderWeight, shoulderTarget, def.AnchorBlendSpeed * dt);
            LeftHandWeight = Mathf.MoveTowards(LeftHandWeight, leftHandTarget, def.AnchorBlendSpeed * dt);

            DebugOverlay.SetLine("Broń", $"{def.DisplayName}, {ReadyStanceLogic.DisplayName(stance)}{(CanFire ? "" : " (strzał zablokowany)")}");
            DebugOverlay.SetLine("Kolba w dołku / lewa dłoń", $"{ShoulderWeight:0.00} / {LeftHandWeight:0.00}");
        }
    }
}
