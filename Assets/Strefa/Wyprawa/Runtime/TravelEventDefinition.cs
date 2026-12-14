using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>Zdarzenie tekstowe w drodze: opis sytuacji i 2–3 wybory (podejść, ominąć, przeczekać).</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Zdarzenie w drodze", fileName = "TravelEvent")]
    public sealed class TravelEventDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        [TextArea(3, 8)] public string Text;
        public List<TravelEventOption> Options = new List<TravelEventOption>();
    }
}
