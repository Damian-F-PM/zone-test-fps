using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Player
{
    /// <summary>
    /// Dolna część ciała (przed FirstPersonBodySolver): obniżenie bioder i ugięcie nóg w przysiadzie,
    /// machanie nogami w rytm kroków i przy obrocie w miejscu, pionowe bujanie bioder.
    /// W leżeniu cały szkielet obraca się wokół bioder twarzą w dół (biodra za środkiem kapsuły, klatka nad nim);
    /// tułów i głowę unosi potem FirstPersonBodySolver.
    /// Ukrywa też głowę przed własną kamerą (cień zostaje).
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class BodyRigController : MonoBehaviour
    {
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform armature;
        [SerializeField] private Transform leftUpperLeg, rightUpperLeg, leftLowerLeg, rightLowerLeg;
        [SerializeField] private Transform[] hiddenFromCamera;
        [SerializeField] private float stepSwingDegrees = 25f;
        [SerializeField] private float stepsPerMeter = 0.8f;
        [SerializeField] private float turnStepDegreesPerStep = 30f;
        [SerializeField] private float legLength = 0.87f;
        [Header("Leżenie")]
        [Tooltip("Biodra w leżeniu (układ gracza): wysokość nad ziemią i przesunięcie do tyłu względem środka kapsuły (m).")]
        [SerializeField] private Vector3 proneHips = new Vector3(0f, 0.16f, -0.45f);
        [Tooltip("Ile zostaje z machania nogami przy czołganiu.")]
        [SerializeField] private float proneLegSwing = 0.3f;

        private float _phase;
        private float _armatureBaseY;
        private Vector3 _armatureRest, _hipsRest;
        private Quaternion _armatureRestRotation = Quaternion.identity;
        private bool _hasHips;
        private float _lastBodyYaw;
        private Quaternion _lUpRest, _rUpRest, _lLowRest, _rLowRest;

        public void Configure(LookController lookController, PlayerMotor playerMotor, Transform armatureRoot,
            Transform lUpper, Transform rUpper, Transform lLower, Transform rLower, Transform[] hidden)
        {
            look = lookController; motor = playerMotor; armature = armatureRoot;
            leftUpperLeg = lUpper; rightUpperLeg = rUpper; leftLowerLeg = lLower; rightLowerLeg = rLower;
            hiddenFromCamera = hidden;
        }

        /// <summary>Renderery ukryte przed kamerą oczu (głowa, szyja: tylko cień). Lustro pokazuje je na czas swojego renderowania.</summary>
        public List<Renderer> HiddenRenderers()
        {
            var list = new List<Renderer>();
            if (hiddenFromCamera == null) return list;
            foreach (var root in hiddenFromCamera)
                if (root != null) list.AddRange(root.GetComponentsInChildren<Renderer>());
            return list;
        }

        private void Start()
        {
            if (armature != null)
            {
                _armatureBaseY = armature.localPosition.y;
                _armatureRest = armature.localPosition;
                _armatureRestRotation = armature.localRotation;
                var hips = leftUpperLeg != null ? leftUpperLeg.parent : null;
                if (hips != null && armature.parent != null)
                {
                    _hipsRest = armature.parent.InverseTransformPoint(hips.position);
                    _hasHips = true;
                }
            }
            if (leftUpperLeg != null) _lUpRest = leftUpperLeg.localRotation;
            if (rightUpperLeg != null) _rUpRest = rightUpperLeg.localRotation;
            if (leftLowerLeg != null) _lLowRest = leftLowerLeg.localRotation;
            if (rightLowerLeg != null) _rLowRest = rightLowerLeg.localRotation;
            _lastBodyYaw = transform.eulerAngles.y;

            if (hiddenFromCamera == null) return;
            foreach (var root in hiddenFromCamera)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        private void LateUpdate()
        {
            if (motor == null) return;
            var s = motor.Settings;
            float dt = Time.deltaTime;

            float prone = Mathf.SmoothStep(0f, 1f, motor.ProneAmount);
            float drop = motor.CrouchAmount * s.CrouchHipDrop * (1f - prone);
            float bend = (1f - prone) * Mathf.Acos(Mathf.Clamp((legLength - drop) / legLength, -1f, 1f)) * Mathf.Rad2Deg;

            // Kroki: z prędkości liniowej i z obrotu w miejscu.
            float bodyYaw = look != null ? look.State.BodyYaw : transform.eulerAngles.y;
            float turnRate = Mathf.Abs(Mathf.DeltaAngle(_lastBodyYaw, bodyYaw)) / Mathf.Max(dt, 1e-4f);
            _lastBodyYaw = bodyYaw;
            float stepRate = motor.Speed * stepsPerMeter + turnRate / Mathf.Max(1f, turnStepDegreesPerStep) * 0.5f;
            _phase += stepRate * dt * Mathf.PI;
            float activity = Mathf.Clamp01(motor.Speed / Mathf.Max(0.01f, s.WalkSpeed) + turnRate / 180f);
            float swing = Mathf.Sin(_phase) * stepSwingDegrees * activity * Mathf.Lerp(1f, proneLegSwing, prone);
            float bob = motor.IsMoving ? Mathf.Abs(Mathf.Sin(_phase)) * s.HipBob * activity * (1f - prone) : 0f;

            if (armature != null)
            {
                if (prone <= 0f || !_hasHips)
                {
                    var p = armature.localPosition;
                    armature.localPosition = new Vector3(p.x, _armatureBaseY - drop + bob, p.z);
                    armature.localRotation = _armatureRestRotation;
                }
                else
                {
                    // Obrót wokół bioder: biodra jadą z pozycji stojącej (obniżonej) do pozycji leżącej, reszta szkieletu za nimi.
                    var (position, rotation) = ProneArmature(_armatureRest, _armatureRestRotation, _hipsRest, drop - bob, proneHips, prone);
                    armature.localPosition = position;
                    armature.localRotation = rotation;
                }
            }
            SetLeg(leftUpperLeg, _lUpRest, leftLowerLeg, _lLowRest, bend + swing, bend);
            SetLeg(rightUpperLeg, _rUpRest, rightLowerLeg, _rLowRest, bend - swing, bend);
        }

        /// <summary>
        /// Położenie i obrót szkieletu (układ rodzica) przy leżeniu w stopniu <paramref name="prone"/> (0..1): obrót o 90° · prone
        /// do przodu wokół bioder, biodra przesuwają się z pozycji spoczynkowej (obniżonej o <paramref name="drop"/>) do <paramref name="proneHips"/>.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) ProneArmature(Vector3 armatureRest, Quaternion armatureRestRotation, Vector3 hipsRest,
            float drop, Vector3 proneHips, float prone)
        {
            var r = Quaternion.Euler(90f * prone, 0f, 0f);
            var hipsStand = hipsRest + Vector3.down * drop;
            var hips = Vector3.Lerp(hipsStand, proneHips, prone);
            return (hips + r * (armatureRest - hipsRest), r * armatureRestRotation);
        }

        private static void SetLeg(Transform upper, Quaternion upperRest, Transform lower, Quaternion lowerRest, float hipForwardDegrees, float kneeBendDegrees)
        {
            if (upper != null) upper.localRotation = upperRest * Quaternion.Euler(-hipForwardDegrees, 0f, 0f);
            if (lower != null) lower.localRotation = lowerRest * Quaternion.Euler(kneeBendDegrees * 2f, 0f, 0f);
        }
    }
}
