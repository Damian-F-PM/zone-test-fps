using System;
using Strefa.Inventory.Layers;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Dane warstw rzeczy z generatora ubrań (eksport obok FBX): <c>&lt;nazwa&gt;.wysokosc.png</c> (R wysokość rzeczy nad skórą,
    /// G co było pod nią przy eksporcie, A gdzie leży; mm) i <c>&lt;nazwa&gt;.maska.png</c> (biały = zakrywa skórę), obie w UV ciała
    /// BaseBody. Siatka rzeczy ma kanał UV <c>UVCiala</c> (<see cref="BodyUvChannel"/>) z punktem ciała pod każdym wierzchołkiem.
    /// </summary>
    [Serializable]
    public sealed class WearableLayerData
    {
        [Tooltip("<nazwa>.wysokosc.png z generatora (Read/Write, liniowa, bez kompresji: importer LayerMapImport).")]
        public Texture2D HeightMap;
        [Tooltip("<nazwa>.maska.png z generatora: skóra zakryta przez rzecz; chowa ciało i niższe warstwy pod rzeczą.")]
        public Texture2D BodyMask;
        [Tooltip("Kanał UV siatki z UV ciała (generator: UVCiala = kanał 2, po UVMap i Wzor).")]
        public int BodyUvChannel = 2;
        [Tooltip("Krój z wtyczki: siatki dłuższe niż 30 cm to sama tkanina i chowają się pod wyższą rzeczą wierzchołkami, a krótsze (kieszeń z guzikiem) w całości. " +
                 "Bez tego lekka siatka swetra liczyłaby się jako sztywny kawałek i znikała cała pod kurtką.")]
        public bool Cloth;
        [Tooltip("Rozwarcie rozpiętego okrycia nad oporządzeniem (generator: maska_ciala.warianty.rozwarcie). Włącza się samo, " +
                 "gdy pod rzeczą jest pancerz albo oporządzenie: poły szerzej, widać ładownice.")]
        public WearableLayerVariant Open = new WearableLayerVariant();

        public bool IsSet => HeightMap != null || BodyMask != null;

        /// <summary>Drobna siatka kroju z wtyczki (kieszeń, łata, szlufka), a nie główna tkanina.</summary>
        public bool IsDetail(Mesh mesh)
        {
            if (!Cloth || mesh == null) return false;
            var s = mesh.bounds.size;
            return Mathf.Max(s.x, Mathf.Max(s.y, s.z)) <= LayerFit.LongPart;
        }
    }

    /// <summary>
    /// Wariant kształtu rzeczy z generatora (np. „rozwarcie”): klucz kształtu (blendshape) ustawiony na 1, inne klucze,
    /// które zastępuje, na 0, i własne mapy warstw z kanałem UV ciała tego stanu (<c>UVCiala_rozwarcie</c>).
    /// </summary>
    [Serializable]
    public sealed class WearableLayerVariant
    {
        [Tooltip("Klucz kształtu (blendshape) w FBX, ustawiany na 1 (generator: rozwarcie).")]
        public string Shape = "rozwarcie";
        [Tooltip("Klucze, które wariant zastępuje: na 0, gdy wariant włączony (generator: rozpieta; nie sumować).")]
        public string[] ReplacesShapes = { "rozpieta" };
        [Tooltip("<nazwa>.rozwarcie.wysokosc.png z generatora.")]
        public Texture2D HeightMap;
        [Tooltip("<nazwa>.rozwarcie.maska.png z generatora.")]
        public Texture2D BodyMask;
        [Tooltip("Kanał UV ciała w stanie wariantu (generator: UVCiala_rozwarcie, numer w maska_ciala.warianty.rozwarcie.kanal).")]
        public int BodyUvChannel = 3;

        public bool IsSet => HeightMap != null || BodyMask != null;
    }
}
