using System;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Jak ręka wykonuje akcję (animacja sięgania w PocketInteraction).</summary>
    public enum ActionMotion
    {
        /// <summary>Wyjmij z kieszeni i trzymaj w lewej dłoni.</summary>
        TakeToHand,
        /// <summary>Wyjmij, podnieś do ust, zużyj (np. picie).</summary>
        ConsumeAtMouth,
        /// <summary>Wyjmij, zużyj przed sobą (np. bandaż).</summary>
        ConsumeInHand,
    }

    /// <summary>
    /// Akcja przedmiotu: komponent doklejany do definicji. Pierwsza akcja na liście komponentów jest domyślna
    /// (klawisz kieszeni); bez akcji przedmiot bierze się do ręki. UI nie zna konkretnych przedmiotów.
    /// </summary>
    [Serializable]
    public abstract class ItemAction : ItemComponent
    {
        public abstract string Label { get; }
        public abstract ActionMotion Motion { get; }
        /// <summary>Czas samej czynności po wyjęciu (s), np. picie.</summary>
        public virtual float Duration => 0f;
        /// <summary>Czas czynności dla tego gracza (np. leczenie trwa dłużej, gdy boli). Domyślnie <see cref="Duration"/>.</summary>
        public virtual float DurationFor(Equipment equipment) => Duration;
        /// <summary>Powód, dla którego akcja nic nie da (dłoń nie sięga, przedmiot zostaje); null = można.</summary>
        public virtual string Refusal(ItemInstance item, Equipment equipment) => null;

        /// <summary>Skutek na końcu akcji. Zwraca opis do nakładki; null = nic się nie stało.</summary>
        public virtual string Apply(ItemInstance item, Pocket pocket) => null;

        /// <summary>Skutek z dostępem do ekwipunku gracza (np. założenie na przedramię). Domyślnie jak <see cref="Apply(ItemInstance, Pocket)"/>.</summary>
        public virtual string Apply(ItemInstance item, Pocket pocket, Equipment equipment) => Apply(item, pocket);
    }

    /// <summary>Weź do lewej dłoni (domyślna akcja każdego przedmiotu).</summary>
    [Serializable]
    public sealed class TakeToHandAction : ItemAction
    {
        public static readonly TakeToHandAction Instance = new TakeToHandAction();
        public override string Label => "Weź do ręki";
        public override ActionMotion Motion => ActionMotion.TakeToHand;
    }

    /// <summary>Zużycie: jedna sztuka ze stosu albo cały przedmiot (woda, bandaż, tabletki).</summary>
    [Serializable]
    public sealed class ConsumeAction : ItemAction
    {
        public string Verb = "Użyj";
        [Min(0f)] public float Seconds = 1.5f;
        [Tooltip("Do ust (picie, jedzenie) czy przed sobą (opatrunek).")]
        public bool AtMouth = true;

        public override string Label => Verb;
        public override ActionMotion Motion => AtMouth ? ActionMotion.ConsumeAtMouth : ActionMotion.ConsumeInHand;
        public override float Duration => Seconds;

        public override string Apply(ItemInstance item, Pocket pocket)
        {
            if (item == null) return null;
            string name = item.Definition.DisplayName;
            UseOne(item, pocket);
            return $"{Verb}: {name}";
        }

        /// <summary>Zużywa jedną sztukę ze stosu albo cały przedmiot.</summary>
        public static void UseOne(ItemInstance item, Pocket pocket)
        {
            if (item == null) return;
            if (item.Count > 1) item.Count -= 1;
            else pocket?.Remove(item);
        }
    }

    public static class ItemActions
    {
        public static ItemAction DefaultFor(ItemInstance item) =>
            item?.Definition?.FindComponent<ItemAction>() ?? TakeToHandAction.Instance;
    }
}
