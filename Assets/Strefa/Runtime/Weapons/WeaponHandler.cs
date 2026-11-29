using Strefa.Debugging;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Ustawia broń w świecie: oko + kierunek celowania (nie kamery, więc freelook nie rusza broni)
    /// + poza z aktualnej pozycji ready, sway od myszy i lekkie bujanie od kroków.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class WeaponHandler : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform holder;
        [SerializeField] private WeaponRig weapon;
        [SerializeField] private ReadyStance stance = ReadyStance.Forward;

        private WeaponPoseSmoother _smoother;
        private Vector2 _sway, _swayVelocity;
        private float _bobPhase;
        private bool _initialized;

        public ReadyStance Stance => stance;
        public bool CanFire => ReadyStanceLogic.CanFire(stance);
        public WeaponRig Weapon => weapon;
        public Transform Holder => holder;

        public void Configure(PlayerInputReader reader, LookController lookController, PlayerMotor playerMotor, Transform weaponHolder, WeaponRig rig)
        {
            input = reader; look = lookController; motor = playerMotor; holder = weaponHolder; weapon = rig;
        }

        private void Update()
        {
            if (weapon == null || weapon.Definition == null || holder == null || look == null) return;
            var def = weapon.Definition;
            float dt = Time.deltaTime;

            if (input != null && input.StanceSteps != 0) stance = ReadyStanceLogic.Apply(stance, input.StanceSteps);

            var target = def.PoseFor(stance);
            if (!_initialized) { _smoother.Snap(target); _initialized = true; }
            _smoother.Step(target, dt, def.PositionSmoothTime, def.RotationSharpness);

            Vector2 lookDeg = input != null && !input.Freelook ? input.LookDelta * look.Settings.Sensitivity : Vector2.zero;
            Vector2 swayTarget = Vector2.ClampMagnitude(-lookDeg * def.SwayPerDegree, def.MaxSwayDegrees);
            _sway = Vector2.SmoothDamp(_sway, swayTarget, ref _swayVelocity, def.SwaySmoothTime, Mathf.Infinity, dt);

            Vector3 bob = Vector3.zero;
            if (motor != null && motor.IsMoving)
            {
                float speedFactor = Mathf.Clamp01(motor.Speed / motor.Settings.WalkSpeed);
                _bobPhase += dt * motor.Settings.BobFrequency * Mathf.PI * Mathf.Max(0.5f, speedFactor);
                bob = new Vector3(Mathf.Sin(_bobPhase) * def.BobLateral, -Mathf.Abs(Mathf.Cos(_bobPhase)) * def.BobVertical, 0f) * speedFactor;
            }

            Transform eye = look.CameraTransform != null && look.CameraTransform.parent != null ? look.CameraTransform.parent : transform;
            var swayRotation = Quaternion.Euler(-_sway.y, _sway.x, 0f);
            var (pos, rot) = WeaponPoseMath.Compose(eye.position, look.State.AimRotation, _smoother.Position + bob, _smoother.Rotation * swayRotation);
            holder.SetPositionAndRotation(pos, rot);

            DebugOverlay.SetLine("Broń", $"{def.DisplayName}, {ReadyStanceLogic.DisplayName(stance)}{(CanFire ? "" : " (strzał zablokowany)")}");
        }
    }
}
