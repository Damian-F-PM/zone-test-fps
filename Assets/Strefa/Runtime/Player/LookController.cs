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

        // --- Oglądanie przedmiotu (plecak w ręce albo na ziemi) ---

        private bool _inspecting;
        private Vector3 _inspectTarget;
        private InspectState _inspect;

        /// <summary>Wzrok przypięty do przedmiotu: mysz rozgląda się po nim w stożku ±<see cref="inspectRange"/>.</summary>
        public bool Inspecting => _inspecting;
        [Tooltip("Pół-zakres rozglądania się po oglądanym przedmiocie (stopnie: yaw, pitch); sięga do strzałek obrotu przy krawędziach.")]
        [SerializeField] private Vector2 inspectRange = new Vector2(46f, 34f);

        public Vector2 InspectRange => inspectRange;
        /// <summary>Włącza oglądanie; punkt (świat) aktualizować co klatkę przez <see cref="SetInspectTarget"/>.</summary>
        public void BeginInspect(Vector3 worldTarget) { _inspecting = true; _inspectTarget = worldTarget; _inspect = default; }
        public void SetInspectTarget(Vector3 worldTarget) => _inspectTarget = worldTarget;
        public void EndInspect() => _inspecting = false;
        /// <summary>Ciało nie obraca się w miejscu za wzrokiem (patrzenie na własne kieszenie: ładownice nie uciekają spod wzroku).</summary>
        public bool HoldBody { get; set; }
        /// <summary>Ruch myszy zajęty przez inne okno (menu kołowe): kamera się nie obraca.</summary>
        public bool MouseCaptured { get; set; }
        /// <summary>Po zmianie widoku wzrok wraca na środek przedmiotu.</summary>
        public void RecenterInspect() => _inspect = default;
        /// <summary>Obrót ciała z kodu (np. postać obchodzi plecak na ziemi).</summary>
        public void SetBodyYaw(float yaw) => _state.BodyYaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;

        private void UpdateInspect(Vector2 delta)
        {
            Vector3 eye = cameraTransform != null ? cameraTransform.position : transform.position + Vector3.up * 1.7f;
            Vector3 dir = _inspectTarget - eye;
            // Prawie pionowo w dół kierunek w poziomie jest niestabilny: wtedy przód ciała.
            float baseYaw = new Vector2(dir.x, dir.z).magnitude < 0.25f * dir.magnitude ? _state.BodyYaw : Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float basePitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            InspectSolver.Step(ref _inspect, delta, inspectRange);
            _state.AimYaw = Mathf.Repeat(baseYaw + _inspect.Offset.x + 180f, 360f) - 180f;
            _state.AimPitch = Mathf.Clamp(basePitch + _inspect.Offset.y, -settings.MaxPitch, settings.MaxPitch);
            _state.FreeYaw = 0f; _state.FreePitch = 0f; _state.Freelook = false;
        }

        private void Update()
        {
            // Otwarte menu kołowe zabiera ruch myszy (wybór kierunkiem), kamera stoi.
            Vector2 delta = input != null && !MouseCaptured ? input.LookDelta * settings.Sensitivity * SensitivityScale : Vector2.zero;
            if (_inspecting)
            {
                UpdateInspect(delta);
                transform.rotation = _state.BodyRotation;
                DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0} (oglądanie)");
                return;
            }
            bool freelook = input != null && input.Freelook;
            bool moving = motor != null && motor.IsMoving;

            LookSolver.Step(ref _state, delta, freelook, moving, Time.deltaTime, settings, HoldBody);

            transform.rotation = _state.BodyRotation;

            DebugOverlay.SetLine("Ciało yaw", _state.BodyYaw.ToString("0.0"));
            DebugOverlay.SetLine("Celowanie yaw/pitch", $"{_state.AimYaw:0.0} / {_state.AimPitch:0.0}");
            DebugOverlay.SetLine("Freelook", _state.Freelook ? $"TAK ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})" : $"nie ({_state.FreeYaw:0.0} / {_state.FreePitch:0.0})");
        }
    }

    /// <summary>Stan rozglądania się po oglądanym przedmiocie.</summary>
    public struct InspectState
    {
        public Vector2 Offset;
    }

    public static class InspectSolver
    {
        /// <summary>Przesuwa wzrok w zakresie ±range (bez obracania przedmiotu: obrót wybiera się strzałką i klawiszem interakcji).</summary>
        public static void Step(ref InspectState s, Vector2 delta, Vector2 range)
        {
            s.Offset = new Vector2(Mathf.Clamp(s.Offset.x + delta.x, -range.x, range.x), Mathf.Clamp(s.Offset.y + delta.y, -range.y, range.y));
        }
    }
}
