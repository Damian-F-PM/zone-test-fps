using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>Pole testowe ran: wejście na nie zadaje ranę z katalogu (albo leczy wszystko). Tylko do sprawdzania mechanik.</summary>
    public sealed class WoundTestPad : MonoBehaviour
    {
        public string WoundId;
        public BodyPart Part = BodyPart.LeftArm;
        public bool HealAll;
        [Min(0.1f)] public float Radius = 0.5f;

        private PlayerWounds _player;
        private bool _inside;

        private void Update()
        {
            if (_player == null) _player = FindAnyObjectByType<PlayerWounds>();
            if (_player == null) return;
            var d = _player.transform.position - transform.position;
            bool inside = Mathf.Abs(d.y) < 1f && new Vector2(d.x, d.z).magnitude <= Radius;
            if (inside && !_inside)
            {
                if (HealAll) _player.HealAll();
                else _player.Inflict(WoundId, Part);
            }
            _inside = inside;
        }
    }
}
