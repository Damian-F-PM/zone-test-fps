using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Ustawienia kroku proceduralnego (<see cref="GaitModel"/>).</summary>
    [Serializable]
    public class GaitSettings
    {
        [Tooltip("Rozstaw stóp od osi ciała w ruchu (m).")] public float HalfWidth = 0.11f;
        [Tooltip("Rozstaw stóp od osi ciała w miejscu (m): mniej więcej szerokość barków, stabilna postawa.")] public float StandHalfWidth = 0.17f;
        [Tooltip("Najmniejszy rozstaw stóp w poprzek (m): stopa nie staje bliżej drugiej ani po jej drugiej stronie (marsz w bok bez krzyżowania nóg).")] public float MinStanceGap = 0.12f;
        [Tooltip("Największy rozstaw stóp w poprzek (m) przy stawianiu kroku.")] public float MaxStanceWidth = 0.75f;
        [Tooltip("Największe wyprzedzenie kroku w bok (m) przy marszu w bok.")] public float MaxSideLead = 0.25f;
        [Tooltip("Czas przeniesienia stopy przy szybkim marszu w bok (s): krótkie, szybkie dostawianie zamiast krzyżowania nóg.")] public float MinSideStepDuration = 0.1f;
        [Tooltip("Prędkość w bok (m/s), przy której krok w bok jest najkrótszy.")] public float FastSideSpeed = 2f;
        [Tooltip("Od tej prędkości (m/s) stopy stawiane są w rozstawie ruchu; wolniej rozstaw rośnie do rozstawu w miejscu.")] public float WidthSpeed = 1.2f;
        [Tooltip("Stopa zostaje w miejscu, dopóki jej miejsce docelowe nie odjedzie dalej niż tyle (m).")] public float StepThreshold = 0.20f;
        [Tooltip("Przy ruchu stopa ląduje tyle sekund ruchu przed ciałem.")] public float LeadTime = 0.22f;
        [Tooltip("Czas przeniesienia stopy w marszu (s).")] public float StepDuration = 0.36f;
        [Tooltip("Czas przeniesienia stopy w biegu (s).")] public float MinStepDuration = 0.2f;
        [Tooltip("Prędkość, przy której krok jest najkrótszy (m/s).")] public float FastSpeed = 5f;
        [Tooltip("Wysokość uniesienia stopy w połowie kroku (m).")] public float StepHeight = 0.08f;
        [Tooltip("Obrót ciała względem stopy, po którym stopa się przestawia (stopnie).")] public float TurnThreshold = 40f;
        [Tooltip("Po zatrzymaniu: po tylu sekundach stopy dostawiają się do rozstawu.")] public float SettleDelay = 0.25f;
        [Tooltip("Po zatrzymaniu: stopa dalej od swojego miejsca niż tyle (m) dostawia się.")] public float SettleDistance = 0.05f;
        [Tooltip("Po zatrzymaniu: stopa obrócona względem ciała o więcej niż tyle (stopnie) dostawia się.")] public float SettleAngle = 2f;
        [Tooltip("Skok ciała dalej niż tyle (teleport) ustawia stopy od nowa (m).")] public float ResetDistance = 1.5f;
    }

    /// <summary>
    /// Krok proceduralny dwóch stóp, bez MonoBehaviour: stopa stoi na ziemi, dopóki ciało nie odjedzie od jej miejsca,
    /// wtedy przenosi się łukiem w miejsce przed ciałem (z wyprzedzeniem prędkości). Naraz przenosi się najwyżej jedna stopa.
    /// Ziemię podaje <see cref="GroundQuery"/> (raycast w grze, funkcja w testach).
    /// </summary>
    public sealed class GaitModel
    {
        /// <summary>Punkt ziemi pod <paramref name="point"/> (szukany w pionie) i jej normalna.</summary>
        public delegate bool GroundQuery(Vector3 point, out Vector3 ground, out Vector3 normal);

        public struct Foot
        {
            public Vector3 Planted, From, Normal;
            public float Yaw, FromYaw;
            public float T;
            public bool Swinging;
        }

        public GaitSettings Settings;
        public readonly Foot[] Feet = new Foot[2];
        /// <summary>Liczba rozpoczętych kroków (do testów i dźwięku kroków).</summary>
        public int Steps { get; private set; }
        /// <summary>Stopa, która zaczęła ostatni krok (0 = lewa, 1 = prawa); -1 przed pierwszym.</summary>
        public int LastStepFoot { get; private set; } = -1;

        private bool _initialized;
        private Vector3 _lastBody;
        private float _still;

        public GaitModel(GaitSettings settings) { Settings = settings ?? new GaitSettings(); }

        private static float Side(int foot) => foot == 0 ? -1f : 1f;

        /// <summary>Miejsce stopy przy ciele (z wyprzedzeniem prędkości), rzucone na ziemię.</summary>
        public Vector3 Home(int foot, Vector3 body, Vector3 velocity, float yaw, GroundQuery ground, out Vector3 normal)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            // Wyprzedzenie kroku: w bok najwyżej MaxSideLead (marsz w bok nie rozrzuca nóg), do przodu i do tyłu bez zmian.
            var lead = Quaternion.Inverse(rot) * (velocity * Settings.LeadTime);
            lead.x = Mathf.Clamp(lead.x, -Settings.MaxSideLead, Settings.MaxSideLead);
            var p = body + rot * (new Vector3(Side(foot) * HalfWidthAt(velocity.magnitude), 0f, 0f) + lead);
            normal = Vector3.up;
            if (ground != null && ground(p, out var g, out var n)) { normal = n; return g; }
            return new Vector3(p.x, body.y, p.z);
        }

        /// <summary>
        /// Miejsce, w które stopa stawia krok: jej miejsce przy ciele, ale nigdy po drugiej stronie stojącej drugiej stopy
        /// (marsz w bok: stopa z tyłu dostawia się do przedniej, nogi się nie krzyżują) ani dalej od niej niż <see cref="GaitSettings.MaxStanceWidth"/>.
        /// </summary>
        public Vector3 Target(int foot, Vector3 body, Vector3 velocity, float yaw, GroundQuery ground, out Vector3 normal)
        {
            var home = Home(foot, body, velocity, yaw, ground, out normal);
            var other = Feet[1 - foot];
            if (other.Swinging) return home;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float side = Side(foot);
            float gap = Vector3.Dot(home - other.Planted, right) * side; // >0: stopa po swojej stronie drugiej
            float clamped = Mathf.Clamp(gap, Settings.MinStanceGap, Settings.MaxStanceWidth);
            if (Mathf.Approximately(clamped, gap)) return home;
            var p = home + right * (side * (clamped - gap));
            if (ground != null && ground(p, out var g, out var n)) { normal = n; return g; }
            return new Vector3(p.x, home.y, p.z);
        }

        /// <summary>Rozstaw stóp od osi ciała przy prędkości <paramref name="speed"/>: w miejscu szerzej (barki), w ruchu węziej.</summary>
        public float HalfWidthAt(float speed) =>
            Mathf.Lerp(Settings.StandHalfWidth, Settings.HalfWidth, Mathf.Clamp01(speed / Mathf.Max(0.01f, Settings.WidthSpeed)));

        public void Reset(Vector3 body, float yaw, GroundQuery ground)
        {
            for (int i = 0; i < 2; i++)
            {
                var home = Home(i, body, Vector3.zero, yaw, ground, out var n);
                Feet[i] = new Foot { Planted = home, From = home, Normal = n, Yaw = yaw, FromYaw = yaw };
            }
            _lastBody = body;
            _still = 0f;
            _initialized = true;
        }

        public void Step(Vector3 body, Vector3 velocity, float yaw, float dt, GroundQuery ground)
        {
            if (!_initialized || (body - _lastBody).magnitude > Settings.ResetDistance) { Reset(body, yaw, ground); return; }
            _lastBody = body;
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            _still = speed < 0.05f ? _still + dt : 0f;
            float duration = Mathf.Lerp(Settings.StepDuration, Settings.MinStepDuration, Mathf.Clamp01(speed / Mathf.Max(0.01f, Settings.FastSpeed)));
            float sideSpeed = Mathf.Abs(Vector3.Dot(velocity, Quaternion.Euler(0f, yaw, 0f) * Vector3.right));
            duration = Mathf.Min(duration, Mathf.Lerp(Settings.StepDuration, Settings.MinSideStepDuration, Mathf.Clamp01(sideSpeed / Mathf.Max(0.01f, Settings.FastSideSpeed))));

            bool anySwinging = false;
            for (int i = 0; i < 2; i++)
            {
                if (!Feet[i].Swinging) continue;
                ref var f = ref Feet[i];
                f.T += dt / duration;
                if (f.T >= 1f)
                {
                    f.Planted = Target(i, body, velocity, yaw, ground, out f.Normal);
                    f.Yaw = yaw;
                    f.Swinging = false;
                    f.T = 0f;
                }
                else anySwinging = true;
            }
            if (anySwinging) return;

            // Która stopa najbardziej potrzebuje kroku (odległość od swojego miejsca albo obrót ciała).
            int best = -1; float bestNeed = 1f;
            for (int i = 0; i < 2; i++)
            {
                var home = Target(i, body, velocity, yaw, ground, out _);
                var d = home - Feet[i].Planted; d.y = 0f;
                float need = Mathf.Max(d.magnitude / Settings.StepThreshold, Mathf.Abs(Mathf.DeltaAngle(Feet[i].Yaw, yaw)) / Settings.TurnThreshold);
                float turn = Mathf.Abs(Mathf.DeltaAngle(Feet[i].Yaw, yaw));
                if (_still >= Settings.SettleDelay && (d.magnitude > Settings.SettleDistance || turn > Settings.SettleAngle))
                    need = Mathf.Max(need, 1.01f + d.magnitude + turn / 180f);
                // Przy równej potrzebie krok robi stopa, która nie szła ostatnio (naprzemiennie).
                if (i != LastStepFoot) need += 1e-3f;
                if (need > bestNeed) { bestNeed = need; best = i; }
            }
            if (best < 0) return;
            ref var s = ref Feet[best];
            s.Swinging = true;
            s.T = 0f;
            s.From = s.Planted;
            s.FromYaw = s.Yaw;
            Steps++;
            LastStepFoot = best;
        }

        /// <summary>Bieżąca pozycja podeszwy (z łukiem kroku) i obrót wokół pionu.</summary>
        public (Vector3 position, float yaw, Vector3 normal) Current(int foot, Vector3 body, Vector3 velocity, float yaw, GroundQuery ground)
        {
            var f = Feet[foot];
            if (!f.Swinging) return (f.Planted, f.Yaw, f.Normal);
            var target = Target(foot, body, velocity, yaw, ground, out var n);
            float t = Mathf.SmoothStep(0f, 1f, f.T);
            var p = Vector3.Lerp(f.From, target, t);
            float lift = Mathf.Max(0f, Mathf.Max(f.From.y, target.y) - p.y);
            p.y += lift + Mathf.Sin(Mathf.PI * f.T) * Settings.StepHeight;
            return (p, Mathf.LerpAngle(f.FromYaw, yaw, t), Vector3.Slerp(f.Normal, n, t));
        }
    }
}
