using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Lustro przy szafie: opisy kieszeni z danych, menu kołowe ubrań, rozkład etykiet przy odbiciu.</summary>
    public class MirrorTests
    {
        private ItemCatalog _c;

        [SetUp]
        public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private PocketSpec PocketOf(string item, string id)
        {
            var def = _c.Get<WearableDefinition>(item);
            return def.BuiltInPockets().Concat(def.AttachPoints).First(p => p.Id == id);
        }

        private string Describe(PocketSpec spec) => PocketDescriptions.Describe(spec, _c.Items, _c.Tags.LabelOf);

        [Test]
        public void SizeName_FromGrid()
        {
            Assert.AreEqual("mała", PocketDescriptions.SizeName(new Vector2Int(1, 1)));
            Assert.AreEqual("średnia", PocketDescriptions.SizeName(new Vector2Int(2, 1)));
            Assert.AreEqual("duża", PocketDescriptions.SizeName(new Vector2Int(2, 2)));
            Assert.AreEqual("duża", PocketDescriptions.SizeName(new Vector2Int(2, 3)));
            Assert.AreEqual("bardzo duża", PocketDescriptions.SizeName(new Vector2Int(4, 3)));
        }

        [Test]
        public void TagLabels_InheritFromParent()
        {
            Assert.AreEqual("magazynek", _c.Tags.LabelOf("Magazine"));
            Assert.AreEqual("leki i opatrunki", _c.Tags.LabelOf("Consumable.Medical.Bandage"));
            Assert.IsNull(_c.Tags.LabelOf("Nieznany.Tag"));
            Assert.IsNull(_c.Tags.LabelOf(null));
        }

        [Test]
        public void Describe_PantsHipPocket_NameSizeAndContents()
        {
            var text = Describe(PocketOf("pants_cargo", "hip_left"));
            StringAssert.StartsWith("Kieszeń biodrowa lewa: średnia (2×1) – ", text);
            StringAssert.DoesNotContain("tylko", text);
            StringAssert.DoesNotContain("nic z katalogu", text);
            // Treść wynika z danych: każda wymieniona nazwa to rzecz z katalogu, która rzeczywiście się mieści.
            var fits = PocketDescriptions.Fits(PocketOf("pants_cargo", "hip_left"), _c.Items, _c.Tags.LabelOf);
            Assert.That(fits.Count, Is.InRange(1, 4));
            foreach (var f in fits) StringAssert.Contains(f, text);
        }

        [Test]
        public void Describe_FilteredPocket_SaysOnly()
        {
            var text = Describe(PocketOf("pants_cargo", InventoryLines.IfakPocketId));
            StringAssert.Contains("duża (2×2)", text);
            StringAssert.EndsWith("tylko leki i opatrunki", text);
        }

        [Test]
        public void Describe_AttachPoint_KindAndOneItem()
        {
            var text = Describe(PocketOf("plate_carrier", "carabiner"));
            StringAssert.StartsWith("Karabińczyk: ", text);
            StringAssert.Contains("jedna rzecz", text);
            StringAssert.Contains("rękawice", text);
            StringAssert.DoesNotContain("łom", text); // łom tylko w troki
        }

        [Test]
        public void Describe_ChangesWithData()
        {
            // Opis nie jest wpisany w widok: inne nazwy tagów i pusty katalog zmieniają tekst.
            var spec = PocketOf("pants_cargo", InventoryLines.IfakPocketId);
            Assert.AreEqual("Cargo lewe udo (IFAK): duża (2×2) – tylko nic z katalogu", PocketDescriptions.Describe(spec, new ItemDefinition[0], _c.Tags.LabelOf));
            var custom = PocketDescriptions.Describe(spec, _c.Items, t => TagPath.IsUnder(t, "Consumable.Medical") ? "medykamenty" : null);
            StringAssert.EndsWith("tylko medykamenty", custom);
        }

        [Test]
        public void Fits_SkipsWearablesAndLimits()
        {
            var big = new PocketSpec("big", "Duża", 6, 6);
            var fits = PocketDescriptions.Fits(big, _c.Items, _c.Tags.LabelOf, 3);
            Assert.AreEqual(3, fits.Count);
            Assert.AreEqual(fits.Count, fits.Distinct().Count());
            var all = PocketDescriptions.Fits(big, _c.Items, _c.Tags.LabelOf, 100);
            Assert.IsFalse(all.Any(f => f.Contains("spodnie") || f.Contains("kamizelka") || f.Contains("ładownica")));
        }

        [Test]
        public void WardrobeMenu_CategoriesAndVariants()
        {
            var wardrobe = _c.Items.OfType<WearableDefinition>().ToList();
            var cats = WardrobeMenu.Categories(wardrobe);
            CollectionAssert.IsSubsetOf(new[] { "Spodnie", "Góra", "Kurtka" }, cats);
            Assert.AreEqual(cats.Count, cats.Distinct().Count());

            var pants = _c.Get<ClothingDefinition>("pants_cargo").CreateItem();
            var variants = WardrobeMenu.Variants("Spodnie", wardrobe, new[] { pants });
            Assert.AreEqual(3, variants.Count); // bojówki (założone), ogrodniczki, zdjęcie bojówek
            var worn = variants.First(v => v.Wear != null && v.Wear.Id == "pants_cargo");
            Assert.IsTrue(worn.IsWorn);
            StringAssert.StartsWith("● ", worn.Label);
            Assert.IsFalse(variants.First(v => v.Wear != null && v.Wear.Id == "overalls").IsWorn);
            var off = variants.Single(v => v.TakeOff != null);
            Assert.AreSame(pants, off.TakeOff);
            Assert.AreEqual("Zdejmij: Spodnie bojówki", off.Label);

            Assert.AreEqual(1, WardrobeMenu.Variants("Kurtka", wardrobe, new[] { pants }).Count);
        }

        [Test]
        public void MirrorLabels_SidesOrderAndNoOverlap()
        {
            var screen = new Vector2(1280, 720);
            var targets = new List<Vector2> { new Vector2(500, 300), new Vector2(520, 310), new Vector2(510, 305), new Vector2(800, 200), new Vector2(700, 700) };
            var labels = MirrorLabels.Layout(targets, screen, 300, 40, 20);
            Assert.AreEqual(targets.Count, labels.Count);
            for (int i = 0; i < labels.Count; i++)
            {
                Assert.AreEqual(i, labels[i].Index);
                var b = labels[i].Box;
                Assert.AreEqual(targets[i].x < 640 ? 20f : 1280f - 20f - 300f, b.x);
                Assert.GreaterOrEqual(b.y, 20f);
                Assert.LessOrEqual(b.yMax, 700f + 0.01f);
                for (int j = 0; j < i; j++) Assert.IsFalse(b.Overlaps(labels[j].Box), $"{i} nachodzi na {j}");
            }
            // W kolumnie kolejność jak wysokość punktów.
            Assert.Less(labels[0].Box.y, labels[2].Box.y);
            Assert.Less(labels[2].Box.y, labels[1].Box.y);
            // Strzałka wychodzi z brzegu bliżej celu.
            Assert.AreEqual(labels[0].Box.xMax, labels[0].Anchor.x);
            Assert.AreEqual(labels[3].Box.x, labels[3].Anchor.x);
        }

        [Test]
        public void MirrorLabels_OverflowStaysOnScreen()
        {
            var screen = new Vector2(800, 300);
            var targets = Enumerable.Range(0, 6).Select(i => new Vector2(100, 280 + i)).ToList();
            var labels = MirrorLabels.Layout(targets, screen, 200, 40, 10);
            foreach (var l in labels)
            {
                Assert.GreaterOrEqual(l.Box.y, 10f);
            }
            Assert.AreEqual(6, labels.Count);
        }
    }
}
