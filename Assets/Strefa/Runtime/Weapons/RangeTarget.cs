using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Tarcza na strzelnicy: liczy trafienia, podaje odchyłkę od środka i krótko błyska po trafieniu.</summary>
    public sealed class RangeTarget : MonoBehaviour
    {
        public string Label = "Tarcza";
        [Tooltip("Płyta tarczy; środek płyty = środek tarczy. Liczą się tylko trafienia w płytę.")]
        public Renderer Plate;
        public Color FlashColor = new Color(1f, 0.9f, 0.2f);
        public float FlashDuration = 0.08f;

        private MaterialPropertyBlock _block;
        private float _flashUntil;
        private bool _flashing;

        public int Hits { get; private set; }
        /// <summary>Odchyłki ostatnich trafień (do rozrzutu na strzelnicy), najnowsze na końcu.</summary>
        public readonly System.Collections.Generic.List<Vector2> Recent = new System.Collections.Generic.List<Vector2>();
        public int RecentLimit = 30;
        [Tooltip("Zostawia ślady trafień na płycie (strzelnica do strojenia).")]
        public bool ShowHoles;
        private readonly System.Collections.Generic.List<GameObject> _holes = new System.Collections.Generic.List<GameObject>();

        /// <summary>Rozrzut serii: największa odległość między dwoma trafieniami (m).</summary>
        public static float ExtremeSpread(System.Collections.Generic.IReadOnlyList<Vector2> hits)
        {
            float best = 0f;
            for (int i = 0; i < hits.Count; i++)
                for (int j = i + 1; j < hits.Count; j++) best = Mathf.Max(best, Vector2.Distance(hits[i], hits[j]));
            return best;
        }

        public void ClearRecent()
        {
            Recent.Clear();
            foreach (var h in _holes) if (h != null) Destroy(h);
            _holes.Clear();
        }
        /// <summary>Ostatnia odchyłka od środka w płaszczyźnie tarczy (m): x = prawo z perspektywy strzelca, y = góra.</summary>
        public Vector2 LastOffset { get; private set; }

        /// <summary>
        /// Odchyłka punktu od środka w płaszczyźnie tarczy, z perspektywy strzelca, który patrzy wzdłuż shooterForward.
        /// </summary>
        public static Vector2 OffsetFromCenter(Vector3 center, Vector3 up, Vector3 shooterForward, Vector3 point)
        {
            Vector3 right = Vector3.Cross(up, shooterForward).normalized;
            Vector3 d = point - center;
            return new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up.normalized));
        }

        public bool Accepts(Collider c) => Plate == null || c.transform == Plate.transform;

        public void RegisterHit(Vector3 point)
        {
            Hits++;
            var plate = Plate != null ? Plate.transform : transform;
            Vector3 center = Plate != null ? Plate.bounds.center : transform.position;
            Vector3 towardTarget = Camera.main != null ? Vector3.ProjectOnPlane(center - Camera.main.transform.position, plate.up) : Vector3.forward;
            if (towardTarget.sqrMagnitude < 1e-6f) towardTarget = Vector3.forward;
            LastOffset = OffsetFromCenter(center, plate.up, towardTarget.normalized, point);
            Recent.Add(LastOffset);
            if (Recent.Count > RecentLimit) Recent.RemoveAt(0);
            if (ShowHoles)
            {
                var hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(hole.GetComponent<Collider>());
                hole.name = "Hole";
                hole.transform.SetParent(transform, true);
                hole.transform.position = point - towardTarget.normalized * 0.002f;
                hole.transform.rotation = Quaternion.LookRotation(towardTarget.normalized, plate.up);
                hole.transform.localScale = Vector3.one * 0.015f;
                var r = hole.GetComponent<Renderer>();
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", Color.black); block.SetColor("_Color", Color.black);
                r.SetPropertyBlock(block);
                _holes.Add(hole);
                if (_holes.Count > RecentLimit) { Destroy(_holes[0]); _holes.RemoveAt(0); }
            }

            string h = LastOffset.x >= 0f ? "w prawo" : "w lewo";
            string v = LastOffset.y >= 0f ? "w górę" : "w dół";
            DebugOverlay.SetLine($"Tarcza {Label}", $"trafień {Hits}, ostatnie {Mathf.Abs(LastOffset.x) * 100f:0} cm {h}, {Mathf.Abs(LastOffset.y) * 100f:0} cm {v}");

            if (Plate != null)
            {
                _block ??= new MaterialPropertyBlock();
                _block.SetColor("_BaseColor", FlashColor);
                _block.SetColor("_Color", FlashColor);
                Plate.SetPropertyBlock(_block);
                _flashing = true;
                _flashUntil = Time.time + FlashDuration;
            }
        }

        private void Update()
        {
            if (_flashing && Time.time >= _flashUntil)
            {
                Plate.SetPropertyBlock(null);
                _flashing = false;
            }
        }
    }
}
