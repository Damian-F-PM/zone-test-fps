using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Player
{
    /// <summary>
    /// Dolna część ciała (przed FirstPersonBodySolver): obniżenie bioder i ugięcie nóg w przysiadzie,
    /// machanie nogami w rytm kroków i przy obrocie w miejscu, pionowe bujanie bioder.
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

        private float _phase;
        private float _armatureBaseY;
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
            if (armature != null) _armatureBaseY = armature.localPosition.y;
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

            float drop = motor.CrouchAmount * s.CrouchHipDrop;
            float bend = Mathf.Acos(Mathf.Clamp((legLength - drop) / legLength, -1f, 1f)) * Mathf.Rad2Deg;

            // Kroki: z prędkości liniowej i z obrotu w miejscu.
            float bodyYaw = look != null ? look.State.BodyYaw : transform.eulerAngles.y;
            float turnRate = Mathf.Abs(Mathf.DeltaAngle(_lastBodyYaw, bodyYaw)) / Mathf.Max(dt, 1e-4f);
            _lastBodyYaw = bodyYaw;
            float stepRate = motor.Speed * stepsPerMeter + turnRate / Mathf.Max(1f, turnStepDegreesPerStep) * 0.5f;
            _phase += stepRate * dt * Mathf.PI;
            float activity = Mathf.Clamp01(motor.Speed / Mathf.Max(0.01f, s.WalkSpeed) + turnRate / 180f);
            float swing = Mathf.Sin(_phase) * stepSwingDegrees * activity;
            float bob = motor.IsMoving ? Mathf.Abs(Mathf.Sin(_phase)) * s.HipBob * activity : 0f;

            if (armature != null)
            {
                var p = armature.localPosition;
                armature.localPosition = new Vector3(p.x, _armatureBaseY - drop + bob, p.z);
            }
            SetLeg(leftUpperLeg, _lUpRest, leftLowerLeg, _lLowRest, bend + swing, bend);
            SetLeg(rightUpperLeg, _rUpRest, rightLowerLeg, _rLowRest, bend - swing, bend);
        }

        private static void SetLeg(Transform upper, Quaternion upperRest, Transform lower, Quaternion lowerRest, float hipForwardDegrees, float kneeBendDegrees)
        {
            if (upper != null) upper.localRotation = upperRest * Quaternion.Euler(-hipForwardDegrees, 0f, 0f);
            if (lower != null) lower.localRotation = lowerRest * Quaternion.Euler(kneeBendDegrees * 2f, 0f, 0f);
        }
    }
}
