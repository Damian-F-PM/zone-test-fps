using UnityEngine;

namespace Strefa.Rendering
{
    /// <summary>
    /// Parametry obrazu retro (asset): rozdzielczość, paleta z ditheringiem i to, jak stan postaci zmienia piksele.
    /// Każdy stan mówi własnym „językiem”: utrata krwi powiększa piksele, ból nimi trzęsie, leki wygładzają obraz.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Obraz/Ustawienia retro", fileName = "RetroSettings")]
    public sealed class RetroSettings : ScriptableObject
    {
        [Header("Obraz")]
        [Tooltip("Wysokość obrazu w pikselach przy pełnym zdrowiu (szerokość z proporcji ekranu).")]
        [Min(16f)] public float BaseHeight = 360f;
        [Tooltip("Poziomy na kanał koloru (6 = 216 kolorów).")]
        [Range(2f, 32f)] public float Levels = 6f;
        [Tooltip("Siła ditheringu (macierz Bayera 4×4); 0 = twarde progi.")]
        [Range(0f, 1.5f)] public float Dither = 1f;

        [Header("Utrata krwi: piksele rosną")]
        [Tooltip("Utrata krwi, od której piksele zaczynają rosnąć (0,1 = 10% krwi).")]
        [Range(0f, 1f)] public float BloodLossFrom = 0.1f;
        [Tooltip("Wielkość piksela (wielokrotność) na progu śmierci: świat rozpada się na bloki.")]
        [Min(1f)] public float BlockAtDeath = 8f;
        [Tooltip("Krzywa: >1 = długo prawie nic, potem gwałtownie.")]
        [Min(0.1f)] public float BloodCurve = 1.6f;

        [Header("Ból: piksele drżą")]
        [Tooltip("Ból (po lekach), od którego wiersze pikseli przeskakują w bok.")]
        [Range(0f, 1f)] public float PainFrom = 0.15f;
        [Tooltip("Część wierszy, które przeskakują o piksel przy bólu 1.")]
        [Range(0f, 1f)] public float JitterAtFullPain = 0.5f;

        [Header("Leki przeciwbólowe: podejrzanie gładko")]
        [Tooltip("Jak mocno leki wygładzają obraz (kolory, dithering) przy pełnej sile leków.")]
        [Range(0f, 1f)] public float PainkillerSmooth = 0.75f;
        [Tooltip("Ile razy rośnie rozdzielczość przy pełnej sile leków.")]
        [Min(1f)] public float PainkillerResolution = 1.5f;
    }
}
