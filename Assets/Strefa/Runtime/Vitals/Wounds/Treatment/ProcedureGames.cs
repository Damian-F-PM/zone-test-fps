using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Przebieg zabiegu na planszy 0..1 (y w dół), bez widoku: dostaje kursor i przycisk, liczy postęp i jakość 0..1.
    /// Nie da się przegrać, można tylko zrobić gorzej.
    /// </summary>
    public interface IProcedureGame
    {
        string Hint { get; }
        bool Done { get; }
        float Quality { get; }
        /// <summary>Narzędzie po drżeniu dłoni.</summary>
        Vector2 Tip { get; }
        /// <param name="pressed">Przycisk wciśnięty w tym kroku.</param>
        /// <param name="held">Przycisk trzymany.</param>
        void Tick(Vector2 cursor, bool pressed, bool held, float dt);
    }

    /// <summary>Drżenie dłoni: gładki ruch z sinusów, amplituda z <see cref="WoundTreatment.Tremor"/>.</summary>
    public static class HandShake
    {
        public static Vector2 Offset(float time, float tremor, float maxAmplitude)
        {
            float a = maxAmplitude * Mathf.Clamp01(tremor);
            return new Vector2(a * (0.65f * Mathf.Sin(time * 11f) + 0.35f * Mathf.Sin(time * 23f + 1f)),
                a * (0.65f * Mathf.Sin(time * 13f + 2f) + 0.35f * Mathf.Sin(time * 19f)));
        }
    }

    /// <summary>Zabieg bez minigry: trwa chwilę (placeholder animacji), jakość z góry znana.</summary>
    public sealed class TimedProcedure : IProcedureGame
    {
        private readonly float _seconds;
        private float _time;
        public TimedProcedure(string hint, float seconds, float quality) { Hint = hint; _seconds = Mathf.Max(0.01f, seconds); Quality = quality; }
        public string Hint { get; }
        public float Progress => Mathf.Clamp01(_time / _seconds);
        public bool Done => _time >= _seconds;
        public float Quality { get; }
        public Vector2 Tip { get; private set; }
        public void Tick(Vector2 cursor, bool pressed, bool held, float dt) { Tip = cursor; _time += dt; }
    }

    /// <summary>
    /// Wyjęcie kuli: pęseta schodzi krętym kanałem rany do kuli, przytrzymany przycisk chwyta, potem trzeba wrócić do wylotu.
    /// Dotykanie ścianek obniża jakość; puszczona kula spada na dno.
    /// </summary>
    public sealed class BulletGame : IProcedureGame
    {
        public const float MouthY = 0.12f, BottomY = 0.85f, HalfWidth = 0.055f, GrabRadius = 0.05f, TipSpeed = 0.9f;
        public const float MaxShake = 0.045f, ContactCost = 0.3f, WorstQuality = 0.2f;

        private readonly float[] _nodes = new float[5];
        private readonly float _tremor;
        private float _time;

        public BulletGame(int seed, float tremor)
        {
            var random = new System.Random(seed);
            _tremor = tremor;
            _nodes[0] = 0.5f;
            for (int i = 1; i < _nodes.Length; i++)
                _nodes[i] = Mathf.Clamp(_nodes[i - 1] + (i % 2 == 0 ? 1f : -1f) * (0.08f + 0.08f * (float)random.NextDouble()), 0.25f, 0.75f);
            Tip = new Vector2(0.5f, 0.04f);
        }

        public Vector2 Tip { get; private set; }
        public bool Grabbed { get; private set; }
        /// <summary>Pęseta dotyka ścianki (widok może to pokazać).</summary>
        public bool Touching { get; private set; }
        public float ContactSeconds { get; private set; }
        public bool Done { get; private set; }
        public float Quality => Mathf.Clamp(1f - ContactCost * ContactSeconds, WorstQuality, 1f);
        public Vector2 Bullet => Grabbed ? Tip : new Vector2(CenterX(BottomY), BottomY);
        public string Hint => Grabbed ? "Trzymaj i wyjmij kulę, nie dotykając brzegów." : "Zejdź pęsetą do kuli i przytrzymaj LPM.";

        /// <summary>Środek kanału rany na głębokości y.</summary>
        public static float Interpolate(float[] nodes, float y)
        {
            float t = Mathf.InverseLerp(MouthY, BottomY, y) * (nodes.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(t), nodes.Length - 2);
            return Mathf.SmoothStep(nodes[i], nodes[i + 1], t - i);
        }

        public float CenterX(float y) => Interpolate(_nodes, y);

        public void Tick(Vector2 cursor, bool pressed, bool held, float dt)
        {
            if (Done || dt <= 0f) return;
            _time += dt;
            var shake = HandShake.Offset(_time, _tremor, MaxShake);
            float dx = cursor.x + shake.x - Tip.x, dy = cursor.y + shake.y - Tip.y;
            float distance = Mathf.Sqrt(dx * dx + dy * dy), step = TipSpeed * dt;
            float k = distance > step ? step / distance : 1f;
            float x = Mathf.Clamp(Tip.x + dx * k, 0f, 1f), y = Mathf.Clamp(Tip.y + dy * k, 0f, BottomY);

            Touching = false;
            if (y > MouthY)
            {
                // Z góry wchodzi się tylko przez wylot; obok jest skóra.
                if (Tip.y <= MouthY && Mathf.Abs(x - CenterX(MouthY)) > HalfWidth) y = MouthY;
                else
                {
                    float center = CenterX(y), inside = Mathf.Clamp(x, center - HalfWidth, center + HalfWidth);
                    Touching = Mathf.Abs(inside - x) > 1e-4f;
                    x = inside;
                    if (Touching) ContactSeconds += dt;
                }
            }
            Tip = new Vector2(x, y);

            if (!held) Grabbed = false;
            else if (!Grabbed)
            {
                float bx = x - CenterX(BottomY), by = y - BottomY;
                Grabbed = bx * bx + by * by <= GrabRadius * GrabRadius;
            }
            if (Grabbed && y <= MouthY) Done = true;
        }
    }

    /// <summary>Szycie: klikasz punkty wkłucia po kolei, raz z jednej, raz z drugiej strony rany. Liczy się celność.</summary>
    public sealed class StitchGame : IProcedureGame
    {
        public const float HitRadius = 0.06f, SideOffset = 0.08f, MaxShake = 0.045f, PrickCost = 0.05f, WorstQuality = 0.2f;

        private readonly List<Vector2> _targets = new List<Vector2>();
        private readonly float _tremor, _bend;
        private float _time, _accuracy;

        public StitchGame(int seed, float tremor, int stitches = 5)
        {
            _tremor = tremor;
            _bend = 0.1f * (float)(new System.Random(seed).NextDouble() * 2.0 - 1.0);
            stitches = Mathf.Max(1, stitches);
            for (int i = 0; i < stitches; i++)
            {
                float x = Mathf.Lerp(0.22f, 0.78f, stitches == 1 ? 0.5f : i / (stitches - 1f));
                _targets.Add(new Vector2(x, WoundY(x) - SideOffset));
                _targets.Add(new Vector2(x, WoundY(x) + SideOffset));
            }
        }

        public IReadOnlyList<Vector2> Targets => _targets;
        /// <summary>Ile wkłuć zrobionych; następny cel to <c>Targets[Index]</c>.</summary>
        public int Index { get; private set; }
        public int Pricks { get; private set; }
        public Vector2 Tip { get; private set; }
        public bool Done => Index >= _targets.Count;
        public float Quality => Index == 0 ? 1f : Mathf.Clamp(_accuracy / Index - PrickCost * Pricks, WorstQuality, 1f);
        public string Hint => "Klikaj zaznaczone punkty po kolei, jak najbliżej środka.";

        /// <summary>Linia rany (lekki łuk).</summary>
        public float WoundY(float x) => 0.5f + _bend * Mathf.Sin(Mathf.InverseLerp(0.1f, 0.9f, x) * Mathf.PI);

        public void Tick(Vector2 cursor, bool pressed, bool held, float dt)
        {
            _time += Mathf.Max(0f, dt);
            var shake = HandShake.Offset(_time, _tremor, MaxShake);
            Tip = new Vector2(Mathf.Clamp01(cursor.x + shake.x), Mathf.Clamp01(cursor.y + shake.y));
            if (Done || !pressed) return;
            float dx = Tip.x - _targets[Index].x, dy = Tip.y - _targets[Index].y;
            float miss = (dx * dx + dy * dy) / (HitRadius * HitRadius);
            if (miss > 1f) { Pricks++; return; }
            _accuracy += 1f - 0.7f * miss;
            Index++;
        }
    }
}
