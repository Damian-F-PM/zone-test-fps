using UnityEngine;

namespace Strefa.World
{
    /// <summary>Miejsce w obozie (namiot, ognisko, wejście): spojrzenie + F otwiera czynności dostępne w tym miejscu.</summary>
    public sealed class CampSpot : MonoBehaviour
    {
        public CampSpotKind Kind = CampSpotKind.Fire;
        public string Label = "Ognisko";
    }
}
