using System;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Parametry swobodnego celowania (broń nie jest przyklejona do środka ekranu, jak w grze Bodycam).
    /// Kąty w stopniach: x = yaw (w prawo), y = pitch (w górę).
    /// </summary>
    [Serializable]
    public class FreeAimSettings
    {
        [Tooltip("Martwa strefa z bronią przy biodrze (półosie elipsy, °): w niej mysz rusza samą bronią, kamera stoi.")]
        public Vector2 HipDeadzone = new Vector2(10f, 6f);
        [Tooltip("Martwa strefa w pełnym celowaniu przez przyrządy (°). 0 = przyrządy zawsze na środku ekranu.")]
        public Vector2 AdsDeadzone = new Vector2(1.5f, 1f);
        [Tooltip("Czas dochodzenia broni do położenia myszy przy masie odniesienia (s). Większy = większa bezwładność.")]
        public float FollowTime = 0.09f;
        [Tooltip("Masa broni odniesienia (kg).")]
        public float ReferenceMass = 3.5f;
        [Tooltip("Jak mocno masa wydłuża czas dochodzenia (wykładnik masy względnej).")]
        public float MassExponent = 0.5f;
        [Tooltip("Najdalej, jak broń może zostać za kamerą przy szybkim obrocie, ponad martwą strefę (°).")]
        public float MaxLag = 12f;
        [Tooltip("Gdy mysz stoi: kamera powoli dochodzi do broni (1/s). Punkt celowania się nie zmienia. 0 = wyłączone.")]
        public float ViewCatchUp = 0.5f;
        [Tooltip("Gdy mysz stoi: broń wraca na środek ekranu (1/s), jak opisują Bodycam gracze. Punkt celowania ucieka. 0 = wyłączone.")]
        public float WeaponRecenter = 0f;
        [Tooltip("Ruch myszy poniżej tego progu (° na klatkę) liczy się jako „mysz stoi”.")]
        public float IdleThreshold = 0.02f;
    }

    /// <summary>Stan swobodnego celowania: odchyłka broni od osi kamery (°).</summary>
    public struct FreeAimState
    {
        /// <summary>Gdzie broń ma być (wynik ruchu myszy w martwej strefie).</summary>
        public Vector2 Target;
        /// <summary>Gdzie broń jest (dochodzi do celu z bezwładnością).</summary>
        public Vector2 Offset;
        public Vector2 Velocity;
    }

    /// <summary>
    /// Swobodne celowanie: mysz przesuwa najpierw broń w martwej strefie; nadmiar ponad strefę obraca kamerę.
    /// Broń dochodzi do celu z bezwładnością zależną od masy. Przy obrocie kamery broń zachowuje kierunek w świecie
    /// i zostaje w tyle (ale nie dalej niż MaxLag ponad strefę).
    /// </summary>
    public static class FreeAimSolver
    {
        /// <param name="mouse">Ruch myszy w stopniach.</param>
        /// <param name="ads">0 = biodro, 1 = pełne celowanie przez przyrządy.</param>
        /// <param name="active">0..1: jak bardzo broń jest w górze (0 = strefa zerowa, broń idzie za kamerą jak dotąd).</param>
        /// <param name="mass">Masa broni (kg).</param>
        /// <returns>Obrót kamery (°), do podania dalej jak zwykły ruch myszy.</returns>
        public static Vector2 Step(ref FreeAimState s, Vector2 mouse, float ads, float active, float mass, float dt, FreeAimSettings set)
        {
            Vector2 zone = Vector2.Lerp(set.HipDeadzone, set.AdsDeadzone, Mathf.Clamp01(ads)) * Mathf.Clamp01(active);
            Vector2 camera = Vector2.zero;
            s.Target += mouse;

            if (mouse.magnitude < set.IdleThreshold && dt > 0f)
            {
                // Kamera dochodzi do broni: oba wektory względne maleją o tyle, o ile obróci się kamera.
                Vector2 catchUp = s.Target * (1f - Mathf.Exp(-set.ViewCatchUp * dt));
                s.Target -= catchUp; s.Offset -= catchUp; camera += catchUp;
                // Broń wraca na środek ekranu (kamera stoi).
                s.Target *= Mathf.Exp(-set.WeaponRecenter * dt);
            }

            Vector2 clamped = ClampEllipse(s.Target, zone);
            Vector2 overflow = s.Target - clamped;
            s.Target = clamped;
            // Kamera obraca się o nadmiar; broń trzyma kierunek w świecie, więc względem kamery cofa się o tyle samo.
            s.Offset -= overflow;
            camera += overflow;

            float time = set.FollowTime * Mathf.Pow(Mathf.Max(0.1f, mass) / Mathf.Max(0.1f, set.ReferenceMass), set.MassExponent);
            if (dt > 0f) s.Offset = Vector2.SmoothDamp(s.Offset, s.Target, ref s.Velocity, Mathf.Max(0.001f, time), Mathf.Infinity, dt);
            s.Offset = ClampEllipse(s.Offset, zone + Vector2.one * set.MaxLag);
            return camera;
        }

        /// <summary>Ściąga punkt promieniowo na elipsę o półosiach <paramref name="half"/> (punkt w środku zostaje). Półoś 0 = zero w tej osi.</summary>
        public static Vector2 ClampEllipse(Vector2 p, Vector2 half)
        {
            float hx = Mathf.Max(0f, half.x), hy = Mathf.Max(0f, half.y);
            if (hx < 1e-4f && hy < 1e-4f) return Vector2.zero;
            if (hx < 1e-4f) return new Vector2(0f, Mathf.Clamp(p.y, -hy, hy));
            if (hy < 1e-4f) return new Vector2(Mathf.Clamp(p.x, -hx, hx), 0f);
            float nx = p.x / hx, ny = p.y / hy;
            float r = Mathf.Sqrt(nx * nx + ny * ny);
            return r <= 1f ? p : p / r;
        }

        /// <summary>Obrót broni względem osi kamery dla odchyłki (°).</summary>
        public static Quaternion Rotation(Vector2 offset) => Quaternion.Euler(-offset.y, offset.x, 0f);
    }
}
