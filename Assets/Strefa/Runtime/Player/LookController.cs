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

        // --- Oglądanie trzymanego przedmiotu (plecak w ręce) ---

        private bool _inspecting;
        private Vector3 _inspectTarget;
        private InspectState _inspect;
        private int _pendingStep;

        /// <summary>Wzrok przypięty do przedmiotu w ręce: mysz rozgląda się po nim w małym stożku, a pchnięcie za krawędź obraca przedmiot.</summary>
        public bool Inspecting => _inspecting;
        [Tooltip("Pół-zakres rozglądania się po trzymanym przedmiocie (stopnie: yaw, pitch).")]
        [SerializeField] private Vector2 inspectRange = new Vector2(14f, 20f);
        [Tooltip("Ile stopni „pchnięcia” za krawędź zakresu obraca przedmiot o jedną ścianę.")]
        [SerializeField] private float inspectStepPush = 6f;

        /// <summary>Włącza oglądanie; punkt (świat) aktualizować co klatkę przez <see cref="SetInspectTarget"/>.</summary>
        public void BeginInspect(Vector3 worldTarget) { _inspecting = true; _inspectTarget = worldTarget; _inspect = default; _pendingStep = 0; }
        public void SetInspectTarget(Vector3 worldTarget) => _inspectTarget = worldTarget;
        public void EndInspect() { _inspecting = false; _pendingStep = 0; }
        /// <summary>Krok obrotu zebrany od ostatniego wywołania: -1 w lewo, +1 w prawo, 0 brak.</summary>
        public int ConsumeInspectStep() { int s = _pendingStep; _pendingStep = 0; return s; }
        /// <summary>Po obrocie przedmiotu wzrok wraca na środek.</summary>
        public void RecenterInspect() => _inspect = default;

        private void UpdateInspect(Vector2 delta)
        {
            Vector3 eye = cameraTransform != null ? cameraTransform.position : transform.position + Vector3.up * 1.7f;
            Vector3 dir = _inspectTarget - eye;
            float baseYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float basePitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            int step = InspectSolver.Step(ref _inspect, delta, inspectRange, inspectStepPush);
            if (step != 0) _pendingStep = step;
            _state.AimYaw = Mathf.Repeat(baseYaw + _inspect.Offset.x + 180f, 360f) - 180f;
            _state.AimPitch = Mathf.Clamp(basePitch + _inspect.Offset.y, -settings.MaxPitch, settings.MaxPitch);
            _state.FreeYaw = 0f; _state.FreePitch = 0f; _state.Freelook = false;
        }

        private void Update()
        {
            Vector2 delta = input != null ? input.LookDelta * settings.Sensitivity * SensitivityScale : Vector2.zero;
            if (_inspecting)
            {
                UpdateInspect(delta);
                transform.rotation = _state.BodyRotation;
                DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0} (oglądanie)");
                return;
            }
            bool freelook = input != null && input.Freelook;
            bool moving = motor != null && motor.IsMoving;

            LookSolver.Step(ref _state, delta, freelook, moving, Time.deltaTime, settings);

            transform.rotation = _state.BodyRotation;

            DebugOverlay.SetLine("Ciało yaw", _state.BodyYaw.ToString("0.0"));
            DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0}");
            DebugOverlay.SetLine("Freelook", _state.Freelook ? $"TAK ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})" : $"nie ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})");
        }
    }

    /// <summary>Stan rozglądania się po trzymanym przedmiocie.</summary>
    public struct InspectState
    {
        public Vector2 Offset;
        public float Push;
    }

    public static class InspectSolver
    {
        /// <summary>
        /// Przesuwa wzrok w zakresie ±range. Ruch dalej w bok zbiera „pchnięcie”; po <paramref name="stepPush"/> stopniach zwraca krok
        /// (+1 w prawo, -1 w lewo) i zeruje stan, żeby jeden ruch nie obrócił o kilka ścian. Ruch z powrotem kasuje pchnięcie.
        /// </summary>
        public static int Step(ref InspectState s, Vector2 delta, Vector2 range, float stepPush)
        {
            float x = s.Offset.x + delta.x;
            if (Mathf.Abs(x) > range.x)
            {
                float over = Mathf.Abs(x) - range.x;
                if (s.Push != 0f && Mathf.Sign(s.Push) != Mathf.Sign(x)) s.Push = 0f;
                s.Push += Mathf.Sign(x) * over;
                x = Mathf.Sign(x) * range.x;
            }
            else if (Mathf.Abs(x) < Mathf.Abs(s.Offset.x)) s.Push = 0f;
            s.Offset = new Vector2(x, Mathf.Clamp(s.Offset.y + delta.y, -range.y, range.y));
            if (Mathf.Abs(s.Push) >= stepPush)
            {
                int step = s.Push > 0f ? 1 : -1;
                s = default;
                return step;
            }
            return 0;
        }
    }
}
