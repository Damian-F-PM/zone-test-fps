using System;
using NUnit.Framework;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class MalfunctionTests
    {
        [Test]
        public void Schedule_NeverByDefault()
        {
            var s = new MalfunctionSchedule();
            for (int i = 0; i < 1000; i++) Assert.IsFalse(s.Tick());
        }

        [Test]
        public void Schedule_FiresOnNthShotOnce()
        {
            var s = new MalfunctionSchedule();
            s.Set(3);
            Assert.IsFalse(s.Tick());
            Assert.IsFalse(s.Tick());
            Assert.IsTrue(s.Tick());
            Assert.AreEqual(-1, s.RoundsUntilNext);
            Assert.IsFalse(s.Tick());
        }

        [Test]
        public void Catalog_StagesMatchMechanics()
        {
            Assert.AreEqual(MalfunctionStage.BeforeFire, MalfunctionCatalog.StageOf(MalfunctionType.FailureToFire));
            Assert.AreEqual(MalfunctionStage.AfterFire, MalfunctionCatalog.StageOf(MalfunctionType.FailureToEject));
            Assert.AreEqual(MalfunctionStage.AfterFire, MalfunctionCatalog.StageOf(MalfunctionType.DoubleFeed));
            foreach (MalfunctionType t in Enum.GetValues(typeof(MalfunctionType)))
                Assert.IsFalse(string.IsNullOrEmpty(MalfunctionCatalog.DisplayName(t)));
            foreach (MalfunctionCause c in Enum.GetValues(typeof(MalfunctionCause)))
                Assert.IsFalse(string.IsNullOrEmpty(MalfunctionCatalog.DisplayName(c)));
        }

        [Test]
        public void ShotEvent_RejectsMalfunctionFromWrongStage()
        {
            Assert.Throws<ArgumentException>(() => new ShotEvent().Block(MalfunctionType.FailureToFire, MalfunctionCause.Ammunition));
        }

        [Test]
        public void Ammo_FireAndFeedSeparately_FeedCanBeSkipped()
        {
            var a = new WeaponAmmo(30, 5, true);
            Assert.IsTrue(a.FireChambered());
            Assert.AreEqual("5+0", a.ToString(), "Bez dosłania (np. łuska w oknie) komora zostaje pusta");
            Assert.IsTrue(a.Feed());
            Assert.AreEqual("4+1", a.ToString());
            Assert.IsFalse(a.Feed(), "Pełna komora: nic do dosłania");
        }
    }
}
