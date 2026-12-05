using Strefa.Body;
using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Wychylenie pod Q / E (przytrzymane): spina <see cref="LeanModel"/> z wejściem, ruchem i ciałem.
    /// Miejsce po bokach sprawdza rzutem kuli od oka (bez wychylenia) w poziomie, prostopadle do kierunku celowania.
    /// Przesunięcie i przechył nakłada <see cref="FirstPersonBodySolver"/> (kamera, tułów, broń).
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class LeanController : MonoBehaviour
    {
        [SerializeField] private LeanSettings settings = new LeanSettings();
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private LookController look;
        [SerializeField] private FirstPersonBodySolver solver;
        [SerializeField] private LayerMask obstacles = ~0;

        private LeanState _state;
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        public LeanSettings Settings => settings;
        /// <summary>-1 pełne w lewo … +1 pełne w prawo.</summary>
        public float Amount => _state.Amount;
        /// <summary>Wolna droga w lewo / w prawo z ostatniej klatki (m).</summary>
        public float ClearanceLeft { get; private set; }
        public float ClearanceRight { get; private set; }

        public void Configure(PlayerInputReader reader, PlayerMotor playerMotor, LookController lookController, FirstPersonBodySolver bodySolver)
        {
            input = reader; motor = playerMotor; look = lookController; solver = bodySolver;
        }

        private void Update()
        {
            int axis = input != null ? input.LeanAxis : 0;
            float target = LeanModel.Target(axis, motor != null && (motor.Running || motor.Prone), motor != null && motor.ExternalControl);

            Vector3 eye = solver != null && solver.HasUnleanedEye ? solver.UnleanedEye : transform.position + Vector3.up * 1.6f;
            float yaw = look != null ? look.State.AimYaw : transform.eulerAngles.y;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            ClearanceLeft = Probe(eye, -right);
            ClearanceRight = Probe(eye, right);

            LeanModel.Step(ref _state, target, LeanModel.Limit(ClearanceLeft, settings), LeanModel.Limit(ClearanceRight, settings), Time.deltaTime, settings);

            if (solver != null)
            {
                solver.LeanOffset = LeanModel.Offset(_state, settings);
                solver.LeanRoll = LeanModel.Roll(_state, settings);
                solver.LeanCameraRoll = LeanModel.CameraRoll(_state, settings);
            }
            DebugOverlay.SetLine("Wychylenie", $"{_state.Amount:+0.00;-0.00;0.00} (miejsce L {ClearanceLeft:0.00} / P {ClearanceRight:0.00} m)");
        }

        /// <summary>Wolna droga środka kuli w kierunku <paramref name="dir"/> (do <see cref="LeanSettings.Offset"/>), z pominięciem własnych colliderów.</summary>
        private float Probe(Vector3 origin, Vector3 dir)
        {
            float best = settings.Offset;
            int count = Physics.SphereCastNonAlloc(origin, settings.ProbeRadius, dir, _hits, settings.Offset, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                // Kula, która już na starcie dotyka przeszkody, zwraca odległość 0: brak miejsca.
                float d = _hits[i].distance;
                if (d < best) best = d;
            }
            return Mathf.Max(0f, best);
        }
    }
}
