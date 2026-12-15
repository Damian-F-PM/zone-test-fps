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
    }
}
