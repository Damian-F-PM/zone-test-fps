using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Łańcuch od ciała, co klatkę po nogach:
    /// 1) tułów (3 kręgi) skręca się do kierunku celowania w limitach, 2) szyja i głowa do kierunku wzroku,
    /// 3) broń: kolba w dołku strzeleckim albo w prawej dłoni (waga), 4) ręce przez IK do chwytów, palce w chwycie,
    /// 5) kamera w oczach głowy (wygładzona pozycja, rotacja = kierunek wzroku).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class FirstPersonBodySolver : MonoBehaviour
    {
        [SerializeField] private LookController look;
        [SerializeField] private WeaponHandler weapon;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private BodyLimits limits = new BodyLimits();
        [SerializeField] private float cameraSmoothTime = 0.02f;

        [Header("Punkty")]
        [SerializeField] private Transform eyePoint;
        [SerializeField] private Transform shoulderPocket;
        [SerializeField] private Transform rightElbowHint, leftElbowHint, leftHandRest;

        [Header("Kości")]
        [SerializeField] private Transform[] spine = new Transform[3];
        [SerializeField] private Transform neck, head;
        [SerializeField] private Transform rightUpperArm, rightLowerArm, rightHand;
        [SerializeField] private Transform leftUpperArm, leftLowerArm, leftHand;
        [SerializeField] private FingerRig rightFingers = new FingerRig();
        [SerializeField] private FingerRig leftFingers = new FingerRig { CurlAxis = new Vector3(0f, 0f, 1f) };
        [SerializeField] private HandPose rightGrip = HandPose.RightGrip();
        [SerializeField] private HandPose leftSupport = HandPose.LeftSupport();

        private Transform[] _restBones;
        private Quaternion[] _restRotations;
        private Vector3 _cameraPosition, _cameraVelocity;
        private bool _cameraInitialized;

        public BodyLimits Limits => limits;

        public void ConfigurePoints(LookController lookController, WeaponHandler weaponHandler, Transform cam, Transform eye, Transform pocket,
            Transform rightHint, Transform leftHint, Transform leftRest)
        {
            look = lookController; weapon = weaponHandler; cameraTransform = cam; eyePoint = eye; shoulderPocket = pocket;
            rightElbowHint = rightHint; leftElbowHint = leftHint; leftHandRest = leftRest;
        }

        public void ConfigureBones(Transform[] spineBones, Transform neckBone, Transform headBone,
            Transform rUpper, Transform rLower, Transform rHand, Transform lUpper, Transform lLower, Transform lHand,
            Transform[] rightFingerBones, Transform[] leftFingerBones)
        {
            spine = spineBones; neck = neckBone; head = headBone;
            rightUpperArm = rUpper; rightLowerArm = rLower; rightHand = rHand;
            leftUpperArm = lUpper; leftLowerArm = lLower; leftHand = lHand;
            rightFingers.Bones = rightFingerBones; leftFingers.Bones = leftFingerBones;
        }

        private void Start()
        {
            _restBones = new[] { spine[0], spine[1], spine[2], neck, head, rightUpperArm, rightLowerArm, rightHand, leftUpperArm, leftLowerArm, leftHand };
            _restRotations = new Quaternion[_restBones.Length];
            for (int i = 0; i < _restBones.Length; i++) _restRotations[i] = _restBones[i] != null ? _restBones[i].localRotation : Quaternion.identity;
            rightFingers.CaptureRest();
            leftFingers.CaptureRest();
        }

        private void LateUpdate()
        {
            if (look == null || _restBones == null) return;
            for (int i = 0; i < _restBones.Length; i++) if (_restBones[i] != null) _restBones[i].localRotation = _restRotations[i];

            var state = look.State;
            Quaternion body = state.BodyRotation;

            // 1) Tułów.
            Quaternion torso = SpineSolver.TorsoRotation(Mathf.DeltaAngle(state.BodyYaw, state.AimYaw), state.AimPitch, limits);
            SpineSolver.ApplyChain(spine, limits.SpineWeights, body, torso);

            // 2) Szyja i głowa: reszta do kierunku wzroku.
            Quaternion gazeRelative = Quaternion.Inverse(body) * state.CameraRotation;
            Quaternion neckTotal = SpineSolver.NeckRotation(Quaternion.Inverse(torso) * gazeRelative, limits);
            SpineSolver.ApplyChain(new[] { neck, head }, new[] { limits.NeckShare, 1f - limits.NeckShare }, body * torso, neckTotal);

            // 3) Broń.
            var rig = weapon != null ? weapon.Weapon : null;
            if (rig != null && weapon.Holder != null && shoulderPocket != null && rig.Definition != null)
            {
                var (shoulderPos, shoulderRot) = WeaponPoseMath.Compose(shoulderPocket.position, state.AimRotation, weapon.ShoulderPosition, weapon.ShoulderRotation);
                var held = rig.Definition.HandHeldPose;
                var (handPos, handRot) = WeaponPoseMath.Compose(shoulderPocket.position, body * torso, held.Position, held.Rotation);
                float w = weapon.ShoulderWeight;
                weapon.Holder.SetPositionAndRotation(Vector3.Lerp(handPos, shoulderPos, w), Quaternion.Slerp(handRot, shoulderRot, w));

                // 4) Ręce.
                Vector3 rHint = rightElbowHint != null ? rightElbowHint.position : rightLowerArm.position + body * Vector3.down;
                TwoBoneIK.Solve(rightUpperArm, rightLowerArm, rightHand, rig.RightGrip.position, rHint, 1f);
                if (rightHand != null) rightHand.rotation = rig.RightGrip.rotation;

                float lw = weapon.LeftHandWeight;
                Vector3 restPos = leftHandRest != null ? leftHandRest.position : leftHand.position;
                Quaternion restRot = leftHandRest != null ? leftHandRest.rotation : leftHand.rotation;
                Vector3 lHint = leftElbowHint != null ? leftElbowHint.position : leftLowerArm.position + body * Vector3.down;
                TwoBoneIK.Solve(leftUpperArm, leftLowerArm, leftHand, Vector3.Lerp(restPos, rig.LeftGrip.position, lw), lHint, 1f);
                if (leftHand != null) leftHand.rotation = Quaternion.Slerp(restRot, rig.LeftGrip.rotation, lw);

                rightFingers.Apply(rightGrip, 1f);
                leftFingers.Apply(leftSupport, lw);

                if (leftHand != null)
                    DebugOverlay.SetLine("Lewa dłoń: brak do chwytu", $"{Vector3.Distance(leftHand.position, rig.LeftGrip.position) * 100f * lw:0.0} cm");
            }

            // 5) Kamera w oczach.
            if (cameraTransform != null && eyePoint != null)
            {
                if (!_cameraInitialized) { _cameraPosition = eyePoint.position; _cameraInitialized = true; }
                _cameraPosition = Vector3.SmoothDamp(_cameraPosition, eyePoint.position, ref _cameraVelocity, cameraSmoothTime);
                cameraTransform.SetPositionAndRotation(_cameraPosition, state.CameraRotation);
            }

            var (ty, tp) = SpineSolver.ToYawPitch(torso);
            DebugOverlay.SetLine("Tułów yaw/pitch", $"{ty:0.0} / {tp:0.0}");
        }
    }
}
