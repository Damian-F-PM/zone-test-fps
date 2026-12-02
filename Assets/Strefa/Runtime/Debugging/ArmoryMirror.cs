using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Lustro przy szafie w zbrojowni testowej (stanowisko <see cref="ArmoryStationKind.Mirror"/>): powierzchnia (+Z = na zewnątrz,
    /// do gracza), szafa, z której bierze ubrania, i dane do opisów kieszeni (katalog przedmiotów, nazwy tagów).
    /// Widok w lustrze i menu robi <see cref="MirrorView"/> na graczu.
    /// </summary>
    public sealed class ArmoryMirror : MonoBehaviour
    {
        [Tooltip("Środek tafli; oś +Z wychodzi z lustra w stronę gracza.")]
        public Transform Surface;
        [Tooltip("Szafa z ubraniami (zdjęte wracają do niej z zawartością kieszeni).")]
        public ArmoryStation Wardrobe;
        [Tooltip("Przedmioty, z których powstają opisy „co się mieści” (bez ubrań i ładownic).")]
        public List<ItemDefinition> Catalog = new List<ItemDefinition>();
        [Tooltip("Rejestr tagów z nazwami dla gracza.")]
        public TagRegistry Tags;
        [Tooltip("Odległość gracza od lustra w widoku lustra (m).")]
        public float ViewDistance = 1.7f;

        public Vector3 Normal => Surface != null ? Surface.forward : transform.forward;
        public Vector3 Center => Surface != null ? Surface.position : transform.position;

        /// <summary>Punkt odbity w płaszczyźnie lustra.</summary>
        public Vector3 Reflect(Vector3 point)
        {
            var n = Normal;
            return point - 2f * Vector3.Dot(point - Center, n) * n;
        }

        /// <summary>Lustro przypisane do szafy (null, gdy brak).</summary>
        public static ArmoryMirror For(ArmoryStation wardrobe)
        {
            foreach (var m in FindObjectsByType<ArmoryMirror>(FindObjectsSortMode.None))
                if (m.Wardrobe == wardrobe) return m;
            return null;
        }
    }
}
