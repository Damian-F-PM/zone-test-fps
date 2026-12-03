using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;

namespace Strefa.Tests
{
    /// <summary>Warstwy w komorze (ostatnio włożone na wierzchu), kolejność od wejścia, organizery z zawartością.</summary>
    public class PocketLayersTests
    {
        private ItemCatalog _c;
        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        private static Pocket Compartment() => new Pocket(new PocketSpec("main", "Komora główna", 4, 4)
            .WithEntry("top", "z góry", EntrySide.Top).WithEntry("bottom", "dolny zamek", EntrySide.Bottom).WithEntry("side", "boczny zamek", EntrySide.Side));

        private static string[] Ids(IEnumerable<ItemInstance> items) => items.Select(i => i.Definition.Id).ToArray();

        [Test]
        public void Layers_LastInsertedOnTop()
        {
            var p = Compartment();
            foreach (var id in new[] { "food_can", "lighter", "notes" }) Assert.IsTrue(p.TryAdd(New(id)));
            CollectionAssert.AreEqual(new[] { "food_can", "lighter", "notes" }, Ids(p.ItemsByLayer()), "od spodu: pierwszy włożony");
            CollectionAssert.AreEqual(new[] { "notes", "lighter", "food_can" }, Ids(PocketLayers.Order(p, EntrySide.Top)), "z góry: wierzch pierwszy");
            CollectionAssert.AreEqual(new[] { "food_can", "lighter", "notes" }, Ids(PocketLayers.Order(p, EntrySide.Bottom)), "z dołu: spód pierwszy");
        }

        [Test]
        public void Remove_DropsLayer_NewItemGoesOnTop()
        {
            var p = Compartment();
            var can = New("food_can"); var lighter = New("lighter"); var notes = New("notes");
            p.TryAdd(can); p.TryAdd(lighter); p.TryAdd(notes);
            Assert.IsTrue(p.Remove(can));
            p.TryAdd(can);
            CollectionAssert.AreEqual(new[] { "food_can", "notes", "lighter" }, Ids(PocketLayers.Order(p, EntrySide.Top)), "wyjęte i włożone z powrotem ląduje na wierzchu");
        }

        [Test]
        public void SideEntry_StartsFromMiddle()
        {
            var order = PocketLayers.Order(new[] { 0, 1, 2, 3, 4 }, EntrySide.Side);
            CollectionAssert.AreEqual(new[] { 2, 3, 1, 4, 0 }, order);
            CollectionAssert.AreEqual(new[] { 1, 2, 0, 3 }, PocketLayers.Order(new[] { 0, 1, 2, 3 }, EntrySide.Front));
            CollectionAssert.IsEmpty(PocketLayers.Order(new int[0], EntrySide.Side));
        }

        [Test]
        public void Entries_DefaultTop_TitleOnlyWithSeveral()
        {
            var plain = new PocketSpec("p", "Kieszeń", 1, 1);
            Assert.AreEqual(1, PocketLayers.EntriesOf(plain).Count);
            Assert.AreEqual(EntrySide.Top, PocketLayers.EntriesOf(plain)[0].Side);
            Assert.AreEqual("Kieszeń", PocketLayers.Title(plain, null));
            var spec = Compartment().Spec;
            Assert.AreEqual("Komora główna – dolny zamek", PocketLayers.Title(spec, spec.Entries[1]));
        }

        [Test]
        public void Backpacks_HaveSeveralEntriesIntoMainCompartment()
        {
            foreach (var id in ItemCatalogBuilder.ModelBackpackIds.Append("backpack_small"))
            {
                var main = _c.Get<BackpackDefinition>(id).Compartments.First(p => p.Id == "main");
                Assert.GreaterOrEqual(main.Entries.Count, 2, id);
                Assert.AreEqual(main.Entries.Count, main.Entries.Select(e => e.Id).Distinct().Count(), id);
            }
            var sides = ItemCatalogBuilder.ModelBackpackIds.Select(id => string.Join(",", _c.Get<BackpackDefinition>(id).Compartments.First(p => p.Id == "main").Entries.Select(e => e.Side)));
            Assert.Greater(sides.Distinct().Count(), 1, "plecaki różnią się wejściami");
        }

        [Test]
        public void Organizer_CreatedWithContents_InOwnPockets()
        {
            var medkit = New("organizer_medkit");
            Assert.IsTrue(OrganizerDefinition.Is(medkit));
            var pockets = InventoryQuery.PocketsOf(medkit).ToList();
            CollectionAssert.AreEquivalent(new[] { "bandage", "painkillers", "gauze", "antiseptic" }, Ids(CombinedPockets.Items(pockets).Select(s => s.Item)));
            Assert.IsFalse(pockets[0].CanAdd(New("lighter")), "apteczka przyjmuje tylko leki i opatrunki");

            var pouch = New("organizer_pouch");
            var slots = CombinedPockets.Items(InventoryQuery.PocketsOf(pouch));
            CollectionAssert.AreEquivalent(new[] { "lighter", "matches" }, Ids(slots.Select(s => s.Item)));
            Assert.AreEqual(2, slots.Select(s => s.Pocket).Distinct().Count(), "każda rzecz we własnej przegródce");
        }

        [Test]
        public void Organizer_InCompartment_IsOnePosition_ContentsReachable()
        {
            var p = Compartment();
            var medkit = New("organizer_medkit");
            p.TryAdd(New("food_can"));
            p.TryAdd(medkit);
            var top = PocketLayers.Order(p, EntrySide.Top);
            Assert.AreEqual(2, top.Count, "organizer to jedna pozycja na pierścieniu komory");
            Assert.AreSame(medkit, top[0], "włożony ostatni, więc z góry pierwszy");
            // Zagnieżdżony pierścień: wyjęcie z przegródki organizera.
            var slot = CombinedPockets.Items(InventoryQuery.PocketsOf(medkit)).First(s => s.Item.Definition.Id == "bandage");
            Assert.IsTrue(slot.Pocket.Remove(slot.Item));
            Assert.AreEqual(3, CombinedPockets.Items(InventoryQuery.PocketsOf(medkit)).Count);
            Assert.IsTrue(p.Contains(medkit));
        }

        [Test]
        public void Loadout_BackpackCarriesOrganizers()
        {
            var items = _c.Loadout.CreateItems();
            var pack = items.First(i => i.Definition is BackpackDefinition);
            var inside = InventoryQuery.PocketsOf(pack).SelectMany(p => p.Items).ToList();
            Assert.IsTrue(inside.Any(i => i.Definition.Id == "organizer_medkit"));
            Assert.IsTrue(inside.Any(i => i.Definition.Id == "organizer_pouch"));
        }
    }
}
