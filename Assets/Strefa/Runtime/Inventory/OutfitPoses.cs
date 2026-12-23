using System;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Poza do przymiarki: kierunki rąk [na zewnątrz, góra, przód] i zgięcia nóg (stopnie).</summary>
    [Serializable]
    public struct OutfitPose
    {
        public string Name;
        public Vector3 LeftUpperArm, LeftForearm, RightUpperArm, RightForearm;
        public float LeftHip, LeftKnee, RightHip, RightKnee;
        /// <summary>Pochylenie tułowia do przodu (stopnie).</summary>
        public float Lean;

        public static OutfitPose Lerp(OutfitPose a, OutfitPose b, float t) => new OutfitPose
        {
            Name = t < 0.5f ? a.Name : b.Name,
            LeftUpperArm = Vector3.Slerp(a.LeftUpperArm.normalized, b.LeftUpperArm.normalized, t),
            LeftForearm = Vector3.Slerp(a.LeftForearm.normalized, b.LeftForearm.normalized, t),
            RightUpperArm = Vector3.Slerp(a.RightUpperArm.normalized, b.RightUpperArm.normalized, t),
            RightForearm = Vector3.Slerp(a.RightForearm.normalized, b.RightForearm.normalized, t),
            LeftHip = Mathf.Lerp(a.LeftHip, b.LeftHip, t), LeftKnee = Mathf.Lerp(a.LeftKnee, b.LeftKnee, t),
            RightHip = Mathf.Lerp(a.RightHip, b.RightHip, t), RightKnee = Mathf.Lerp(a.RightKnee, b.RightKnee, t),
            Lean = Mathf.Lerp(a.Lean, b.Lean, t),
        };
    }

    /// <summary>
    /// Manekin do przymiarki ubrań (scena Ubrania): przechodzi po kolei przez pozy, w których krój najłatwiej się psuje.
    /// Bez animacji: obroty kości liczone wprost, biodra schodzą tak, żeby niższa stopa stała na ziemi.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class OutfitPoses : MonoBehaviour
    {
        public static readonly OutfitPose[] All =
        {
            Pose("stoi", V(0.24f, -1f, 0.02f), V(0.1f, -1f, 0.18f), V(0.24f, -1f, 0.02f), V(0.1f, -1f, 0.18f), 0, 0, 0, 0, 0),
            Pose("krok", V(0.22f, -1f, 0.42f), V(0f, -0.8f, 0.7f), V(0.22f, -1f, -0.35f), V(0.05f, -1f, 0.1f), -18, 14, 32, 14, 3),
            Pose("broń opuszczona", V(0.2f, -1f, 0.35f), V(-0.55f, -0.45f, 0.7f), V(0.35f, -1f, 0f), V(-0.35f, -0.25f, 0.9f), 6, 8, -4, 6, 4),
            Pose("broń przy ramieniu", V(0.05f, -0.45f, 0.9f), V(-0.3f, 0.35f, 0.9f), V(0.55f, -0.6f, 0.55f), V(-0.55f, 0.55f, 0.6f), 10, 10, -6, 8, 6),
            Pose("przysiad", V(0.2f, -0.7f, 0.7f), V(-0.4f, 0.1f, 0.9f), V(0.35f, -0.8f, 0.4f), V(-0.4f, 0.2f, 0.9f), 85, 110, 80, 110, 22),
            Pose("klęk", V(0.25f, -1f, 0.2f), V(0f, -0.4f, 0.9f), V(0.25f, -1f, 0.1f), V(0f, -0.6f, 0.8f), 88, 88, -2, 92, 4),
            Pose("ręce w górze", V(0.35f, 1f, 0.15f), V(0.05f, 1f, 0.15f), V(0.35f, 1f, 0.15f), V(0.05f, 1f, 0.15f), 0, 0, 0, 0, -3),
        };

        [Tooltip("Ile sekund manekin stoi w jednej pozie.")] [SerializeField] private float hold = 2.5f;
        [Tooltip("Ile sekund trwa przejście.")] [SerializeField] private float blend = 0.9f;
        [Tooltip("Przesunięcie w czasie, żeby manekiny nie ruszały się równo.")] [SerializeField] private float offset;

        private Transform[] _bones;
        private Vector3 _hipsRest;
        private float _footRest;
        private int _fixed = -1;

        public void Configure(float timeOffset) => offset = timeOffset;

        /// <summary>Zatrzymuje na pozie o tym numerze (zrzuty, testy); −1 = dalej w kółko.</summary>
        public void Freeze(int pose) => _fixed = pose;

        private static Vector3 V(float outward, float up, float forward) => new Vector3(outward, up, forward);

        private static OutfitPose Pose(string name, Vector3 lu, Vector3 lf, Vector3 ru, Vector3 rf, float lh, float lk, float rh, float rk, float lean) =>
            new OutfitPose { Name = name, LeftUpperArm = lu, LeftForearm = lf, RightUpperArm = ru, RightForearm = rf,
                LeftHip = lh, LeftKnee = lk, RightHip = rh, RightKnee = rk, Lean = lean };

        /// <summary>Poza w chwili <paramref name="time"/> (s) cyklu.</summary>
        public static OutfitPose At(float time, float hold, float blend)
        {
            float step = Mathf.Max(0.01f, hold + blend);
            float t = Mathf.Repeat(time, step * All.Length);
            int i = Mathf.Min(All.Length - 1, Mathf.FloorToInt(t / step));
            float into = t - i * step - hold;
            return into <= 0f || blend <= 0f ? All[i] : OutfitPose.Lerp(All[i], All[(i + 1) % All.Length], Mathf.SmoothStep(0f, 1f, into / blend));
        }

        private void LateUpdate() => Apply(_fixed >= 0 ? All[_fixed % All.Length] : At(Time.time + offset, hold, blend));

        public void Apply(OutfitPose pose)
        {
            if (_bones == null && !Find()) return;
            _bones[0].localPosition = _hipsRest;
            _bones[1].localRotation = Quaternion.Euler(pose.Lean, 0f, 0f);
            Arm(2, pose.LeftUpperArm, pose.LeftForearm, -1f);
            Arm(4, pose.RightUpperArm, pose.RightForearm, 1f);
            float low = Mathf.Min(Leg(6, pose.LeftHip, pose.LeftKnee), Leg(9, pose.RightHip, pose.RightKnee));
            _bones[0].localPosition = _hipsRest + Vector3.up * (_footRest - low);
        }

        private void Arm(int first, Vector3 upper, Vector3 fore, float side)
        {
            _bones[first].rotation = Aim(upper, side);
            _bones[first + 1].rotation = Aim(fore, side);
        }

        private Quaternion Aim(Vector3 limb, float side) =>
            transform.rotation * Quaternion.FromToRotation(new Vector3(side, 0f, 0f), new Vector3(limb.x * side, limb.y, limb.z));

        /// <summary>Ustawia nogę i zwraca wysokość najniższego punktu stopy (staw skokowy albo palce) w układzie postaci.</summary>
        private float Leg(int first, float hip, float knee)
        {
            _bones[first].localRotation = Quaternion.Euler(-hip, 0f, 0f);
            _bones[first + 1].localRotation = Quaternion.Euler(knee, 0f, 0f);
            // Stopa płasko; przy goleni prawie poziomej (klęk) palce zostają podwinięte.
            _bones[first + 2].localRotation = Quaternion.Euler(Mathf.Clamp(hip - knee, -45f, 45f), 0f, 0f);
            float low = transform.InverseTransformPoint(_bones[first + 2].position).y;
            float kneeHeight = transform.InverseTransformPoint(_bones[first + 1].position).y;
            return Mathf.Min(low, kneeHeight + 0.02f);
        }

        private bool Find()
        {
            var animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return false;
            var ids = new[]
            {
                HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            };
            var found = Array.ConvertAll(ids, animator.GetBoneTransform);
            foreach (var b in found) if (b == null) return false;
            _bones = found;
            _hipsRest = found[0].localPosition;
            _footRest = transform.InverseTransformPoint(found[8].position).y;
            return true;
        }
    }
}
