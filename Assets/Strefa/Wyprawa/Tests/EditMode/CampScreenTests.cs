using System.Linq;
using NUnit.Framework;
using Strefa.Vitals;
using Strefa.World;
using UnityEngine;

namespace Strefa.Wyprawa.Tests
{
    public class CampScreenTests
    {
        private CampSettings _camp;

        [SetUp]
        public void SetUp() => _camp = CampSettings.CreateDefault();

        private CampScreen At(float hour, WoundsStatus wounds = null, bool weapon = true) =>
            CampScreen.Build(_camp, "Polana", new GameClock(hour, 1f), wounds, weapon, null);

        private static CampActivityRow Row(CampScreen s, CampActivityKind kind) => s.Rows.Single(r => r.Activity.Kind == kind);

        [Test]
        public void By_day_you_can_wait_but_not_sleep()
        {
            var s = At(14f);
            StringAssert.Contains("zmrok o 22:00", s.Time);
            var wait = Row(s, CampActivityKind.WaitForDusk);
            Assert.IsTrue(wait.Enabled);
            StringAssert.Contains("(8 h)", wait.Text);
            var sleep = Row(s, CampActivityKind.Sleep);
            Assert.IsFalse(sleep.Enabled);
            StringAssert.Contains("22:00", sleep.Reason);
            Assert.IsNull(s.ActivityAt(sleep.Index), "zablokowana czynność nie reaguje na klawisz");
        }

        [Test]
        public void At_night_you_can_sleep_until_dawn()
        {
            var s = At(23f);
            StringAssert.Contains("do świtu 6 h", s.Time);
            var sleep = Row(s, CampActivityKind.Sleep);
            Assert.AreSame(sleep.Activity, s.ActivityAt(sleep.Index));
            StringAssert.Contains("(6 h)", sleep.Text);
            Assert.IsFalse(Row(s, CampActivityKind.WaitForDusk).Enabled);
        }

        [Test]
        public void Waiting_moves_clock_to_dusk()
        {
            var clock = new GameClock(14f, 1f);
            var wait = _camp.Activities.Single(a => a.Kind == CampActivityKind.WaitForDusk);
            CampNight.Apply(_camp, wait, new VitalsModel(), clock);
            Assert.AreEqual(22f, clock.Hours, 1e-3f);
            Assert.IsTrue(CampNight.IsNight(_camp, clock.Hours));
        }

        [Test]
        public void Bleeding_and_tourniquet_are_shown_and_unlock_care()
        {
            var clean = At(23f, new WoundsStatus());
            Assert.IsEmpty(clean.Body);
            Assert.IsFalse(Row(clean, CampActivityKind.TreatWounds).Enabled);
            Assert.IsFalse(Row(clean, CampActivityKind.RemoveTourniquet).Enabled);

            var wounds = new WoundsStatus();
            var cut = ScriptableObject.CreateInstance<WoundDefinition>();
            cut.BleedPerMinute = 0.05f;
            var strap = ScriptableObject.CreateInstance<WoundDefinition>();
            strap.StopsBleedingOnPart = true;
            wounds.Inflict(cut, BodyPart.RightArm);
            wounds.Inflict(strap, BodyPart.LeftLeg);
            var s = At(23f, wounds);
            Assert.IsTrue(s.Body.Any(l => l.Contains("Krwawisz")));
            Assert.IsTrue(s.Body.Any(l => l.Contains("opaskę")));
            Assert.IsTrue(Row(s, CampActivityKind.TreatWounds).Enabled);
            Assert.IsTrue(Row(s, CampActivityKind.RemoveTourniquet).Enabled);
        }

        [Test]
        public void Weapon_care_needs_weapon() => Assert.IsFalse(Row(At(23f, weapon: false), CampActivityKind.ServiceWeapon).Enabled);
    }
}
