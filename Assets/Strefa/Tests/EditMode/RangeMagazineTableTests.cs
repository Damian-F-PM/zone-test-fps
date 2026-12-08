using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Editor.WeaponParts;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Stół strzelecki na strzelnicy: dobór magazynków do broni.</summary>
    public class RangeMagazineTableTests
    {
        private static MagazineDefinition Mag(string id, int capacity, string ammo)
        {
            var m = ScriptableObject.CreateInstance<MagazineDefinition>();
            m.name = id;
            m.Capacity = capacity;
            m.DefaultAmmo = ammo;
            return m;
        }

        [Test]
        public void Matching_ChecksCapacityAndCaliber()
        {
            var stanag30 = Mag("stanag30", 30, "Ammo.556x45.FMJ");
            var stanag20 = Mag("stanag20", 20, "Ammo.556x45.FMJ");
            var ak30 = Mag("ak30", 30, "Ammo.545x39.Std");
            var all = new[] { stanag30, stanag20, ak30 };
            CollectionAssert.AreEqual(new[] { stanag30 }, MagazineRules.Matching(all, 30, "Ammo.556x45"));
            CollectionAssert.AreEqual(new[] { stanag20 }, MagazineRules.Matching(all, 20, "Ammo.556x45"));
            CollectionAssert.AreEqual(new[] { ak30 }, MagazineRules.Matching(all, 30, "Ammo.545x39"));
            CollectionAssert.IsEmpty(MagazineRules.Matching(all, 17, "Ammo.9x19"));
        }

        [Test]
        public void EveryWeaponOnTheRack_HasMagazinesForTheTable()
        {
            var mags = ItemCatalogBuilder.Build().Items.OfType<MagazineDefinition>().ToList();
            foreach (var preset in WeaponPartCatalogBuilder.Build().Presets)
            {
                int capacity = preset.MagazineCapacity > 0 ? preset.MagazineCapacity : 30;
                Assert.IsNotEmpty(MagazineRules.Matching(mags, capacity, preset.Caliber), $"{preset.name}: brak magazynka {preset.Caliber}, {capacity} nab.");
            }
        }
    }
}
