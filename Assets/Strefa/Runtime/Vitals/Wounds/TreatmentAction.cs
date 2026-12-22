using System;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Akcja przedmiotu medycznego pierwszej pomocy (bandaż, opaska uciskowa, szyna, leki, stymulant): klawisz kieszeni wykonuje czynność
    /// na najgorszej pasującej ranie (<see cref="WoundCare"/>). Gdy nic nie da (np. nic nie krwawi), przedmiot zostaje w kieszeni.
    /// </summary>
    [Serializable]
    public sealed class TreatmentAction : ItemAction
    {
        public string Verb = "Opatrz";
        public TreatmentSpec Spec = new TreatmentSpec();

        public override string Label => Verb;
        public override ActionMotion Motion => Spec.Kind == TreatmentKind.Painkiller ? ActionMotion.ConsumeAtMouth : ActionMotion.ConsumeInHand;
        public override float Duration => Spec.Seconds;
        public override float DurationFor(Equipment equipment) => WoundCare.Duration(StatusOf(equipment), Spec);
        /// <summary>Wołane raz na początku czynności; odmowę od razu widać na ekranie.</summary>
        public override string Refusal(ItemInstance item, Equipment equipment)
        {
            string reason = WoundCare.Refusal(StatusOf(equipment), Spec);
            if (reason != null && equipment != null && equipment.TryGetComponent<PlayerWounds>(out var wounds)) wounds.Show(reason);
            return reason;
        }

        public override string Apply(ItemInstance item, Pocket pocket, Equipment equipment)
        {
            var wounds = equipment != null ? equipment.GetComponent<PlayerWounds>() : null;
            if (wounds == null || wounds.Status == null) return null;
            string message = WoundCare.Apply(wounds.Status, Spec, id => wounds.Catalog != null ? wounds.Catalog.Get(id) : null, out bool used);
            if (used) ConsumeAction.UseOne(item, pocket);
            wounds.Show(message);
            return message;
        }

        private static WoundsStatus StatusOf(Equipment equipment)
        {
            var wounds = equipment != null ? equipment.GetComponent<PlayerWounds>() : null;
            return wounds != null ? wounds.Status : null;
        }
    }
}
