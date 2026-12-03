using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Nakrycia głowy i twarzy (sloty, kolizje), okrycia wierzchnie: zasłaniają ładownice (nie blokują), izolują, kreskowanie na schemacie.</summary>
    public class HeadwearOvercoatTests
    {
        private ItemCatalog _c;
        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        [Test]
        public void HeadAndFace_LayersCombineRealistically()
        {
            var w = new WornSet();
            Assert.IsTrue(w.TryWear(New("balaclava")), "kominiarka");
            Assert.IsTrue(w.TryWear(New("helmet")), "hełm na kominiarkę");
            Assert.IsFalse(w.CanWear(New("cap")), "czapka z daszkiem nie pod hełm");
            Assert.IsTrue(w.TryWear(New("goggles")), "gogle");
            Assert.IsTrue(w.TryWear(New("dust_mask")), "maska przeciwpyłowa");
            Assert.IsTrue(w.TryWear(New("bandana")), "chusta na maskę");
            Assert.IsFalse(w.CanWear(New("balaclava")), "druga kominiarka koliduje");

            foreach (var id in new[] { "cap", "beanie", "balaclava", "helmet", "bandana", "dust_mask", "goggles" })
            {
                var def = _c.Get<ClothingDefinition>(id);
                Assert.Greater(def.Parts.Count, 0, $"{id}: bryły placeholdera");
                Assert.IsTrue(def.Parts.All(p => p.OnHead), $"{id}: na głowie (z oczu niewidoczne, w lustrze widać)");
                Assert.IsTrue(def.Category == "Głowa" || def.Category == "Twarz", id);
            }
            var categories = WardrobeMenu.Categories(_c.Items.OfType<WearableDefinition>());
            CollectionAssert.IsSubsetOf(new[] { "Głowa", "Twarz", "Okrycie" }, categories, "kategorie w lustrze");
        }

        [Test]
        public void Overcoat_OverGear_VeilsPouchesWithoutBlocking()
        {
            var w = new WornSet();
            var rig = New("chest_rig");
            Assert.IsTrue(w.TryWear(New("jacket")));
            Assert.IsTrue(w.TryWear(rig));
            Assert.IsTrue(w.TryWear(New("backpack_assault")), "plecak pod okryciem nie koliduje");
            int before = w.Pockets().Count();
            var cape = New("poncho_cape");
            Assert.IsTrue(w.TryWear(cape), "płaszcz na oporządzenie i kurtkę");
            Assert.AreEqual(before, w.Pockets().Count(), "zasłonięte, nie zablokowane: te same kieszenie pod ręką");
            var rigPockets = InventoryQuery.PocketsOf(rig).Where(p => !p.Spec.IsAttachPoint).ToList();
            Assert.IsTrue(rigPockets.All(p => w.VeiledBy(p) == cape), "płaszcz zasłania wszystkie ładownice rigu");
            Assert.IsFalse(w.CanWear(New("jacket_open")), "dwa okrycia naraz nie");

            w.Remove(cape);
            Assert.IsTrue(rigPockets.All(p => !w.IsVeiled(p)), "bez okrycia odsłonięte");
            var open = New("jacket_open");
            Assert.IsTrue(w.TryWear(open));
            var byId = rigPockets.ToDictionary(p => p.Spec.Id);
            Assert.IsTrue(w.IsVeiled(byId["mag_1"]) && w.IsVeiled(byId["mag_3"]), "rozpięta kurtka zasłania boki");
            Assert.IsFalse(w.IsVeiled(byId["mag_2"]), "środek klatki odkryty");
        }

        [Test]
        public void Overcoat_Insulates()
        {
            var w = new WornSet();
            w.TryWear(New("shirt"));
            float shirt = w.ZoneTotals(BodyZone.Chest).Get(_c.Insulation);
            w.TryWear(New("poncho_cape"));
            Assert.AreEqual(shirt + 3f, w.ZoneTotals(BodyZone.Chest).Get(_c.Insulation), 1e-4f, "płaszcz z pałatki: +3 izolacji na klatce");
            Assert.Greater(w.ZoneTotals(BodyZone.Back).Get(_c.Insulation), 0f);
        }

        [Test]
        public void Veiled_StepFactorAndSchematicFlag()
        {
            Assert.AreEqual(3f, WornSet.VeiledStepFactor);
            var m = BodySchematic.Layout(new[] { new SchematicPocket(0, 2, "Ładownica 1", new Vector3(-0.1f, 1.3f, 0.2f), new[] { "STANAG" }, veiled: true) }, 1.8f);
            Assert.IsTrue(m[0].Pocket.Veiled);
        }
    }
}
