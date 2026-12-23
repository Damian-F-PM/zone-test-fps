using UnityEngine;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Dane warstwy jednej rzeczy w UV ciała, z generatora ubrań (eksport <c>&lt;nazwa&gt;.wysokosc.png</c> i <c>.maska.png</c>):
    /// <see cref="Top"/> (R) = wysokość rzeczy nad skórą, <see cref="Under"/> (G) = wysokość tego, co leżało pod nią
    /// przy eksporcie (0 = skóra), <see cref="Present"/> (A) = rzecz leży nad tym miejscem ciała, w metrach;
    /// <see cref="Covers"/> = maska ciała (rzecz zakrywa skórę, biały). Każda część może być pusta (null).
    /// </summary>
    public sealed class LayerField
    {
        /// <summary>Poziom kanału mapy wysokości w metrach (generator: 1 mm na poziom, <c>skala_mm</c> w opisie).</summary>
        public const float MetersPerLevel = 0.001f;
        /// <summary>Grubość materiału w R (generator: Solidify 3 mm): spód rzeczy = R − grubość.</summary>
        public const float DefaultThickness = 0.003f;

        public readonly UvGrid Heights;
        public readonly float[] Top;
        public readonly float[] Under;
        public readonly bool[] Present;
        public readonly UvGrid Mask;
        public readonly bool[] Covers;
        /// <summary>Gdzie rzecz chowa ubrania pod sobą (G maski: szerszy margines przy brzegach niż dla skóry). Stare maski: to samo co skóra.</summary>
        public readonly bool[] CoversClothes;
        /// <summary>Grubość materiału (m): spód rzeczy leży na wysokości <see cref="Top"/> − grubość.</summary>
        public readonly float Thickness;

        public bool HasHeights => Top != null;
        public bool HasMask => Covers != null;

        public LayerField(UvGrid heights, float[] top, float[] under, bool[] present, UvGrid mask = default, bool[] covers = null,
            float thickness = DefaultThickness, bool[] coversClothes = null)
        {
            Heights = heights; Top = top; Under = under; Present = present; Mask = mask; Covers = covers; CoversClothes = coversClothes ?? covers; Thickness = thickness;
        }

        /// <summary>
        /// Z pikseli RGBA (4 bajty na teksel, wiersz 0 = v 0): mapa wysokości i/lub maska ciała (próg 0,5; R chowa skórę, G ubrania pod spodem).
        /// </summary>
        public static LayerField FromPixels(int heightWidth, int heightHeight, byte[] heightRgba, int maskWidth = 0, int maskHeight = 0, byte[] maskRgba = null,
            float metersPerLevel = MetersPerLevel, float thickness = DefaultThickness)
        {
            UvGrid hg = default, mg = default;
            float[] top = null, under = null;
            bool[] present = null, covers = null, clothes = null;
            if (heightRgba != null && heightRgba.Length >= heightWidth * heightHeight * 4 && heightWidth > 0 && heightHeight > 0)
            {
                hg = new UvGrid(heightWidth, heightHeight);
                top = new float[hg.Count]; under = new float[hg.Count]; present = new bool[hg.Count];
                for (int i = 0; i < hg.Count; i++)
                {
                    present[i] = heightRgba[i * 4 + 3] > 127;
                    top[i] = heightRgba[i * 4] * metersPerLevel;
                    under[i] = heightRgba[i * 4 + 1] * metersPerLevel;
                }
            }
            if (maskRgba != null && maskRgba.Length >= maskWidth * maskHeight * 4 && maskWidth > 0 && maskHeight > 0)
            {
                mg = new UvGrid(maskWidth, maskHeight);
                covers = new bool[mg.Count];
                clothes = new bool[mg.Count];
                for (int i = 0; i < mg.Count; i++)
                {
                    covers[i] = maskRgba[i * 4] > 127;
                    clothes[i] = maskRgba[i * 4 + 1] > 127;
                }
            }
            return new LayerField(hg, top, under, present, mg, covers, thickness, clothes);
        }

        /// <summary>
        /// Z tekstur (muszą mieć Read/Write: importer <c>LayerMapImport</c> ustawia to dla map z generatora).
        /// Null, gdy żadnej nie da się przeczytać.
        /// </summary>
        public static LayerField FromTextures(Texture2D heightMap, Texture2D bodyMask, float thickness = DefaultThickness)
        {
            byte[] h = Pixels(heightMap), m = Pixels(bodyMask);
            if (h == null && m == null) return null;
            return FromPixels(heightMap != null ? heightMap.width : 0, heightMap != null ? heightMap.height : 0, h,
                bodyMask != null ? bodyMask.width : 0, bodyMask != null ? bodyMask.height : 0, m, MetersPerLevel, thickness);
        }

        private static byte[] Pixels(Texture2D t)
        {
            if (t == null) return null;
            if (!t.isReadable)
            {
                Debug.LogWarning($"[Strefa] Mapa warstw {t.name} bez Read/Write: rzecz nie jest wypychana ani maskowana.");
                return null;
            }
            var px = t.GetPixels32();
            var bytes = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++)
            {
                bytes[i * 4] = px[i].r; bytes[i * 4 + 1] = px[i].g; bytes[i * 4 + 2] = px[i].b; bytes[i * 4 + 3] = px[i].a;
            }
            return bytes;
        }

        /// <summary>Maska ciała zakrywa punkt UV (najbliższy teksel, bez szukania obok: maska ma już margines 3 cm).</summary>
        public bool CoversAt(Vector2 uv) => Covers != null && Covers[Mask.Index(uv)];

        /// <summary>Rzecz chowa w punkcie UV ubrania pod sobą (kanał G maski).</summary>
        public bool CoversClothesAt(Vector2 uv) => CoversClothes != null && CoversClothes[Mask.Index(uv)];
    }
}
