using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>Punkt wejścia gracza do lokacji z mapy podróży (id punktu mapy → miejsce w scenie).</summary>
    [Serializable]
    public sealed class LocationAnchor
    {
        public string NodeId;
        public Transform Spawn;
    }

    /// <summary>
    /// Dane sceny wyprawy dla komponentu, który ją prowadzi: treść (mapa, kontrakt, zdarzenia) i miejsca, w których gracz staje
    /// po przejściu (baza, obóz, lokacje). Całą wyprawę mieści jedna scena: obszary leżą daleko od siebie, a przejście z mapy
    /// podróży przenosi gracza (bez ładowania scen, więc ekwipunek i stan ciała zostają). Wypełnia go generator sceny.
    /// </summary>
    public sealed class ExpeditionSite : MonoBehaviour
    {
        public TravelMapDefinition Map;
        public ContractDefinition Contract;
        public List<TravelEventDefinition> Events = new List<TravelEventDefinition>();
        [Tooltip("Miejsce gracza w bazie (start wyprawy, powrót z mapy w bazie).")]
        public Transform BaseSpawn;
        [Tooltip("Miejsce gracza w obozie (punkt mapy rodzaju Camp).")]
        public Transform CampSpawn;
        public List<LocationAnchor> Locations = new List<LocationAnchor>();

        public TravelEventDefinition Event(string id)
        {
            foreach (var e in Events) if (e != null && e.Id == id) return e;
            return null;
        }

        /// <summary>Miejsce, w którym gracz staje po dotarciu do punktu mapy (null: punkt bez sceny, np. rozstaje).</summary>
        public Transform SpawnFor(TravelNode node)
        {
            if (node == null) return null;
            switch (node.Kind)
            {
                case TravelNodeKind.Base: return BaseSpawn;
                case TravelNodeKind.Camp: return CampSpawn;
                case TravelNodeKind.Location:
                    foreach (var l in Locations) if (l != null && l.NodeId == node.Id) return l.Spawn;
                    return null;
                default: return null;
            }
        }
    }
}
