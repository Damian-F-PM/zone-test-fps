using NUnit.Framework;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    public class MovementAudioTests
    {
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator PlayerStartsWithMovementAudio()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Assets/Strefa/Scenes/TestGym.unity");
            yield return null;
            var player = Object.FindFirstObjectByType<FootstepNoise>();
            Assert.IsNotNull(player);
            Assert.IsTrue(player.TryGetComponent<MovementAudio>(out var audio));
            Assert.IsTrue(audio.isActiveAndEnabled);
            Assert.AreEqual(2, System.Array.FindAll(player.GetComponents<AudioSource>(), s => s.loop && s.clip != null).Length);
        }

        [Test]
        public void AllSamplesImportedAndSurfaceOverrideWorks()
        {
            var clips = Resources.LoadAll<AudioClip>("Strefa/Movement");
            Assert.AreEqual(32, clips.Length);
            foreach (var clip in clips) Assert.Greater(clip.samples, 1000, clip.name);
            var floor = new GameObject("Greybox_Floor");
            try
            {
                var c = floor.AddComponent<BoxCollider>();
                Assert.AreEqual(GroundSound.Stone, MovementAudio.Resolve(c));
                floor.name = "Grass";
                Assert.AreEqual(GroundSound.Soft, MovementAudio.Resolve(c));
                floor.name = "Metal";
                Assert.AreEqual(GroundSound.Metal, MovementAudio.Resolve(c));
                floor.name = "Wood";
                Assert.AreEqual(GroundSound.Wood, MovementAudio.Resolve(c));
                floor.AddComponent<FootstepSurface>().Surface = GroundSound.Snow;
                Assert.AreEqual(GroundSound.Snow, MovementAudio.Resolve(c));
            }
            finally { Object.Destroy(floor); }
        }

        [Test]
        public void AmbientAndMovementDoNotEmitExtraNoise()
        {
            var obj = new GameObject("MovementAudioTest");
            int events = 0;
            void Count(NoiseEvent e) => events++;
            NoiseBus.Emitted += Count;
            try
            {
                var audio = obj.AddComponent<MovementAudio>();
                var sources = obj.GetComponents<AudioSource>();
                Assert.AreEqual(2, System.Array.FindAll(sources, s => s.loop && s.clip != null).Length);
                audio.Step(obj.transform.position, 5, true);
                Assert.AreEqual(0, events);
                NoiseBus.Emit(obj.transform.position, 6, "lądowanie");
                Assert.AreEqual(1, events);
                audio.enabled = false;
                Assert.IsFalse(System.Array.Exists(sources, s => s.isPlaying));
            }
            finally { NoiseBus.Emitted -= Count; Object.Destroy(obj); }
        }
    }
}
