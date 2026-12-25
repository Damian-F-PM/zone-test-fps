#if UNITY_EDITOR
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Strefa.Weapons;

namespace Strefa.Tests
{
    public class ShotPlaybackTests
    {
        [Test]
        public void FireUsesCurrentDefinitionAndDoesNotRetunePreviousShots()
        {
            var owner = new GameObject("ShotPlaybackTest");
            var def = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponDefinition>(
                "Assets/Strefa/Generated/Weapons/Rifle_AR15.asset"));
            var random = Random.state;
            try
            {
                var rig = owner.AddComponent<WeaponRig>();
                rig.Definition = def;
                rig.Muzzle = owner.transform;
                var handler = owner.AddComponent<WeaponHandler>();
                handler.Configure(null, null, null, null, rig, null);
                var shooter = owner.AddComponent<WeaponShooter>();
                shooter.Configure(null, handler);
                var fire = typeof(WeaponShooter).GetMethod("Fire", BindingFlags.Instance | BindingFlags.NonPublic);
                fire.Invoke(shooter, new object[] {rig});
                var voices = owner.GetComponents<AudioSource>();
                Assert.AreEqual(2, voices.Length);
                Assert.AreSame(def.ShotClips[0], voices[0].clip);
                Assert.AreSame(def.ActionClip, voices[1].clip);
                float level = voices[0].volume;
                Assert.Greater(level, 0f);
                def.Forcing.SecondaryShare = 0f;
                rig.SuppressorAttached = true;
                fire.Invoke(shooter, new object[] {rig});
                voices = owner.GetComponents<AudioSource>();
                Assert.AreEqual(3, voices.Length);
                Assert.AreSame(def.SuppressedClip, voices[2].clip);
                Assert.Less(voices[2].volume, level);
                Assert.AreEqual(level, voices[0].volume);
                Assert.AreEqual(2, shooter.ShotsFired);
                Assert.AreEqual(Time.time, handler.LastShotTime);
            }
            finally
            {
                Random.state = random;
                Object.Destroy(owner);
                Object.Destroy(def);
            }
        }
    }
}
#endif
