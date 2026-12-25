using UnityEngine;

namespace Strefa.World
{
    // One local listener per player. Never sends events back into AI perception.
    [DisallowMultipleComponent]
    public sealed class MovementAudio : MonoBehaviour
    {
        const string Root = "Strefa/Movement/";
        [Range(0, 1)] public float Movement = .38f;
        [Range(0, 1)] public float Ambience = .085f;
        private AudioSource _steps, _fabric, _equipment, _forest, _wind;
        private AudioClip[] _stone, _soft, _snow, _cloth, _gear, _leather;
        private int _step;
        private float _nextRoof, _shelter = 1, _lastLanding = -10;
        private readonly RaycastHit[] _hits = new RaycastHit[12];

        private AudioSource Source(string loop = null)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            if (loop != null)
            {
                source.loop = true;
                source.volume = 0;
                source.clip = Resources.Load<AudioClip>(Root + loop);
            }
            return source;
        }

        private static AudioClip[] Load(string name, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = Resources.Load<AudioClip>(Root + name + "/" + i);
            return clips;
        }

        private void Awake()
        {
            _stone = Load("Stone", 6); _soft = Load("Soft", 6); _snow = Load("Snow", 6);
            _cloth = Load("Cloth", 4); _gear = Load("Gear", 4); _leather = Load("Leather", 4);
            _steps = Source(); _fabric = Source(); _equipment = Source();
            _forest = Source("Forest"); _wind = Source("Wind");
        }

        private void OnEnable()
        {
            NoiseBus.Emitted += OnNoise;
            if (_forest.clip) _forest.Play();
            if (_wind.clip) _wind.Play();
        }

        private void OnDisable()
        {
            NoiseBus.Emitted -= OnNoise;
            _forest.Stop(); _wind.Stop(); _steps.Stop(); _fabric.Stop(); _equipment.Stop();
        }

        private Collider Trace(Vector3 start, Vector3 dir, float distance)
        {
            int n = Physics.RaycastNonAlloc(start, dir, _hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider best = null;
            for (int i = 0; i < n; i++)
            {
                var hit = _hits[i];
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(transform)) continue;
                distance = hit.distance;
                best = hit.collider;
            }
            return best;
        }

        private void Update()
        {
            if (Time.time >= _nextRoof)
            {
                _nextRoof = Time.time + .4f;
                _shelter = Trace(transform.position + Vector3.up, Vector3.up, 10f) ? .22f : 1f;
            }
            _forest.volume = Mathf.MoveTowards(_forest.volume, Ambience * _shelter, Time.deltaTime * .09f);
            _wind.volume = _forest.volume * .42f;
        }

        public static GroundSound Resolve(Collider ground)
        {
            if (!ground) return GroundSound.Stone;
            var surface = ground.GetComponentInParent<FootstepSurface>();
            if (surface) return surface.Surface;
            var renderer = ground.GetComponent<Renderer>();
            var mat = renderer ? renderer.sharedMaterial : null;
            var name = (ground.name + " " + (mat ? mat.name : "")).ToLowerInvariant();
            if (name.Contains("snow") || name.Contains("śnieg")) return GroundSound.Snow;
            if (name.Contains("metal") || name.Contains("steel") || name.Contains("grate")) return GroundSound.Metal;
            if (name.Contains("wood") || name.Contains("plank") || name.Contains("deska") || name.Contains("drewno")) return GroundSound.Wood;
            if (ground is TerrainCollider || name.Contains("grass") || name.Contains("dirt") || name.Contains("sand")
                || name.Contains("trawa") || name.Contains("piasek") || name.Contains("ziemia")) return GroundSound.Soft;
            return GroundSound.Stone;
        }

        private void Hit(AudioSource source, AudioClip[] bank, float gain)
        {
            var clip = bank[_step % bank.Length];
            if (clip && gain > 0) source.PlayOneShot(clip, Mathf.Clamp01(gain * Movement));
        }

        public void Step(Vector3 feet, float radius, bool rattle, bool landing = false)
        {
            if (!isActiveAndEnabled) return;
            var ground = Trace(feet + Vector3.up * .32f, Vector3.down, 1.15f);
            var kind = Resolve(ground);
            float gain = landing ? 1.25f : Mathf.Clamp(Mathf.Sqrt(radius / 8f), .22f, 1.15f);
            var bank = kind == GroundSound.Soft ? _soft : kind == GroundSound.Snow ? _snow :
                       kind == GroundSound.Wood ? _leather : _stone;
            Hit(_steps, bank, gain);
            Hit(_fabric, _cloth, gain * (landing ? .48f : .19f));
            if (rattle || kind == GroundSound.Metal) Hit(_equipment, _gear, gain * (rattle ? .4f : .29f));
            _step = (_step + 1) % 12;
        }

        public void Land(Vector3 feet, bool heavy)
        {
            // Both the ground transition and traversal can report the same landing.
            if (Time.time - _lastLanding < .1f) return;
            _lastLanding = Time.time;
            Step(feet, 6f, heavy, true);
        }

        private void OnNoise(NoiseEvent e)
        {
            if ((e.Position - transform.position).sqrMagnitude > 9f) return;
            switch (e.Source)
            {
                case "lądowanie": case "upadek":
                    Land(e.Position, e.Radius > 10);
                    break;
                case "przeskok": case "wspinanie": case "przechodzenie przez płot": case "odbicie od ściany":
                    Hit(_fabric, _cloth, .63f);
                    Hit(_steps, _leather, .42f);
                    break;
                case "plecak szoruje po ziemi": case "przerzucony plecak":
                    Hit(_fabric, _leather, .49f);
                    break;
            }
        }
    }
}
