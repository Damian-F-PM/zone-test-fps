using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Hideout;
using Strefa.Editor.WeaponParts;
using Strefa.World;

namespace Strefa.Tests
{
    /// <summary>Ekran hideoutu: lista stacji z powodami, dla których stacja jest niedostępna (bez rysowania).</summary>
    public class HideoutTests
    {
        private static HideoutScreen Screen(HideoutWeapon weapon, bool skill = false) =>
            HideoutScreen.Build("Hideout", weapon, skill);

        private static HideoutScreen.Row Row(HideoutScreen s, HideoutAction action) => s.Rows.First(r => r.Action == action);

        [Test]
        public void Cleaning_IsOpen_ForDirtyM4A1_AndShowsItsDirt()
        {
            var c = WeaponPartCatalogBuilder.Build();
            var gun = c.Presets[1].Build();
            gun.Find("upper/bolt").GetState<Strefa.Devices.PartConditionState>().Dirt = 0.6f;
            var row = Row(Screen(HideoutWeapon.Of("M4A1", gun, FieldStripCatalogBuilder.Build())), HideoutAction.CleanWeapon);
            Assert.IsTrue(row.Enabled, row.Reason);
            StringAssert.Contains("M4A1", row.Text);
            StringAssert.Contains("60", row.Text);
        }

        [Test]
        public void Cleaning_IsClosed_WithoutAWeapon()
        {
            var row = Row(Screen(HideoutWeapon.Of("", null, FieldStripCatalogBuilder.Build())), HideoutAction.CleanWeapon);
            Assert.IsFalse(row.Enabled);
            Assert.IsNotEmpty(row.Reason);
        }

        [Test]
        public void Cleaning_IsClosed_WhenNoProcedureFits_AndNamesTheWeapon()
        {
            var gun = WeaponPartCatalogBuilder.Build().Presets[1].Build();
            var row = Row(Screen(HideoutWeapon.Of("AKM", gun, new Strefa.Weapons.FieldStripProcedure[0])), HideoutAction.CleanWeapon);
            Assert.IsFalse(row.Enabled);
            StringAssert.Contains("AKM", row.Reason);
        }

        [Test]
        public void Cleaning_IsClosed_ForAnIncompleteWeapon()
        {
            var gun = WeaponPartCatalogBuilder.Build().Presets[1].Build();
            gun.Remove(gun.Root, "upper");
            var row = Row(Screen(HideoutWeapon.Of("M4A1", gun, FieldStripCatalogBuilder.Build())), HideoutAction.CleanWeapon);
            Assert.IsFalse(row.Enabled);
        }

        [Test]
        public void QuickCleaning_NeedsTheSkill()
        {
            var weapon = HideoutWeapon.Of("M4A1", WeaponPartCatalogBuilder.Build().Presets[1].Build(), FieldStripCatalogBuilder.Build());
            Assert.IsFalse(Row(Screen(weapon), HideoutAction.QuickClean).Enabled);
            Assert.IsTrue(Row(Screen(weapon, skill: true), HideoutAction.QuickClean).Enabled);
        }
    }
}
