using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Organizer: przedmiot w komorze plecaka, który sam jest małą ładownicą z przegródkami (saszetka na drobiazgi,
    /// kosmetyczka-apteczka, worek na ubrania, pokrowiec). Na pierścieniu komory to jedna pozycja; wybór otwiera jego
    /// zawartość jako zagnieżdżony pierścień. Nowy egzemplarz dostaje <see cref="StartContents"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Organizer", fileName = "Organizer")]
    public sealed class OrganizerDefinition : ItemDefinition
    {
        [Tooltip("Przegródki organizera.")]
        public List<PocketSpec> Pockets = new List<PocketSpec>();
        [Tooltip("Zawartość nowego egzemplarza (wkładana po kolei, co się zmieści).")]
        public List<ItemDefinition> StartContents = new List<ItemDefinition>();

        protected override void OnCreateInstance(ItemInstance item)
        {
            var container = new ContainerState(Pockets);
            item.AddState(container);
            if (StartContents == null) return;
            foreach (var def in StartContents)
            {
                if (def == null || def is OrganizerDefinition) continue;
                var content = def.CreateItem();
                foreach (var p in container.Pockets)
                    if (p.TryAdd(content)) break;
            }
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            foreach (var p in Pockets)
                foreach (var t in p.ReferencedTags()) yield return t;
        }

        public static bool Is(ItemInstance item) => item != null && item.Definition is OrganizerDefinition;
    }
}
