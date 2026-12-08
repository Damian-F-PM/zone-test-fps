using Strefa.Body;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Stopy na ziemi: krok proceduralny (<see cref="GaitModel"/>) i IK nóg (<see cref="TwoBoneIK"/>, kolano do przodu).
    /// Działa po <see cref="BodyRigController"/> (obniżenie bioder w przysiadzie, leżenie) i przed
    /// <see cref="FirstPersonBodySolver"/>, więc obniżenie miednicy na stopniach i zboczach przesuwa też kamerę.
    /// W leżeniu i w powietrzu waga IK spada do zera (zostaje machanie nogami z BodyRigController).
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class FootPlacement : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private LookController look;
        [SerializeField] private Transform armature;
        [SerializeField] private Transform leftUpperLeg, leftLowerLeg, leftFoot, rightUpperLeg, rightLowerLeg, rightFoot;
        [SerializeField] private GaitSettings gait = new GaitSettings();
        [Tooltip("Wysokość kostki nad podeszwą (m) przy stopie rozmiaru 1.")]
        [SerializeField] private float ankleHeight = 0.06f;
        [Tooltip("Najwięcej, o ile miednica schodzi, żeby niższa stopa sięgnęła ziemi (m).")]
        [SerializeField] private float maxPelvisDrop = 0.25f;
        [Tooltip("Szybkość dochodzenia miednicy (1/s).")]
        [SerializeField] private float pelvisSharpness = 12f;
        [Tooltip("Ziemia dalej pod ciałem niż tyle (m) = w powietrzu.")]
        [SerializeField] private float groundedDistance = 0.3f;
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private bool footIK = true;

        private GaitModel _gait;
        private Vector3 _lastBody, _velocity;
        private bool _hasLast;
        private float _pelvis, _weight;
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private GaitModel.GroundQuery _query;

        public GaitModel Gait => _gait;
        public float Weight => _weight;
        public float PelvisDrop => _pelvis;

        public void Configure(PlayerMotor playerMotor, LookController lookController, Transform armatureRoot,
            Transform lUpper, Transform lLower, Transform lFoot, Transform rUpper, Transform rLower, Transform rFoot)
        {
            motor = playerMotor; look = lookController; armature = armatureRoot;
            leftUpperLeg = lUpper; leftLowerLeg = lLower; leftFoot = lFoot;
            rightUpperLeg = rUpper; rightLowerLeg = rLower; rightFoot = rFoot;
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Jeden krok rigu nóg (publiczny dla testów w EditMode).</summary>
        public void Tick(float dt)
        {
            _gait ??= new GaitModel(gait);
            _query ??= (Vector3 p, out Vector3 g, out Vector3 n) => GroundAt(p, StepDownReach, out g, out n);
            float yaw = look != null ? look.State.BodyYaw : transform.eulerAngles.y;
            var body = transform.position;
            // Prędkość z rzeczywistego przesunięcia ciała (po kolizjach), wygładzona; skok dalej niż krok = teleport.
            if (dt > 0f && _hasLast)
            {
                var measured = (body - _lastBody) / dt;
                measured.y = 0f;
                if (measured.magnitude > 20f) measured = Vector3.zero;
                _velocity = Vector3.Lerp(_velocity, measured, 1f - Mathf.Exp(-10f * dt));
            }
            _lastBody = body; _hasLast = true;
            var velocity = _velocity;

            bool grounded = GroundAt(body, groundedDistance, out _, out _);
            float prone = motor != null ? Mathf.SmoothStep(0f, 1f, motor.ProneAmount) : 0f;
            float target = footIK && grounded ? 1f - prone : 0f;
            _weight = Mathf.MoveTowards(_weight, target, dt * 6f);
            if (dt <= 0f) _weight = target;
            _gait.Step(body, velocity, yaw, dt, _query);
            if (_weight <= 0f || armature == null) { _pelvis = 0f; return; }

            float footScale = FootScale();
            var l = _gait.Current(0, body, velocity, yaw, _query);
            var r = _gait.Current(1, body, velocity, yaw, _query);
            var lAnkle = l.position + l.normal * (ankleHeight * footScale);
            var rAnkle = r.position + r.normal * (ankleHeight * footScale);

            // Miednica w dół, jeśli niższa kostka jest poza zasięgiem nogi (stopnie, zbocza).
            float reach = Mathf.Max(Deficit(leftUpperLeg, leftLowerLeg, leftFoot, lAnkle), Deficit(rightUpperLeg, rightLowerLeg, rightFoot, rAnkle));
            float want = Mathf.Clamp(reach, 0f, maxPelvisDrop) * _weight;
            _pelvis = dt > 0f ? Mathf.Lerp(_pelvis, want, 1f - Mathf.Exp(-pelvisSharpness * dt)) : want;
            armature.position -= Vector3.up * _pelvis;

            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Leg(leftUpperLeg, leftLowerLeg, leftFoot, lAnkle, l.yaw, l.normal, forward);
            Leg(rightUpperLeg, rightLowerLeg, rightFoot, rAnkle, r.yaw, r.normal, forward);
        }

        private float FootScale()
        {
            var shape = leftFoot != null ? leftFoot.Find(SkeletonLayout.ShapeName(HumanBodyBones.LeftFoot)) : null;
            return shape != null ? shape.localScale.y : 1f;
        }

        private static float Deficit(Transform upper, Transform lower, Transform foot, Vector3 ankle)
        {
            if (upper == null || lower == null || foot == null) return 0f;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, foot.position);
            return Vector3.Distance(upper.position, ankle) - length * 0.98f;
        }

        private void Leg(Transform upper, Transform lower, Transform foot, Vector3 ankle, float yaw, Vector3 normal, Vector3 forward)
        {
            if (upper == null || lower == null || foot == null) return;
            var hint = lower.position + forward * 0.5f;
            var footStart = foot.rotation;
            TwoBoneIK.Solve(upper, lower, foot, ankle, hint, _weight);
            // Stopa: palcami w kierunku kroku, podeszwą na ziemi (T-poza: obrót stopy = obrót ciała).
            var aligned = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
            foot.rotation = Quaternion.Slerp(footStart, aligned, _weight);
        }

        /// <summary>Jak głęboko pod ciałem stopa szuka ziemi (zejście ze stopnia), m.</summary>
        private const float StepDownReach = 0.6f;

        /// <summary>Ziemia pod punktem (do <paramref name="maxBelow"/> niżej): najbliższe trafienie w dół, bez własnych zderzaczy gracza.</summary>
        public bool GroundAt(Vector3 point, float maxBelow, out Vector3 ground, out Vector3 normal)
        {
            ground = point; normal = Vector3.up;
            const float above = 0.6f;
            var origin = point + Vector3.up * above;
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, above + maxBelow, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.transform.IsChildOf(transform) || h.distance >= best) continue;
                best = h.distance; ground = h.point; normal = h.normal;
            }
            return !float.IsPositiveInfinity(best);
        }
    }
}
