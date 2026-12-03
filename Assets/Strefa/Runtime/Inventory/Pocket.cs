using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Jedno zajęte miejsce w siatce kieszeni. Zwykle jeden przedmiot (albo stos), a przy regule upakowania
    /// kilka osobnych egzemplarzy o tym samym rozmiarze (np. dwa magazynki w podwójnej ładownicy).
    /// </summary>
    [Serializable]
    public sealed class PocketSlot
    {
        [SerializeField] private Vector2Int position;
        [SerializeField] private Vector2Int footprint;
        [SerializeField] private int depth = 1;
        [SerializeReference] private List<ItemInstance> items = new List<ItemInstance>();

        private PocketSlot() { }

        internal PocketSlot(Vector2Int position, Vector2Int footprint, int depth)
        {
            this.position = position; this.footprint = footprint; this.depth = Mathf.Max(1, depth);
        }

        /// <summary>Lewy górny róg w kratkach.</summary>
        public Vector2Int Position => position;
        /// <summary>Zajęty obszar (po ewentualnym obrocie).</summary>
        public Vector2Int Footprint => footprint;
        /// <summary>Ile egzemplarzy zmieści to miejsce (z reguły upakowania; 1 bez reguły).</summary>
        public int Depth => depth;
        public IReadOnlyList<ItemInstance> Items => items;
        public bool Rotated(ItemInstance item) => item.Size != footprint;
        internal List<ItemInstance> MutableItems => items;

        public bool Covers(Vector2Int cell) =>
            cell.x >= position.x && cell.y >= position.y && cell.x < position.x + footprint.x && cell.y < position.y + footprint.y;
    }

    /// <summary>
    /// Kieszeń w egzemplarzu przedmiotu: siatka z miejscami. Wkładanie najpierw dołącza do stosów,
    /// potem do miejsc z wolnym upakowaniem, a na końcu szuka wolnego obszaru (z obrotem, jeśli wolno).
    /// </summary>
    [Serializable]
    public sealed class Pocket
    {
        [SerializeField] private PocketSpec spec;
        [SerializeField] private List<PocketSlot> slots = new List<PocketSlot>();
        /// <summary>Kolejność wkładania (od spodu do wierzchu): ostatnio włożony leży na wierzchu.</summary>
        [SerializeReference] private List<ItemInstance> layers = new List<ItemInstance>();

        private Pocket() { }

        public Pocket(PocketSpec spec) { this.spec = spec ?? new PocketSpec(); }

        public PocketSpec Spec => spec;
        public IReadOnlyList<PocketSlot> Slots => slots;
        public bool IsEmpty => slots.Count == 0;

        public IEnumerable<ItemInstance> Items
        {
            get
            {
                foreach (var s in slots)
                    foreach (var i in s.Items) yield return i;
            }
        }

        /// <summary>
        /// Przedmioty warstwami, od spodu do wierzchu (kolejność wkładania; ostatnio włożony na końcu).
        /// Przedmioty bez zapisanej kolejności (stare dane) idą na spód w kolejności miejsc.
        /// </summary>
        public List<ItemInstance> ItemsByLayer()
        {
            var result = new List<ItemInstance>();
            foreach (var i in Items)
                if (!layers.Contains(i)) result.Add(i);
            foreach (var i in layers)
                if (i != null && Contains(i) && !result.Contains(i)) result.Add(i);
            return result;
        }

        public int ItemCount
        {
            get { int n = 0; foreach (var s in slots) n += s.Items.Count; return n; }
        }

        public int FreeCells
        {
            get
            {
                int used = 0;
                foreach (var s in slots) used += s.Footprint.x * s.Footprint.y;
                return spec.Grid.x * spec.Grid.y - used;
            }
        }

        public bool Contains(ItemInstance item) => FindSlot(item) != null;

        public PocketSlot FindSlot(ItemInstance item)
        {
            foreach (var s in slots)
                if (s.MutableItems.Contains(item)) return s;
            return null;
        }

        /// <summary>Filtr kieszeni i rozmiar (w którejś orientacji) pozwalają w ogóle włożyć ten przedmiot.</summary>
        public bool Accepts(ItemInstance item)
        {
            if (item == null || item.Definition == null || !spec.Accepts.Matches(item.Tags)) return false;
            var s = item.Size;
            if (s.x <= spec.Grid.x && s.y <= spec.Grid.y) return true;
            return spec.AllowRotation && s.y <= spec.Grid.x && s.x <= spec.Grid.y;
        }

        /// <summary>Sprawdza bez zmian, czy cały przedmiot (cały stos) zmieści się w kieszeni.</summary>
        public bool CanAdd(ItemInstance item)
        {
            if (!Accepts(item) || Contains(item)) return false;
            int space = 0;
            foreach (var s in slots)
                foreach (var other in s.Items)
                    if (item.CanMergeWith(other)) space += item.Definition.MaxStack - other.Count;
            if (space >= item.Count) return true;
            return FindJoinableSlot(item) != null || (!Full && FindFreeArea(item, out _, out _));
        }

        /// <summary>
        /// Wkłada przedmiot. True = cały trafił do kieszeni (stos mógł się rozpłynąć w istniejących stosach).
        /// False = nic nie włożono albo, dla stosu, dołączono tylko część (wtedy item.Count to reszta poza kieszenią).
        /// </summary>
        public bool TryAdd(ItemInstance item)
        {
            if (!Accepts(item) || Contains(item)) return false;

            MergeIntoStacks(item);
            if (item.Count == 0) return true;

            var join = FindJoinableSlot(item);
            if (join != null) { join.MutableItems.Add(item); layers.Add(item); return true; }

            if (Full || !FindFreeArea(item, out var position, out bool rotated)) return false;
            Place(item, position, rotated);
            return true;
        }

        /// <summary>Limit miejsc (<see cref="PocketSpec.MaxSlots"/>) wyczerpany: można tylko dołożyć do stosu.</summary>
        public bool Full => spec.MaxSlots > 0 && slots.Count >= spec.MaxSlots;

        /// <summary>Wkłada w konkretne miejsce (np. przeciągnięcie w UI): na wolny obszar albo do miejsca z wolnym upakowaniem.</summary>
        public bool TryAddAt(ItemInstance item, Vector2Int position, bool rotated)
        {
            if (!Accepts(item) || Contains(item)) return false;
            if (rotated && !spec.AllowRotation) return false;
            var footprint = rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size;

            foreach (var s in slots)
                if (s.Position == position && s.Footprint == footprint && CanJoin(s, item))
                {
                    s.MutableItems.Add(item);
                    layers.Add(item);
                    return true;
                }

            if (Full || !IsAreaFree(position, footprint)) return false;
            Place(item, position, rotated);
            return true;
        }

        public bool Remove(ItemInstance item)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].MutableItems.Remove(item)) continue;
                if (slots[i].Items.Count == 0) slots.RemoveAt(i);
                layers.Remove(item);
                return true;
            }
            return false;
        }

        public override string ToString()
        {
            if (IsEmpty) return $"{spec.DisplayName}: pusta";
            var parts = new List<string>();
            foreach (var i in Items) parts.Add(i.ToString());
            return $"{spec.DisplayName}: {string.Join(", ", parts)}";
        }

        private void MergeIntoStacks(ItemInstance item)
        {
            if (item.Definition.MaxStack <= 1) return;
            foreach (var s in slots)
                foreach (var other in s.Items)
                {
                    if (!item.CanMergeWith(other)) continue;
                    int moved = Mathf.Min(item.Definition.MaxStack - other.Count, item.Count);
                    if (moved <= 0) continue;
                    other.Count += moved;
                    item.Count -= moved;
                    if (item.Count == 0) return;
                }
        }

        private PocketSlot FindJoinableSlot(ItemInstance item)
        {
            foreach (var s in slots)
                if (CanJoin(s, item)) return s;
            return null;
        }

        /// <summary>Do zajętego miejsca można dołożyć, gdy reguła kieszeni pasuje do wszystkich przedmiotów w nim i jest wolne upakowanie.</summary>
        private bool CanJoin(PocketSlot slot, ItemInstance item)
        {
            if (slot.Items.Count >= slot.Depth) return false;
            var size = item.Size;
            bool sameFootprint = size == slot.Footprint || (spec.AllowRotation && new Vector2Int(size.y, size.x) == slot.Footprint);
            if (!sameFootprint) return false;
            var rule = spec.RuleFor(item.Tags);
            if (rule == null) return false;
            foreach (var other in slot.Items)
                if (spec.RuleFor(other.Tags) != rule) return false;
            return true;
        }

        private void Place(ItemInstance item, Vector2Int position, bool rotated)
        {
            var footprint = rotated ? new Vector2Int(item.Size.y, item.Size.x) : item.Size;
            var rule = spec.RuleFor(item.Tags);
            var slot = new PocketSlot(position, footprint, rule != null ? rule.Depth : 1);
            slot.MutableItems.Add(item);
            slots.Add(slot);
            layers.Add(item);
        }

        private bool FindFreeArea(ItemInstance item, out Vector2Int position, out bool rotated)
        {
            var size = item.Size;
            if (FindFreeArea(size, out position)) { rotated = false; return true; }
            rotated = true;
            if (spec.AllowRotation && size.x != size.y && FindFreeArea(new Vector2Int(size.y, size.x), out position)) return true;
            rotated = false;
            return false;
        }

        private bool FindFreeArea(Vector2Int footprint, out Vector2Int position)
        {
            for (int y = 0; y + footprint.y <= spec.Grid.y; y++)
                for (int x = 0; x + footprint.x <= spec.Grid.x; x++)
                {
                    position = new Vector2Int(x, y);
                    if (IsAreaFree(position, footprint)) return true;
                }
            position = default;
            return false;
        }

        private bool IsAreaFree(Vector2Int position, Vector2Int footprint)
        {
            if (position.x < 0 || position.y < 0 || position.x + footprint.x > spec.Grid.x || position.y + footprint.y > spec.Grid.y) return false;
            foreach (var s in slots)
            {
                bool overlap = position.x < s.Position.x + s.Footprint.x && s.Position.x < position.x + footprint.x
                            && position.y < s.Position.y + s.Footprint.y && s.Position.y < position.y + footprint.y;
                if (overlap) return false;
            }
            return true;
        }
    }
}
