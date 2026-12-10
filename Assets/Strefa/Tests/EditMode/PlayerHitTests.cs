using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Editor.Wounds;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Tests
{
    public class PlayerHitTests
    {
        private WoundCatalog _c;

        [SetUp] public void SetUp() => _c = WoundCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var w in _c.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_c);
        }

        /// <summary>Atrapa pancerza: stała ochrona na wybranych strefach.</summary>
        private sealed class FakeArmor : IArmorQuery
        {
            public readonly Dictionary<BodyZone, float> Zones = new Dictionary<BodyZone, float>();
            public float Protection(BodyZone zone) => Zones.TryGetValue(zone, out float v) ? v : 0f;
        }

        private static FakeArmor Plate(float joules)
        {
            var a = new FakeArmor();
            a.Zones[BodyZone.Chest] = joules;
            a.Zones[BodyZone.Back] = joules;
            return a;
        }

        private static Dictionary<HitTarget, int> Count(PlayerHitModel model, IArmorQuery armor, float energy, int n, List<PlayerHit> hits = null)
        {
            var counts = new Dictionary<HitTarget, int>();
            foreach (HitTarget t in System.Enum.GetValues(typeof(HitTarget))) counts[t] = 0;
            for (int i = 0; i < n; i++)
            {
                var hit = model.Roll(armor, energy, fromBehind: false);
                counts[hit.Target]++;
                hits?.Add(hit);
            }
            return counts;
        }

        private static VitalsModel Model(out WoundsStatus wounds)
        {
            var model = new VitalsModel(PlayerVitals.DefaultStatuses());
            wounds = model.Get<WoundsStatus>();
            return model;
        }

        private static void Run(VitalsModel m, float seconds, float dt = 0.1f)
        {
            var c = new ExertionContext();
            for (float t = 0f; t < seconds - 1e-4f; t += dt) m.Tick(c, dt);
        }

        [Test]
        public void NoArmor_HitsLimbsMoreThanTorso()
        {
            var model = new PlayerHitModel(new PlayerHitSettings(), new System.Random(1));
            var hits = new List<PlayerHit>();
            var n = Count(model, new FakeArmor(), 2000f, 4000, hits);
            int limbs = n[HitTarget.LeftArm] + n[HitTarget.RightArm] + n[HitTarget.LeftLeg] + n[HitTarget.RightLeg];
            int torso = n[HitTarget.Chest] + n[HitTarget.Abdomen];
            Assert.Greater(limbs, 0.65f * 4000, "Bez pancerza kule idą głównie w kończyny");
            Assert.Less(torso, 0.3f * 4000);
            Assert.IsFalse(hits.Exists(h => h.Stopped), "Bez pancerza nic nie zatrzymuje kuli");
            Assert.IsTrue(hits.TrueForAll(h => h.Target != HitTarget.Head || h.WoundId == Ballistics.Scratch), "Głowa tylko draśnięta");
        }

        [Test]
        public void Plate_DrawsHitsAndStopsThem()
        {
            var settings = new PlayerHitSettings();
            var hits = new List<PlayerHit>();
            var withPlate = Count(new PlayerHitModel(settings, new System.Random(7)), Plate(3000f), 2000f, 4000, hits);
            var without = Count(new PlayerHitModel(settings, new System.Random(7)), new FakeArmor(), 2000f, 4000);
            Assert.Greater(withPlate[HitTarget.Chest], 2.5f * without[HitTarget.Chest], "Płyta przyciąga trafienia");
            Assert.Greater(withPlate[HitTarget.Chest], 0.35f * 4000);
            foreach (var h in hits)
                if (h.Target == HitTarget.Chest)
                {
                    Assert.IsTrue(h.Stopped);
                    Assert.AreEqual("bruise", h.WoundId, "Płyta zatrzymała: stłuczenie");
                    Assert.AreEqual(BodyPart.Torso, h.Part);
                }
        }

        [Test]
        public void Plate_PenetratedByStrongerBullet()
        {
            var model = new PlayerHitModel(new PlayerHitSettings(), new System.Random(3));
            var hits = new List<PlayerHit>();
            Count(model, Plate(3000f), 3500f, 500, hits);
            Assert.IsFalse(hits.Exists(h => h.Stopped), "7,62×51 przebija płytę");
            Assert.IsTrue(hits.Exists(h => h.Target == HitTarget.Chest && h.WoundId == "gunshot"));
        }

        [Test]
        public void FromBehind_TorsoHitsTheBack()
        {
            Assert.AreEqual(BodyZone.Back, PlayerHitModel.ZoneOf(HitTarget.Chest, true));
            Assert.AreEqual(BodyZone.Back, PlayerHitModel.ZoneOf(HitTarget.Abdomen, true));
            Assert.AreEqual(BodyZone.Chest, PlayerHitModel.ZoneOf(HitTarget.Chest, false));
            Assert.AreEqual(BodyZone.LeftThigh, PlayerHitModel.ZoneOf(HitTarget.LeftLeg, false));
        }

        [Test]
        public void Shock_LastsBetweenMinAndMax_ThenTremorGoes()
        {
            var settings = new PlayerHitSettings();
            var model = new PlayerHitModel(settings, new System.Random(5));
            for (int i = 0; i < 50; i++)
            {
                float s = model.Roll(new FakeArmor(), 2000f, false).ShockSeconds;
                Assert.GreaterOrEqual(s, settings.ShockMinSeconds);
                Assert.LessOrEqual(s, settings.ShockMaxSeconds);
            }

            var m = Model(out var w);
            var calm = Model(out _);
            var hit = new PlayerHit { Target = HitTarget.LeftArm, Part = BodyPart.LeftArm, WoundId = "bruise", ShockSeconds = 4f };
            model.Apply(w, _c.Get("bruise"), hit);
            Run(m, 2f); Run(calm, 2f);
            Assert.IsTrue(w.Shock.Active);
            Assert.AreEqual(2f, w.Shock.Remaining, 0.05f);
            Assert.AreEqual(1f, w.Shock.Strength, 1e-4f);
            Assert.Greater(m.Get(VitalChannels.Tremor), calm.Get(VitalChannels.Tremor) + 0.5f * settings.ShockTremor, "Wstrząs: drżenie");
            Run(m, 2.1f);
            Assert.IsFalse(w.Shock.Active, "Po 4 s wstrząs mija");
            Assert.AreEqual(0f, w.Shock.Tremor, 1e-5f);
        }

        [Test]
        public void Adrenaline_MasksPainOfNewWound_UntilShockEnds()
        {
            var model = new PlayerHitModel(new PlayerHitSettings(), new System.Random(2));
            var m = Model(out var w);
            var hit = new PlayerHit { Target = HitTarget.LeftLeg, Part = BodyPart.LeftLeg, WoundId = "gunshot", ShockSeconds = 4f };
            var wound = model.Apply(w, _c.Get("gunshot"), hit);
            Assert.IsNotNull(wound);
            float masked = wound.Pain;
            Run(m, 4.1f);
            Assert.AreEqual(0f, wound.PainMaskSeconds, 1e-5f);
            Assert.Less(masked, 0.25f * wound.Pain, "Adrenalina tłumi ból świeżej rany");
        }

        [Test]
        public void NewWound_Unchecked_UntilInspected()
        {
            var model = new PlayerHitModel(new PlayerHitSettings(), new System.Random(4));
            var m = Model(out var w);
            var hit = new PlayerHit { Target = HitTarget.LeftLeg, Part = BodyPart.LeftLeg, WoundId = "gunshot", ShockSeconds = 3f };
            var wound = model.Apply(w, _c.Get("gunshot"), hit);
            Run(m, 1f);

            Assert.IsTrue(wound.Unchecked);
            Assert.IsTrue(w.HasUnchecked);
            var lines = string.Join(" ", WoundInspection.Inspect(w)[0].Lines);
            StringAssert.Contains(WoundInspection.UncheckedLine, lines);
            StringAssert.DoesNotContain("krwawi", lines, "Przed oględzinami nie wiadomo, że krwawi");
            Assert.AreEqual(PartSeverity.Hurt, WoundInspection.Inspect(w)[0].Severity);
            StringAssert.DoesNotContain("tracisz krew", WoundInspection.General(w));
            StringAssert.Contains("nie wiesz", WoundInspection.General(w));

            Assert.AreEqual(1, w.MarkChecked());
            Assert.IsFalse(w.HasUnchecked);
            var report = WoundInspection.Inspect(w)[0];
            Assert.AreEqual(PartSeverity.Bleeding, report.Severity, "Po oględzinach: krwawiący postrzał");
            StringAssert.Contains("Rana postrzałowa", string.Join(" ", report.Lines));
            StringAssert.Contains("tracisz krew", WoundInspection.General(w));
        }

        [Test]
        public void WornArmor_ReadsBallisticProperty_PlateCarrier()
        {
            var items = ItemCatalogBuilder.Build();
            try
            {
                var worn = new WornSet();
                Assert.IsTrue(worn.TryWear(items.Get<ItemDefinition>("plate_carrier").CreateItem()));
                var armor = new WornArmorQuery(worn, items.BallisticProtection);
                Assert.AreEqual(ItemCatalogBuilder.PlateProtection, armor.Protection(BodyZone.Chest), 1e-3f);
                Assert.AreEqual(ItemCatalogBuilder.PlateProtection, armor.Protection(BodyZone.Back), 1e-3f);
                Assert.AreEqual(ItemCatalogBuilder.SoftProtection, armor.Protection(BodyZone.Abdomen), 1e-3f);
                Assert.AreEqual(0f, armor.Protection(BodyZone.LeftArm), 1e-4f);
                Assert.AreEqual(0f, new WornArmorQuery(new WornSet(), items.BallisticProtection).Protection(BodyZone.Chest), 1e-4f);
                Assert.AreEqual(0f, new WornArmorQuery(worn, null).Protection(BodyZone.Chest), 1e-4f, "bez właściwości brak ochrony");

                // Płyta przyciąga trafienia, wkład miękki na brzuchu (poniżej progu płyty) nie.
                var model = new PlayerHitModel(new PlayerHitSettings());
                var chest = model.Settings.Targets.Find(t => t.Target == HitTarget.Chest);
                var belly = model.Settings.Targets.Find(t => t.Target == HitTarget.Abdomen);
                Assert.AreEqual(chest.Weight * model.Settings.ArmoredWeightScale, model.WeightOf(chest, armor, false), 1e-5f);
                Assert.AreEqual(belly.Weight, model.WeightOf(belly, armor, false), 1e-5f);
            }
            finally
            {
                foreach (var a in items.AllAssets()) Object.DestroyImmediate(a);
            }
        }

        [Test]
        public void Ballistics_EnergyFromCaliber_FallbackForUnknown()
        {
            Assert.IsTrue(Strefa.Weapons.AmmoRecoilTable.TryMuzzleEnergy("Ammo.762x39", out float e));
            Assert.AreEqual(e, Ballistics.MuzzleEnergy("Ammo.762x39"), 1e-3f);
            Assert.AreEqual(Ballistics.DefaultEnergy, Ballistics.MuzzleEnergy("Ammo.Unknown"), 1e-3f);
            Assert.IsTrue(Ballistics.Stops(e, ItemCatalogBuilder.PlateProtection), "płyta zatrzymuje 7,62×39");
            Assert.IsFalse(Ballistics.Stops(e, ItemCatalogBuilder.SoftProtection));
            Assert.IsFalse(Ballistics.Stops(100f, 0f), "bez pancerza nic nie zatrzymuje");
        }
    }
}
