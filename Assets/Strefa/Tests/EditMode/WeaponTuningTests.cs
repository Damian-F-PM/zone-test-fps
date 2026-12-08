using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponTuningTests
    {
        [Test]
        public void ExtremeSpread_IsLargestPairDistance()
        {
            var hits = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0f, 0.04f) };
            Assert.AreEqual(0.05f, RangeTarget.ExtremeSpread(hits), 1e-5f);
            Assert.AreEqual(0f, RangeTarget.ExtremeSpread(new List<Vector2>()));
        }

        [Test]
        public void HandlingFor_UsesOverrideOnlyForItsBuild()
        {
            var baseDef = ScriptableObject.CreateInstance<WeaponDefinition>();
            var own = ScriptableObject.CreateInstance<WeaponDefinition>();
            try
            {
                baseDef.HandlingOverrides.Add(new WeaponDefinition.HandlingOverride { Build = "AK-74", Handling = own });
                Assert.AreSame(own, baseDef.HandlingFor("AK-74"));
                Assert.AreSame(baseDef, baseDef.HandlingFor("AR-15"));
                Assert.AreSame(baseDef, baseDef.HandlingFor(null));
            }
            finally { Object.DestroyImmediate(baseDef); Object.DestroyImmediate(own); }
        }
    }
}
