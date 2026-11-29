using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Liczy trzy osie (biodra, celowanie, wzrok) i obraca korzeń postaci (biodra).
    /// Kręgosłup, szyję, głowę, broń i kamerę ustawia FirstPersonBodySolver.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class LookController : MonoBehaviour
    {
        [SerializeField] private LookSettings settings = new LookSettings();
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform cameraTransform;

        private LookState _state;

        public LookState State => _state;
        public LookSettings Settings => settings;
        public Transform CameraTransform => cameraTransform;
        /// <summary>Mnożnik czułości (celowanie zwęża pole widzenia, więc czułość spada proporcjonalnie).</summary>
        public float SensitivityScale { get; set; } = 1f;

        public void Configure(PlayerInputReader reader, PlayerMotor playerMotor, Transform cam)
        {
            input = reader; motor = playerMotor; cameraTransform = cam;
        }

        private void Start()
        {
            float yaw = transform.eulerAngles.y;
            _state.BodyYaw = yaw;
            _state.AimYaw = yaw;
        }

        private void Update()
        {
            Vector2 delta = input != null ? input.LookDelta * settings.Sensitivity * SensitivityScale : Vector2.zero;
            bool freelook = input != null && input.Freelook;
            bool moving = motor != null && motor.IsMoving;

            LookSolver.Step(ref _state, delta, freelook, moving, Time.deltaTime, settings);

            transform.rotation = _state.BodyRotation;

            DebugOverlay.SetLine("Ciało yaw", _state.BodyYaw.ToString("0.0"));
            DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0}");
            DebugOverlay.SetLine("Freelook", _state.Freelook ? $"TAK ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})" : $"nie ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})");
        }
    }
}
