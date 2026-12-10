using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Segment ciała przeciwnika na kości z colliderem (ten sam collider służy ragdollowi): część ciała dla rany, strefa
    /// pancerza i strefy krytyczne w środku (kule w układzie kości). Szyja jest krytyczna w całości.
    /// Ustawiany przez generator (Editor/Building/EnemyBuilder).
    /// </summary>
    public sealed class HitSegment : MonoBehaviour
    {
        public BodyPart Part = BodyPart.Torso;
        [Tooltip("Strefa ciała, której pancerz (ochrona balistyczna) chroni ten segment od przodu.")]
        public BodyZone Zone = BodyZone.Chest;
        [Tooltip("Cały segment jest krytyczny (szyja); None = tylko kule poniżej.")]
        public CriticalKind WholeCritical = CriticalKind.None;
        public List<CriticalSphere> Critical = new List<CriticalSphere>();

        /// <summary>Strefa krytyczna na drodze kuli wchodzącej w punkcie <paramref name="point"/> w kierunku <paramref name="direction"/> (świat).</summary>
        public CriticalKind CriticalAlong(Vector3 point, Vector3 direction)
        {
            if (WholeCritical != CriticalKind.None) return WholeCritical;
            var origin = transform.InverseTransformPoint(point - direction.normalized * 0.01f);
            var dir = transform.InverseTransformDirection(direction);
            return HitResolver.FirstCritical(origin, dir, Critical);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (var s in Critical) if (s != null) Gizmos.DrawWireSphere(s.Center, s.Radius);
        }
    }
}
