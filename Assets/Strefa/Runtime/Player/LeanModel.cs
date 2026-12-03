using System;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Parametry wychylenia zza przeszkody (Q / E).</summary>
    [Serializable]
    public class LeanSettings
    {
        [Tooltip("Przesunięcie oka w bok przy pełnym wychyleniu (m).")]
        public float Offset = 0.3f;
        [Tooltip("Przechył tułowia (łuk od kręgosłupa nad miednicą) przy pełnym wychyleniu (stopnie). Głowa, ręce i broń idą za tułowiem.")]
        public float Roll = 13f;
        [Tooltip("Przechył obrazu (kamery wokół osi patrzenia) przy pełnym wychyleniu (stopnie). Mniejszy niż tułowia: głowa częściowo się prostuje, więc horyzont przechyla się mało, a broń i ręce widocznie się przechylają.")]
        public float CameraRoll = 6f;
        [Tooltip("Czas wejścia w wychylenie i powrotu (s).")]
        public float TransitionTime = 0.2f;
        [Tooltip("Promień kuli sprawdzającej miejsce obok głowy (m): wychylenie kończy się tyle przed ścianą.")]
        public float ProbeRadius = 0.12f;
    }

    /// <summary>Stan wychylenia: -1 pełne w lewo, +1 pełne w prawo.</summary>
    public struct LeanState
    {
        public float Amount;
        public float Velocity;
    }

    /// <summary>
    /// Wychylenie (czysty C#): cel z klawiszy (Q w lewo, E w prawo; nie w biegu ani przy sterowaniu z zewnątrz, np. lina),
    /// płynne dojście w ok. <see cref="LeanSettings.TransitionTime"/>, skrócenie przy przeszkodzie z boku
    /// (wolna droga z rzutu kulą po danej stronie; skraca się od razu, bez przenikania przez ścianę).
    /// </summary>
    public static class LeanModel
    {
        /// <summary>Kierunek wychylenia z klawiszy: -1, 0, +1 (oba naraz = 0). W biegu albo przy sterowaniu z zewnątrz zawsze 0.</summary>
        public static float Target(int axis, bool running, bool externalControl)
        {
            if (running || externalControl) return 0f;
            return Mathf.Clamp(axis, -1, 1);
        }

        /// <summary>Ile wychylenia (0–1) mieści się po stronie z wolną drogą <paramref name="clearance"/> (m).</summary>
        public static float Limit(float clearance, LeanSettings s)
        {
            if (s.Offset <= 0f) return 0f;
            return Mathf.Clamp01(clearance / s.Offset);
        }

        /// <summary>
        /// Krok wygładzenia do celu. Cel i bieżące wychylenie są przycinane do miejsca po każdej stronie
        /// (<paramref name="limitLeft"/>, <paramref name="limitRight"/> w 0–1): przy ścianie wychylenie skraca się od razu.
        /// </summary>
        public static void Step(ref LeanState s, float target, float limitLeft, float limitRight, float dt, LeanSettings settings)
        {
            float lo = -Mathf.Clamp01(limitLeft), hi = Mathf.Clamp01(limitRight);
            float goal = Mathf.Clamp(target, lo, hi);
            if (dt > 0f)
            {
                float smooth = Mathf.Max(1e-4f, settings.TransitionTime * 0.3f);
                // Limit prędkości: przejście z jednej strony na drugą też bez szarpnięcia.
                float maxSpeed = 1.6f / Mathf.Max(1e-4f, settings.TransitionTime);
                s.Amount = Mathf.SmoothDamp(s.Amount, goal, ref s.Velocity, smooth, maxSpeed, dt);
                if (Mathf.Abs(s.Amount - goal) < 1e-3f && Mathf.Abs(s.Velocity) < 1e-2f) { s.Amount = goal; s.Velocity = 0f; }
            }
            if (s.Amount < lo) { s.Amount = lo; s.Velocity = Mathf.Max(0f, s.Velocity); }
            if (s.Amount > hi) { s.Amount = hi; s.Velocity = Mathf.Min(0f, s.Velocity); }
        }

        /// <summary>Przesunięcie w bok (m, + w prawo) dla stanu.</summary>
        public static float Offset(in LeanState s, LeanSettings settings) => s.Amount * settings.Offset;

        /// <summary>Przechył tułowia (stopnie, + w prawo) dla stanu.</summary>
        public static float Roll(in LeanState s, LeanSettings settings) => s.Amount * settings.Roll;

        /// <summary>Przechył obrazu (stopnie, + w prawo) dla stanu.</summary>
        public static float CameraRoll(in LeanState s, LeanSettings settings) => s.Amount * settings.CameraRoll;

        /// <summary>
        /// Obrót kamery w wychyleniu: przechył wokół lokalnej osi patrzenia, po yaw i pitch (mnożenie z prawej).
        /// Kierunek patrzenia się nie zmienia, przy patrzeniu w bok, w górę i w dół obraz tylko się przechyla.
        /// </summary>
        public static Quaternion CameraRotation(Quaternion view, float cameraRollDegrees) => view * RollRotation(cameraRollDegrees);

        /// <summary>
        /// Przechył tułowia w układzie bioder: obrót wokół poziomej osi skierowanej tam, gdzie celuje postać
        /// (<paramref name="aimYawFromBody"/> względem bioder), niezależnie od pochylenia celowania. Mnożony z lewej do obrotu tułowia
        /// daje łuk wokół nasady kręgosłupa (głowa idzie w bok i lekko w dół).
        /// </summary>
        public static Quaternion BodyRollRotation(float rollDegrees, float aimYawFromBody) =>
            Quaternion.AngleAxis(-rollDegrees, Quaternion.Euler(0f, aimYawFromBody, 0f) * Vector3.forward);

        /// <summary>Obrót przechyłu w układzie patrzenia (oś do przodu); wychylenie w prawo przechyla prawą stronę w dół.</summary>
        public static Quaternion RollRotation(float rollDegrees) => Quaternion.AngleAxis(-rollDegrees, Vector3.forward);
    }
}
