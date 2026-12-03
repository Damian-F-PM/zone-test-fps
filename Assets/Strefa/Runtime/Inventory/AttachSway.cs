using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kołysanie rzeczy przypiętej na zewnątrz (bez MonoBehaviour): wahadło tłumione pobudzane przyspieszeniem punktu.
    /// Rzecz na karabińczyku buja się przy ruszaniu, zatrzymaniu, skręcie i krokach, a gdy zawraca z większego wychylenia –
    /// cicho brzęknie (<see cref="Step"/> zwraca true). Troki i kieszeń na butelkę trzymają mocno: małe kołysanie, bez brzęku.
    /// Zamiast mnożnika hałasu: gracz widzi i słyszy, że coś wisi, bez liczb.
    /// </summary>
    public sealed class AttachSway
    {
        /// <summary>Częstotliwość własna (Hz): krótkie wahadło na karabińczyku.</summary>
        public float Frequency = 1.8f;
        /// <summary>Współczynnik tłumienia (0 = bez tłumienia, 1 = krytyczne).</summary>
        public float Damping = 0.12f;
        /// <summary>Jaka część wychylenia prawdziwego wahadła (atan(a/g)): 1 = swobodnie wiszące, mniej = przyciśnięte do plecaka.</summary>
        public float Gain = 0.4f;
        /// <summary>Największe wychylenie (stopnie).</summary>
        public float MaxAngle = 35f;
        /// <summary>Brzęk przy zawróceniu z wychylenia co najmniej takiego (stopnie).</summary>
        public float ClinkAngle = 6f;
        /// <summary>Najmniejszy odstęp brzęków (s).</summary>
        public float ClinkCooldown = 0.2f;
        /// <summary>Czy w ogóle brzęczy (karabińczyk tak, troki nie).</summary>
        public bool Clinks = true;

        /// <summary>Wychylenie: x – w bok (wokół osi Z punktu), y – w przód/tył (wokół osi X punktu), stopnie.</summary>
        public Vector2 Angle { get; private set; }
        public Vector2 Velocity => _velocity;
        /// <summary>Siła ostatniego brzęku 0..1 (głośność).</summary>
        public float LastClinkStrength { get; private set; }

        private Vector2 _velocity;
        private float _cooldown;

        /// <summary>Ustawienia dla rodzaju punktu: karabińczyk buja się i brzęczy, troki i kieszeń na butelkę ledwo się ruszają.</summary>
        public static AttachSway For(PocketSpec spec)
        {
            var sway = new AttachSway();
            if (spec != null && (spec.Mount == MountKind.Strap || spec.AttachUpright))
            {
                sway.Gain = 0.08f; sway.MaxAngle = 4f; sway.Frequency = 4f; sway.Damping = 0.4f; sway.Clinks = false;
            }
            return sway;
        }

        /// <summary>
        /// Krok symulacji. <paramref name="localAcceleration"/>: przyspieszenie punktu w jego układzie (m/s², x w bok, z na zewnątrz).
        /// Zwraca true, gdy właśnie brzęknęło.
        /// </summary>
        public bool Step(float dt, Vector3 localAcceleration)
        {
            if (dt <= 0f) return false;
            dt = Mathf.Min(dt, 0.05f);
            float w = 2f * Mathf.PI * Frequency;
            // Bezwładność: punkt przyspiesza w +x, rzecz zostaje w tyle (wychyla się w −x).
            var drive = new Vector2(-localAcceleration.x, -localAcceleration.z) * (Gain * Mathf.Rad2Deg / 9.81f) * w * w;
            var before = _velocity;
            var accel = -w * w * Angle - 2f * Damping * w * _velocity + drive;
            _velocity += accel * dt;
            var angle = Angle + _velocity * dt;
            if (angle.magnitude > MaxAngle) { angle = angle.normalized * MaxAngle; _velocity *= 0.5f; }
            Angle = angle;

            _cooldown -= dt;
            if (!Clinks || _cooldown > 0f) return false;
            // Zawrócenie (prędkość zmienia zwrot wzdłuż wychylenia) przy dużym wychyleniu: rzecz uderza o pas/klamrę.
            bool turned = Vector2.Dot(before, Angle) > 0f && Vector2.Dot(_velocity, Angle) <= 0f;
            if (!turned || Angle.magnitude < ClinkAngle) return false;
            _cooldown = ClinkCooldown;
            LastClinkStrength = Mathf.Clamp01(Angle.magnitude / MaxAngle * 2f);
            return true;
        }

        /// <summary>Obrót modelu wokół punktu dla obecnego wychylenia (wahadło zwisa w −Y).</summary>
        public Quaternion Rotation => Quaternion.Euler(-Angle.y, 0f, Angle.x);
    }
}
