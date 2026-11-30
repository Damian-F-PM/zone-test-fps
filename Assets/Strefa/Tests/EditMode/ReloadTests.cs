using System.Linq;
using NUnit.Framework;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class ReloadTests
    {
        [Test]
        public void Ammo_FireConsumesChamberThenFeedsFromMagazine()
        {
            var a = new WeaponAmmo(30, 2, true);
            Assert.IsTrue(a.TryFire()); Assert.AreEqual("1+1", a.ToString());
            Assert.IsTrue(a.TryFire()); Assert.AreEqual("0+1", a.ToString());
            Assert.IsTrue(a.TryFire()); Assert.AreEqual("0+0", a.ToString());
            Assert.IsFalse(a.TryFire(), "Pusta komora: suchy trzask");
        }

        [Test]
        public void Ammo_TacticalReload_KeepsChamberedRound()
        {
            var a = new WeaponAmmo(30, 12, true);
            Assert.AreEqual(12, a.RemoveMagazine());
            Assert.IsFalse(a.MagazineInserted);
            Assert.IsTrue(a.TryFire(), "Nabój w komorze strzela także bez magazynka");
            a = new WeaponAmmo(30, 12, true);
            a.RemoveMagazine();
            a.InsertMagazine(30);
            Assert.AreEqual(31, a.Total);
        }

        [Test]
        public void Ammo_EmptyReload_NeedsBoltRelease()
        {
            var a = new WeaponAmmo(30, 0, false);
            a.RemoveMagazine();
            a.InsertMagazine(30);
            Assert.IsFalse(a.Chambered);
            a.ReleaseBolt();
            Assert.AreEqual("29+1", a.ToString());
        }

        [Test]
        public void Ammo_CanReload_OnlyWhenNotFull()
        {
            Assert.IsFalse(new WeaponAmmo(30, 30, true).CanReload);
            Assert.IsTrue(new WeaponAmmo(30, 29, true).CanReload);
            Assert.IsTrue(new WeaponAmmo(30, 30, false).CanReload);
        }

        [Test]
        public void Plan_Tactical_StowsOldMagazine_NoBoltRelease()
        {
            var phases = ReloadPlan.Build(magazineHasRounds: true, chambered: true).Select(s => s.Phase).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                ReloadPhase.Unshoulder, ReloadPhase.PullMagazine, ReloadPhase.ToPouch, ReloadPhase.SwapInPouch,
                ReloadPhase.ToWeapon, ReloadPhase.Insert, ReloadPhase.Reshoulder,
            }, phases);
        }

        [Test]
        public void Plan_Empty_DropsMagazine_ReleasesBolt()
        {
            var steps = ReloadPlan.Build(magazineHasRounds: false, chambered: false);
            CollectionAssert.AreEqual(new[]
            {
                ReloadPhase.Unshoulder, ReloadPhase.TakeFromPouch, ReloadPhase.ToWeapon, ReloadPhase.Insert,
                ReloadPhase.BoltRelease, ReloadPhase.Reshoulder,
            }, steps.Select(s => s.Phase).ToArray());
            Assert.AreEqual(ReloadPoint.Pouch, steps[0].To, "Z pustego dłoń idzie prosto do ładownicy");
        }

        [Test]
        public void Plan_HandPathIsContinuous_AndOnlyLastStepReshoulders()
        {
            foreach (var (rounds, chambered) in new[] { (true, true), (true, false), (false, true), (false, false) })
            {
                var steps = ReloadPlan.Build(rounds, chambered);
                for (int i = 1; i < steps.Count; i++)
                    Assert.AreEqual(steps[i - 1].To, steps[i].From, $"Skok dłoni między {steps[i - 1].Phase} a {steps[i].Phase}");
                for (int i = 0; i < steps.Count - 1; i++)
                {
                    Assert.AreEqual(0f, steps[i].Shoulder);
                    Assert.AreEqual(0f, steps[i].LeftHand);
                }
                Assert.AreEqual(1f, steps[steps.Count - 1].Shoulder);
                Assert.AreEqual(1f, steps[steps.Count - 1].LeftHand);
            }
        }

        [Test]
        public void Plan_Durations_RealisticAndScaled()
        {
            float tactical = ReloadPlan.TotalDuration(ReloadPlan.Build(true, true));
            float empty = ReloadPlan.TotalDuration(ReloadPlan.Build(false, false));
            Assert.That(tactical, Is.InRange(1.5f, 3.5f));
            Assert.That(empty, Is.InRange(1.5f, 3.5f));
            Assert.AreEqual(tactical * 2f, ReloadPlan.TotalDuration(ReloadPlan.Build(true, true, 2f)), 1e-4f);
        }
    }
}
