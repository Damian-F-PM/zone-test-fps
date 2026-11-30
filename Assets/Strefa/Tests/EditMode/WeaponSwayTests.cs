using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.WeaponParts;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponSwayTests
    {
        [Test]
        public void Player_HasVitalsAndSway()
        {
            var player = PlayerBuilder.Build(null);
            try
            {
                var vitals = player.GetComponent<PlayerVitals>();
                Assert.IsNotNull(vitals);
                Assert.IsNotNull(player.GetComponent<WeaponSway>());
                Assert.IsNotNull(vitals.Get<HeartRateStatus>());
                Assert.IsNotNull(vitals.Get<LongFatigueStatus>());
                Assert.IsNotNull(vitals.Get<ArmFatigueStatus>());
            }
            finally { Object.DestroyImmediate(player); }
        }

        [Test]
        public void Suppressor_IncreasesHoldMoment()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            var rig = WeaponBuilder.BuildCarbine(def, null, null);
            try
            {
                float bare = rig.HoldMoment, mass = rig.Mass;
                Assert.AreEqual(rig.MassOverride * rig.CenterOfMassOverride, bare, 1e-4f, "Broń z podzespołów liczy moment z części");
                var suppressor = WeaponPartCatalogBuilder.Build().Get("suppressor_556");
                var modular = rig.GetComponent<ModularWeapon>();
                Assert.IsTrue(modular.Assembly.TryInstallAt("barrel/muzzle", suppressor.CreateItem(), out string reason), reason);
                modular.Rebuild();
                Assert.Greater(rig.HoldMoment, bare + 0.3f, "Tłumik na końcu lufy mocno zwiększa moment");
                Assert.AreEqual(mass + 0.5f, rig.Mass, 1e-4f);
            }
            finally { Object.DestroyImmediate(rig.gameObject); Object.DestroyImmediate(def); }
        }

        [Test]
        public void Handler_AppliesVitalsOffsetToPose()
        {
            var go = new GameObject("handler");
            try
            {
                var handler = go.AddComponent<WeaponHandler>();
                Vector3 before = handler.ShoulderPosition;
                Quaternion beforeRot = handler.SwayRotation;
                handler.SetVitalsSway(Quaternion.Euler(2f, 0f, 0f), new Vector3(0f, -0.03f, 0f), new Vector3(0.004f, 0f, 0f), 0.6f, 0.6f);
                Assert.AreEqual(-0.03f, handler.ShoulderPosition.y - before.y, 1e-5f);
                Assert.AreEqual(2f, Quaternion.Angle(beforeRot, handler.SwayRotation), 1e-3f);
                Assert.AreEqual(0.004f, handler.AdsEyeOffset.x, 1e-6f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Layers_AtRest_AreSmall()
        {
            var go = new GameObject("vitals");
            try
            {
                var vitals = go.AddComponent<PlayerVitals>();
                vitals.Model.Tick(new ExertionContext { WalkSpeed = 2.5f, SprintSpeed = 5f }, 0.02f);
                float max = 0f;
                foreach (var layer in WeaponSway.DefaultLayers())
                    for (int i = 0; i < 200; i++) max = Mathf.Max(max, layer.Evaluate(vitals, i * 0.02f, 0.02f).magnitude);
                Assert.Less(max, 0.2f, "W spoczynku zostaje tylko delikatny oddech");

                vitals.Get<HeartRateStatus>().Value = 175f;
                vitals.Get<ArmFatigueStatus>().Value = 1f;
                vitals.Model.Tick(new ExertionContext { WalkSpeed = 2.5f, SprintSpeed = 5f, WeaponRaised = true }, 0.001f);
                float tired = 0f;
                foreach (var layer in WeaponSway.DefaultLayers())
                    for (int i = 0; i < 200; i++) tired = Mathf.Max(tired, layer.Evaluate(vitals, i * 0.02f, 0.02f).magnitude);
                Assert.Greater(tired, 1f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
