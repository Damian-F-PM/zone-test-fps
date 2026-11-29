using System;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Położenie stopki kolby względem punktu zaczepienia (dołek strzelecki), w układzie odniesienia (+Z = przód, +Y = góra, +X = prawo).
    /// Rotacja: X dodatnie = lufa w dół.
    /// </summary>
    [Serializable]
    public struct WeaponPose
    {
        public Vector3 Position;
        public Vector3 Euler;

        public WeaponPose(Vector3 position, Vector3 euler) { Position = position; Euler = euler; }

        public Quaternion Rotation => Quaternion.Euler(Euler);
    }

    /// <summary>Płynne przejście między pozami (sprężyna położenia, wykładnicze dochodzenie rotacji).</summary>
    public struct WeaponPoseSmoother
    {
        public Vector3 Position;
        public Quaternion Rotation;
        private Vector3 _velocity;

        public void Snap(WeaponPose pose)
        {
            Position = pose.Position;
            Rotation = pose.Rotation;
            _velocity = Vector3.zero;
        }

        public void Step(WeaponPose target, float dt, float positionSmoothTime, float rotationSharpness)
        {
            Position = Vector3.SmoothDamp(Position, target.Position, ref _velocity, positionSmoothTime, Mathf.Infinity, dt);
            Rotation = Quaternion.Slerp(Rotation, target.Rotation, 1f - Mathf.Exp(-rotationSharpness * dt));
        }
    }

    public static class WeaponPoseMath
    {
        /// <summary>Pozycja i rotacja broni w świecie z punktu zaczepienia, układu odniesienia i lokalnej pozy.</summary>
        public static (Vector3 position, Quaternion rotation) Compose(Vector3 anchor, Quaternion frame, Vector3 localPosition, Quaternion localRotation) =>
            (anchor + frame * localPosition, frame * localRotation);
    }
}
