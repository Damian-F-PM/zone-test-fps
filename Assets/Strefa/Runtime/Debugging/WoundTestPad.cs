using System;
using System.Collections.Generic;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Pole testowe ran: wejście na nie zadaje ranę z katalogu (albo leczy wszystko). Scenariusz: najpierw leczy,
    /// potem zadaje kilka ran naraz (<see cref="More"/>). Tylko do sprawdzania mechanik.
    /// </summary>
    public sealed class WoundTestPad : MonoBehaviour
    {
        [Serializable]
        public struct Hit
        {
            public string Id;
            public BodyPart Part;
            public Hit(string id, BodyPart part) { Id = id; Part = part; }
        }

        public string WoundId;
        public BodyPart Part = BodyPart.LeftArm;
        public bool HealAll;
        [Tooltip("Najpierw wylecz wszystko (scenariusz zaczyna się od zera).")]
        public bool ClearFirst;
        [Tooltip("Dodatkowe rany zadawane razem z pierwszą.")]
        public List<Hit> More = new List<Hit>();
        [Tooltip("Ustaw krew (0..1) bez ran; ujemne = nie zmieniaj (test obrazu przy utracie krwi).")]
        public float SetBlood = -1f;
        [Tooltip("Podaj leki przeciwbólowe (70% na 10 min).")]
        public bool Painkillers;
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
                else
                {
                    if (ClearFirst) _player.Status?.Clear();
                    if (!string.IsNullOrEmpty(WoundId)) _player.Inflict(WoundId, Part);
                    foreach (var h in More) _player.Inflict(h.Id, h.Part);
                    var status = _player.Status;
                    if (status != null && SetBlood >= 0f) { status.Value = SetBlood; _player.Show($"Krew: {SetBlood:P0} (test obrazu)."); }
                    if (status != null && Painkillers) { status.TakePainkiller(0.7f, 600f); _player.Show("Leki przeciwbólowe (test)."); }
                }
            }
            _inside = inside;
        }
    }
}
