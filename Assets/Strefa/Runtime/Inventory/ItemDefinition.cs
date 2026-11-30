using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wspólna baza wszystkich przedmiotów: to, co takie samo dla każdego egzemplarza.
    /// Kategorie z własnym zachowaniem dziedziczą (ubranie, oporządzenie, plecak, ładownica, magazynek),
    /// a parametry i mechaniki dokleja się jako komponenty, bez nowych klas.
    /// </summary>
    public abstract class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stały identyfikator (do zapisu gry i odwołań z kodu).")]
        public string Id = "item";
        public string DisplayName = "Przedmiot";
        [Tooltip("Krótka nazwa do ikon przy kieszeniach. Pusto = pełna nazwa.")]
        public string ShortName = "";
        [Tooltip("Rozmiar w kratkach kieszeni (szerokość × wysokość).")]
        public Vector2Int Size = Vector2Int.one;
        [Tooltip("Ile identycznych sztuk łączy się w jeden stos (1 = nie łączy się). Przedmioty ze stanem nigdy się nie łączą.")]
        [Min(1)] public int MaxStack = 1;
        public TagSet Tags = new TagSet();
        [Tooltip("Właściwości globalne przedmiotu (np. masa).")]
        public PropertyBag Properties = new PropertyBag();
        [SerializeReference, SubclassPicker]
        public List<ItemComponent> Components = new List<ItemComponent>();

        public string Label => string.IsNullOrEmpty(ShortName) ? DisplayName : ShortName;

        public T FindComponent<T>() where T : ItemComponent
        {
            for (int i = 0; i < Components.Count; i++)
                if (Components[i] is T t) return t;
            return null;
        }

        /// <summary>Nowy egzemplarz ze stanami wszystkich komponentów i stanem właściwym dla kategorii.</summary>
        public ItemInstance CreateItem(int count = 1)
        {
            var item = new ItemInstance(this, Mathf.Min(count, MaxStack));
            foreach (var c in Components)
                if (c != null) item.AddState(c.CreateState());
            OnCreateInstance(item);
            return item;
        }

        /// <summary>Kategoria dokłada swój stan (np. magazynek: naboje; ubranie: kieszenie).</summary>
        protected virtual void OnCreateInstance(ItemInstance item) { }

        /// <summary>Wszystkie tagi, do których definicja się odwołuje (do walidacji w <see cref="TagRegistry"/>).</summary>
        public virtual IEnumerable<string> ReferencedTags() => Tags;

        protected virtual void OnValidate()
        {
            Size = Vector2Int.Max(Size, Vector2Int.one);
            if (MaxStack < 1) MaxStack = 1;
        }
    }

    /// <summary>Atrybut dla pól [SerializeReference]: w inspektorze pokazuje menu wyboru konkretnej klasy.</summary>
    public sealed class SubclassPickerAttribute : PropertyAttribute { }
}
