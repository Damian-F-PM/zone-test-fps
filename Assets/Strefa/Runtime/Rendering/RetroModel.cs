using UnityEngine;

namespace Strefa.Rendering
{
    /// <summary>Parametry shadera w jednej klatce.</summary>
    public struct RetroState
    {
        /// <summary>Wysokość obrazu w pikselach (po powiększeniu pikseli przez utratę krwi).</summary>
        public float Height;
        /// <summary>Wielkość piksela względem pełnego zdrowia (1 = bez zmian).</summary>
        public float Block;
        public float Levels;
        public float Dither;
        /// <summary>Część wierszy przeskakujących o piksel (ból).</summary>
        public float Jitter;
        /// <summary>0..1: ile z oryginalnych kolorów wraca ponad paletę (leki).</summary>
        public float Smooth;

        /// <summary>Rozdzielczość obrazu dla danej proporcji ekranu (szerokość / wysokość).</summary>
        public Vector2 Resolution(float aspect) => new Vector2(Mathf.Max(1f, Mathf.Round(Height * aspect)), Mathf.Max(1f, Mathf.Round(Height)));
    }

    /// <summary>
    /// Obraz retro bez MonoBehaviour: z bólu, utraty krwi i leków liczy rozdzielczość, paletę, dithering i drżenie pikseli.
    /// Komponent <see cref="RetroScreen"/> przekazuje wynik do shadera.
    /// </summary>
    public static class RetroModel
    {
        /// <param name="pain">Ból odczuwany 0..1 (już po lekach).</param>
        /// <param name="bloodLoss">Utrata krwi 0..1.</param>
        /// <param name="painkillers">Siła leków przeciwbólowych 0..1.</param>
        /// <param name="deathLoss">Utrata krwi, przy której postać umiera.</param>
        public static RetroState Evaluate(RetroSettings s, float pain, float bloodLoss, float painkillers, float deathLoss)
        {
            float bloodT = Mathf.Pow(Mathf.InverseLerp(s.BloodLossFrom, Mathf.Max(s.BloodLossFrom + 1e-3f, deathLoss), bloodLoss), s.BloodCurve);
            float block = Mathf.Lerp(1f, s.BlockAtDeath, bloodT);
            float smooth = Mathf.Clamp01(painkillers) * s.PainkillerSmooth;
            float resolution = Mathf.Lerp(1f, s.PainkillerResolution, Mathf.Clamp01(painkillers));
            return new RetroState
            {
                Block = block,
                Height = Mathf.Max(8f, s.BaseHeight * resolution / block),
                Levels = s.Levels,
                Dither = s.Dither * (1f - smooth),
                Jitter = Mathf.InverseLerp(s.PainFrom, 1f, pain) * s.JitterAtFullPain,
                Smooth = smooth,
            };
        }
    }
}
