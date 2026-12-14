using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>Mapa podróży wyprawy: punkty i odcinki. Dane, nie logika.</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Mapa podróży", fileName = "TravelMap")]
    public sealed class TravelMapDefinition : ScriptableObject
    {
        public string StartNodeId = "baza";
        public List<TravelNode> Nodes = new List<TravelNode>();
        public List<TravelRoute> Routes = new List<TravelRoute>();

        public TravelNode Node(string id)
        {
            foreach (var n in Nodes) if (n != null && n.Id == id) return n;
            return null;
        }

        public IEnumerable<TravelRoute> RoutesFrom(string node)
        {
            foreach (var r in Routes) if (r != null && r.Connects(node)) yield return r;
        }
    }
}
