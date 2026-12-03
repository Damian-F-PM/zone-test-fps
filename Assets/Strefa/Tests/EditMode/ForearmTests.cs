using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Przedramię (Tab): sloty na urządzenia naręczne, zakładanie z kieszeni, zegar gry, wskazówki i igła kompasu.</summary>
    public class ForearmTests
    {
        private ItemCatalog _c;
        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        [Test]
        public void Slots_WatchToWrist_CompassNext_HmiOnlyNearElbowOrMiddle()
        {
            var f = new ForearmSlots();
            Assert.AreEqual(3, f.Count);
            Assert.AreEqual(0, f.TryEquip(New("wrist_watch")), "zegarek na nadgarstek");
            Assert.AreEqual(1, f.TryEquip(New("wrist_compass")), "kompas na środek przedramienia");
            Assert.AreEqual(-1, f.TryEquip(New("wrist_compass")), "drugi kompas: nie ma miejsca (przy łokciu tylko panel detektora)");
            Assert.IsFalse(f.CanEquip(2, New("wrist_watch"), out var why), why);
            Assert.IsTrue(f.Spec(2).Allows(WristDeviceKind.DetectorHmi));
            Assert.IsTrue(f.Spec(1).Allows(WristDeviceKind.DetectorHmi));
            Assert.AreEqual(1, f.Find(WristDeviceKind.Compass));
        }

        [Test]
        public void Slots_RejectNonDevices_AndRemoveFreesSlot()
        {
            var f = new ForearmSlots();
            int changes = 0;
            f.Changed += () => changes++;
            Assert.AreEqual(-1, f.TryEquip(New("bandage")));
            var watch = New("wrist_watch");
            Assert.AreEqual(0, f.TryEquip(watch));
            Assert.IsFalse(f.TryEquip(0, New("wrist_compass")), "zajęte");
            Assert.AreSame(watch, f.Remove(0));
            Assert.IsTrue(f.IsEmpty);
            Assert.AreEqual(0, f.TryEquip(New("wrist_compass")), "kompas też na nadgarstek, gdy wolny");
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void WearAction_MovesFromPocketToForearm_OrStaysWhenFull()
        {
            var pocket = new Pocket(new PocketSpec("p", "Kieszeń", 2, 2));
            var watch = New("wrist_watch");
            Assert.IsTrue(pocket.TryAdd(watch));
            Assert.IsInstanceOf<WearOnForearmAction>(ItemActions.DefaultFor(watch), "domyślna akcja: na przedramię");
            var f = new ForearmSlots();
            StringAssert.Contains("Nadgarstek", WearOnForearmAction.Wear(watch, pocket, f));
            Assert.IsFalse(pocket.Contains(watch));
            Assert.IsTrue(f.Contains(watch));

            var full = new ForearmSlots(new[] { new ForearmSlotSpec("w", "Nadgarstek", 0.9f, WristDeviceKind.Watch) });
            full.TryEquip(New("wrist_watch"));
            var second = New("wrist_watch");
            pocket.TryAdd(second);
            StringAssert.Contains("brak wolnego", WearOnForearmAction.Wear(second, pocket, full));
            Assert.IsTrue(pocket.Contains(second), "bez miejsca zostaje w kieszeni");
        }

        [Test]
        public void Clock_AdvancesScaled_AndWrapsDay()
        {
            var clock = new GameClock(23.5f, 60f);
            Assert.AreEqual("23:30", clock.ToString());
            clock.Advance(30f); // 30 s × 60 = 30 min
            Assert.AreEqual("00:00", clock.ToString());
            Assert.AreEqual(1, clock.Day);
            clock.Advance(-5f);
            Assert.AreEqual(0f, clock.Hours, 1e-3f, "czas nie cofa się");
        }

        [Test]
        public void Watch_HandAngles()
        {
            var (h, m) = WristInstruments.WatchHands(15.5f);
            Assert.AreEqual(105f, h, 1e-3f, "15:30: godzinowa między 3 a 4");
            Assert.AreEqual(180f, m, 1e-3f);
            (h, m) = WristInstruments.WatchHands(0f);
            Assert.AreEqual(0f, h, 1e-3f);
            Assert.AreEqual(0f, m, 1e-3f);
        }

        [Test]
        public void Compass_NeedlePointsToWorldNorth()
        {
            Assert.AreEqual(0f, WristInstruments.Heading(Vector3.forward), 1e-3f);
            Assert.AreEqual(90f, WristInstruments.Heading(Vector3.right), 1e-3f);
            // Tarcza poziomo, godzina 12 na wschód: północ po lewej (godzina 9).
            Assert.AreEqual(270f, WristInstruments.NeedleAngle(Vector3.right, Vector3.up), 1e-3f);
            // Tarcza pionowo przed oczami (12 w górę, normalna do patrzącego): odczyt wg kierunku patrzenia przez tarczę.
            Assert.AreEqual(180f, WristInstruments.NeedleAngle(Vector3.up, Vector3.forward), 1e-3f, "patrzysz na południe → igła w dół");
            Assert.AreEqual(0f, WristInstruments.NeedleAngle(Vector3.up, Vector3.back), 1e-3f, "patrzysz na północ → igła w górę");
            // Tarcza pochylona do oka (jak na uniesionym przedramieniu): nadal kierunek patrzenia.
            Assert.AreEqual(90f, WristInstruments.NeedleAngle(new Vector3(0f, 0.85f, 0.5f), new Vector3(0.95f, -0.3f, 0f)), 1e-3f, "patrzysz na zachód → igła w prawo");
        }
    }
}
