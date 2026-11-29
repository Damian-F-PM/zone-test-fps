using System;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Odrzut: impuls (lufa w górę, broń do tyłu, losowo w bok) i sprężynowy powrót do zera.</summary>
    [Serializable]
    public struct WeaponRecoil
    {
        /// <summary>Przesunięcie broni w układzie celowania (m).</summary>
        public Vector3 Offset;
        /// <summary>Kąty broni: x = pitch (ujemny = lufa w górę), y = yaw (stopnie).</summary>
        public Vector2 Angles;
        private Vector3 _offsetVelocity;
        private Vector2 _angleVelocity;

        public Quaternion Rotation => Quaternion.Euler(Angles.x, Angles.y, 0f);

        public void Kick(float pitchDegrees, float back, float yawDegrees)
        {
            Angles += new Vector2(-pitchDegrees, yawDegrees);
            Offset += Vector3.back * back;
        }

        public void Step(float dt, float recoverTime)
        {
            Offset = Vector3.SmoothDamp(Offset, Vector3.zero, ref _offsetVelocity, recoverTime, Mathf.Infinity, dt);
            Angles = Vector2.SmoothDamp(Angles, Vector2.zero, ref _angleVelocity, recoverTime, Mathf.Infinity, dt);
        }
    }
}
