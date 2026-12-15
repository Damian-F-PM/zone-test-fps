using System;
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

        public bool IsSet => HeightMap != null || BodyMask != null;
    }
}
