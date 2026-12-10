using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Wymuszenie odrzutu: pęd strzału (pocisk + gazy prochowe) rozłożony w czasie na impuls główny (ciśnienie w lufie)
    /// i wtórny (suwadło / zamek uderza w bufor). Kształt zależy od amunicji i od broni (system działania, bufor, hamulec).
    /// </summary>
    [Serializable]
    public sealed class RecoilForcing
    {
        [Header("Amunicja (gdy kaliber nie jest w tabeli AmmoRecoilTable)")]
        [Tooltip("Masa pocisku (g).")] public float BulletMass = 4f;
        [Tooltip("Prędkość wylotowa (m/s).")] public float MuzzleVelocity = 920f;
        [Tooltip("Masa ładunku prochowego (g).")] public float PowderMass = 1.6f;
        [Tooltip("Prędkość gazów względem prędkości pocisku (zwykle 1,5–1,75).")] public float GasVelocityFactor = 1.75f;

        [Header("Broń: kształt impulsu")]
        [Tooltip("Czas impulsu głównego (s).")] public float PrimaryDuration = 0.004f;
        [Tooltip("Część pędu oddana później przez zamek / suwadło w bufor (0 = broń powtarzalna, ok. 0,35 = gazowa, ok. 0,6 = zamek swobodny).")]
        [Range(0f, 0.9f)] public float SecondaryShare = 0.35f;
        [Tooltip("Opóźnienie impulsu wtórnego (s).")] public float SecondaryDelay = 0.025f;
        [Tooltip("Czas impulsu wtórnego (bufor, sprężyna) (s).")] public float SecondaryDuration = 0.02f;

        /// <summary>Pęd odrzutu swobodnego (N·s).</summary>
        public static float Momentum(float bulletGrams, float velocity, float powderGrams, float gasFactor) =>
            bulletGrams * 0.001f * velocity + powderGrams * 0.001f * velocity * gasFactor;

        /// <summary>Siła w chwili t od strzału (N) dla pędu p: dwa impulsy w kształcie połówki sinusa, razem dają p.</summary>
        public float Force(float t, float momentum)
        {
            float f = 0f;
            float primary = momentum * (1f - SecondaryShare);
            f += HalfSine(t, 0f, PrimaryDuration, primary);
            f += HalfSine(t, SecondaryDelay, SecondaryDuration, momentum * SecondaryShare);
            return f;
        }

        /// <summary>Koniec wymuszenia (s).</summary>
        public float Duration => Mathf.Max(PrimaryDuration, SecondaryShare > 0f ? SecondaryDelay + SecondaryDuration : 0f);

        private static float HalfSine(float t, float start, float duration, float impulse)
        {
            if (impulse <= 0f || duration <= 0f || t < start || t > start + duration) return 0f;
            // Całka z (pi/2T)·sin(pi·t/T) po [0, T] = 1.
            return impulse * Mathf.PI / (2f * duration) * Mathf.Sin(Mathf.PI * (t - start) / duration);
        }
    }

    /// <summary>Wzmocnienia regulatora PID jednej osi (strzelec trzyma broń w punkcie celowania).</summary>
    [Serializable]
    public sealed class PidGains
    {
        public float Kp, Ki, Kd;
        [Tooltip("Ograniczenie całki (anti-windup).")] public float IntegralLimit = 0.05f;
        public PidGains() { }
        public PidGains(float kp, float ki, float kd, float limit) { Kp = kp; Ki = ki; Kd = kd; IntegralLimit = limit; }
    }

    /// <summary>
    /// Jedna oś obiektu z bezwładnością (masa albo moment bezwładności) pod wymuszeniem, sprowadzana do zera przez PID.
    /// </summary>
    [Serializable]
    public struct PidAxis
    {
        public float Position, Velocity, Integral;

        public void Step(float force, float inertia, PidGains g, float gain, float dt)
        {
            Integral = Mathf.Clamp(Integral + Position * dt, -g.IntegralLimit, g.IntegralLimit);
            float control = -(g.Kp * gain * Position + g.Ki * gain * Integral + g.Kd * gain * Velocity);
            Velocity += (force + control) / Mathf.Max(1e-4f, inertia) * dt;
            Position += Velocity * dt;
        }

        public void Reset() { Position = Velocity = Integral = 0f; }
    }

    /// <summary>
    /// Odrzut jako układ dynamiczny: wymuszenie strzału (<see cref="RecoilForcing"/>) działa na broń o masie M i momencie
    /// bezwładności I względem dołka; siła wzdłuż osi lufy wypycha broń do tyłu, a ramię (oś lufy nad punktem podparcia kolby)
    /// podrzuca lufę. Strzelec trzyma broń regulatorami PID na trzech osiach (tył, góra–dół, bok). Ciało na razie nie reaguje.
    /// Wyjście: <see cref="Offset"/> i <see cref="Angles"/> w układzie celowania, jak wcześniej.
    /// </summary>
    public sealed class WeaponRecoil
    {
        public const float SubStep = 0.0005f;

        /// <summary>Przesunięcie broni w układzie celowania (m).</summary>
        public Vector3 Offset => new Vector3(0f, 0f, -_back.Position);
        /// <summary>Kąty broni: x = pitch (ujemny = lufa w górę), y = yaw (stopnie).</summary>
        public Vector2 Angles => new Vector2(-_pitch.Position * Mathf.Rad2Deg, _yaw.Position * Mathf.Rad2Deg);
        public Quaternion Rotation => Quaternion.Euler(Angles.x, Angles.y, 0f);

        private PidAxis _back, _pitch, _yaw;
        private readonly List<Shot> _shots = new List<Shot>();
        private float _accumulator;

        private struct Shot
        {
            public float Time, Momentum, YawSign;
            public RecoilForcing Forcing;
        }

        /// <summary>Parametry obiektu: masa, moment bezwładności, ramię i regulatory; ustawia je broń co klatkę.</summary>
        public RecoilPlant Plant = new RecoilPlant();

        /// <summary>Strzał: pęd (N·s) z amunicji i broni, kształt impulsu z <paramref name="forcing"/>; yawSign w [-1, 1].</summary>
        public void Fire(RecoilForcing forcing, float momentum, float yawSign)
        {
            if (forcing == null || momentum <= 0f) return;
            _shots.Add(new Shot { Time = 0f, Momentum = momentum, YawSign = yawSign, Forcing = forcing });
        }

        public void Reset()
        {
            _back.Reset(); _pitch.Reset(); _yaw.Reset(); _shots.Clear(); _accumulator = 0f;
        }

        public void Step(float dt)
        {
            _accumulator += Mathf.Min(dt, 0.1f);
            while (_accumulator >= SubStep)
            {
                Integrate(SubStep);
                _accumulator -= SubStep;
            }
        }

        private void Integrate(float h)
        {
            var p = Plant;
            float force = 0f, yawTorque = 0f;
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                var s = _shots[i];
                float f = s.Forcing.Force(s.Time, s.Momentum);
                force += f;
                yawTorque += f * p.BoreHeight * p.YawTorqueRatio * s.YawSign;
                s.Time += h;
                if (s.Time > s.Forcing.Duration + h) _shots.RemoveAt(i); else _shots[i] = s;
            }
            _back.Step(force, p.Mass, p.LinearPid, p.Gain, h);
            _pitch.Step(force * p.BoreHeight, p.Inertia, p.PitchPid, p.Gain, h);
            _yaw.Step(yawTorque, p.Inertia, p.YawPid, p.Gain, h);
        }
    }

    /// <summary>Broń jako obiekt regulacji: masa, bezwładność, ramię odrzutu i wzmocnienia regulatorów strzelca.</summary>
    [Serializable]
    public sealed class RecoilPlant
    {
        public float Mass = 3.4f;
        /// <summary>Moment bezwładności względem dołka (kg·m²).</summary>
        public float Inertia = 0.35f;
        /// <summary>Oś lufy nad punktem podparcia kolby (m): ramię, na którym odrzut podrzuca lufę.</summary>
        public float BoreHeight = 0.12f;
        public float YawTorqueRatio = 0.25f;
        public PidGains LinearPid = new PidGains(3000f, 0f, 200f, 0.02f);
        public PidGains PitchPid = new PidGains(80f, 0f, 12f, 0.02f);
        public PidGains YawPid = new PidGains(67f, 0f, 10f, 0.02f);
        /// <summary>Mnożnik wszystkich wzmocnień (chwyt, zmęczenie).</summary>
        public float Gain = 1f;
    }

    /// <summary>Pęd odrzutu typowych kalibrów (tag amunicji → pocisk, prędkość, proch).</summary>
    public static class AmmoRecoilTable
    {
        private static readonly Dictionary<string, (float bullet, float velocity, float powder)> Table = new Dictionary<string, (float, float, float)>
        {
            { "545x39", (3.4f, 880f, 1.45f) },
            { "556x45", (4.0f, 940f, 1.65f) },
            { "762x39", (7.9f, 715f, 1.6f) },
            { "762x51", (9.5f, 840f, 2.8f) },
            { "762x54", (9.6f, 830f, 3.1f) },
            { "9x19", (8.0f, 360f, 0.4f) },
            { "9x18", (6.1f, 320f, 0.3f) },
            { "45acp", (14.9f, 255f, 0.35f) },
            { "46x30", (2.0f, 720f, 0.45f) },
            { "57x28", (2.0f, 715f, 0.4f) },
            { "9x39", (16.2f, 295f, 0.75f) },
            { "12ga", (32f, 400f, 2.0f) },
            { "22lr", (2.6f, 370f, 0.1f) },
            { "303", (11.3f, 745f, 2.4f) },
            { "32acp", (4.7f, 300f, 0.15f) },
        };

        /// <summary>Pęd (N·s) dla tagu amunicji, np. „Ammo.545x39”; false, gdy kaliber nieznany.</summary>
        public static bool TryMomentum(string caliberTag, float gasFactor, out float momentum)
        {
            momentum = 0f;
            if (!TryEntry(caliberTag, out var e)) return false;
            momentum = RecoilForcing.Momentum(e.bullet, e.velocity, e.powder, gasFactor);
            return true;
        }

        /// <summary>Energia pocisku u wylotu (J) dla tagu amunicji (trafienia, pancerz); false, gdy kaliber nieznany.</summary>
        public static bool TryMuzzleEnergy(string caliberTag, out float joules)
        {
            joules = 0f;
            if (!TryEntry(caliberTag, out var e)) return false;
            float kg = e.bullet / 1000f;
            joules = 0.5f * kg * e.velocity * e.velocity;
            return true;
        }

        private static bool TryEntry(string caliberTag, out (float bullet, float velocity, float powder) entry)
        {
            entry = default;
            if (string.IsNullOrEmpty(caliberTag)) return false;
            string key = caliberTag.ToLowerInvariant().Replace("ammo.", "").Replace(".", "").Replace("×", "x").Replace(" ", "");
            foreach (var kv in Table)
                if (key.Contains(kv.Key)) { entry = kv.Value; return true; }
            return false;
        }
    }
}
