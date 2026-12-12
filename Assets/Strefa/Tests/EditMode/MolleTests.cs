using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    public class MolleTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();
        [TearDown] public void TearDown() { foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a); }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private PouchDefinition P(string id) => _c.Get<PouchDefinition>(id);
        private ItemInstance Carrier() => New("plate_carrier");
        private PouchDefinition Resolve(string id) => P(id);

        [Test]
        public void Address_RoundTrip()
        {
            var a = MountAddress.Parse("front@2,1");
            Assert.AreEqual(MountKind.Molle, a.Kind);
            Assert.AreEqual("front", a.Point);
            Assert.AreEqual(new Vector2Int(2, 1), a.Cell);
            Assert.AreEqual("front@2,1", a.ToString());
            Assert.AreEqual(MountKind.Slot, MountAddress.Parse("front_1").Kind, "Dawny slot dyskretny");
            Assert.AreEqual("side_left@0,0", MountAddress.Molle("side_left", 0, 0).ToString());
        }

        [Test]
        public void Grids_PlateCarrierAndMolleBackpacks()
        {
            Assert.AreEqual(3, Molle.GridsOf(Carrier()).Count);
            Assert.IsNotNull(New("backpack_assault").GetState<MountState>(), "Plecak z MOLLE ma stan mocowań");
            Assert.IsNotNull(New("backpack_zipperfox40").GetState<MountState>());
            Assert.IsNull(New("backpack_bundeswehr").GetState<MountState>(), "Plecak bez MOLLE");
            Assert.AreEqual(new Vector2Int(2, 2), Molle.Footprint(P("pouch_ifak")));
            Assert.AreEqual(new Vector2Int(2, 1), Molle.Footprint(P("pouch_mag_double")));
        }

        [Test]
        public void Place_Bounds()
        {
            var c = Carrier();
            Assert.IsFalse(Molle.CanPlace(c, P("pouch_mag_double"), "front", new Vector2Int(5, 0), out string reason), "6 kolumn: podwójna od 5 wystaje");
            StringAssert.Contains("poza panelem", reason);
            Assert.IsFalse(Molle.CanPlace(c, P("pouch_ifak"), "front", new Vector2Int(0, 3), out _), "IFAK 2 rzędy od ostatniego (4.) rzędu");
            Assert.IsFalse(Molle.CanPlace(c, P("pouch_small"), "front", new Vector2Int(-1, 0), out _));
            Assert.IsFalse(Molle.CanPlace(c, P("pouch_small"), "back", Vector2Int.zero, out reason), "Brak panelu");
            Assert.IsTrue(Molle.TryPlace(c, P("pouch_mag_double").CreateItem(), "front", new Vector2Int(4, 0)));
            Assert.IsTrue(Molle.TryPlace(c, P("pouch_ifak").CreateItem(), "front", new Vector2Int(0, 1)));
        }

        [Test]
        public void Place_CollisionsAndMultiColumn()
        {
            var c = Carrier();
            var dbl = P("pouch_mag_double").CreateItem();
            Assert.IsTrue(Molle.TryPlace(c, dbl, "front", new Vector2Int(1, 0)));
            Assert.IsFalse(Molle.CanPlace(c, P("pouch_small"), "front", new Vector2Int(2, 0), out string reason), "Druga kolumna podwójnej zajęta");
            StringAssert.Contains("koliduje", reason);
            Assert.IsFalse(Molle.TryPlace(c, P("pouch_ifak").CreateItem(), "front", new Vector2Int(0, 0)), "IFAK nachodzi na podwójną");
            Assert.IsTrue(Molle.TryPlace(c, P("pouch_small").CreateItem(), "front", new Vector2Int(0, 0)), "Sąsiednia kolumna wolna");
            Assert.IsTrue(Molle.TryPlace(c, P("pouch_small").CreateItem(), "front", new Vector2Int(1, 1)), "Rząd niżej wolny");
            Assert.IsTrue(Molle.TryPlace(c, P("pouch_small").CreateItem(), "side_left", new Vector2Int(0, 0)), "Inny panel niezależny");
            Assert.AreSame(dbl, Molle.At(c, "front", new Vector2Int(2, 0)));
            Assert.IsNull(Molle.At(c, "front", new Vector2Int(3, 0)));
            Assert.IsFalse(Molle.TryPlace(c, dbl, "front", new Vector2Int(3, 2)), "Ta sama ładownica drugi raz");
            Assert.AreEqual(4, c.GetState<MountState>().All.Count);
            Assert.AreEqual(4, InventoryQuery.PocketsOf(c).Count(p => !p.Spec.IsAttachPoint), "Każda ładownica dodaje kieszeń");
        }

        [Test]
        public void Remove_And_Move_KeepContents()
        {
            var c = Carrier();
            var dbl = P("pouch_mag_double").CreateItem();
            Molle.TryPlace(c, dbl, "front", new Vector2Int(0, 0));
            InventoryQuery.TryStore(c, New("mag_stanag30"));
            Assert.IsTrue(Molle.TryMove(c, dbl, "front", new Vector2Int(1, 0)), "Przesunięcie nachodzące tylko na siebie");
            Assert.IsTrue(Molle.TryFind(c, dbl, out var a));
            Assert.AreEqual("front@1,0", a.ToString());
            Assert.IsTrue(Molle.TryMove(c, dbl, "side_right", new Vector2Int(0, 1)), "Na inny panel");
            Assert.AreEqual(1, InventoryQuery.PocketsOf(dbl).Single().ItemCount, "Zawartość jedzie z ładownicą");
            Assert.IsTrue(Molle.Remove(c, dbl));
            Assert.IsFalse(Molle.Remove(c, dbl));
            Assert.AreEqual(0, InventoryQuery.PocketsOf(c).Count(p => !p.Spec.IsAttachPoint));
            Assert.AreEqual(1, InventoryQuery.PocketsOf(dbl).Single().ItemCount, "Zdjęta ładownica zabiera zawartość");
        }

        [Test]
        public void Loadout_UsesMolleAddresses()
        {
            var carrier = _c.Loadout.CreateItems().Single(i => i.Definition.Id == "plate_carrier");
            var placed = Molle.Placed(carrier).Select(p => p.address.ToString()).OrderBy(s => s).ToArray();
            CollectionAssert.AreEqual(new[] { "front@0,0", "front@2,0", "front@4,0", "side_left@0,0", "side_right@0,0" }, placed);
        }

        [Test]
        public void Placements_PositionFromGrid()
        {
            var c = Carrier();
            Molle.TryPlace(c, P("pouch_small").CreateItem(), "front", new Vector2Int(0, 0));
            Molle.TryPlace(c, P("pouch_small").CreateItem(), "front", new Vector2Int(5, 2));
            var ps = Molle.Placements(c).ToList();
            var first = ps.Single(p => p.Address.Column == 0);
            var last = ps.Single(p => p.Address.Column == 5);
            Assert.Greater(first.Center.x, last.Center.x, "Z zewnątrz kolumna 0 jest po prawej noszącego (+X)");
            Assert.Greater(first.Center.y, last.Center.y, "Rząd 0 na górze");
            Assert.Greater(first.Normal.z, 0.9f, "Przód kamizelki na zewnątrz (+Z)");
            Assert.AreEqual(BodyZone.Chest, first.Zone);

            var pack = New("backpack_assault");
            Molle.TryPlace(pack, P("pouch_small").CreateItem(), "front", Vector2Int.zero);
            var bp = Molle.Placements(pack).Single();
            Assert.Less(bp.Normal.z, -0.9f, "Panel plecaka zwrócony do tyłu (−Z)");
            Assert.Less(bp.Center.x, 0f, "Od tyłu kolumna 0 jest po lewej noszącego");
        }

        [Test]
        public void WornBackpackPouches_RequireRemoval()
        {
            var worn = new WornSet();
            var pack = New("backpack_assault");
            Molle.TryPlace(pack, P("pouch_small").CreateItem(), "front", Vector2Int.zero);
            worn.TryWear(pack);
            Assert.AreEqual(0, worn.Pockets().Count(), "Ładownica na plecaku na plecach nie jest pod ręką");
            Assert.AreEqual(7, worn.Pockets(true).Count(), "2 komory + ładownica + karabińczyk, troki i 2 kieszenie na butelkę po zdjęciu");
            var carrier = Carrier();
            Molle.TryPlace(carrier, P("pouch_small").CreateItem(), "front", Vector2Int.zero);
            worn.TryWear(carrier);
            Assert.AreEqual(1, worn.Pockets().Count(x => !x.pocket.Spec.IsAttachPoint), "Ładownica na kamizelce pod ręką");
        }

        [Test]
        public void Preset_CaptureAndApply()
        {
            var src = Carrier();
            Molle.TryPlace(src, P("pouch_mag_double").CreateItem(), "front", new Vector2Int(0, 0));
            Molle.TryPlace(src, P("pouch_ifak").CreateItem(), "front", new Vector2Int(2, 1));
            Molle.TryPlace(src, P("pouch_grenade").CreateItem(), "side_left", new Vector2Int(1, 2));
            var preset = MollePreset.Capture("Szturm", src);
            Assert.AreEqual("plate_carrier", preset.WearableId);
            Assert.AreEqual(3, preset.Count);

            var fresh = preset.Create(_c.Get<WearableDefinition>("plate_carrier"), Resolve);
            Assert.AreEqual(3, Molle.Placed(fresh).Count());
            Assert.AreEqual("pouch_ifak", Molle.At(fresh, "front", new Vector2Int(3, 2)).Definition.Id);
            Assert.AreEqual(0, InventoryQuery.CarriedItems(fresh).Count(i => i.Definition.Id == "mag_stanag30"), "Ładownice z presetu puste");

            // Na istniejącym egzemplarzu: pasująca ładownica zostaje z zawartością, reszta zdjęta.
            var target = Carrier();
            var keep = P("pouch_mag_double").CreateItem();
            Molle.TryPlace(target, keep, "side_right", Vector2Int.zero);
            InventoryQuery.TryStore(target, New("mag_stanag30"));
            var extra = P("pouch_small").CreateItem();
            Molle.TryPlace(target, extra, "front", new Vector2Int(5, 0));
            var left = new List<ItemInstance>();
            Assert.AreEqual(3, preset.ApplyTo(target, Resolve, left));
            Assert.AreSame(keep, Molle.At(target, "front", new Vector2Int(1, 0)), "Ten sam egzemplarz na nowym miejscu");
            Assert.AreEqual(1, InventoryQuery.PocketsOf(keep).Single().ItemCount);
            CollectionAssert.AreEqual(new[] { extra }, left);
        }

        [Test]
        public void Library_JsonAndNames()
        {
            var lib = new MollePresetLibrary();
            Assert.AreEqual("Układ 1", lib.NextName("plate_carrier", "Układ"));
            var src = Carrier();
            Molle.TryPlace(src, P("pouch_small").CreateItem(), "front", Vector2Int.zero);
            lib.Add(MollePreset.Capture("Układ 1", src));
            Assert.AreEqual("Układ 2", lib.NextName("plate_carrier", "Układ"));
            Assert.AreEqual("Układ 1", lib.NextName("backpack_assault", "Układ"), "Nazwy osobno per element");
            lib.Add(MollePreset.Capture("Układ 1", Carrier()));
            Assert.AreEqual(1, lib.Presets.Count, "Ta sama nazwa zastępuje");
            Assert.AreEqual(0, lib.Presets[0].Count);

            lib.Add(MollePreset.Capture("Lekki", src));
            var copy = MollePresetLibrary.FromJson(lib.ToJson());
            Assert.AreEqual(2, copy.Presets.Count);
            var light = copy.For("plate_carrier").Single(p => p.Name == "Lekki");
            Assert.AreEqual("front@0,0", light.Placements[0].Address);
            Assert.AreEqual("pouch_small", light.Placements[0].PouchId);
            Assert.AreEqual(0, MollePresetLibrary.FromJson("").Presets.Count);
        }

        [Test]
        public void Editor_DragDropRejectRemove()
        {
            var palette = new[] { P("pouch_mag_double"), P("pouch_ifak"), P("pouch_small") };
            var gear = Carrier();
            var e = new MolleEditor(gear, palette);
            int changes = 0;
            e.Changed += () => changes++;

            Assert.IsTrue(e.BeginFromPalette(0));
            Assert.AreEqual(Vector2Int.zero, e.Grab, "Podwójna 2×1: chwyt za lewą komórkę");
            Assert.IsTrue(e.CanDrop("front", new Vector2Int(0, 0), out _));
            Assert.IsFalse(e.CanDrop("front", new Vector2Int(5, 0), out _), "Podgląd czerwony: wystaje");
            Assert.AreEqual(MolleDrop.Placed, e.Drop("front", new Vector2Int(0, 0)));
            var dbl = Molle.At(gear, "front", Vector2Int.zero);
            Assert.IsNotNull(dbl);

            e.BeginFromPalette(1); // IFAK 2×2 nachodzi na podwójną
            Assert.AreEqual(MolleDrop.Rejected, e.Drop("front", new Vector2Int(1, 0)));
            StringAssert.Contains("koliduje", e.Message);
            Assert.AreEqual(1, Molle.Placed(gear).Count());

            Assert.IsTrue(e.BeginFromGrid("front", new Vector2Int(1, 0)), "Chwyt za drugą kolumnę podwójnej");
            Assert.AreEqual(new Vector2Int(1, 0), e.Grab);
            Assert.AreEqual(MolleDrop.Moved, e.Drop("front", new Vector2Int(4, 2)), "Druga kolumna pod kursorem: róg w 3,2");
            Assert.IsTrue(Molle.TryFind(gear, dbl, out var a));
            Assert.AreEqual("front@3,2", a.ToString());

            e.BeginFromGrid("front", new Vector2Int(3, 2));
            Assert.AreEqual(MolleDrop.Rejected, e.Drop("front", new Vector2Int(5, 2)), "Nie pasuje: zostaje na starym miejscu");
            Assert.AreSame(dbl, Molle.At(gear, "front", new Vector2Int(3, 2)));

            e.BeginFromGrid("front", new Vector2Int(3, 2));
            Assert.AreEqual(MolleDrop.Removed, e.Drop(null, default), "Poza siatkę: zdjęta");
            Assert.AreEqual(0, Molle.Placed(gear).Count());
            CollectionAssert.Contains(e.Removed, dbl);

            e.BeginFromPalette(2);
            Assert.AreEqual(MolleDrop.Cancelled, e.Drop(null, default), "Z palety poza siatkę: nic");
            e.BeginFromPalette(2);
            e.Drop("side_left", new Vector2Int(1, 1));
            Assert.IsFalse(e.RemoveAt("side_left", new Vector2Int(0, 0)), "PPM na wolnej komórce");
            Assert.IsTrue(e.RemoveAt("side_left", new Vector2Int(1, 1)), "PPM zdejmuje");
            Assert.AreEqual(5, changes, "Zmiany: przypięcie, przesunięcie, zdjęcie, przypięcie, PPM");
        }

        [Test]
        public void Layout_HitTestMapsCellsTilesButtons()
        {
            var grids = Molle.GridsOf(Carrier());
            var l = MolleBenchLayout.Compute(new Vector2(1920, 1080), grids, 8, 3);
            Assert.AreEqual(3, l.Panels.Count);
            Assert.AreEqual(8, l.Tiles.Count);
            Assert.LessOrEqual(l.Cell, MolleBenchLayout.MaxCell);
            Assert.GreaterOrEqual(l.Cell, 32f, "Czytelne komórki w Full HD");
            foreach (var g in grids)
                for (int c = 0; c < g.Columns; c++)
                    for (int r = 0; r < g.Rows; r++)
                    {
                        var hit = l.HitTest(l.CellCenter(g.Id, new Vector2Int(c, r)));
                        Assert.AreEqual(MolleHitKind.Cell, hit.Kind);
                        Assert.AreEqual(g.Id, hit.Panel);
                        Assert.AreEqual(new Vector2Int(c, r), hit.Cell);
                    }
            Assert.AreEqual(MolleHitKind.Palette, l.HitTest(l.Tiles[5].center).Kind);
            Assert.AreEqual(5, l.HitTest(l.Tiles[5].center).Index);
            Assert.AreEqual(MolleHitKind.Save, l.HitTest(l.SaveButton.center).Kind);
            Assert.AreEqual(MolleHitKind.Take, l.HitTest(l.TakeButton.center).Kind);
            Assert.AreEqual(MolleHitKind.Exit, l.HitTest(l.ExitButton.center).Kind);
            Assert.AreEqual(MolleHitKind.Preset, l.HitTest(l.PresetButtons[2].center).Kind);
            Assert.AreEqual(MolleHitKind.None, l.HitTest(new Vector2(1, 1)).Kind);
            foreach (var p in l.Panels) Assert.IsFalse(p.Area.Overlaps(l.Palette), "Siatki nie wchodzą na paletę");

            var small = MolleBenchLayout.Compute(new Vector2(1280, 720), Molle.GridsOf(New("backpack_zipperfox40")), 8, 0);
            Assert.AreEqual(3, small.Panels.Count);
            Assert.GreaterOrEqual(small.Cell, 24f);
        }

        [Test]
        public void Deposit_KeepsOnlyPouchesWithContentsAndLooseItems()
        {
            var d = new ItemDeposit();
            var empty = P("pouch_mag_double").CreateItem();
            var full = P("pouch_mag_double").CreateItem();
            InventoryQuery.PocketsOf(full).Single().TryAdd(New("mag_stanag30"));
            Assert.IsFalse(d.Add(empty), "Pusta ładownica wraca do puli");
            Assert.IsTrue(d.Add(full), "Ładownica z zawartością do skrzyni");
            Assert.IsFalse(d.Add(full), "Drugi raz nie");
            Assert.IsTrue(d.Add(New("rope_15")), "Odpięty przedmiot do skrzyni");
            Assert.AreEqual(2, d.Count);
        }

        [Test]
        public void Deposit_UnpackLeavesWhatDoesNotFit_EmptyPouchLeaves()
        {
            var d = new ItemDeposit();
            var full = P("pouch_mag_double").CreateItem();
            var pocket = InventoryQuery.PocketsOf(full).Single();
            pocket.TryAdd(New("mag_stanag30"));
            pocket.TryAdd(New("mag_stanag30"));
            d.Add(full);
            int accepted = 0;
            Assert.AreEqual(1, d.Unpack(full, _ => accepted++ == 0), "Przyjęty tylko pierwszy");
            Assert.AreEqual(1, pocket.ItemCount, "Drugi zostaje w ładownicy");
            CollectionAssert.Contains(d.Items, full);
            Assert.AreEqual(1, d.Unpack(full, _ => true));
            Assert.AreEqual(0, d.Count, "Opróżniona ładownica wraca do puli");

            var rope = New("rope_15");
            d.Add(rope);
            Assert.IsFalse(d.Take(rope, _ => false));
            CollectionAssert.Contains(d.Items, rope, "Nieprzyjęta zostaje w skrzyni");
            Assert.IsTrue(d.Take(rope, _ => true));
            Assert.AreEqual(0, d.Count);
        }

        [Test]
        public void Editor_RemovedWithContentsGoesToDeposit()
        {
            var gear = Carrier();
            var e = new MolleEditor(gear, new[] { P("pouch_mag_double"), P("pouch_small") }) { Deposit = new ItemDeposit() };
            e.BeginFromPalette(0);
            e.Drop("front", Vector2Int.zero);
            var dbl = Molle.At(gear, "front", Vector2Int.zero);
            InventoryQuery.PocketsOf(dbl).Single().TryAdd(New("mag_stanag30"));
            e.BeginFromPalette(1);
            e.Drop("front", new Vector2Int(3, 0));

            Assert.IsTrue(e.RemoveAt("front", new Vector2Int(3, 0)));
            Assert.AreEqual(0, e.Deposit.Count, "Pusta: do puli");
            e.BeginFromGrid("front", Vector2Int.zero);
            Assert.AreEqual(MolleDrop.Removed, e.Drop(null, default));
            CollectionAssert.Contains(e.Deposit.Items, dbl);
            StringAssert.Contains("skrzyni", e.Message);
            Assert.AreEqual(1, InventoryQuery.PocketsOf(dbl).Single().ItemCount, "Z zawartością");
        }

    }
}
