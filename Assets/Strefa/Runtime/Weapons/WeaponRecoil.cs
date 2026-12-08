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
        // Impuls jeszcze nie oddany (narasta przez czas rise w Step).
        private Vector3 _pendingOffset;
        private Vector2 _pendingAngles;
        private float _riseTime;

        public Quaternion Rotation => Quaternion.Euler(Angles.x, Angles.y, 0f);

        /// <param name="riseTime">Stała narastania impulsu (s): 0 = całe kopnięcie od razu, więcej = łagodniejszy, rozciągnięty impuls.</param>
        public void Kick(float pitchDegrees, float back, float yawDegrees, float riseTime = 0f)
        {
            var angles = new Vector2(-pitchDegrees, yawDegrees);
            Vector3 offset = Vector3.back * back;
            if (riseTime <= 0f) { Angles += angles; Offset += offset; return; }
            _pendingAngles += angles;
            _pendingOffset += offset;
            _riseTime = riseTime;
        }

        public void Step(float dt, float recoverTime)
        {
            float f = _riseTime <= 0f ? 1f : 1f - Mathf.Exp(-dt / _riseTime);
            Vector2 da = _pendingAngles * f;
            Vector3 dofs = _pendingOffset * f;
            _pendingAngles -= da; _pendingOffset -= dofs;
            Angles += da; Offset += dofs;
            Offset = Vector3.SmoothDamp(Offset, Vector3.zero, ref _offsetVelocity, recoverTime, Mathf.Infinity, dt);
            Angles = Vector2.SmoothDamp(Angles, Vector2.zero, ref _angleVelocity, recoverTime, Mathf.Infinity, dt);
        }
    }
}
