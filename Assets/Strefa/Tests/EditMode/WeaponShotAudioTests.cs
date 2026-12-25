using NUnit.Framework;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Tests
{
    public class WeaponShotAudioTests
    {
        [TestCase("Rifle_AR15")]
        [TestCase("Rifle_M16_TorPrzeszkod")]
        public void BankIsConnected(string name)
        {
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Strefa/Generated/Weapons/" + name + ".asset");
            Assert.IsNotNull(def);
            Assert.AreEqual(3, def.ShotClips.Length);
            foreach (var clip in def.ShotClips)
            {
                Assert.IsTrue(clip != null && clip.samples > 100 && clip.channels == 1);
            }
            Assert.IsTrue(def.ActionClip != null && def.SuppressedClip != null && def.ShotVolume > 0);
        }

        [Test]
        public void ResponseIsBounded()
        {
            Assert.AreEqual(1f, WeaponShotAudio.Level(6f));
            Assert.Less(WeaponShotAudio.Level(2f), WeaponShotAudio.Level(8f));
            Assert.LessOrEqual(WeaponShotAudio.Level(800f), 1.3f);
            Assert.AreEqual(1f, WeaponShotAudio.Pitch(.004f, .004f));
            Assert.Less(WeaponShotAudio.Pitch(.008f,.004f), WeaponShotAudio.Pitch(.002f,.004f));
            Assert.LessOrEqual(WeaponShotAudio.Pitch(0f, .004f), 1.14f);
        }
    }
}
