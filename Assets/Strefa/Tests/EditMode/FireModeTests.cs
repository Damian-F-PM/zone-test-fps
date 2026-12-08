using System.Linq;
using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;

namespace Strefa.Tests
{
    /// <summary>Tryby ognia (X): przełącznik broni, spust w trybach pojedynczym, serii i ciągłym, dane arsenału.</summary>
    public class FireModeTests
    {
        [Test]
        public void Selector_CyclesModes_AndKeepsCurrentWhenAvailable()
        {
            var s = new FireSelector();
            Assert.AreEqual(FireMode.Semi, s.Current);
            Assert.IsFalse(s.Cycle(), "Jeden tryb: przełącznik nie rusza");

            s.SetModes(new[] { FireMode.Semi, FireMode.Auto });
            Assert.IsTrue(s.Cycle());
            Assert.AreEqual(FireMode.Auto, s.Current);
            Assert.IsTrue(s.Cycle());
            Assert.AreEqual(FireMode.Semi, s.Current, "Po ostatniej pozycji wraca na pierwszą");

            s.Cycle();
            s.SetModes(new[] { FireMode.Auto });
            Assert.AreEqual(FireMode.Auto, s.Current, "Tryb zostaje, gdy nowa konfiguracja go ma");
            s.SetModes(new[] { FireMode.Semi, FireMode.Burst });
            Assert.AreEqual(FireMode.Semi, s.Current, "Brak trybu: pierwszy");
            s.SetModes(null);
            Assert.AreEqual(FireMode.Semi, s.Current);
        }

        [Test]
        public void Semi_OneShotPerPress_EvenWhenHeld()
        {
            var t = new TriggerLogic();
            t.Tick(FireMode.Semi, 3, pressed: true, held: true);
            Assert.IsTrue(t.Wants);
            t.OnShot();
            t.Tick(FireMode.Semi, 3, pressed: false, held: true);
            Assert.IsFalse(t.Wants, "Trzymany spust nie strzela drugi raz");
        }

        [Test]
        public void Semi_PressWaitsForInterval()
        {
            var t = new TriggerLogic();
            t.Tick(FireMode.Semi, 3, pressed: true, held: false);
            t.Tick(FireMode.Semi, 3, pressed: false, held: false);
            Assert.IsTrue(t.Wants, "Szybkie kliknięcie czeka, aż minie odstęp strzałów");
        }

        [Test]
        public void Auto_FiresWhileHeld_StopsOnRelease()
        {
            var t = new TriggerLogic();
            t.Tick(FireMode.Auto, 3, pressed: true, held: true);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(t.Wants, $"strzał {i}");
                t.OnShot();
                t.Tick(FireMode.Auto, 3, pressed: false, held: true);
            }
            t.Tick(FireMode.Auto, 3, pressed: false, held: false);
            Assert.IsFalse(t.Wants);
        }

        [Test]
        public void Auto_InterruptNeedsRelease()
        {
            var t = new TriggerLogic();
            t.Tick(FireMode.Auto, 3, pressed: true, held: true);
            t.Interrupt(); // pusta komora
            t.Tick(FireMode.Auto, 3, pressed: false, held: true);
            Assert.IsFalse(t.Wants, "Po kliknięciu pustej komory trzeba puścić spust");
            t.Tick(FireMode.Auto, 3, pressed: false, held: false);
            t.Tick(FireMode.Auto, 3, pressed: true, held: true);
            Assert.IsTrue(t.Wants);
        }

        [Test]
        public void Burst_FiresExactlyBurstLength_EvenAfterRelease()
        {
            var t = new TriggerLogic();
            t.Tick(FireMode.Burst, 3, pressed: true, held: false);
            int shots = 0;
            for (int i = 0; i < 10; i++)
            {
                if (t.Wants) { t.OnShot(); shots++; }
                t.Tick(FireMode.Burst, 3, pressed: false, held: i < 5);
            }
            Assert.AreEqual(3, shots);
        }

        [Test]
        public void Arsenal_EveryWeaponHasFireSpec_ManualActionsSemiOnly()
        {
            foreach (var w in WeaponArsenalCatalog.Load().weapons)
                Assert.IsTrue(WeaponArsenalCatalog.Fire.ContainsKey(w.key), $"{w.key}: brak trybów ognia");
            CollectionAssert.AreEqual(new[] { FireMode.Semi }, WeaponArsenalCatalog.FireFor("r870").Modes);
            CollectionAssert.AreEqual(new[] { FireMode.Semi }, WeaponArsenalCatalog.FireFor("saiga12").Modes, "Cywilna Saiga tylko pojedynczy");
            CollectionAssert.AreEqual(new[] { FireMode.Auto }, WeaponArsenalCatalog.FireFor("pkm").Modes);
            Assert.Less(WeaponArsenalCatalog.FireFor("mosin").Rate, 60f, "Broń powtarzalna: wolne tempo");
        }

        [Test]
        public void Presets_CarryFireModes()
        {
            var c = WeaponPartCatalogBuilder.Build();
            DevicePreset P(string id) => c.Presets.Find(p => p.name == id);
            CollectionAssert.AreEqual(new[] { FireMode.Semi, FireMode.Burst }, P("preset_m16a2").FireModes);
            CollectionAssert.AreEqual(new[] { FireMode.Semi, FireMode.Auto }, P("preset_ak74").FireModes);
            Assert.Greater(P("preset_ak74").CyclicRate, 0f);
        }

        [Test]
        public void Rig_FireIntervalFromCyclicRate()
        {
            var go = new UnityEngine.GameObject("rig");
            try
            {
                var rig = go.AddComponent<WeaponRig>();
                rig.CyclicRate = 600f;
                Assert.AreEqual(0.1f, rig.EffectiveFireInterval, 1e-5f);
                rig.FireModes.Add(FireMode.Semi); rig.FireModes.Add(FireMode.Auto);
                rig.RefreshFireModes();
                Assert.IsTrue(rig.Selector.CanSwitch);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
