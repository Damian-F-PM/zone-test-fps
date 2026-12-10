using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Punkty osłon jednego miejsca (pozycje świata), wypiekane przez generator sceny po zbudowaniu NavMesha.
    /// Wybór osłony: <see cref="CoverScorer"/>.
    /// </summary>
    public sealed class CoverSet : MonoBehaviour
    {
        public List<CoverPoint> Points = new List<CoverPoint>();

        private void OnDrawGizmosSelected()
        {
            foreach (var p in Points)
            {
                Gizmos.color = p.High ? new Color(0.2f, 0.6f, 1f) : new Color(0.3f, 1f, 0.5f);
                Gizmos.DrawSphere(p.Position + Vector3.up * 0.1f, 0.12f);
                Gizmos.DrawLine(p.Position + Vector3.up * 0.1f, p.Position + Vector3.up * 0.1f + p.Facing * 0.5f);
            }
        }
    }
}
