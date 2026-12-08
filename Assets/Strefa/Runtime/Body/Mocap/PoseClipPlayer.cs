using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Body.Mocap
{
    /// <summary>
    /// Odtwarza <see cref="PoseClip"/> jako cele IK rąk względem bieżących celów w świecie (ładownica tam, gdzie jest teraz).
    /// Podłącza się jak każdy inny system rąk (<see cref="ILeftHandGoal"/>, <see cref="IRightHandGoal"/>); palce podaje
    /// <see cref="TryGetFingers"/>. Czas płynie z zewnątrz (<see cref="Advance"/>), więc ten sam klip może iść
    /// szybciej przy zmęczeniu albo wolniej w stresie.
    /// </summary>
    public sealed class PoseClipPlayer : ILeftHandGoal, IRightHandGoal
    {
        public PoseClip Clip { get; private set; }
        public float Time { get; private set; }
        public bool Playing => Clip != null && Time <= Clip.Duration;
        private Transform _leftTarget, _rightTarget;

        public void Play(PoseClip clip, Transform leftTarget, Transform rightTarget)
        {
            Clip = clip; _leftTarget = leftTarget; _rightTarget = rightTarget; Time = 0f;
        }

        public void Stop() => Clip = null;

        public void Advance(float dt) { if (Clip != null) Time += dt; }

        public bool TryGetLeftHandGoal(out Vector3 position, out Quaternion rotation) => TryGet(false, out position, out rotation);
        public bool TryGetRightHandGoal(out Vector3 position, out Quaternion rotation) => TryGet(true, out position, out rotation);

        public bool TryGetFingers(bool right, out HandPose fingers)
        {
            fingers = null;
            if (!Playing || Clip.Track(right).IsEmpty) return false;
            fingers = Clip.Track(right).Sample(Time).Fingers;
            return fingers != null;
        }

        private bool TryGet(bool right, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            var target = right ? _rightTarget : _leftTarget;
            if (!Playing || target == null || Clip.Track(right).IsEmpty) return false;
            var k = Clip.Track(right).Sample(Time);
            position = target.TransformPoint(k.Position);
            rotation = target.rotation * k.Rotation;
            return true;
        }
    }
}
