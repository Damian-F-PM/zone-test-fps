using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Postawa strzelecka i patrzenie w dół (dane solvera ciała).</summary>
    [Serializable]
    public sealed class PostureSettings
    {
        [Tooltip("Pochylenie tułowia do przodu z bronią w górze (stopnie, ponad pochylenie z wypoczętego chwytu): agresywna postawa, ciężar na przedniej nodze.")]
        public float AggressiveLean = 6f;
        [Tooltip("Dodatkowe pochylenie do przodu z bronią w górze przy patrzeniu w dół (stopnie przy pełnym kącie z LookDownLeanPitch): bliski cel niżej od gracza nie jest w martwej strefie.")]
        public float LookDownLean = 12f;
        [Tooltip("Kąt patrzenia w dół (stopnie), przy którym pochylenie z patrzenia w dół jest pełne.")]
        public float LookDownLeanPitch = 45f;
        [Tooltip("Od tego kąta w dół (stopnie) oko wysuwa się przed klatkę (głowa schyla się do przodu), do pełnego przy LookDownFullPitch.")]
        public float LookDownStartPitch = 35f;
        public float LookDownFullPitch = 80f;
        [Tooltip("O ile (m) oko wysuwa się do przodu przy pełnym patrzeniu w dół: kamera jest przed kamizelką, nie nad kołnierzem.")]
        public float LookDownEyeForward = 0.12f;
        [Tooltip("O ile stopni tułów skręca się lewym barkiem do przodu z kolbą w ramieniu (postawa skośna; referencja ok. 45° do linii strzału, część robią biodra).")]
        public float Blade = 30f;
        [Tooltip("Prawy łokieć przy boku z kolbą w ramieniu: punkt bieguna łokcia względem górnej klatki (m; x w prawo, y w górę, z do przodu).")]
        public Vector3 TuckedRightElbow = new Vector3(0.28f, -0.60f, -0.05f);
        [Tooltip("Wolna, opuszczona ręka (bez chwytu i zadania): punkt bieguna łokcia względem górnej klatki (m), z boku i z tyłu. " +
                 "Biegun chwytu (25 cm przed klatką) skręcał wolne lewe ramię o ok. 100° i rękaw okrycia razem z nim.")]
        public Vector3 FreeLeftElbow = new Vector3(-0.35f, -0.35f, -0.30f);
        public Vector3 FreeRightElbow = new Vector3(0.35f, -0.35f, -0.30f);
        [Tooltip("Patrząc w dół tułów prostuje się: skręt postawy skośnej maleje od tego kąta w dół (stopnie)…")]
        public float StraightenStartPitch = 30f;
        [Tooltip("…do zera przy tym kącie (stopnie). W celowaniu przez przyrządy skręt zostaje.")]
        public float StraightenFullPitch = 60f;
    }

    /// <summary>Model postawy bez MonoBehaviour: pochylenie do przodu, wysunięcie oka przy patrzeniu w dół.</summary>
    public static class PostureMath
    {
        /// <summary>0..1: jak bardzo gracz patrzy w dół (<paramref name="pitchUp"/> w stopniach, + w górę).</summary>
        public static float LookDown(float pitchUp, PostureSettings s) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.LookDownStartPitch, s.LookDownFullPitch, -pitchUp));

        /// <summary>Pochylenie tułowia do przodu (stopnie) z bronią w górze (<paramref name="raised"/> 0..1): stałe plus rosnące z patrzeniem w dół.</summary>
        public static float ForwardLean(float raised, float pitchUp, PostureSettings s)
        {
            float down = Mathf.Clamp01(-pitchUp / Mathf.Max(1f, s.LookDownLeanPitch));
            return Mathf.Clamp01(raised) * (s.AggressiveLean + s.LookDownLean * down);
        }

        /// <summary>Ile zostaje ze skrętu postawy skośnej (1 = cały, 0 = tułów prosto) przy patrzeniu w dół; w ADS (<paramref name="ads"/>) skręt wraca.</summary>
        public static float BladeShare(float pitchUp, float ads, PostureSettings s)
        {
            float straighten = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.StraightenStartPitch, s.StraightenFullPitch, -pitchUp));
            return 1f - straighten * (1f - Mathf.Clamp01(ads));
        }

        /// <summary>Wysunięcie oka do przodu (m, w poziomie) przy patrzeniu w dół.</summary>
        public static float EyeForward(float pitchUp, PostureSettings s) => s.LookDownEyeForward * LookDown(pitchUp, s);
    }
}
