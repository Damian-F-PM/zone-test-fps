using System.Collections.Generic;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Ciemne pomieszczenie (piwnica): gdy kamera jest w środku prostopadłościanu <see cref="Size"/> (lokalnie, środek w obiekcie),
    /// światło otoczenia płynnie gaśnie do <see cref="Ambient"/>, a po wyjściu wraca. Słońce zasłania strop.
    /// Placeholder do czasu cyklu dnia i nocy w oświetleniu.
    /// </summary>
    public sealed class DarkZone : MonoBehaviour
    {
        private static readonly List<DarkZone> Zones = new List<DarkZone>();
        private static Color _outside;
        private static bool _captured;
        private static float _blend;
        private static Color _inside = Color.black;

        public Vector3 Size = new Vector3(8f, 3f, 10f);
        public Color Ambient = new Color(0.015f, 0.015f, 0.02f);
        [Tooltip("Szybkość przejścia (pełne przejście w 1/FadeSpeed s): oczy przyzwyczajają się do ciemności.")]
        public float FadeSpeed = 2.5f;

        public static float Blend => _blend;

        private void OnEnable() { if (!Zones.Contains(this)) Zones.Add(this); }

        private void OnDisable()
        {
            Zones.Remove(this);
            if (Zones.Count == 0 && _captured) { RenderSettings.ambientLight = _outside; _captured = false; _blend = 0f; }
        }

        public bool Contains(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            return Mathf.Abs(l.x) <= Size.x * 0.5f && Mathf.Abs(l.y) <= Size.y * 0.5f && Mathf.Abs(l.z) <= Size.z * 0.5f;
        }

        /// <summary>Krok przejścia 0 (na zewnątrz) .. 1 (w ciemności).</summary>
        public static float Step(float current, bool inside, float dt, float speed) =>
            Mathf.MoveTowards(current, inside ? 1f : 0f, Mathf.Max(0f, dt) * Mathf.Max(0f, speed));

        private void LateUpdate()
        {
            if (Zones.Count == 0 || Zones[0] != this) return; // jedna strefa prowadzi wszystkie
            var cam = Camera.main;
            if (cam == null) return;
            if (!_captured) { _outside = RenderSettings.ambientLight; _captured = true; }
            DarkZone inside = null;
            foreach (var z in Zones) if (z.Contains(cam.transform.position)) { inside = z; break; }
            if (inside != null) _inside = inside.Ambient;
            _blend = Step(_blend, inside != null, Time.deltaTime, (inside != null ? inside : this).FadeSpeed);
            RenderSettings.ambientLight = Color.Lerp(_outside, _inside, _blend);
        }
    }
}
