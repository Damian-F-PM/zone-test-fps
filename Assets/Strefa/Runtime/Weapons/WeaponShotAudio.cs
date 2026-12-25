using UnityEngine;

namespace Strefa.Weapons
{
    // FPP. Separate voices keep the tails and delayed action of earlier shots intact.
    public sealed class WeaponShotAudio
    {
        private readonly AudioSource[] _voices = new AudioSource[16];
        private int _next;

        public static float Level(float momentum) =>
            Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, momentum) / 6f), .45f, 1.3f);

        public static float Pitch(float duration, float reference) =>
            Mathf.Clamp(Mathf.Pow(reference / Mathf.Max(.0001f, duration), .12f), .86f, 1.14f);

        public void Play(GameObject owner, WeaponRig rig, float momentum, int number)
        {
            var def = rig.Definition;
            if (def == null || def.ShotVolume <= 0f || def.Forcing == null) return;
            var clips = def.ShotClips;
            var shot = rig.SuppressorAttached ? def.SuppressedClip : null;
            if (shot == null && clips != null && clips.Length > 0)
                shot = clips[(number - 1) % clips.Length];
            if (shot == null) return;

            var force = def.Forcing;
            float volume = Mathf.Clamp01(def.ShotVolume * Level(momentum));
            Voice(owner, shot, volume * (rig.SuppressorAttached ? .42f : 1f),
                  Pitch(force.PrimaryDuration, .004f), 0f);
            if (def.ActionClip != null && force.SecondaryShare > 0 && force.SecondaryDuration > 0)
                Voice(owner, def.ActionClip, volume * Mathf.Clamp01(force.SecondaryShare),
                      Pitch(force.SecondaryDuration, .020f), Mathf.Max(0f, force.SecondaryDelay));
        }

        private void Voice(GameObject owner, AudioClip clip, float gain, float pitch, float delay)
        {
            int index = _next;
            _next = (_next + 1) % _voices.Length;
            var source = _voices[index];
            if (source == null)
            {
                source = _voices[index] = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            source.Stop();
            source.clip = clip;
            source.volume = gain;
            source.pitch = pitch;
            if (delay > 0) source.PlayDelayed(delay);
            else source.Play();
        }
    }
}
