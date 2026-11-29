using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Player
{
    /// <summary>
    /// Ustawia cel dla skrętu kręgosłupa i głowy (Animation Rigging) w kierunku wzroku kamery,
    /// macha nogami w rytm kroków, ugina je przy kucaniu i ukrywa głowę przed własną kamerą (cień zostaje).
    /// </summary>
    public sealed class BodyRigController : MonoBehaviour
    {
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform aimTarget;
        [SerializeField] private Transform armature;
        [SerializeField] private Transform leftUpperLeg, rightUpperLeg, leftLowerLeg, rightLowerLeg;
        [SerializeField] private Transform[] hiddenFromCamera;
        [SerializeField] private float aimTargetDistance = 10f;
        [SerializeField] private float stepSwingDegrees = 25f;
        [SerializeField] private float stepsPerMeter = 0.8f;
        [SerializeField] private float legLength = 0.87f;

        private float _phase;
        private float _armatureBaseY;

        public void Configure(LookController lookController, PlayerMotor playerMotor, Transform target, Transform armatureRoot,
            Transform lUpper, Transform rUpper, Transform lLower, Transform rLower, Transform[] hidden)
        {
            look = lookController; motor = playerMotor; aimTarget = target; armature = armatureRoot;
            leftUpperLeg = lUpper; rightUpperLeg = rUpper; leftLowerLeg = lLower; rightLowerLeg = rLower;
            hiddenFromCamera = hidden;
        }

        private void Start()
        {
            if (armature != null) _armatureBaseY = armature.localPosition.y;
            if (hiddenFromCamera == null) return;
            foreach (var root in hiddenFromCamera)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        private void Update()
        {
            if (look == null || aimTarget == null) return;
            var cam = look.CameraTransform;
            Vector3 origin = cam != null ? cam.position : transform.position + Vector3.up * 1.7f;
            aimTarget.position = origin + look.State.CameraRotation * Vector3.forward * aimTargetDistance;
        }

        private void LateUpdate()
        {
            if (motor == null) return;
            var s = motor.Settings;

            float crouch = Mathf.Clamp01(Mathf.InverseLerp(s.StandEyeHeight, s.CrouchEyeHeight, CurrentEyeHeight()));
            float drop = crouch * (s.StandEyeHeight - s.CrouchEyeHeight);
            if (armature != null)
            {
                var p = armature.localPosition;
                armature.localPosition = new Vector3(p.x, _armatureBaseY - drop, p.z);
            }
            float bend = Mathf.Acos(Mathf.Clamp((legLength - drop) / legLength, -1f, 1f)) * Mathf.Rad2Deg;

            float speed = motor.Speed;
            _phase += speed * stepsPerMeter * Time.deltaTime * Mathf.PI;
            float swing = Mathf.Sin(_phase) * stepSwingDegrees * Mathf.Clamp01(speed / Mathf.Max(0.01f, s.WalkSpeed));

            SetLeg(leftUpperLeg, leftLowerLeg, bend + swing, bend);
            SetLeg(rightUpperLeg, rightLowerLeg, bend - swing, bend);
        }

        private float CurrentEyeHeight()
        {
            var cam = look != null ? look.CameraTransform : null;
            return cam != null && cam.parent != null ? cam.parent.localPosition.y : motor.Settings.StandEyeHeight;
        }

        private static void SetLeg(Transform upper, Transform lower, float hipForwardDegrees, float kneeBendDegrees)
        {
            if (upper != null) upper.localRotation = Quaternion.Euler(-hipForwardDegrees, 0f, 0f);
            if (lower != null) lower.localRotation = Quaternion.Euler(kneeBendDegrees * 2f, 0f, 0f);
        }
    }
}
