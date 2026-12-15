using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory.Layers
{
    /// <summary>
    /// Rzeczy założone na postaci od ciała na zewnątrz (kolejność z <see cref="WornSet.Layered"/>), z danymi warstw
    /// z generatora. Liczy raz, przy przebraniu:
    /// <list type="bullet">
    /// <item><b>Wypychanie</b> (decyzja Damiana 15.12: wyższe warstwy wypycha się nad niższe). W każdym tekselu UV ciała
    /// E = wierzch tego, co już leży pod rzeczą k (po ich własnym przesunięciu). Rzecz przesuwa się wzdłuż normalnej ciała
    /// (<see cref="Offset"/>): na zewnątrz tylko tyle, żeby jej spód (R − grubość) nie wszedł w to, co pod nią (luźna kurtka
    /// mieści koszulę bez ruszania), do środka o tyle, o ile pod spodem jest mniej niż przy eksporcie (G: kamizelka z eksportu
    /// na kurtce, założona na samą koszulę, schodzi na koszulę), ale nie w to, co pod spodem. Potem E = max(E, R_k + przesunięcie).
    /// Przesunięcie jest wygładzone (średnia w promieniu kilku tekseli), żeby pojedyncze teksele (dziury w mapie,
    /// brzegi) nie robiły wgnieceń.</item>
    /// <item><b>Maska warstw</b>: wierzchołek rzeczy k (albo ciała, warstwa −1) jest ukryty, gdy maska ciała którejś
    /// rzeczy wyżej zakrywa jego punkt UV ciała (kurtka pod kamizelką nie przebija przez szelki).</item>
    /// </list>
    /// Czysty C# (bez Unity poza typami wektorów): testy EditMode.
    /// </summary>
    public sealed class LayerStack
    {
        /// <summary>Rozdzielczość siatki wypychania (jak mapy z generatora).</summary>
        public const int DefaultResolution = 512;
        /// <summary>Przesunięcie przycięte do tego zakresu (m): ochrona przed złą mapą.</summary>
        public const float MaxInward = 0.06f, MaxOutward = 0.12f;
        /// <summary>Szukanie wartości wokół teksela bez danych (wierzchołek przy brzegu wyspy UV), w tekselach.</summary>
        public const int SearchRadius = 3;
        /// <summary>Wygładzanie przesunięcia: promień średniej w tekselach (512²: teksel ≈ 4 mm na ciele).</summary>
        public const int DefaultSmoothRadius = 3;
        /// <summary>Luz między spodem rzeczy a tym, co pod nią, przy wypychaniu (m).</summary>
        public const float Clearance = 0.002f;

        private readonly List<LayerField> _layers;
        private readonly UvGrid _grid;
        private readonly float[][] _push;     // per warstwa: przesunięcie w tekselu, NaN = rzeczy tam nie ma
        private readonly float[] _envelope;   // wierzch wszystkiego po ostatniej warstwie

        public int Count => _layers.Count;
        public UvGrid Grid => _grid;

        /// <param name="layers">Od ciała na zewnątrz; null na pozycji = rzecz bez danych (nie wypycha, nie maskuje).</param>
        /// <param name="smoothRadius">Promień wygładzania przesunięcia w tekselach (0 = bez).</param>
        public LayerStack(IList<LayerField> layers, int resolution = DefaultResolution, int smoothRadius = DefaultSmoothRadius)
        {
            _layers = new List<LayerField>(layers);
            _grid = new UvGrid(resolution, resolution);
            _push = new float[_layers.Count][];
            _envelope = new float[_grid.Count];
            var top = new float[_grid.Count];
            for (int k = 0; k < _layers.Count; k++)
            {
                var f = _layers[k];
                if (f == null || !f.HasHeights) continue;
                var push = _push[k] = new float[_grid.Count];
                for (int t = 0; t < _grid.Count; t++)
                {
                    int i = f.Heights.Index(_grid.Center(t));
                    if (!f.Present[i]) { push[t] = float.NaN; continue; }
                    push[t] = Mathf.Clamp(Offset(_envelope[t], f.Top[i], f.Under[i], f.Thickness), -MaxInward, MaxOutward);
                    top[t] = f.Top[i];
                }
                if (smoothRadius > 0) Smooth(push, _grid, smoothRadius);
                for (int t = 0; t < _grid.Count; t++)
                    if (!float.IsNaN(push[t])) _envelope[t] = Mathf.Max(_envelope[t], top[t] + push[t]);
            }
        }

        /// <summary>
        /// Przesunięcie rzeczy w jednym punkcie (m). <paramref name="envelope"/>: wierzch tego, co pod nią; <paramref name="top"/>:
        /// jej wysokość nad skórą (R); <paramref name="under"/>: co było pod nią przy eksporcie (G).
        /// <c>kontakt = E − spód + luz</c> (spód = R − grubość): najmniejsze przesunięcie, przy którym spód nie wchodzi w to, co pod spodem.
        /// Gdy kontakt &gt; 0, rzecz wychodzi dokładnie o tyle (wypychanie). Gdy jest miejsce, schodzi o <c>E − G</c>, o ile pod spodem
        /// jest mniej niż przy eksporcie, ale nie niżej niż do kontaktu.
        /// </summary>
        public static float Offset(float envelope, float top, float under, float thickness)
        {
            float contact = envelope - (top - thickness) + Clearance;
            if (contact > 0f) return contact;
            return Mathf.Max(contact, Mathf.Min(0f, envelope - under));
        }

        /// <summary>Średnia w kwadracie (2r+1)² po tekselach z wartością (NaN zostaje NaN); dwa przebiegi rozdzielne.</summary>
        private static void Smooth(float[] values, UvGrid grid, int r)
        {
            int w = grid.Width, h = grid.Height;
            var sum = new float[values.Length];
            var cnt = new int[values.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0f; int c = 0;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int xx = x + dx;
                        if (xx < 0 || xx >= w) continue;
                        float v = values[y * w + xx];
                        if (float.IsNaN(v)) continue;
                        s += v; c++;
                    }
                    sum[y * w + x] = s; cnt[y * w + x] = c;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (float.IsNaN(values[i])) continue;
                    float s = 0f; int c = 0;
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        s += sum[yy * w + x]; c += cnt[yy * w + x];
                    }
                    values[i] = c > 0 ? s / c : values[i];
                }
        }

        /// <summary>Wierzch wszystkiego, co założone, nad punktem UV ciała (m; 0 = goła skóra).</summary>
        public float EnvelopeAt(Vector2 uv) => _envelope[_grid.Index(uv)];

        /// <summary>
        /// Przesunięcie wzdłuż normalnej ciała dla wierzchołka rzeczy <paramref name="layer"/> w punkcie UV ciała (m).
        /// 0, gdy rzecz nie ma mapy wysokości albo nie leży w pobliżu tego punktu.
        /// </summary>
        public float PushAt(int layer, Vector2 uv)
        {
            if (layer < 0 || layer >= _push.Length || _push[layer] == null) return 0f;
            var push = _push[layer];
            int t = _grid.Find(uv, SearchRadius, i => !float.IsNaN(push[i]));
            return t >= 0 ? push[t] : 0f;
        }

        /// <summary>Czy rzecz ma czym się wypchnąć (mapę wysokości).</summary>
        public bool Pushes(int layer) => layer >= 0 && layer < _push.Length && _push[layer] != null;

        /// <summary>
        /// Wierzchołek warstwy <paramref name="layer"/> (−1 = ciało) w punkcie UV ciała jest ukryty pod maską ciała
        /// którejś rzeczy wyżej.
        /// </summary>
        public bool HiddenAt(int layer, Vector2 uv)
        {
            for (int k = Mathf.Max(0, layer + 1); k < _layers.Count; k++)
                if (_layers[k] != null && _layers[k].CoversAt(uv)) return true;
            return false;
        }

        /// <summary>Czy cokolwiek wyżej niż <paramref name="layer"/> ma maskę ciała (bez tego nie trzeba nic ukrywać).</summary>
        public bool AnyMaskAbove(int layer)
        {
            for (int k = Mathf.Max(0, layer + 1); k < _layers.Count; k++)
                if (_layers[k] != null && _layers[k].HasMask) return true;
            return false;
        }
    }
}
