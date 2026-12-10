using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Editor.Wounds;
using Strefa.Enemies;
using Strefa.Inventory;
using Strefa.Vitals;
using Strefa.Weapons;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    public class EnemyTests
    {
        private ItemCatalog _c;
        private WoundCatalog _w;

        [SetUp]
        public void SetUp()
        {
            _c = ItemCatalogBuilder.Build();
            _w = WoundCatalogBuilder.Build();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
            foreach (var w in _w.Wounds) Object.DestroyImmediate(w);
            Object.DestroyImmediate(_w);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();

        private static float Energy(string caliber)
        {
            Assert.IsTrue(AmmoRecoilTable.TryMuzzleEnergy(caliber, out float e), caliber);
            return e;
        }

        // --- Energia pocisku i pancerz ---

        [Test]
        public void MuzzleEnergy_FromBulletMassAndVelocity()
        {
            Assert.AreEqual(0.5f * 0.004f * 940f * 940f, Energy("Ammo.556x45.FMJ"), 1f);
            Assert.AreEqual(0.5f * 0.008f * 360f * 360f, Energy("Ammo.9x19"), 1f);
            Assert.IsFalse(AmmoRecoilTable.TryMuzzleEnergy("Ammo.Unknown", out _));
        }

        [Test]
        public void Plate_StopsRifleAndPistol_ButNot762x51()
        {
            float plate = ItemCatalogBuilder.PlateProtection;
            var rifle = HitResolver.Resolve(BodyPart.Torso, CriticalKind.Heart, Energy("Ammo.556x45"), plate);
            Assert.IsTrue(rifle.Stopped);
            Assert.AreEqual(Ballistics.Bruise, rifle.WoundId);
            Assert.IsFalse(rifle.Lethal, "płyta zatrzymała kulę przed sercem");
            Assert.IsTrue(HitResolver.Resolve(BodyPart.Torso, CriticalKind.None, Energy("Ammo.762x39"), plate).Stopped);
            Assert.IsTrue(HitResolver.Resolve(BodyPart.Torso, CriticalKind.None, Energy("Ammo.9x19"), plate).Stopped);
            var battle = HitResolver.Resolve(BodyPart.Torso, CriticalKind.Heart, Energy("Ammo.762x51"), plate);
            Assert.IsFalse(battle.Stopped, "7,62×51 przebija płytę");
            Assert.IsTrue(battle.Lethal);
        }

        [Test]
        public void SoftArmor_StopsPistolOnly()
        {
            float soft = ItemCatalogBuilder.SoftProtection;
            Assert.AreEqual(Ballistics.Bruise, HitResolver.Resolve(BodyPart.Torso, CriticalKind.None, Energy("Ammo.9x19"), soft).WoundId);
            Assert.AreEqual(Ballistics.Bruise, HitResolver.Resolve(BodyPart.Torso, CriticalKind.None, Energy("Ammo.45acp"), soft).WoundId);
            var rifle = HitResolver.Resolve(BodyPart.Torso, CriticalKind.None, Energy("Ammo.545x39"), soft);
            Assert.IsFalse(rifle.Stopped);
            Assert.AreEqual(Ballistics.Gunshot, rifle.WoundId);
        }

        [Test]
        public void Criticals_BrainHeartKill_LungNeckBleed_NoArmorGunshot()
        {
            float e = Ballistics.DefaultEnergy;
            Assert.IsTrue(HitResolver.Resolve(BodyPart.Head, CriticalKind.Brain, e, 0f).Lethal);
            Assert.IsTrue(HitResolver.Resolve(BodyPart.Torso, CriticalKind.Heart, e, 0f).Lethal);
            var lung = HitResolver.Resolve(BodyPart.Torso, CriticalKind.Lung, e, 0f);
            Assert.AreEqual(Ballistics.Artery, lung.WoundId);
            Assert.IsFalse(lung.Lethal);
            Assert.AreEqual(Ballistics.Artery, HitResolver.Resolve(BodyPart.Head, CriticalKind.Neck, e, 0f).WoundId);
            var leg = HitResolver.Resolve(BodyPart.LeftLeg, CriticalKind.None, e, 0f);
            Assert.AreEqual(Ballistics.Gunshot, leg.WoundId);
            Assert.AreEqual(BodyPart.LeftLeg, leg.Part);
        }

        [Test]
        public void ArmorZone_ChestFromBehindIsBack()
        {
            Assert.IsTrue(Ballistics.FromBehind(Vector3.forward, Vector3.forward));
            Assert.IsFalse(Ballistics.FromBehind(Vector3.back, Vector3.forward));
            Assert.AreEqual(BodyZone.Back, Ballistics.ArmorZone(BodyZone.Chest, true));
            Assert.AreEqual(BodyZone.Chest, Ballistics.ArmorZone(BodyZone.Chest, false));
            Assert.AreEqual(BodyZone.LeftThigh, Ballistics.ArmorZone(BodyZone.LeftThigh, true));
            Assert.AreEqual(BodyZone.Back, Ballistics.ArmorZone(BodyZone.Abdomen, true));
        }

        [Test]
        public void CriticalSpheres_RayFindsHeartOrLungOrNothing()
        {
            var spheres = new[]
            {
                new CriticalSphere(CriticalKind.Heart, new Vector3(-0.03f, 0.12f, 0.03f), 0.05f),
                new CriticalSphere(CriticalKind.Lung, new Vector3(-0.08f, 0.16f, 0f), 0.065f),
                new CriticalSphere(CriticalKind.Lung, new Vector3(0.08f, 0.16f, 0f), 0.065f),
            };
            Assert.AreEqual(CriticalKind.Heart, HitResolver.FirstCritical(new Vector3(0f, 0.12f, 0.12f), Vector3.back, spheres));
            Assert.AreEqual(CriticalKind.Lung, HitResolver.FirstCritical(new Vector3(0.08f, 0.16f, 0.12f), Vector3.back, spheres));
            Assert.AreEqual(CriticalKind.None, HitResolver.FirstCritical(new Vector3(0f, 0.30f, 0.12f), Vector3.back, spheres));
            Assert.AreEqual(CriticalKind.None, HitResolver.FirstCritical(new Vector3(0f, 0.12f, 0.12f), Vector3.forward, spheres), "kula leci od strefy");
            Assert.AreEqual(0f, HitResolver.RaySphere(Vector3.zero, Vector3.forward, Vector3.zero, 0.1f), "start w środku");
        }

        // --- Rany przeciwnika ---

        private EnemyVitals Hit(params (string id, BodyPart part)[] hits)
        {
            var v = new EnemyVitals();
            foreach (var (id, part) in hits) v.Apply(new HitOutcome(id, part, false, false, CriticalKind.None), _w);
            return v;
        }

        [Test]
        public void Vitals_TwoTorsoGunshotsKnockDown_OneLegGunshotNot()
        {
            Assert.IsFalse(Hit(("gunshot", BodyPart.LeftLeg)).Down, "jeden postrzał nogi nie powala");
            var two = Hit(("gunshot", BodyPart.Torso), ("gunshot", BodyPart.Torso));
            Assert.IsTrue(two.Downed, "padł z bólu: ranny na ziemi, nie martwy");
            Assert.IsFalse(two.Dead);
            Assert.Greater(two.Severity, 0.8f);
            Assert.AreEqual(2, two.Wounds.Wounds.Count, "te same rany co u gracza");
            for (int i = 0; i < 2000 && !two.Dead; i++) two.Tick(0.5f);
            Assert.IsTrue(two.Dead, "ranny na ziemi wykrwawia się w kilka minut");
            Assert.AreEqual("wykrwawienie", two.Cause);
        }

        [Test]
        public void Vitals_BloodLossDowns()
        {
            var v = Hit(("gunshot", BodyPart.LeftLeg));
            for (int i = 0; i < 2000 && !v.Downed; i++) v.Tick(0.5f);
            Assert.IsTrue(v.Downed, "utrata krwi powala, zanim zabije");
            Assert.IsFalse(v.Dead);
        }

        [Test]
        public void Vitals_ArmorBruisesNeedMany()
        {
            Assert.IsFalse(Hit(("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso)).Down);
            Assert.IsTrue(Hit(("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso), ("bruise", BodyPart.Torso)).Downed);
        }

        [Test]
        public void Vitals_LethalKillsAtOnce_ArteryBleedsOut()
        {
            var v = new EnemyVitals();
            v.Apply(new HitOutcome("gunshot", BodyPart.Head, true, false, CriticalKind.Brain), _w);
            Assert.IsTrue(v.Dead);

            var artery = Hit(("artery", BodyPart.Torso));
            Assert.IsFalse(artery.Dead);
            for (int i = 0; i < 400 && !artery.Dead; i++) artery.Tick(0.5f);
            Assert.IsTrue(artery.Dead, "krwotok: kilka minut");
            Assert.AreEqual("wykrwawienie", artery.Cause);
        }

        // --- Pancerz jako dane ---

        [Test]
        public void PlateCarrier_PlatesFrontBack_SoftOnBelly_HelmetSoft()
        {
            var worn = new WornSet();
            Assert.IsTrue(worn.TryWear(New("plate_carrier")));
            Assert.IsTrue(worn.TryWear(New("helmet")));
            var p = _c.BallisticProtection;
            Assert.AreEqual(ItemCatalogBuilder.PlateProtection, worn.ZoneTotals(BodyZone.Chest).Get(p), 1e-3f);
            Assert.AreEqual(ItemCatalogBuilder.PlateProtection, worn.ZoneTotals(BodyZone.Back).Get(p), 1e-3f);
            Assert.AreEqual(ItemCatalogBuilder.SoftProtection, worn.ZoneTotals(BodyZone.Abdomen).Get(p), 1e-3f);
            Assert.AreEqual(ItemCatalogBuilder.SoftProtection, worn.ZoneTotals(BodyZone.Head).Get(p), 1e-3f);
            Assert.IsFalse(worn.ZoneTotals(BodyZone.LeftThigh).Values.ContainsKey(p), "nogi bez pancerza");
        }

        // --- Przeszukanie ciała ---

        [Test]
        public void CorpseSearch_RearPouchAndCoveredPocketsAreSlow()
        {
            var worn = new WornSet();
            foreach (var id in new[] { "shirt", "pants_cargo", "plate_carrier", "belt_rear_pouch" }) Assert.IsTrue(worn.TryWear(New(id)), id);
            var spots = CorpseSearch.Spots(worn);
            var rear = spots.Single(s => s.Owner.Definition.Id == "belt_rear_pouch");
            Assert.AreEqual(BodyZone.Back, rear.Zone);
            Assert.IsTrue(rear.Hidden, "ładownica na plecach leży pod ciałem");
            Assert.IsFalse(spots.First(s => s.Pocket.Spec.Id == "hip_left").Hidden);
            Assert.IsTrue(spots.Single(s => s.Owner.Definition.Id == "shirt").Hidden, "kieszeń koszuli pod kamizelką");
            Assert.AreEqual(3f, CorpseSearch.StepTime(1f, true), 1e-5f);
            Assert.AreEqual(1f, CorpseSearch.StepTime(1f, false), 1e-5f);
        }

        [Test]
        public void CorpseSearch_BackpackDetachedNotSearchedOnBody()
        {
            var worn = new WornSet();
            var pack = New("backpack_small");
            Assert.IsTrue(worn.TryWear(New("pants_cargo")));
            Assert.IsTrue(worn.TryWear(pack));
            Assert.AreSame(pack, CorpseSearch.Backpack(worn));
            Assert.IsFalse(CorpseSearch.Spots(worn).Any(s => s.Owner == pack), "komory plecaka przeszukuje się po odpięciu, nie na ciele");
        }

        [Test]
        public void SoldierLoadout_KeyInRearPouch()
        {
            var items = _c.EnemyLoadout("loadout_enemy_soldier").CreateItems();
            var worn = new WornSet();
            foreach (var i in items) Assert.IsTrue(worn.TryWear(i), i.Definition.Id);
            var rear = CorpseSearch.Spots(worn).Single(s => s.Zone == BodyZone.Back);
            Assert.IsTrue(rear.Pocket.Items.Any(i => i.Definition.Id == "key_shed"));
            Assert.IsNotNull(_c.EnemyLoadout("loadout_enemy_bandit"));
            Assert.IsNotNull(CorpseSearch.Backpack(WornOf("loadout_enemy_packer")), "tragarz ma plecak");
        }

        private WornSet WornOf(string loadout)
        {
            var worn = new WornSet();
            foreach (var i in _c.EnemyLoadout(loadout).CreateItems()) worn.TryWear(i);
            return worn;
        }

        // --- Klucz do drzwi ---

        [Test]
        public void Door_KeyOpensMatchingLockSilently()
        {
            var door = new DoorModel(new DoorSpec { KeyId = "shed" });
            var wrong = door.UseKey("other");
            Assert.IsFalse(wrong.Opened);
            Assert.AreEqual(DoorLock.Locked, door.Lock);
            var right = door.UseKey("shed");
            Assert.IsTrue(right.Opened);
            Assert.AreEqual(0f, right.Noise);
            Assert.AreEqual(DoorLock.Unlocked, door.Lock);
            Assert.IsFalse(new DoorModel(new DoorSpec()).UseKey("").Opened, "drzwi bez klucza");
        }
    }
}
