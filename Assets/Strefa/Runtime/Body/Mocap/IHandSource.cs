using UnityEngine;

namespace Strefa.Body.Mocap
{
    /// <summary>
    /// Źródło ruchu dłoni do nagrywania: śledzenie dłoni z gogli (Quest 3 przez OpenXR / XR Hands, osobna asemblacja,
    /// gdy pakiety będą w projekcie) albo rig postaci (<see cref="RigHandSource"/>, do nagrań z gry i testów).
    /// </summary>
    public interface IHandSource
    {
        bool TryGetHand(bool right, out Vector3 wristPosition, out Quaternion wristRotation, out HandPose fingers);
    }

    /// <summary>Źródło z kości postaci: nadgarstek z kości dłoni, palce odczytane z obrotów (<see cref="FingerRig.Read"/>).</summary>
    public sealed class RigHandSource : IHandSource
    {
        private readonly Transform _left, _right;
        private readonly FingerRig _leftFingers, _rightFingers;

        public RigHandSource(Transform leftHand, FingerRig leftFingers, Transform rightHand, FingerRig rightFingers)
        {
            _left = leftHand; _right = rightHand; _leftFingers = leftFingers; _rightFingers = rightFingers;
        }

        public bool TryGetHand(bool right, out Vector3 wristPosition, out Quaternion wristRotation, out HandPose fingers)
        {
            var hand = right ? _right : _left;
            var rig = right ? _rightFingers : _leftFingers;
            wristPosition = hand != null ? hand.position : Vector3.zero;
            wristRotation = hand != null ? hand.rotation : Quaternion.identity;
            fingers = rig != null ? rig.Read() : null;
            return hand != null;
        }
    }
}
