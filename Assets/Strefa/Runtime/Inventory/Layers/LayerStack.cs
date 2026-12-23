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
    /// <summary>
    /// Sposób dopasowania warstw. Nakładanie (domyślne, Damian 15.12 po oględzinach): ubrania zostają w kształcie z eksportu
    /// i tylko się przykrywają (maska chowa to, co pod spodem), nie rosną; dopasowuje się sam szpej (warstwy z
    /// <c>conform</c>: taśmy i panele leżą na tym, co pod nimi). Wypychanie: każda rzecz wyższa nad niższe. Spłaszczanie:
    /// rzecz na wierzchu w kształcie z eksportu, miękkie pod nią dociskane pod jej spód.
    /// </summary>
    public enum LayerFitMode { Push, Flatten, Overlap }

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
        /// <summary>Największa własna grubość szpeju bez ładownic (panel + taśma + klamra) przy nakładaniu (m).</summary>
        public const float GearOwnMax = 0.02f;

        private readonly List<LayerField> _layers;
        private readonly UvGrid _grid;
        private readonly int _smoothRadius;
        private readonly float[][] _push;     // per warstwa: przesunięcie w tekselu, NaN = rzeczy tam nie ma
        private readonly float[] _envelope;   // wierzch wszystkiego z warstw już policzonych
        private float[] _below;               // wierzch pod ostatnio policzoną warstwą
        private float[] _raised;              // bufor Raise (poza użyciem −∞)
        private int _built;
        private readonly bool[] _conform;     // nakładanie: które warstwy dopasowują się do tego, co pod nimi (szpej)

        public int Count => _layers.Count;
        public UvGrid Grid => _grid;
        /// <summary>Ile warstw (od ciała) ma już policzone wypychanie.</summary>
        public int Built => _built;

        /// <param name="layers">Od ciała na zewnątrz; null na pozycji = rzecz bez danych (nie wypycha, nie maskuje).</param>
        /// <param name="smoothRadius">Promień wygładzania przesunięcia w tekselach (0 = bez).</param>
        /// <param name="deferred">true: wypychanie liczy się warstwa po warstwie (<see cref="Build"/>), a między nimi
        /// <see cref="Raise"/> podnosi wierzch prawdziwą geometrią dopasowanej rzeczy (ładownice wyżej niż jej mapa).</param>
        /// <param name="mode">Spłaszczanie: przesunięcia liczone od razu od wierzchu w dół (<see cref="Build"/> tylko je odsłania).</param>
        public LayerStack(IList<LayerField> layers, int resolution = DefaultResolution, int smoothRadius = DefaultSmoothRadius, bool deferred = false,
            LayerFitMode mode = LayerFitMode.Push, IList<bool> conform = null)
        {
            _layers = new List<LayerField>(layers);
            _grid = new UvGrid(resolution, resolution);
            _smoothRadius = smoothRadius;
            _push = new float[_layers.Count][];
            _envelope = new float[_grid.Count];
            Mode = mode;
            _conform = new bool[_layers.Count];
            for (int k = 0; k < _conform.Length; k++) _conform[k] = conform == null || (k < conform.Count && conform[k]);
            if (mode == LayerFitMode.Flatten) Flatten();
            if (!deferred)
                for (int k = 0; k < _layers.Count; k++) Build(k);
        }

        public LayerFitMode Mode { get; }

        /// <summary>
        /// Spłaszczanie: nic nie wychodzi na zewnątrz. Najpierw (od ciała) rzecz schodzi tam, gdzie pod nią jest mniej niż przy
        /// eksporcie; potem (od wierzchu) sufit S = najniższy spód rzeczy wyżej (R − grubość − luz, po ich spłaszczeniu) i rzecz
        /// schodzi o tyle, żeby jej wierzch był pod sufitem, ale nie niżej niż do skóry.
        /// </summary>
        private void Flatten()
        {
            // 1. Od ciała: tylko schodzenie tam, gdzie pod spodem jest mniej niż przy eksporcie (jak przy wypychaniu,
            //    bez wychodzenia na zewnątrz): LBV z eksportu na kurtce, założone na samą koszulę, schodzi na koszulę.
            var inward = new float[_layers.Count][];
            var env = new float[_grid.Count];
            var top = new float[_grid.Count];
            for (int k = 0; k < _layers.Count; k++)
            {
                var f = _layers[k];
                if (f == null || !f.HasHeights) continue;
                var p = inward[k] = new float[_grid.Count];
                for (int t = 0; t < _grid.Count; t++)
                {
                    int i = f.Heights.Index(_grid.Center(t));
                    if (!f.Present[i]) { p[t] = float.NaN; continue; }
                    top[t] = f.Top[i];
                    p[t] = Mathf.Clamp(Offset(env[t], f.Top[i], f.Under[i], f.Thickness), -MaxInward, 0f);
                }
                if (_smoothRadius > 0) Smooth(p, _grid, _smoothRadius);
                for (int t = 0; t < _grid.Count; t++)
                    if (!float.IsNaN(p[t])) env[t] = Mathf.Max(env[t], top[t] + p[t]);
            }
            // 2. Od wierzchu: sufit = najniższy spód rzeczy wyżej; niższa schodzi pod niego, nie niżej niż do skóry.
            var ceiling = new float[_grid.Count];
            for (int t = 0; t < ceiling.Length; t++) ceiling[t] = float.PositiveInfinity;
            for (int k = _layers.Count - 1; k >= 0; k--)
            {
                var f = _layers[k];
                if (f == null || !f.HasHeights) continue;
                var push = _push[k] = new float[_grid.Count];
                var p = inward[k];
                for (int t = 0; t < _grid.Count; t++)
                {
                    int i = f.Heights.Index(_grid.Center(t));
                    if (!f.Present[i]) { push[t] = float.NaN; continue; }
                    float r = f.Top[i];
                    top[t] = r;
                    float d = float.IsNaN(p[t]) ? 0f : p[t];
                    if (!float.IsPositiveInfinity(ceiling[t])) d = Mathf.Min(d, ceiling[t] - r);
                    push[t] = Mathf.Max(d, Mathf.Max(f.Thickness - r, -MaxInward));
                }
                if (_smoothRadius > 0) Smooth(push, _grid, _smoothRadius);
                for (int t = 0; t < _grid.Count; t++)
                    if (!float.IsNaN(push[t])) ceiling[t] = Mathf.Min(ceiling[t], top[t] + push[t] - f.Thickness - Clearance);
            }
        }

        /// <summary>Liczy wypychanie warstwy <paramref name="k"/> nad wierzchem poprzednich; warstwy po kolei od ciała.</summary>
        public void Build(int k)
        {
            if (k != _built) throw new System.InvalidOperationException($"Warstwa {k} przed {_built}: wypychanie liczy się po kolei od ciała.");
            _built++;
            _below = (float[])_envelope.Clone();
            var f = _layers[k];
            if (f == null || !f.HasHeights) return;
            if (Mode == LayerFitMode.Flatten)
            {
                var flat = _push[k];
                for (int t = 0; t < _grid.Count; t++)
                    if (!float.IsNaN(flat[t])) _envelope[t] = Mathf.Max(_envelope[t], f.Top[f.Heights.Index(_grid.Center(t))] + flat[t]);
                return;
            }
            if (Mode == LayerFitMode.Overlap && !_conform[k])
            {
                // Ubranie przy nakładaniu: bez przesunięcia (Pushes = false), wierzch jak w eksporcie.
                for (int t = 0; t < _grid.Count; t++)
                {
                    int i = f.Heights.Index(_grid.Center(t));
                    if (f.Present[i]) _envelope[t] = Mathf.Max(_envelope[t], f.Top[i]);
                }
                return;
            }
            var push = _push[k] = new float[_grid.Count];
            var top = new float[_grid.Count];
            for (int t = 0; t < _grid.Count; t++)
            {
                int i = f.Heights.Index(_grid.Center(t));
                if (!f.Present[i]) { push[t] = float.NaN; continue; }
                // Szpej (także przy nakładaniu) schodzi o tyle, o ile pod nim ubyło od eksportu (E − G), a klamra na panelu
                // idzie razem z panelem; sam kontakt (R − 3 mm) wciskał klamry i taśmy w panele.
                // Przy nakładaniu G szpeju nie niżej niż R − GearOwnMax: klamry poza siatką podkładu mają w eksporcie G = 0
                // i zostawały w powietrzu przed koszulą, gdy reszta LBV schodziła.
                float under = Mode == LayerFitMode.Overlap ? Mathf.Max(f.Under[i], f.Top[i] - GearOwnMax) : f.Under[i];
                push[t] = Mathf.Clamp(Offset(_envelope[t], f.Top[i], under, f.Thickness), -MaxInward, MaxOutward);
                top[t] = f.Top[i];
            }
            if (_smoothRadius > 0) Smooth(push, _grid, _smoothRadius);
            for (int t = 0; t < _grid.Count; t++)
                if (!float.IsNaN(push[t])) _envelope[t] = Mathf.Max(_envelope[t], top[t] + push[t]);
        }

        /// <summary>Największy zasięg trójkąta w UV ciała przy <see cref="Raise"/>: dłuższe (szwy, zawinięcia) się pomija.</summary>
        public const float RaiseMaxUvSpan = 0.05f;

        /// <summary>
        /// Podnosi wierzch do prawdziwych wysokości nad skórą (m) dopasowanej siatki: trójkąty wypełnione w UV ciała
        /// z interpolacją wysokości, plus teksel każdego wierzchołka, ze stokiem dookoła (<see cref="RaiseSlope"/>). Następne warstwy
        /// wypychają się nad to (rozpięta kurtka nad ładownicami, nie tylko nad panelem z mapy).
        /// </summary>
        public void Raise(IReadOnlyList<Vector2> uv, IReadOnlyList<float> heights, IReadOnlyList<int> triangles)
        {
            if (uv == null || heights == null || uv.Count != heights.Count || Mode == LayerFitMode.Flatten) return;
            int w = _grid.Width, h = _grid.Height;
            // Prostokąt tekseli z podniesieniem (sam stok sięga dalej o najwyższe podniesienie / spadek).
            int bx0 = w, by0 = h, bx1 = -1, by1 = -1;
            float top = 0f;
            for (int i = 0; i < uv.Count; i++)
            {
                if (float.IsNaN(heights[i])) continue;
                _grid.Cell(uv[i], out int cx, out int cy);
                bx0 = Mathf.Min(bx0, cx); bx1 = Mathf.Max(bx1, cx); by0 = Mathf.Min(by0, cy); by1 = Mathf.Max(by1, cy);
                top = Mathf.Max(top, heights[i]);
            }
            if (bx1 < 0) return;
            int reach = Mathf.Min(w, Mathf.CeilToInt(Mathf.Min(top, MaxRaise) / RaiseSlope) + 2);
            bx0 = Mathf.Max(0, bx0 - reach); by0 = Mathf.Max(0, by0 - reach);
            bx1 = Mathf.Min(w - 1, bx1 + reach); by1 = Mathf.Min(h - 1, by1 + reach);
            if (_raised == null) { _raised = new float[_grid.Count]; for (int i = 0; i < _raised.Length; i++) _raised[i] = float.NegativeInfinity; }
            var raised = _raised;
            RasterMax(raised, uv, heights, triangles);
            // Stok wokół podniesienia (odległość fazowana, dwa przebiegi): kurtka nad ładownicą opada łagodnie,
            // zamiast skakać o 10 cm na brzegu ładownicy (poszarpane poły).
            float diag = RaiseSlope * 1.41421356f;
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    int i = y * w + x;
                    float m = raised[i];
                    if (x > bx0) m = Mathf.Max(m, raised[i - 1] - RaiseSlope);
                    if (y > by0)
                    {
                        m = Mathf.Max(m, raised[i - w] - RaiseSlope);
                        if (x > bx0) m = Mathf.Max(m, raised[i - w - 1] - diag);
                        if (x < bx1) m = Mathf.Max(m, raised[i - w + 1] - diag);
                    }
                    raised[i] = m;
                }
            for (int y = by1; y >= by0; y--)
                for (int x = bx1; x >= bx0; x--)
                {
                    int i = y * w + x;
                    float m = raised[i];
                    if (x < bx1) m = Mathf.Max(m, raised[i + 1] - RaiseSlope);
                    if (y < by1)
                    {
                        m = Mathf.Max(m, raised[i + w] - RaiseSlope);
                        if (x < bx1) m = Mathf.Max(m, raised[i + w + 1] - diag);
                        if (x > bx0) m = Mathf.Max(m, raised[i + w - 1] - diag);
                    }
                    raised[i] = m;
                    if (m > _envelope[i]) _envelope[i] = Mathf.Min(m, MaxRaise);
                }
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++) raised[y * w + x] = float.NegativeInfinity;
        }

        /// <summary>Wysokości wierzchołków (NaN = pomiń) w siatce UV: max z teksela wierzchołka i z wnętrza trójkątów.</summary>
        private void RasterMax(float[] target, IReadOnlyList<Vector2> uv, IReadOnlyList<float> heights, IReadOnlyList<int> triangles)
        {
            int w = _grid.Width, h = _grid.Height;
            for (int i = 0; i < uv.Count; i++)
                if (!float.IsNaN(heights[i])) { int t = _grid.Index(uv[i]); target[t] = Mathf.Max(target[t], heights[i]); }
            if (triangles == null) return;
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (a >= uv.Count || b >= uv.Count || c >= uv.Count) continue;
                float ha = heights[a], hb = heights[b], hc = heights[c];
                if (float.IsNaN(ha) || float.IsNaN(hb) || float.IsNaN(hc)) continue;
                Vector2 ua = uv[a], ub = uv[b], uc = uv[c];
                float minX = Mathf.Min(ua.x, Mathf.Min(ub.x, uc.x)), maxX = Mathf.Max(ua.x, Mathf.Max(ub.x, uc.x));
                float minY = Mathf.Min(ua.y, Mathf.Min(ub.y, uc.y)), maxY = Mathf.Max(ua.y, Mathf.Max(ub.y, uc.y));
                if (maxX - minX > RaiseMaxUvSpan || maxY - minY > RaiseMaxUvSpan) continue;
                Vector2 pa = new Vector2(ua.x * w, ua.y * h), pb = new Vector2(ub.x * w, ub.y * h), pc = new Vector2(uc.x * w, uc.y * h);
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
                if (Mathf.Abs(area) < 1e-9f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(minX * w)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(maxX * w));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(minY * h)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(maxY * h));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float wa = ((pb.x - p.x) * (pc.y - p.y) - (pc.x - p.x) * (pb.y - p.y)) / area;
                        float wb = ((pc.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pc.y - p.y)) / area;
                        float wc = 1f - wa - wb;
                        if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                        int i = y * w + x;
                        target[i] = Mathf.Max(target[i], ha * wa + hb * wb + hc * wc);
                    }
            }
        }

        /// <summary>Spadek wierzcha wokół podniesienia z <see cref="Raise"/> na teksel (m; 512²: teksel ≈ 4 mm, ok. 50°).</summary>
        public const float RaiseSlope = 0.005f;

        /// <summary>Wierzch z prawdziwej geometrii najwyżej tyle nad skórą (m): ochrona przed złym UV ciała.</summary>
        public const float MaxRaise = 0.2f;

        /// <summary>Przesunięcie, przy którym spód rzeczy (R − grubość) leży na wierzchu tego, co pod nią, z luzem (m).</summary>
        public static float Contact(float envelope, float top, float thickness) => envelope - (top - thickness) + Clearance;

        /// <summary>
        /// Przesunięcie rzeczy w jednym punkcie (m). <paramref name="envelope"/>: wierzch tego, co pod nią; <paramref name="top"/>:
        /// jej wysokość nad skórą (R); <paramref name="under"/>: co było pod nią przy eksporcie (G).
        /// <c>kontakt = E − spód + luz</c> (spód = R − grubość): najmniejsze przesunięcie, przy którym spód nie wchodzi w to, co pod spodem.
        /// Gdy kontakt &gt; 0, rzecz wychodzi dokładnie o tyle (wypychanie). Gdy jest miejsce, schodzi o <c>E − G</c>, o ile pod spodem
        /// jest mniej niż przy eksporcie, ale nie niżej niż do kontaktu.
        /// </summary>
        public static float Offset(float envelope, float top, float under, float thickness)
        {
            float contact = Contact(envelope, top, thickness);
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

        /// <summary>
        /// Wierzch tego, co leży pod ostatnio policzoną warstwą (<see cref="Build"/>), nad punktem UV ciała (m), razem z tym,
        /// co podniosło <see cref="Raise"/> przed nią.
        /// </summary>
        public float BelowAt(Vector2 uv) => _below != null ? _below[_grid.Index(uv)] : 0f;

        /// <summary>Wierzch wszystkiego, co założone, nad punktem UV ciała (m; 0 = goła skóra).</summary>
        public float EnvelopeAt(Vector2 uv) => _envelope[_grid.Index(uv)];

        /// <summary>
        /// Przesunięcie wzdłuż normalnej ciała dla wierzchołka rzeczy <paramref name="layer"/> w punkcie UV ciała (m).
        /// 0, gdy rzecz nie ma mapy wysokości albo nie leży w pobliżu tego punktu.
        /// </summary>
        public float PushAt(int layer, Vector2 uv)
        {
            return TryPushAt(layer, uv, out float push) ? push : 0f;
        }

        /// <summary>Jak <see cref="PushAt"/>, ale mówi, czy rzecz leży w pobliżu tego punktu (bez tego wierzchołek nie ma zdania).</summary>
        public bool TryPushAt(int layer, Vector2 uv, out float push)
        {
            push = 0f;
            if (layer < 0 || layer >= _push.Length || _push[layer] == null) return false;
            var grid = _push[layer];
            int t = _grid.Find(uv, SearchRadius, i => !float.IsNaN(grid[i]));
            if (t < 0) return false;
            push = grid[t];
            return true;
        }

        /// <summary>
        /// Wierzch rzeczy <paramref name="layer"/> nad punktem UV ciała po wypchnięciu (R + przesunięcie, m); NaN, gdy
        /// jej tam nie ma albo nie jest jeszcze policzona.
        /// </summary>
        public float SurfaceAt(int layer, Vector2 uv, bool exact = false)
        {
            if (layer < 0 || layer >= _push.Length || _push[layer] == null) return float.NaN;
            var grid = _push[layer];
            int t = _grid.Find(uv, exact ? 0 : SearchRadius, i => !float.IsNaN(grid[i]));
            if (t < 0) return float.NaN;
            var f = _layers[layer];
            return f.Top[f.Heights.Index(_grid.Center(t))] + grid[t];
        }

        /// <summary>
        /// Punkt na wysokości <paramref name="height"/> nad skórą (m) leży pod wierzchem którejś rzeczy wyżej niż
        /// <paramref name="layer"/> (z zapasem <paramref name="tolerance"/>): ładownica pod połą rozpiętej kurtki.
        /// </summary>
        /// <param name="exact">Tylko teksel tego punktu (bez szukania w pobliżu): brzeg poły nie zasłania tego, co obok.</param>
        public bool UnderSurfaceAbove(int layer, Vector2 uv, float height, float tolerance = CoverTolerance, bool exact = false)
        {
            for (int k = Mathf.Max(0, layer + 1); k < _built; k++)
            {
                float s = SurfaceAt(k, uv, exact);
                if (!float.IsNaN(s) && s >= height - tolerance) return true;
            }
            return false;
        }

        /// <summary>
        /// Któraś rzecz wyżej niż <paramref name="layer"/> leży nad tym punktem skóry (A w jej mapie, dokładnie ten teksel);
        /// nie zależy od policzonego wypychania, więc działa przed <see cref="Build"/> wyższych warstw.
        /// </summary>
        public bool PresentAbove(int layer, Vector2 uv)
        {
            for (int k = Mathf.Max(0, layer + 1); k < _layers.Count; k++)
            {
                var f = _layers[k];
                if (f != null && f.HasHeights && f.Present[f.Heights.Index(uv)]) return true;
            }
            return false;
        }

        /// <summary>
        /// Nakładanie: szpej warstwy <paramref name="layer"/> leży tu pod ubraniem wyżej, które się nie rusza (poła
        /// rozpiętej kurtki); ubranie jest w kształcie z eksportu, więc wszystko, co z szpeju wystaje przez nie, chowa się.
        /// </summary>
        public bool UnderFixedAbove(int layer, Vector2 uv)
        {
            if (Mode != LayerFitMode.Overlap || layer < 0 || layer >= _conform.Length || !_conform[layer]) return false;
            for (int k = layer + 1; k < _layers.Count; k++)
            {
                var f = _layers[k];
                if (!_conform[k] && f != null && f.HasHeights && f.Present[f.Heights.Index(uv)]) return true;
            }
            return false;
        }

        /// <summary>Zapas przy <see cref="UnderSurfaceAbove"/> (m): wygładzone wypchnięcie bywa o tyle niższe od ładownicy.</summary>
        public const float CoverTolerance = 0.015f;

        /// <summary>Czy rzecz ma czym się wypchnąć (mapę wysokości).</summary>
        public bool Pushes(int layer) => layer >= 0 && layer < _push.Length && _push[layer] != null;

        /// <summary>
        /// Wierzchołek warstwy <paramref name="layer"/> (−1 = ciało) w punkcie UV ciała jest ukryty pod maską ciała
        /// którejś rzeczy wyżej.
        /// </summary>
        public bool HiddenAt(int layer, Vector2 uv)
        {
            for (int k = Mathf.Max(0, layer + 1); k < _layers.Count; k++)
                if (_layers[k] != null && (layer < 0 ? _layers[k].CoversAt(uv) : _layers[k].CoversClothesAt(uv))) return true;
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
