using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Steruje trzema osiami: obraca korzeń postaci (ciało) i kamerę (celowanie + freelook).
    /// Kamera jest sterowana kodem i nie zależy od animacji głowy.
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
            Vector2 delta = input != null ? input.LookDelta * settings.Sensitivity : Vector2.zero;
            bool freelook = input != null && input.Freelook;
            bool moving = motor != null && motor.IsMoving;

            LookSolver.Step(ref _state, delta, freelook, moving, Time.deltaTime, settings);

            transform.rotation = _state.BodyRotation;
            if (cameraTransform != null) cameraTransform.rotation = _state.CameraRotation;

            DebugOverlay.SetLine("Ciało yaw", _state.BodyYaw.ToString("0.0"));
            DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0}");
            DebugOverlay.SetLine("Freelook", _state.Freelook ? $"TAK ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})" : $"nie ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})");
        }
    }
}
