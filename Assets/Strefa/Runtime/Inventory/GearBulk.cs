using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Obrys elementu na ciele: o ile wystaje poza sylwetkę (m), w układzie stojącej postaci.
    /// Plecy (plecak, tył kamizelki), przód (ładownice, płyty), boki (kieszenie boczne, stelaż), góra (plecak ponad barkami).
    /// </summary>
    [Serializable]
    public struct GearBulk
    {
        [Tooltip("Ponad plecy (m).")] public float Back;
        [Tooltip("Ponad klatkę i brzuch (m).")] public float Front;
        [Tooltip("Na każdy bok (m).")] public float Side;
        [Tooltip("Ponad barki (m).")] public float Top;

        public GearBulk(float back, float front, float side = 0f, float top = 0f) { Back = back; Front = front; Side = side; Top = top; }

        public bool IsZero => Back <= 0f && Front <= 0f && Side <= 0f && Top <= 0f;

        /// <summary>Warstwy na plecach i z przodu się sumują (kamizelka pod plecakiem), boki i góra – największa.</summary>
        public static GearBulk Combine(GearBulk a, GearBulk b) =>
            new GearBulk(a.Back + b.Back, a.Front + b.Front, Mathf.Max(a.Side, b.Side), Mathf.Max(a.Top, b.Top));

        public static GearBulk Sum(IEnumerable<GearBulk> parts)
        {
            var total = default(GearBulk);
            if (parts == null) return total;
            foreach (var p in parts) total = Combine(total, p);
            return total;
        }

        public override string ToString() => $"plecy {Back:0.00}, przód {Front:0.00}, boki {Side:0.00}, góra {Top:0.00} m";
    }
}
