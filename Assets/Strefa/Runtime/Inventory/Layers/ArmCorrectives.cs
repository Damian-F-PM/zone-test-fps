using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Punkt interpolacji klucza korekcyjnego: kierunek kości w układzie kończyny i klucz kształtu (pusty = bez klucza).</summary>
    [Serializable]
    public sealed class CorrectivePoint
    {
        [Tooltip("Klucz kształtu (blendshape) z generatora, np. korekta_reka_L_gora; pusty = punkt bez klucza (poza A, ręka w dół).")]
        public string Shape;
        [Tooltip("Kierunek kości (głowa → koniec) w układzie kończyny: [na zewnątrz od tułowia, przód, góra].")]
        public Vector3 Direction;
    }

    /// <summary>Klucze korekcyjne jednej kości (generator: opis .ubranie.json, sekcja <c>korekty.rece</c>).</summary>
    [Serializable]
    public sealed class CorrectiveSet
    {
        public HumanBodyBones Bone = HumanBodyBones.LeftUpperArm;
        [Tooltip("Wykładnik interpolacji Sheparda (generator: korekty.wykladnik).")]
        public float Exponent = 2f;
        public List<CorrectivePoint> Points = new List<CorrectivePoint>();

        /// <summary>Lewa ręka: „na zewnątrz” = w lewo (−X postaci).</summary>
        public bool Left => Bone == HumanBodyBones.LeftUpperArm || Bone == HumanBodyBones.LeftLowerArm || Bone == HumanBodyBones.LeftShoulder;
    }

    /// <summary>
    /// Blendshape'y korekcyjne rąk długich okryć (decyzja Damiana 15.12, generator <c>gra/pozy.py ustaw_korekty</c>): co klatkę
    /// wagi kluczy z kierunku ramienia, interpolacją Sheparda po kątach do punktów z opisu. Czysty C#.
    /// </summary>
    public static class ArmCorrectives
    {
        /// <summary>
        /// Kierunek w układzie postaci Unity (przód +Z, góra +Y, lewa −X) → układ kończyny generatora [na zewnątrz, przód, góra].
        /// </summary>
        public static Vector3 ToLimb(Vector3 characterDirection, bool left) =>
            new Vector3((left ? -1f : 1f) * characterDirection.x, characterDirection.z, characterDirection.y);

        /// <summary>
        /// w_i = kąt_i^−p / Σ kąt_j^−p; przy kącie ≈ 0 punkt dostaje 1, reszta 0. <paramref name="weights"/> ma długość punktów.
        /// </summary>
        public static void Weights(Vector3 limbDirection, IReadOnlyList<CorrectivePoint> points, float exponent, float[] weights)
        {
            int n = points.Count;
            var d = limbDirection.normalized;
            int nearest = -1;
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                var p = points[i].Direction.normalized;
                float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, p), -1f, 1f));
                if (angle < 1e-6f) { nearest = i; break; }
                weights[i] = Mathf.Pow(angle, -exponent);
                sum += weights[i];
            }
            if (nearest >= 0) { for (int i = 0; i < n; i++) weights[i] = i == nearest ? 1f : 0f; return; }
            for (int i = 0; i < n; i++) weights[i] = sum > 0f ? weights[i] / sum : 0f;
        }

        /// <summary>Klucze korekcyjne nie wchodzą do dopasowania warstw (zmieniają się co klatkę).</summary>
        public static bool IsCorrective(string shape) => shape != null && (shape.StartsWith("korekta_") || GarmentCorrectives.TryParse(shape, out _));
    }
}
