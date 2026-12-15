using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Inventory.Layers;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>
    /// Warstwy dynamiczne bez Unity: kolejność ubierania (LayerOrder), wypychanie i maska warstw (LayerStack, LayerFit),
    /// normalne ciała w UV (BodyNormalAtlas). Mapy jak z generatora ubrań: R/G w mm, A = rzecz leży.
    /// </summary>
    public class LayerStackTests
    {
        private const int N = 8;
        private const float C = LayerStack.Clearance;

        /// <summary>Mapa N×N: rzecz leży tam, gdzie present(x, y); R = top, G = under (mm).</summary>
        private static LayerField Field(int topMm, int underMm, System.Func<int, int, bool> present = null, System.Func<int, int, bool> covers = null)
        {
            var h = new byte[N * N * 4];
            var m = covers != null ? new byte[N * N * 4] : null;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = (y * N + x) * 4;
                    if (present == null || present(x, y)) { h[i] = (byte)topMm; h[i + 1] = (byte)underMm; h[i + 3] = 255; }
                    if (m != null && covers(x, y)) { m[i] = 255; m[i + 1] = 255; m[i + 2] = 255; m[i + 3] = 255; }
                }
            return LayerField.FromPixels(N, N, h, m != null ? N : 0, m != null ? N : 0, m);
        }

        private static Vector2 Uv(int x, int y) => new Vector2((x + 0.5f) / N, (y + 0.5f) / N);

        /// <summary>Mapa N×N z R i G zależnymi od teksela (mm); null = rzeczy tam nie ma.</summary>
        private static LayerField FieldAt(System.Func<int, int, (int top, int under)?> at)
        {
            var h = new byte[N * N * 4];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var v = at(x, y);
                    if (!v.HasValue) continue;
                    int i = (y * N + x) * 4;
                    h[i] = (byte)v.Value.top; h[i + 1] = (byte)v.Value.under; h[i + 3] = 255;
                }
            return LayerField.FromPixels(N, N, h);
        }

        /// <summary>Płaskie ciało w testach: punkt skóry pod UV leży w (u, v, 0), normalna +Z, więc wysokość = z.</summary>
        private static Vector3? FlatPoint(Vector2 uv) => new Vector3(uv.x, uv.y, 0f);
        private static Vector3 FlatNormal(Vector2 uv) => Vector3.forward;

        // --- Kolejność ubierania ---

        [Test]
        public void Order_NewItemGoesAfterLastLowerRank_ShirtSlidesUnderJacket()
        {
            // Kurtka (3), LBV (4,5), plecak (zawsze ostatni); koszula (1,5) zakładana po nich wchodzi pod kurtkę.
            var worn = new List<(float, float, bool)> { (1f, 3f, false), (2f, 4.5f, false), (3f, 9f, true) };
            Assert.Less(LayerOrder.KeyForNew(worn, 1.5f), 1f, "koszula pod kurtką");
            float coat = LayerOrder.KeyForNew(worn, 5f);
            Assert.Greater(coat, 2f, "płaszcz na LBV");
            float vest = LayerOrder.KeyForNew(worn, 4f);
            Assert.Greater(vest, 1f); Assert.Less(vest, 2f);
            Assert.AreEqual(1f, LayerOrder.KeyForNew(new List<(float, float, bool)>(), 3f), 1e-6f);
        }

        [Test]
        public void Order_BackpackAlwaysLast_AndCannotMove()
        {
            var items = new List<string> { "plecak", "kurtka", "koszula" };
            var keys = new Dictionary<string, float> { ["plecak"] = 0f, ["kurtka"] = 2f, ["koszula"] = 1f };
            bool Last(string s) => s == "plecak";
            var sorted = LayerOrder.Sort(items, s => keys[s], Last);
            CollectionAssert.AreEqual(new[] { "koszula", "kurtka", "plecak" }, sorted);
            Assert.IsNull(LayerOrder.Move(sorted, "plecak", -1, Last, out _, out _), "plecak nie zmienia miejsca");
            var moved = LayerOrder.Move(sorted, "kurtka", 5, Last, out _, out _);
            Assert.IsNull(moved, "kurtka już ostatnia przed plecakiem: nic nie wchodzi za plecak");
        }

        [Test]
        public void Order_VestUnderOpenJacket()
        {
            var layered = new List<string> { "koszula", "kurtka", "lbv", "plecak" };
            var moved = LayerOrder.Move(layered, "lbv", -1, s => s == "plecak", out int from, out int to);
            CollectionAssert.AreEqual(new[] { "koszula", "lbv", "kurtka" }, moved);
            Assert.AreEqual(2, from); Assert.AreEqual(1, to);
        }

        // --- Wypychanie ---

        private static LayerStack Stack(params LayerField[] layers) => new LayerStack(layers, N, 0);

        [Test]
        public void Push_TightLayerSitsOnLowerOne_EvenIfExportedOnSkin()
        {
            var shirt = Field(5, 0);     // koszula 5 mm na skórze
            var tight = Field(3, 0);     // obcisła rzecz wyeksportowana na gołe ciało (spód na skórze, grubość 3 mm)
            var stack = Stack(shirt, tight);
            Assert.AreEqual(0f, stack.PushAt(0, Uv(3, 3)), 1e-6f, "koszula na skórze zostaje");
            Assert.AreEqual(0.005f + C, stack.PushAt(1, Uv(3, 3)), 1e-6f, "spód na wierzchu koszuli (+ luz)");
            Assert.AreEqual(0.008f + C, stack.EnvelopeAt(Uv(3, 3)), 1e-6f);
        }

        [Test]
        public void Push_LooseLayerWithRoom_StaysPut()
        {
            // Luźna kurtka (spód 22 mm nad skórą) mieści koszulę 5 mm: nie trzeba jej ruszać.
            var stack = Stack(Field(5, 0), Field(25, 0));
            Assert.AreEqual(0f, stack.PushAt(1, Uv(2, 2)), 1e-6f);
            // Ta sama kurtka na grubym swetrze (30 mm): spód musi wyjść nad sweter (+ luz 2 mm).
            var thick = Stack(Field(30, 0), Field(25, 0));
            Assert.AreEqual(0.030f - 0.022f + LayerStack.Clearance, thick.PushAt(1, Uv(2, 2)), 1e-6f);
        }

        [Test]
        public void Push_SameUnderneathAsAtExport_StaysPut()
        {
            // Koszula, kurtka wyeksportowana na niej (G = 20 mm), kamizelka na obu (G = 50 mm): w grze ten sam zestaw, bez zmian.
            var stack = Stack(Field(20, 0), Field(50, 20), Field(80, 50));
            Assert.AreEqual(0f, stack.PushAt(1, Uv(5, 5)), 1e-6f);
            Assert.AreEqual(0f, stack.PushAt(2, Uv(5, 5)), 1e-6f);
        }

        [Test]
        public void Push_UsesPushedTopOfLowerLayers()
        {
            // Obcisła warstwa wypchnięta nad koszulę (wierzch 3 + 5 + luz); kamizelka wyeksportowana na niej bez koszuli
            // (G = 3 mm, spód 3 mm) leży na jej wypchniętym wierzchu, nie na mapie z eksportu.
            var stack = Stack(Field(5, 0), Field(3, 0), Field(6, 3));
            Assert.AreEqual(0.008f + C - 0.003f + C, stack.PushAt(2, Uv(1, 1)), 1e-6f);
        }

        [Test]
        public void Push_LessUnderneathThanAtExport_MovesInward()
        {
            // Kamizelka wyeksportowana na koszuli i kurtce (G = 40 mm), w grze na samej koszuli (10 mm): schodzi o 30 mm.
            var stack = Stack(Field(10, 0), Field(70, 40));
            Assert.AreEqual(-0.030f, stack.PushAt(1, Uv(4, 4)), 1e-6f);
            Assert.AreEqual(0.040f, stack.EnvelopeAt(Uv(4, 4)), 1e-6f);
        }

        [Test]
        public void Push_OnlyWhereLowerLayerLies_AndItemWithoutMapIsIgnored()
        {
            // Koszula tylko w lewej połowie UV; rzecz bez danych (null) w środku stosu nie wypycha.
            var shirt = Field(10, 0, (x, y) => x < N / 2);
            var stack = Stack(shirt, null, Field(6, 0));   // spód 3 mm nad skórą
            Assert.AreEqual(0.010f - 0.003f + C, stack.PushAt(2, Uv(1, 2)), 1e-6f);
            Assert.AreEqual(0f, stack.PushAt(2, Uv(6, 2)), 1e-6f, "na gołej skórze ma miejsce: zostaje");
            Assert.IsFalse(stack.Pushes(1));
            Assert.AreEqual(0f, stack.PushAt(1, Uv(1, 2)), 1e-6f);
        }

        [Test]
        public void Push_VertexBesideItsIsland_TakesNearestValue()
        {
            // Rzecz leży w kolumnach 0..3; wierzchołek z UV w kolumnie 4 (tuż za brzegiem wyspy) bierze sąsiada.
            var stack = Stack(Field(10, 0), Field(6, 0, (x, y) => x < 4));
            Assert.AreEqual(0.010f - 0.003f + C, stack.PushAt(1, Uv(4, 3)), 1e-6f);
            Assert.AreEqual(0f, stack.PushAt(1, Uv(7, 3)), 1e-6f, "dalej niż promień szukania: bez przesunięcia");
        }

        [Test]
        public void Offset_NeverIntoWhatIsUnderneath_EvenWithBadExportData()
        {
            // G większe niż własny spód (szum mapy, np. pacha): schodzi najwyżej do kontaktu z tym, co pod spodem.
            Assert.AreEqual(0.012f - 0.045f + C, LayerStack.Offset(0.012f, 0.048f, 0.137f, 0.003f), 1e-6f);
            // G = 0 mimo podkładu (rzecz i tak zbudowana z luzem): nie wypycha, bo spód jest nad tym, co pod spodem.
            Assert.AreEqual(0f, LayerStack.Offset(0.015f, 0.055f, 0f, 0.003f), 1e-6f);
            // Wchodzi w to, co pod spodem: wychodzi dokładnie nad to (+ luz), niezależnie od G.
            Assert.AreEqual(0.088f - 0.050f + C, LayerStack.Offset(0.088f, 0.053f, 0.024f, 0.003f), 1e-6f);
        }

        [Test]
        public void Push_IsClamped()
        {
            var stack = Stack(Field(250, 0), Field(4, 0));
            Assert.AreEqual(LayerStack.MaxOutward, stack.PushAt(1, Uv(2, 2)), 1e-6f);
        }

        [Test]
        public void Push_IsSmoothed_SingleHoleDoesNotDent()
        {
            // Koszula z dziurą w jednym tekselu (np. brzeg kieszeni): obcisła warstwa nad nią bez wygładzania wpada w dziurę.
            var shirt = Field(10, 0, (x, y) => !(x == 4 && y == 4));
            var raw = Stack(shirt, Field(6, 0));
            Assert.AreEqual(0f, raw.PushAt(1, Uv(4, 4)), 1e-6f);
            var smooth = new LayerStack(new[] { shirt, Field(6, 0) }, N, 1);
            Assert.Greater(smooth.PushAt(1, Uv(4, 4)), 0.007f, "średnia z sąsiadów (9 mm)");
        }

        // --- Maska warstw ---

        [Test]
        public void Mask_HidesLowerLayersAndBody_UnderHigherMask()
        {
            var shirt = Field(5, 0, null, (x, y) => true);
            var vest = Field(40, 5, null, (x, y) => x >= 4);    // kamizelka zakrywa prawą połowę
            var stack = Stack(shirt, vest);
            Assert.IsTrue(stack.HiddenAt(0, Uv(5, 5)), "koszula pod kamizelką ukryta");
            Assert.IsFalse(stack.HiddenAt(0, Uv(1, 5)), "koszula obok kamizelki widoczna");
            Assert.IsFalse(stack.HiddenAt(1, Uv(5, 5)), "najwyższa warstwa nigdy");
            Assert.IsTrue(stack.HiddenAt(-1, Uv(1, 5)), "ciało pod koszulą");
            Assert.IsTrue(stack.AnyMaskAbove(-1));
            Assert.IsFalse(stack.AnyMaskAbove(1));
        }

        [Test]
        public void Fit_MovesAlongBodyNormal_AndDropsTrianglesWithHiddenVertex()
        {
            var stack = Stack(Field(10, 0, null, (x, y) => x == 0), Field(6, 0));
            var vertices = new List<Vector3> { Vector3.zero, Vector3.right, Vector3.up, new Vector3(1f, 1f, 0f) };
            var uv = new List<Vector2> { Uv(0, 0), Uv(5, 0), Uv(5, 5), Uv(6, 6) };
            var top = LayerFit.Fit(stack, 1, vertices, uv, _ => Vector3.forward);
            Assert.AreEqual(4, top.Moved);
            Assert.AreEqual(0.010f - 0.003f + C, top.Vertices[0].z, 1e-6f, "wzdłuż normalnej ciała, spód nad koszulą");
            Assert.IsNull(top.Hidden);

            var bottom = LayerFit.Fit(stack, 0, vertices, uv, _ => Vector3.forward);
            Assert.IsNull(bottom.Hidden, "kurtka bez maski: koszula nie znika");
            var masked = Stack(Field(10, 0), Field(30, 0, null, (x, y) => x == 0));
            var under = LayerFit.Fit(masked, 0, vertices, uv, null);
            Assert.AreEqual(1, under.HiddenCount);
            var tris = LayerFit.VisibleTriangles(new[] { 0, 1, 2, 1, 3, 2 }, under.Hidden);
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, tris, "ściana z ukrytym wierzchołkiem znika");
        }

        // --- Normalne ciała ---

        [Test]
        public void NormalAtlas_InterpolatesInsideTriangles_AndFindsNearestOutside()
        {
            // Kwadrat UV [0, 0,5]² z dwóch trójkątów; normalne: lewa krawędź skośnie w −X, prawa w +X (jak bok walca).
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f) };
            Vector3 l = new Vector3(-1f, 0f, 1f).normalized, r = new Vector3(1f, 0f, 1f).normalized;
            var n = new List<Vector3> { l, r, r, l };
            var atlas = new BodyNormalAtlas(uv, n, new[] { 0, 1, 2, 0, 2, 3 }, 16);
            Assert.AreEqual(0.25f, atlas.Coverage, 0.05f);
            Assert.Less(atlas.NormalAt(new Vector2(0.05f, 0.25f)).x, -0.4f);
            Assert.Greater(atlas.NormalAt(new Vector2(0.45f, 0.25f)).x, 0.4f);
            Assert.AreEqual(1f, atlas.NormalAt(new Vector2(0.25f, 0.25f)).sqrMagnitude, 1e-3f, "jednostkowa (albo zero)");
            Assert.Greater(atlas.NormalAt(new Vector2(0.55f, 0.25f)).x, 0.4f, "tuż za brzegiem: najbliższy teksel");
            Assert.AreEqual(Vector3.zero, atlas.NormalAt(new Vector2(0.95f, 0.95f)), "daleko od ciała: brak");
        }

        // --- Prawdziwa geometria: sztywne kawałki, podniesienie wierzchu, chowanie pod połą ---

        [Test]
        public void Build_GoesLayerByLayer_FromBody()
        {
            var stack = new LayerStack(new[] { Field(5, 0), Field(20, 0) }, N, 0, deferred: true);
            Assert.AreEqual(0, stack.Built);
            Assert.Throws<System.InvalidOperationException>(() => stack.Build(1));
            stack.Build(0);
            Assert.AreEqual(1, stack.Built);
            Assert.AreEqual(0.005f, stack.EnvelopeAt(Uv(3, 3)), 1e-6f);
        }

        [Test]
        public void Raise_LiftsEnvelopeWithSlope_AndNextLayerGoesOverIt()
        {
            var stack = new LayerStack(new[] { Field(5, 0), Field(20, 0) }, N, 0, deferred: true);
            stack.Build(0);
            // Ładownica 10 cm nad skórą nad tekselem (2, 2).
            var uv = new List<Vector2> { Uv(2, 2), Uv(3, 2), Uv(2, 3) };
            stack.Raise(uv, new[] { 0.10f, 0.10f, 0.10f }, new[] { 0, 1, 2 });
            Assert.AreEqual(0.10f, stack.EnvelopeAt(Uv(2, 2)), 1e-5f);
            float far = stack.EnvelopeAt(Uv(7, 2));
            Assert.Less(far, 0.10f, "dalej niżej (stok)");
            Assert.Greater(far, 0.10f - 6 * LayerStack.RaiseSlope, "ale bez skoku do koszuli");
            stack.Build(1);
            Assert.AreEqual(0.10f - (0.020f - 0.003f) + C, stack.PushAt(1, Uv(2, 2)), 1e-5f, "kurtka nad ładownicą, nie nad mapą");
        }

        [Test]
        public void Fit_RigidPart_FollowsPushAtItsAnchor_NotTheMedian()
        {
            // Lewa połowa: rzecz z eksportu na 3 cm podkładu, tu bez niego → schodzi o 2,5 cm; prawa: bez zmian.
            var vest = FieldAt((x, y) => (30, x < 4 ? 30 : 0));
            var stack = new LayerStack(new[] { vest }, N, 0, deferred: true);
            stack.Build(0);
            Assert.AreEqual(-0.025f, stack.PushAt(0, Uv(1, 1)), 1e-6f);
            Assert.AreEqual(0f, stack.PushAt(0, Uv(5, 1)), 1e-6f);
            // Ładownica: zaczep (najbliżej ciała) nad lewą połową, reszta nad prawą.
            var uv = new List<Vector2> { Uv(1, 1), Uv(5, 1), Uv(5, 2), Uv(5, 3) };
            var v = new List<Vector3>();
            for (int i = 0; i < uv.Count; i++) v.Add(new Vector3(uv[i].x, uv[i].y, i == 0 ? 0.03f : 0.08f));
            var fit = LayerFit.Fit(stack, 0, v, uv, FlatNormal, new[] { 0, 1, 2, 0, 2, 3 }, bodyPointAt: FlatPoint, hide: false);
            for (int i = 0; i < 4; i++) Assert.AreEqual(v[i].z - 0.025f, fit.Vertices[i].z, 1e-5f, "cała ładownica za zaczepem");
            Assert.AreEqual(0.005f, fit.Heights[0], 1e-5f);
        }

        [Test]
        public void Fit_WholeRigid_SeparateObjectMovesAsOne()
        {
            var vest = FieldAt((x, y) => (30, x < 4 ? 30 : 0));
            var stack = new LayerStack(new[] { vest }, N, 0);
            // Ładownica i klapka: dwa osobne trójkąty (klapka nie dotyka ładownicy), jeden obiekt rzecz__ładownica.
            var uv = new List<Vector2> { Uv(1, 1), Uv(2, 1), Uv(1, 2), Uv(5, 5), Uv(6, 5), Uv(5, 6) };
            var v = new List<Vector3>();
            foreach (var u in uv) v.Add(new Vector3(u.x * 10f, u.y * 10f, 0.05f));
            var split = LayerFit.Fit(stack, 0, v, uv, FlatNormal, new[] { 0, 1, 2, 3, 4, 5 });
            Assert.Greater(Mathf.Abs(split.Vertices[0].z - split.Vertices[3].z), 1e-4f, "bez tego klapka odjeżdża od ładownicy");
            var whole = LayerFit.Fit(stack, 0, v, uv, FlatNormal, new[] { 0, 1, 2, 3, 4, 5 }, wholeRigid: true);
            Assert.AreEqual(1, whole.Parts.Count);
            var w = whole.Vertices ?? v.ToArray();
            Assert.AreEqual(w[0].z, w[3].z, 1e-6f);
        }

        [Test]
        public void Fit_RigidPartOutsideItsMap_LiesOnWhatIsUnderneath()
        {
            // Ładownica barkowa trafia tam, gdzie mapy kamizelki nie ma: kładzie się na koszuli, nie zostaje 5 cm w górze.
            var stack = new LayerStack(new[] { Field(5, 0), Field(10, 0, (x, y) => x < 2) }, N, 0, deferred: true);
            stack.Build(0); stack.Build(1);
            var uv = new List<Vector2> { Uv(6, 1), Uv(7, 1), Uv(6, 2) };
            var v = new List<Vector3> { new Vector3(0f, 0f, 0.05f), new Vector3(1f, 0f, 0.06f), new Vector3(0f, 1f, 0.07f) };
            var fit = LayerFit.Fit(stack, 1, v, uv, FlatNormal, new[] { 0, 1, 2 }, bodyPointAt: FlatPoint, hide: false);
            Assert.AreEqual(0.005f + C, fit.Heights[0], 1e-5f);
            Assert.AreEqual(0.005f + C + 0.02f, fit.Heights[2], 1e-5f, "sztywno: reszta o tyle samo");
        }

        [Test]
        public void Hide_PouchUnderOpenJacketFlap_HiddenWhole_EvenWithoutMask()
        {
            // Pod spodem kamizelka z ładownicami, na wierzchu rozpięta kurtka tylko po prawej (x ≥ 5), bez maski ciała.
            var stack = new LayerStack(new[] { Field(10, 0), Field(20, 0, (x, y) => x >= 5) }, N, 0, deferred: true);
            stack.Build(0);
            int[] tris = { 0, 1, 2, 3, 4, 5 };
            var uv = new List<Vector2> { Uv(6, 1), Uv(7, 1), Uv(6, 2), Uv(0, 5), Uv(1, 5), Uv(0, 6) };
            var v = new List<Vector3>();
            for (int i = 0; i < uv.Count; i++) v.Add(new Vector3(i < 3 ? 0f : 5f, i % 3, 0.03f));
            var fit = LayerFit.Fit(stack, 0, v, uv, FlatNormal, tris, bodyPointAt: FlatPoint, hide: false);
            stack.Raise(uv, LayerFit.RigidHeights(fit, stack, 0, uv), tris);
            stack.Build(1);
            Assert.AreEqual(0.020f, stack.SurfaceAt(1, Uv(6, 1)), 1e-5f, "poła leży na kamizelce, nie wybrzusza się nad schowaną ładownicą");
            LayerFit.Hide(stack, 0, uv, fit);
            Assert.IsTrue(fit.Hidden[0] && fit.Hidden[1] && fit.Hidden[2], "ładownica pod połą schowana w całości");
            Assert.IsFalse(fit.Hidden[3] || fit.Hidden[4] || fit.Hidden[5], "w rozpięciu widać");
        }

        [Test]
        public void Hide_LongRigidPart_HidesOnlyWhereCovered()
        {
            // Pas (dłuższy niż LongPart) przechodzi pod połą po prawej i jest widoczny w rozpięciu po lewej.
            var stack = new LayerStack(new[] { Field(10, 0), Field(20, 0, (x, y) => x >= 5) }, N, 0, deferred: true);
            stack.Build(0);
            var uv = new List<Vector2>(); var v = new List<Vector3>(); var tris = new List<int>();
            for (int x = 0; x < N; x++)
            {
                uv.Add(Uv(x, 1)); uv.Add(Uv(x, 2));
                v.Add(new Vector3(x * 0.1f, 0f, 0.03f)); v.Add(new Vector3(x * 0.1f, 0.04f, 0.03f));
                if (x > 0) { int a = 2 * x - 2; tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            // Osobny obiekt rzecz__pas: sztywny w całości, a mimo to chowa się wierzchołkami (pas jest długi).
            var fit = LayerFit.Fit(stack, 0, v, uv, FlatNormal, tris, bodyPointAt: FlatPoint, hide: false, wholeRigid: true);
            Assert.AreEqual(1, fit.Parts.Count);
            var raise = LayerFit.RigidHeights(fit, stack, 0, uv);
            Assert.IsTrue(float.IsNaN(raise[2 * 6]), "pod połą pas nie podnosi kurtki");
            Assert.AreEqual(0.03f, raise[2 * 1], 1e-5f, "w rozpięciu tak");
            stack.Raise(uv, raise, tris);
            stack.Build(1);
            LayerFit.Hide(stack, 0, uv, fit);
            Assert.IsTrue(fit.Hidden[2 * 6], "pod połą");
            Assert.IsFalse(fit.Hidden[2 * 1], "w rozpięciu");
        }

        [Test]
        public void Fit_SmoothsPushAlongTheMesh()
        {
            // Pasek wierzchołków przez granicę: lewa połowa schodzi o 2,5 cm, prawa stoi (jak dwie wyspy UV ciała).
            var vest = FieldAt((x, y) => (30, x < 4 ? 30 : 0));
            var stack = new LayerStack(new[] { vest }, N, 0);
            var uv = new List<Vector2>(); var v = new List<Vector3>(); var tris = new List<int>();
            for (int x = 0; x < N; x++)
            {
                uv.Add(Uv(x, 1)); uv.Add(Uv(x, 2));
                v.Add(new Vector3(x, 0f, 0f)); v.Add(new Vector3(x, 1f, 0f));
                if (x > 0) { int a = 2 * x - 2; tris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            var step = LayerFit.Fit(stack, 0, v, uv, FlatNormal, tris, rigidMaxVertices: 0, smoothIterations: 0);
            Assert.AreEqual(0f, step.Vertices[2 * 4].z, 1e-6f);
            var smooth = LayerFit.Fit(stack, 0, v, uv, FlatNormal, tris, rigidMaxVertices: 0);
            float z = smooth.Vertices[2 * 4].z;
            Assert.Less(z, -0.001f, "przy granicy łagodnie, nie schodek");
            Assert.Greater(z, -0.024f);
        }

        [Test]
        public void Flatten_TopStaysAsExported_LowerPressedUnderItsUnderside()
        {
            // Koszula 15 mm, kurtka z eksportu na 10 mm (spód 7 mm): kurtka zostaje, koszula schodzi pod spód kurtki z luzem.
            var stack = new LayerStack(new[] { Field(15, 0), Field(10, 0) }, N, 0, mode: LayerFitMode.Flatten);
            Assert.AreEqual(0f, stack.PushAt(1, Uv(3, 3)), 1e-6f, "wierzch jak w eksporcie");
            Assert.AreEqual(0.010f - 0.003f - C - 0.015f, stack.PushAt(0, Uv(3, 3)), 1e-6f);
            // Luźna kurtka nad cienką koszulą: nic się nie dzieje.
            var loose = new LayerStack(new[] { Field(5, 0), Field(30, 0) }, N, 0, mode: LayerFitMode.Flatten);
            Assert.AreEqual(0f, loose.PushAt(0, Uv(3, 3)), 1e-6f);
            // Nie pod skórę: grubość koszuli zostaje.
            var tight = new LayerStack(new[] { Field(15, 0), Field(4, 0) }, N, 0, mode: LayerFitMode.Flatten);
            Assert.AreEqual(0.003f - 0.015f, tight.PushAt(0, Uv(3, 3)), 1e-6f);
            // Tylko tam, gdzie wyższa rzecz leży.
            var half = new LayerStack(new[] { Field(15, 0), Field(10, 0, (x, y) => x >= 4) }, N, 0, mode: LayerFitMode.Flatten);
            Assert.AreEqual(0f, half.PushAt(0, Uv(1, 3)), 1e-6f);
            // Wierzch z eksportu na grubszym podkładzie schodzi na to, co jest (bez wychodzenia na zewnątrz).
            var vest = new LayerStack(new[] { Field(5, 0), Field(40, 30) }, N, 0, mode: LayerFitMode.Flatten);
            Assert.AreEqual(Mathf.Max(0.005f - 0.030f, 0.005f - (0.040f - 0.003f) + C), vest.PushAt(1, Uv(3, 3)), 1e-6f);
            Assert.Less(vest.PushAt(1, Uv(3, 3)), 0f);
        }

        [Test]
        public void Overlap_ClothesKeepExportShape_GearSitsOnClothes()
        {
            // Koszula 15 mm, kurtka z eksportu na 10 mm (nad samą skórą), LBV z eksportu na 40 mm nad 30 mm podkładu,
            // rozpięta kurtka na wierzchu. Ubrania nie rosną ani nie maleją; LBV schodzi o tyle, o ile pod nim ubyło.
            var stack = new LayerStack(new[] { Field(15, 0), Field(10, 0), Field(40, 30), Field(12, 0) }, N, 0,
                mode: LayerFitMode.Overlap, conform: new[] { false, false, true, false });
            Assert.IsFalse(stack.Pushes(0)); Assert.IsFalse(stack.Pushes(1)); Assert.IsFalse(stack.Pushes(3), "okrycie nad szpejem nie rośnie");
            Assert.IsTrue(stack.Pushes(2));
            Assert.AreEqual(0f, stack.PushAt(1, Uv(3, 3)), 1e-6f);
            Assert.AreEqual(0.015f - 0.030f, stack.PushAt(2, Uv(3, 3)), 1e-6f, "LBV schodzi o tyle, o ile pod nim ubyło (E − G)");
            // Klamra na panelu (wierzch 45 mm, G 30 mm) schodzi tyle samo co panel, nie do kontaktu z koszulą (15 − 30 mm).
            var buckle = new LayerStack(new[] { Field(15, 0), Field(45, 30) }, N, 0, mode: LayerFitMode.Overlap, conform: new[] { false, true });
            Assert.AreEqual(0.015f - 0.030f, buckle.PushAt(1, Uv(3, 3)), 1e-6f);
            // Klamra z G = 0 (poza podkładem w eksporcie), wierzch 80 mm: schodzi jak na podkładzie R − 20 mm, nie wisi.
            var loose = new LayerStack(new[] { Field(15, 0), Field(80, 0) }, N, 0, mode: LayerFitMode.Overlap, conform: new[] { false, true });
            Assert.AreEqual(0.015f - (0.080f - LayerStack.GearOwnMax), loose.PushAt(1, Uv(3, 3)), 1e-6f);
            Assert.AreEqual(0f, stack.PushAt(3, Uv(3, 3)), 1e-6f);
            // Pod połą (kurtka na x ≥ 4) szpej chowa się wierzchołkami, w rozpięciu zostaje.
            var coat = new LayerStack(new[] { Field(15, 0), Field(40, 30), Field(12, 0, (x, y) => x >= 4) }, N, 0,
                mode: LayerFitMode.Overlap, conform: new[] { false, true, false });
            Assert.IsTrue(coat.UnderFixedAbove(1, Uv(5, 3)));
            Assert.IsFalse(coat.UnderFixedAbove(1, Uv(1, 3)));
            Assert.IsFalse(coat.UnderFixedAbove(0, Uv(5, 3)), "koszula nie jest szpejem");
        }

        [Test]
        public void Atlas_PointAt_InterpolatesBodyPositions()
        {
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f) };
            var n = new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            var p = new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 0f), new Vector3(0f, 1f, 0f) };
            var atlas = new BodyNormalAtlas(uv, n, new[] { 0, 1, 2, 0, 2, 3 }, 16, p);
            Assert.IsTrue(atlas.HasPoints);
            var q = atlas.PointAt(new Vector2(0.25f, 0.25f));
            Assert.IsTrue(q.HasValue);
            Assert.AreEqual(0.5f, q.Value.x, 0.07f); Assert.AreEqual(0.5f, q.Value.y, 0.07f);
            Assert.IsNull(atlas.PointAt(new Vector2(0.95f, 0.95f)));
            Assert.IsNull(new BodyNormalAtlas(uv, n, new[] { 0, 1, 2 }, 16).PointAt(new Vector2(0.4f, 0.1f)), "bez położeń");
        }
    }
}
