using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>
    /// Wariant „rozwarcie” rozpiętego okrycia (generator: maska_ciala.warianty.rozwarcie): kiedy się włącza i jak dopasowanie
    /// liczy się na siatce z kluczami kształtu.
    /// </summary>
    public class LayerVariantsTests
    {
        private Texture2D _map;

        [SetUp] public void SetUp() => _map = new Texture2D(1, 1);
        [TearDown] public void TearDown() => Object.DestroyImmediate(_map);

        private WearableLayerData WithOpen() => new WearableLayerData
        {
            HeightMap = _map,
            Open = new WearableLayerVariant { HeightMap = _map, BodyMask = _map },
        };

        [Test]
        public void OpensOnlyOverArmorOrGear()
        {
            var data = WithOpen();
            Assert.IsFalse(LayerVariants.UseOpen(data, new float[0]), "sama kurtka");
            Assert.IsFalse(LayerVariants.UseOpen(data, new[] { 1.5f, 3f }), "koszula i kurtka pod spodem");
            Assert.IsTrue(LayerVariants.UseOpen(data, new[] { 1.5f, 4.5f }), "oporządzenie pod spodem");
            Assert.IsTrue(LayerVariants.UseOpen(data, new[] { 4f }), "pancerz pod spodem");
            Assert.IsFalse(LayerVariants.UseOpen(data, new[] { 5f }), "inne okrycie pod spodem to nie szpej");
        }

        [Test]
        public void OverlapConformsOnlyGear()
        {
            Assert.IsFalse(LayerVariants.Conforms(1.5f, false), "koszula");
            Assert.IsFalse(LayerVariants.Conforms(3f, false), "kurtka");
            Assert.IsTrue(LayerVariants.Conforms(4f, false), "pancerz");
            Assert.IsTrue(LayerVariants.Conforms(4.5f, false), "oporządzenie");
            Assert.IsFalse(LayerVariants.Conforms(5f, false), "okrycie");
            Assert.IsTrue(LayerVariants.Conforms(1.5f, true), "plecak");
        }

        [Test]
        public void NoVariantNoOpening()
        {
            var data = new WearableLayerData { HeightMap = _map };
            Assert.IsFalse(LayerVariants.UseOpen(data, new[] { 4.5f }));
            Assert.IsFalse(LayerVariants.UseOpen(null, new[] { 4.5f }));
        }

        [Test]
        public void OpenStateUsesVariantMaps()
        {
            var open = new Texture2D(1, 1);
            try
            {
                var data = new WearableLayerData { HeightMap = _map, BodyMask = _map, Open = new WearableLayerVariant { HeightMap = open, BodyMask = open } };
                Assert.AreSame(open, LayerVariants.Maps(data, true).Height);
                Assert.AreSame(open, LayerVariants.Maps(data, true).Mask);
                Assert.AreSame(_map, LayerVariants.Maps(data, false).Height);
                data.Open = new WearableLayerVariant();
                Assert.AreSame(_map, LayerVariants.Maps(data, true).Height, "bez wariantu zwykłe mapy");
            }
            finally { Object.DestroyImmediate(open); }
        }

        [Test]
        public void FitOnPosedShapeWritesDifferenceToMesh()
        {
            var v = new[] { Vector3.zero, Vector3.right };
            var deltas = new[] { new[] { new Vector3(0f, 0.1f, 0f), Vector3.zero }, new[] { Vector3.forward, Vector3.forward } };
            var posed = LayerVariants.Posed(v, deltas, new[] { 1f, 0f });
            Assert.AreEqual(new Vector3(0f, 0.1f, 0f), posed[0]);
            Assert.AreEqual(Vector3.right, posed[1]);
            // Dopasowanie wypycha o 2 cm w Z; po dodaniu kluczy przez GPU ma wyjść dokładnie to.
            var fitted = new[] { posed[0] + new Vector3(0f, 0f, 0.02f), posed[1] };
            var mesh = LayerVariants.Unposed(v, posed, fitted);
            var shown = LayerVariants.Posed(mesh, deltas, new[] { 1f, 0f });
            Assert.That(Vector3.Distance(shown[0], fitted[0]), Is.LessThan(1e-6f));
            Assert.That(Vector3.Distance(shown[1], fitted[1]), Is.LessThan(1e-6f));
            Assert.AreSame(v, LayerVariants.Unposed(v, posed, null), "nic nie przesunięte: siatka bez zmian");
        }
    }
}
