using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Editor.Wounds;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Tests
{
    public class HealingTests
    {
        private WoundCatalog _c;

        [SetUp] public void SetUp() => _c = WoundCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var w in _c.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_c);
        }

        private static VitalsModel Model(out WoundsStatus wounds)
        {
            var model = new VitalsModel(PlayerVitals.DefaultStatuses());
            wounds = model.Get<WoundsStatus>();
            return model;
        }

        private static void Run(VitalsModel m, float seconds, float dt = 0.5f)
        {
            var c = new ExertionContext();
            for (float t = 0f; t < seconds; t += dt) m.Tick(c, dt);
        }

        private static TreatmentSpec Bandage => new TreatmentSpec { Kind = TreatmentKind.Dressing, Seconds = 6f, StopsBleedUpTo = 0.05f, ResidualBleed = 0.6f };
        private static TreatmentSpec Tourniquet => new TreatmentSpec { Kind = TreatmentKind.Tourniquet, Seconds = 4f, ConditionId = "tourniquet" };
        private static TreatmentSpec Splint => new TreatmentSpec { Kind = TreatmentKind.Splint, Seconds = 15f, SplintEffectScale = 0.45f, SplintPainScale = 0.6f };

        private static TreatmentSpec Pills => new TreatmentSpec { Kind = TreatmentKind.Painkiller, Seconds = 2f, PainRelief = 0.7f, ReliefSeconds = 600f };
        private static TreatmentSpec Stim => new TreatmentSpec { Kind = TreatmentKind.Stimulant, Seconds = 2f, StimulantSeconds = 180f };

        private string Apply(WoundsStatus w, TreatmentSpec spec, out bool used) => WoundCare.Apply(w, spec, _c.Get, out used);

        [Test]
        public void Bandage_StopsGunshot()
        {
            Model(out var w);
            w.Inflict(_c.Get("gunshot"), BodyPart.LeftArm);
            Apply(w, Bandage, out bool used);
            Assert.IsTrue(used);
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
        }

        [Test]
        public void Bandage_OnArtery_SoaksThrough_NeedsTourniquet()
        {
            Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftArm);
            string msg = Apply(w, Bandage, out _);
            StringAssert.Contains("przesiąka", msg);
            Assert.AreEqual(0.15f * 0.6f, w.TotalBleed, 1e-4f, "Zwykły bandaż nie zatrzyma krwotoku");
            StringAssert.Contains("opaska", WoundCare.Refusal(w, Bandage), "Drugi bandaż nic nie da");

            Assert.IsTrue(w.BleedsUntilDressed);
            Apply(w, Tourniquet, out bool used);
            Assert.IsTrue(used);
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
            Assert.IsFalse(w.BleedsUntilDressed);
        }

        [Test]
        public void Dressing_TargetsWorstBleeding()
        {
            Model(out var w);
            var scratch = w.Inflict(_c.Get("scratch"), BodyPart.LeftArm);
            var gunshot = w.Inflict(_c.Get("gunshot"), BodyPart.RightLeg);
            Assert.AreSame(gunshot, WoundCare.DressingTarget(w, Bandage));
            Apply(w, Bandage, out _);
            Assert.IsTrue(gunshot.Bandaged);
            Assert.IsFalse(scratch.Bandaged);
        }

        [Test]
        public void NothingBleeding_RefusesDressingAndTourniquet_ItemNotUsed()
        {
            Model(out var w);
            w.Inflict(_c.Get("bruise"), BodyPart.LeftLeg);
            Assert.IsNotNull(WoundCare.Refusal(w, Bandage));
            Assert.IsNotNull(WoundCare.Refusal(w, Tourniquet));
            Apply(w, Bandage, out bool used);
            Assert.IsFalse(used);
        }

        [Test]
        public void Tourniquet_StopsLimbBleeding_ButSlowsLeg()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            Run(m, 1f);
            float speedBefore = m.Get(WoundChannels.MoveSpeedScale);
            Apply(w, Tourniquet, out bool used);
            Assert.IsTrue(used);
            Assert.AreEqual(0f, w.TotalBleed, 1e-6f);
            Assert.IsTrue(w.HasTourniquet(BodyPart.LeftLeg));
            Run(m, 1f);
            Assert.Less(m.Get(WoundChannels.MoveSpeedScale), speedBefore, "Opaska upośledza nogę");
            Assert.IsNotNull(WoundCare.Refusal(w, Tourniquet), "Druga opaska nic nie da");
        }

        [Test]
        public void Tourniquet_RefusedOnTorso()
        {
            Model(out var w);
            w.Inflict(_c.Get("gunshot"), BodyPart.Torso);
            StringAssert.Contains("tułów", WoundCare.Refusal(w, Tourniquet));
            Assert.IsNull(WoundCare.Refusal(w, Bandage));
        }

        [Test]
        public void Splint_SoftensFracture_PainAndSpeed()
        {
            var m = Model(out var w);
            var fracture = w.Inflict(_c.Get("fracture"), BodyPart.RightLeg);
            Run(m, 1f);
            float speed = m.Get(WoundChannels.MoveSpeedScale);
            float pain = fracture.Pain;
            Apply(w, Splint, out bool used);
            Assert.IsTrue(used);
            Run(m, 0.5f);
            float splinted = m.Get(WoundChannels.MoveSpeedScale);
            Assert.Greater(splinted, speed);
            Assert.Less(splinted, 1f, "Szyna nie leczy złamania");
            Assert.Less(fracture.Pain, pain);
            Assert.IsNotNull(WoundCare.Refusal(w, Splint), "Druga szyna nic nie da");
        }

        [Test]
        public void Splint_RefusedWithoutFractureOrSprain()
        {
            Model(out var w);
            w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            Assert.IsNotNull(WoundCare.Refusal(w, Splint));
        }

        [Test]
        public void Painkillers_LowerPain_MaskInspection_AndWearOff()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("fracture"), BodyPart.LeftArm);
            float raw = w.TotalPain;
            Apply(w, Pills, out bool used);
            Assert.IsTrue(used);
            Assert.Less(w.TotalPain, raw * 0.5f);
            Assert.IsTrue(w.PainMasked);
            StringAssert.Contains("leki", string.Join(" ", WoundInspection.Inspect(w)[0].Lines));
            Run(m, 700f, 5f);
            Assert.IsFalse(w.PainMasked);
            Assert.AreEqual(w.RawPain, w.TotalPain, 1e-5f, "Leki przestały działać");
        }

        [Test]
        public void Duration_LongerWithPain()
        {
            Model(out var w);
            float calm = WoundCare.Duration(w, Bandage);
            Assert.AreEqual(6f, calm, 1e-4f);
            w.Inflict(_c.Get("fracture"), BodyPart.LeftLeg);
            Assert.Greater(WoundCare.Duration(w, Bandage), calm);
        }

        [Test]
        public void Inspection_DescribesInWords()
        {
            Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            w.Inflict(_c.Get("gunshot"), BodyPart.LeftArm);
            var reports = WoundInspection.Inspect(w);
            Assert.AreEqual(2, reports.Count);
            Assert.AreEqual(BodyPart.LeftArm, reports[0].Part, "Od głowy do nóg");
            Assert.AreEqual(PartSeverity.Bleeding, reports[1].Severity);
            StringAssert.Contains("leje się krew", reports[1].Lines[0]);

            Apply(w, Tourniquet, out _);
            Apply(w, Bandage, out _);
            reports = WoundInspection.Inspect(w);
            string leg = string.Join(" ", reports[1].Lines);
            StringAssert.Contains("Opaska uciskowa: założona przed chwilą", leg);
            StringAssert.Contains("zatrzymane opaską", leg);
            Assert.AreEqual(PartSeverity.Treated, reports[1].Severity);
            StringAssert.Contains("opatrzona", reports[0].Lines[0]);
        }

        [Test]
        public void Inspection_GeneralFromBlood()
        {
            Model(out var w);
            StringAssert.Contains("normalnie", WoundInspection.General(w));
            w.Value = 0.6f;
            StringAssert.Contains("Ciemno", WoundInspection.General(w));
        }

        [Test]
        public void Stimulant_CarriesThroughWounds_ThenCrash()
        {
            var m = Model(out var w);
            w.Inflict(_c.Get("fracture"), BodyPart.LeftLeg);
            Run(m, 0.5f);
            float slow = m.Get(WoundChannels.MoveSpeedScale);
            Apply(w, Stim, out bool used);
            Assert.IsTrue(used);
            Run(m, 0.5f);
            Assert.Greater(m.Get(WoundChannels.MoveSpeedScale), slow + 0.2f);
            Assert.Less(m.Get(VitalChannels.FatigueRateScale), 1f);
            Assert.IsNotNull(WoundCare.Refusal(w, Stim), "Druga dawka nic nie da");
            var fatigue = m.Get<LongFatigueStatus>();
            float before = fatigue.Value;
            Run(m, 181f);
            Assert.IsFalse(w.StimulantActive);
            Assert.Greater(fatigue.Value, before + 0.25f, "Zjazd");
            Assert.AreEqual(slow, m.Get(WoundChannels.MoveSpeedScale), 0.02f, "Złamanie wraca z pełną siłą");
        }

        [Test]
        public void Heal_LightWounds_FadeAndDisappear()
        {
            var m = Model(out var w);
            var bruise = w.Inflict(_c.Get("bruise"), BodyPart.LeftLeg);
            Run(m, 0.5f);
            float slow = m.Get(WoundChannels.MoveSpeedScale), pain = bruise.Pain;
            Assert.AreEqual(0, w.Heal(5f));
            Run(m, 0.5f);
            Assert.Greater(m.Get(WoundChannels.MoveSpeedScale), slow, "Skutki słabną w miarę gojenia");
            Assert.Less(bruise.Pain, pain * 0.6f);
            StringAssert.Contains("goi się", WoundInspection.Inspect(w)[0].Lines[0]);
            Assert.AreEqual(1, w.Heal(5f));
            Assert.AreEqual(0, w.Wounds.Count);
        }

        [Test]
        public void Heal_Laceration_OnlyWhenDressed()
        {
            Model(out var w);
            var cut = w.Inflict(_c.Get("laceration"), BodyPart.LeftArm);
            w.Heal(100f);
            Assert.AreEqual(0f, cut.Healing);
            Apply(w, Bandage, out _);
            Assert.AreEqual(1, w.Heal(100f));
        }

        [Test]
        public void Heal_SevereWound_NeedsTreatmentAndBase()
        {
            Model(out var w);
            var gunshot = w.Inflict(_c.Get("gunshot"), BodyPart.LeftLeg);
            Apply(w, Bandage, out _);
            w.Heal(500f, inBase: true);
            Assert.AreEqual(0f, gunshot.Healing, "Bandaż to tylko pierwsza pomoc");
            StringAssert.Contains("wymaga leczenia", WoundInspection.Inspect(w)[0].Lines[0]);
            gunshot.Cleaned = true;
            w.Heal(500f);
            Assert.AreEqual(0f, gunshot.Healing, "W terenie nie zagoi się do końca");
            w.Heal(48f, inBase: true);
            Assert.AreEqual(0.5f, gunshot.Healing, 1e-4f);
            Assert.AreEqual(1, w.Heal(48f, inBase: true));
        }

        [Test]
        public void Heal_NeverRemovesTourniquet()
        {
            Model(out var w);
            w.Inflict(_c.Get("artery"), BodyPart.LeftLeg);
            Apply(w, Tourniquet, out _);
            w.Heal(1000f, inBase: true);
            Assert.IsTrue(w.HasTourniquet(BodyPart.LeftLeg));
        }

        [Test]
        public void Ago_PolishPlural()
        {
            Assert.AreEqual("przed chwilą", WoundInspection.Ago(30f));
            Assert.AreEqual("minutę temu", WoundInspection.Ago(61f));
            Assert.AreEqual("3 minuty temu", WoundInspection.Ago(200f));
            Assert.AreEqual("12 minut temu", WoundInspection.Ago(12 * 60f + 5f));
            Assert.AreEqual("22 minuty temu", WoundInspection.Ago(22 * 60f + 5f));
        }

        [Test]
        public void Catalog_MedicalItemsHaveTreatments()
        {
            var items = ItemCatalogBuilder.Build();
            try
            {
                foreach (var (id, kind) in new[] { ("bandage", TreatmentKind.Dressing), ("tourniquet", TreatmentKind.Tourniquet),
                             ("splint", TreatmentKind.Splint), ("painkillers", TreatmentKind.Painkiller), ("stimulant", TreatmentKind.Stimulant) })
                {
                    var action = items.Get<ItemDefinition>(id)?.FindComponent<TreatmentAction>();
                    Assert.IsNotNull(action, id);
                    Assert.AreEqual(kind, action.Spec.Kind, id);
                    Assert.AreSame(action, ItemActions.DefaultFor(items.Get<ItemDefinition>(id).CreateItem()), $"{id}: leczenie to domyślna akcja");
                }
                foreach (var id in new[] { "gauze", "antiseptic" })
                    Assert.IsNull(items.Get<ItemDefinition>(id).FindComponent<TreatmentAction>(), $"{id}: tylko do leczenia w obozie");
                Assert.IsNotNull(_c.Get("tourniquet"));
                Assert.IsTrue(_c.Get("tourniquet").StopsBleedingOnPart);
                Assert.IsTrue(_c.Get("fracture").Splintable);
            }
            finally { foreach (var a in items.AllAssets()) Object.DestroyImmediate(a); }
        }
    }
}
