using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Postęp jednego ruchu ręki (<see cref="StripMotion"/>) z położeń kursora na macie. Przy składaniu kierunek jest odwrotny.
    /// Pomyłka kosztuje tylko powtórzenie ruchu.
    /// </summary>
    public sealed class StripGesture
    {
        /// <summary>Najszybszy bezpieczny ruch przy sprężynie (jednostki maty na sekundę).</summary>
        public const float SpringMaxSpeed = 0.6f;

        private readonly StripMotion _motion;
        private readonly Vector2 _direction, _center;
        private readonly float _amount, _sign;

        public float Progress { get; private set; }
        /// <summary>Sprężyna wyskoczyła z palców: trzeba złapać od nowa.</summary>
        public bool Slipped { get; private set; }
        public bool Done => Progress >= 1f;

        public StripGesture(StripStep step, Vector2 center, bool reversed)
        {
            _motion = step.Motion;
            _sign = reversed ? -1f : 1f;
            _direction = step.Direction.normalized * _sign;
            _amount = Mathf.Max(1e-4f, step.Amount);
            _center = center;
        }

        public void Advance(Vector2 from, Vector2 to, float dt)
        {
            if (Done || Slipped) return;
            float gain;
            switch (_motion)
            {
                case StripMotion.Push: gain = dt; break;
                case StripMotion.Turn: gain = SignedAngle(from - _center, to - _center) * _sign; break;
                default: gain = Vector2.Dot(to - from, _direction); break;
            }
            if (_motion == StripMotion.Spring && gain > SpringMaxSpeed * dt)
            {
                Slipped = true;
                Progress = 0f;
                return;
            }
            Progress = Mathf.Clamp01(Progress + gain / _amount);
        }

        /// <summary>Puszczenie: niedociśnięty kołek i niedociągnięta sprężyna wracają, reszta zostaje tam, gdzie była.</summary>
        public void Release()
        {
            if (!Done && (_motion == StripMotion.Push || _motion == StripMotion.Spring)) Progress = 0f;
        }

        private static float SignedAngle(Vector2 a, Vector2 b)
        {
            if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(a.x * b.y - a.y * b.x, Vector2.Dot(a, b)) * Mathf.Rad2Deg;
        }
    }
}
