using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>Kontrakt z odprawy: cel w lokacji (przedmiot do przyniesienia) i teksty raportu.</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Kontrakt", fileName = "Contract")]
    public sealed class ContractDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        [TextArea(4, 12)] public string Briefing;
        [Tooltip("Punkt mapy z lokacją celu.")]
        public string TargetNodeId;
        [Tooltip("Id przedmiotu, który trzeba przynieść do bazy.")]
        public string ObjectiveItemId;
        public string ObjectiveName;
        [Tooltip("Czas na wykonanie (h): po nim raport mówi o spóźnieniu, bez kary w grze.")]
        public float DeadlineHours = 48f;
        [TextArea] public string SuccessText;
        [TextArea] public string FailureText;
    }
}
