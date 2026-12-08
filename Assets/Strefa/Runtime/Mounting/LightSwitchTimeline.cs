using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>
    /// Przebieg włączania latarki: ręka sięga do włącznika, naciska, wraca. Czas sięgania to jedyna cena miejsca włącznika
    /// (ustalenie z 2026-12-08): z tyłu latarki lewa ręka puszcza łoże i sięga, pad żelowy naciska sam kciuk.
    /// Bez MonoBehaviour: <see cref="Advance"/> co klatkę, <see cref="Reach"/> mówi, jak daleko jest ręka (0 = na chwycie, 1 = na włączniku).
    /// </summary>
    public sealed class LightSwitchTimeline
    {
        public readonly struct Timing
        {
            public readonly float Reach, Press, Return;
            public Timing(float reach, float press, float back) { Reach = reach; Press = press; Return = back; }
            public float Total => Reach + Press + Return;
            /// <summary>Chwila przełączenia światła: w połowie nacisku.</summary>
            public float ToggleAt => Reach + Press * 0.5f;
        }

        public static Timing For(SwitchKind kind) => kind == SwitchKind.Pad
            ? new Timing(0.06f, 0.08f, 0.06f)
            : new Timing(0.30f, 0.12f, 0.25f);

        private Timing _timing;
        private float _t = -1f;
        private bool _toggled;

        public bool Active => _t >= 0f;
        public float Elapsed => Mathf.Max(0f, _t);
        public Timing Current => _timing;

        /// <summary>Zaczyna naciśnięcie (ignorowane, gdy poprzednie trwa).</summary>
        public bool Start(SwitchKind kind)
        {
            if (Active) return false;
            _timing = For(kind);
            _t = 0f;
            _toggled = false;
            return true;
        }

        public void Cancel() { _t = -1f; _toggled = false; }

        /// <summary>Przesuwa czas. Zwraca true w klatce, w której światło ma się przełączyć.</summary>
        public bool Advance(float dt)
        {
            if (!Active) return false;
            _t += Mathf.Max(0f, dt);
            bool toggle = false;
            if (!_toggled && _t >= _timing.ToggleAt) { _toggled = true; toggle = true; }
            if (_t >= _timing.Total) _t = -1f;
            return toggle;
        }

        /// <summary>Wysunięcie ręki 0..1 (wygładzone), 0 gdy nic się nie dzieje.</summary>
        public float Reach
        {
            get
            {
                if (!Active) return 0f;
                if (_t < _timing.Reach) return Mathf.SmoothStep(0f, 1f, _t / Mathf.Max(1e-4f, _timing.Reach));
                if (_t < _timing.Reach + _timing.Press) return 1f;
                return Mathf.SmoothStep(1f, 0f, (_t - _timing.Reach - _timing.Press) / Mathf.Max(1e-4f, _timing.Return));
            }
        }
    }
}
