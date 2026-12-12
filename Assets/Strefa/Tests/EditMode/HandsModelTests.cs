using NUnit.Framework;
using Strefa.Inventory;
using Strefa.Player.Hands;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class HandsModelTests
    {
        private readonly object _backpack = new object(), _bench = new object(), _pockets = new object(), _gunsmith = new object();

        private static void AssertTargets(WeaponAnchorTargets t, float sling, float right, float shoulder, float left)
        {
            Assert.AreEqual(sling, t.Sling, 1e-4f, "pas");
            Assert.AreEqual(right, t.RightHand, 1e-4f, "prawa");
            Assert.AreEqual(shoulder, t.Shoulder, 1e-4f, "kolba");
            Assert.AreEqual(left, t.LeftHand, 1e-4f, "lewa");
        }

        [Test]
        public void BezŻądań_BrońWObuRękach()
        {
            var m = new HandsModel();
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
            Assert.AreEqual(WeaponHold.BothHands, m.Hold);
            Assert.AreEqual(HandState.WeaponGrip, m.StateOf(Hand.Right));
            Assert.AreEqual(HandState.WeaponForend, m.StateOf(Hand.Left));
            Assert.IsNull(m.StanceOverride);
        }

        [Test]
        public void ObieRęce_BrońNaPas_PoZwolnieniuWRękach()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimBothHands(_backpack));
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
            Assert.AreEqual(WeaponHold.Slung, m.Hold);
            Assert.AreEqual(HandState.Busy, m.StateOf(Hand.Left));
            m.Release(_backpack);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
            Assert.AreEqual(0, m.ClaimCount);
        }

        [Test]
        public void ZwolnienieZPrzekazaniem_BrońZostajeNaPasie()
        {
            var m = new HandsModel();
            m.ClaimBothHands(_backpack);
            m.Release(_backpack, keepSlung: true);
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
            // Kieszenie (cele bezpośrednie) zdejmują potem broń z pasa same.
            m.SetDirect(WeaponAnchorTargets.Ready);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
        }

        [Test]
        public void SamPas_NieRuszaDłoni()
        {
            var m = new HandsModel();
            m.ClaimSling(_gunsmith);
            AssertTargets(m.Targets, 1f, 1f, 1f, 1f);
            Assert.AreEqual(WeaponHold.Slung, m.Hold);
            m.Release(_gunsmith);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
        }

        [Test]
        public void LewaZajęta_KolbaZostajeWDołku()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimHand(_pockets, Hand.Left, HandUse.Reach));
            AssertTargets(m.Targets, 0f, 1f, 1f, 0f);
            Assert.AreEqual(WeaponHold.RightOnly, m.Hold);
            Assert.AreEqual(HandState.Reach, m.StateOf(Hand.Left));
            Assert.AreEqual(HandState.WeaponGrip, m.StateOf(Hand.Right));
        }

        [Test]
        public void PrawaZajęta_BrońWLewejZaŁoże()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimHand(_pockets, Hand.Right, HandUse.Item));
            AssertTargets(m.Targets, 0f, 0f, 0f, 1f);
            Assert.AreEqual(WeaponHold.LeftOnly, m.Hold);
            Assert.AreEqual(HandState.Item, m.StateOf(Hand.Right));
            Assert.AreEqual(HandState.WeaponForend, m.StateOf(Hand.Left));
        }

        [Test]
        public void ObiePojedynczeRęceZajęte_BrońNaPas()
        {
            var m = new HandsModel();
            m.ClaimHand(_pockets, Hand.Right, HandUse.Item);
            m.ClaimHand(_bench, Hand.Left, HandUse.Reach);
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
        }

        [Test]
        public void RękaInnegoWłaściciela_Odmowa()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimHand(_pockets, Hand.Left, HandUse.Reach));
            Assert.IsFalse(m.ClaimHand(_bench, Hand.Left, HandUse.Item));
            Assert.IsFalse(m.ClaimBothHands(_backpack));
            Assert.AreSame(_pockets, m.OwnerOf(Hand.Left));
            // Ten sam właściciel zmienia swoje żądanie.
            Assert.IsTrue(m.ClaimHand(_pockets, Hand.Left, HandUse.Item));
            Assert.AreEqual(HandState.Item, m.StateOf(Hand.Left));
        }

        [Test]
        public void DowolnaRęka_BierzeWolną()
        {
            var m = new HandsModel();
            m.ClaimHand(_bench, Hand.Left, HandUse.Reach);
            Assert.AreEqual(Hand.Right, m.ClaimAnyHand(_pockets, HandUse.Reach, Hand.Left));
            Assert.IsNull(m.ClaimAnyHand(_gunsmith, HandUse.Reach));
        }

        [Test]
        public void ObieRęceZajęte_DrugiSystemDwuręcznyDostajeSamPas()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimFreeHands(_backpack));
            Assert.IsFalse(m.ClaimFreeHands(_bench));
            m.Release(_backpack);
            // Stół dalej trzyma pas z wolnymi rękami: broń nie wraca do rąk w trakcie jego pracy.
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
            m.Release(_bench);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
        }

        [Test]
        public void DwaSystemyDwuręczneNaZmianę_BrońWracaPoOstatnim()
        {
            var m = new HandsModel();
            m.ClaimSling(_gunsmith);
            m.ClaimBothHands(_backpack);
            m.Release(_gunsmith);
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
            m.Release(_backpack);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
        }

        [Test]
        public void CeleBezpośrednie_OstatniZapisWygrywa()
        {
            var m = new HandsModel();
            m.SetDirectRightHand(0f);
            m.SetDirectAnchors(0f, 1f);
            AssertTargets(m.Targets, 0f, 0f, 0f, 1f);
            m.SetDirectSling(2f);
            Assert.AreEqual(1f, m.Targets.Sling, 1e-4f);
        }

        [Test]
        public void PasMaPierwszeństwoPrzedPojedyncząRęką()
        {
            var m = new HandsModel();
            m.ClaimHand(_pockets, Hand.Left, HandUse.Reach);
            m.ClaimSling(_gunsmith);
            Assert.AreEqual(1f, m.Targets.Sling, 1e-4f);
            Assert.AreEqual(WeaponHold.Slung, m.Hold);
            Assert.AreEqual(HandState.Reach, m.StateOf(Hand.Left));
        }

        [Test]
        public void Postawa_NajpóźniejszeŻądanieWygrywa_PotemBezpośrednia()
        {
            var m = new HandsModel();
            m.SetDirectStance(ReadyStance.LowReady);
            Assert.AreEqual(ReadyStance.LowReady, m.StanceOverride);
            m.ClaimStance(_pockets, ReadyStance.HighReady);
            m.ClaimStance(_bench, ReadyStance.Forward);
            Assert.AreEqual(ReadyStance.Forward, m.StanceOverride);
            m.Release(_bench);
            Assert.AreEqual(ReadyStance.HighReady, m.StanceOverride);
            m.Release(_pockets);
            Assert.AreEqual(ReadyStance.LowReady, m.StanceOverride);
        }

        [Test]
        public void PowtórzonaTaSamaPostawa_NieZmieniaKolejności()
        {
            var m = new HandsModel();
            m.ClaimStance(_pockets, ReadyStance.LowReady);
            m.ClaimStance(_bench, ReadyStance.HighReady);
            m.ClaimStance(_pockets, ReadyStance.LowReady); // co klatkę to samo
            Assert.AreEqual(ReadyStance.HighReady, m.StanceOverride);
        }

        [Test]
        public void ZwolnienieRęki_NieRuszaPasuIPostawy()
        {
            var m = new HandsModel();
            m.ClaimStance(_pockets, ReadyStance.LowReady);
            m.ClaimHand(_pockets, Hand.Right, HandUse.Reach);
            m.ReleaseHand(_pockets, Hand.Right);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
            Assert.AreEqual(ReadyStance.LowReady, m.StanceOverride);
            m.ReleaseHands(_pockets);
            Assert.AreEqual(ReadyStance.LowReady, m.StanceOverride);
            m.Release(_pockets);
            Assert.IsNull(m.StanceOverride);
        }

        [Test]
        public void NarzędzieNaPasieKieszeni_PlecakPrzejmujeIOddaje()
        {
            var m = new HandsModel();
            Assert.IsTrue(m.ClaimFreeHands(_pockets));     // narzędzie w dłoni: broń na pas
            Assert.IsFalse(m.ClaimFreeHands(_backpack));   // plecak w ręce: sam pas z wolnymi rękami
            m.ReleaseHands(_pockets, keepSlung: true);     // narzędzie schowane przy otwartym plecaku
            AssertTargets(m.Targets, 1f, 0f, 0f, 0f);
            m.Release(_backpack);
            AssertTargets(m.Targets, 0f, 1f, 1f, 1f);
        }

        [Test]
        public void ZwolnienieObcego_NicNieZmienia()
        {
            var m = new HandsModel();
            m.SetDirectRightHand(0f);
            m.Release(_bench);
            Assert.AreEqual(0f, m.Targets.RightHand, 1e-4f);
            Assert.IsFalse(m.Holds(_bench));
        }
    }
}
