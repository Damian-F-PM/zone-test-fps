using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Wynik upuszczenia przeciąganej ładownicy.</summary>
    public enum MolleDrop { None, Placed, Moved, Removed, Rejected, Cancelled }

    /// <summary>
    /// Edycja układu MOLLE na stole (bez MonoBehaviour): przeciąganie ładownicy z palety albo z siatki, podgląd czy pasuje,
    /// upuszczenie (montaż, przesunięcie), wyrzucenie poza siatkę albo PPM (zdjęcie), presety. Widok mapuje mysz na komórki.
    /// Ładownica „chwycona” za komórkę <see cref="Grab"/>: ta komórka zostaje pod kursorem.
    /// </summary>
    public sealed class MolleEditor
    {
        private readonly List<PouchDefinition> _palette = new List<PouchDefinition>();

        public ItemInstance Gear { get; }
        public WearableDefinition Wearable => Gear?.Definition as WearableDefinition;
        public IReadOnlyList<MolleGridSpec> Grids => Molle.GridsOf(Gear);
        public IReadOnlyList<PouchDefinition> Palette => _palette;

        /// <summary>Przeciągana ładownica (definicja); null = nic.</summary>
        public PouchDefinition DragDef { get; private set; }
        /// <summary>Przeciągany egzemplarz z siatki (null = nowa z palety).</summary>
        public ItemInstance DragPouch { get; private set; }
        /// <summary>Komórka ładownicy trzymana pod kursorem (względem jej lewego górnego rogu).</summary>
        public Vector2Int Grab { get; private set; }
        public bool Dragging => DragDef != null;
        /// <summary>Ostatni komunikat (powód odrzucenia, co zdjęto).</summary>
        public string Message { get; private set; } = "";
        /// <summary>Ładownice zdjęte w trakcie edycji (z zawartością).</summary>
        public readonly List<ItemInstance> Removed = new List<ItemInstance>();
        /// <summary>Po każdej zmianie układu (np. przebudowa wyglądu założonej kamizelki).</summary>
        public event Action Changed;
        /// <summary>
        /// Skrzynia na zdjęte rzeczy (null: brak). Ładownice z zawartością i odpięte przedmioty trafiają tutaj od razu,
        /// puste ładownice wracają do puli palety (pula jest na razie nieograniczona).
        /// </summary>
        public ItemDeposit Deposit { get; set; }

        /// <summary>Zdjęta rzecz: do listy zdjętych i do skrzyni; zwraca dopisek do komunikatu.</summary>
        private string Discard(ItemInstance item, List<ItemInstance> list)
        {
            list.Add(item);
            return Deposit != null && Deposit.Add(item) ? " (do skrzyni z zawartością)" : "";
        }

        public MolleEditor(ItemInstance gear, IEnumerable<PouchDefinition> palette, IEnumerable<ItemDefinition> items = null)
        {
            Gear = gear;
            if (palette != null) foreach (var p in palette) if (p != null) _palette.Add(p);
            if (items != null) foreach (var i in items) if (i != null && !(i is PouchDefinition)) _items.Add(i);
            _points.AddRange(Attachments.PointsOf(gear));
        }

        // --- Karabińczyki i troki ---

        private readonly List<ItemDefinition> _items = new List<ItemDefinition>();
        private readonly List<Pocket> _points = new List<Pocket>();
        private readonly Dictionary<ItemDefinition, ItemInstance> _probes = new Dictionary<ItemDefinition, ItemInstance>();

        /// <summary>Przedmioty do przypięcia (paleta pod ładownicami).</summary>
        public IReadOnlyList<ItemDefinition> Items => _items;
        /// <summary>Punkty zewnętrzne edytowanego elementu (karabińczyki, troki).</summary>
        public IReadOnlyList<Pocket> Points => _points;
        /// <summary>Przeciągany przedmiot (definicja); null = żaden.</summary>
        public ItemDefinition DragItemDef { get; private set; }
        /// <summary>Przeciągany egzemplarz zdjęty z punktu (null = nowy z palety).</summary>
        public ItemInstance DragItem { get; private set; }
        public bool DraggingItem => DragItemDef != null;

        public static ItemInstance ItemIn(Pocket point)
        {
            if (point == null) return null;
            foreach (var i in point.Items) return i;
            return null;
        }

        public bool BeginItemFromPalette(int index)
        {
            if (index < 0 || index >= _items.Count) return false;
            Cancel();
            DragItemDef = _items[index];
            return true;
        }

        /// <summary>Chwyta przedmiot wiszący na punkcie; false, gdy punkt pusty.</summary>
        public bool BeginFromPoint(int index)
        {
            var item = index >= 0 && index < _points.Count ? ItemIn(_points[index]) : null;
            if (item == null) return false;
            Cancel();
            DragItem = item;
            DragItemDef = item.Definition;
            return true;
        }

        /// <summary>Podgląd: czy przeciągany przedmiot pasuje do punktu (ten sam punkt = pasuje).</summary>
        public bool CanDropOnPoint(int index, out string reason)
        {
            reason = null;
            if (!DraggingItem) { reason = "nic nie trzymasz"; return false; }
            if (index < 0 || index >= _points.Count) { reason = "brak punktu"; return false; }
            var point = _points[index];
            if (DragItem != null && point.Contains(DragItem)) return true;
            return Attachments.CanAttach(point, DragItem ?? Probe(DragItemDef), out reason);
        }

        /// <summary>Upuszcza przedmiot: na punkt (przypięcie, przełożenie) albo poza (<paramref name="index"/> &lt; 0: zdjęcie).</summary>
        public MolleDrop DropItem(int index)
        {
            if (!DraggingItem) return MolleDrop.None;
            var def = DragItemDef;
            var item = DragItem;
            bool ok = CanDropOnPoint(index, out string reason);
            Cancel();
            if (index < 0 || index >= _points.Count)
            {
                if (item == null) { Message = ""; return MolleDrop.Cancelled; }
                RemoveItem(item);
                Message = $"Odpięte: {def.DisplayName}{Discard(item, RemovedItems)}";
                Changed?.Invoke();
                return MolleDrop.Removed;
            }
            var point = _points[index];
            if (item != null && point.Contains(item)) { Message = ""; return MolleDrop.Cancelled; }
            if (!ok) { Message = $"Nie pasuje: {reason}"; return MolleDrop.Rejected; }
            if (item == null)
            {
                item = def.CreateItem(1);
                point.TryAdd(item);
                Message = $"Przypięte ({Attachments.KindName(point.Spec.Mount)}): {def.DisplayName}";
                Changed?.Invoke();
                return MolleDrop.Placed;
            }
            RemoveItem(item);
            point.TryAdd(item);
            Message = $"Przełożone: {def.DisplayName} → {point.Spec.DisplayName}";
            Changed?.Invoke();
            return MolleDrop.Moved;
        }

        /// <summary>Odpina przedmiot z punktu (PPM); false, gdy punkt pusty.</summary>
        public bool RemoveFromPoint(int index)
        {
            var item = index >= 0 && index < _points.Count ? ItemIn(_points[index]) : null;
            if (item == null || !_points[index].Remove(item)) return false;
            Message = $"Odpięte: {item.Definition.DisplayName}{Discard(item, RemovedItems)}";
            Changed?.Invoke();
            return true;
        }

        /// <summary>Przedmioty odpięte w trakcie edycji.</summary>
        public readonly List<ItemInstance> RemovedItems = new List<ItemInstance>();

        private void RemoveItem(ItemInstance item)
        {
            foreach (var p in _points) if (p.Remove(item)) return;
        }

        private ItemInstance Probe(ItemDefinition def)
        {
            if (def == null) return null;
            if (!_probes.TryGetValue(def, out var probe)) _probes[def] = probe = def.CreateItem(1);
            return probe;
        }

        public static Vector2Int DefaultGrab(PouchDefinition def)
        {
            var size = Molle.Footprint(def);
            return new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
        }

        public bool BeginFromPalette(int index)
        {
            if (index < 0 || index >= _palette.Count) return false;
            Cancel();
            DragDef = _palette[index];
            DragPouch = null;
            Grab = DefaultGrab(DragDef);
            return true;
        }

        /// <summary>Chwyta ładownicę leżącą na komórce panelu; false, gdy komórka wolna.</summary>
        public bool BeginFromGrid(string panel, Vector2Int cell)
        {
            var pouch = Molle.At(Gear, panel, cell);
            if (pouch == null || !Molle.TryFind(Gear, pouch, out var a)) return false;
            Cancel();
            DragDef = pouch.Definition as PouchDefinition;
            DragPouch = pouch;
            Grab = cell - a.Cell;
            return true;
        }

        public void Cancel() { DragDef = null; DragPouch = null; DragItemDef = null; DragItem = null; }

        /// <summary>Lewy górny róg ładownicy, gdy kursor jest nad komórką <paramref name="cell"/>.</summary>
        public Vector2Int TopLeft(Vector2Int cell) => cell - Grab;

        /// <summary>Podgląd: czy przeciągana ładownica pasuje z kursorem nad komórką panelu.</summary>
        public bool CanDrop(string panel, Vector2Int cell, out string reason)
        {
            reason = null;
            if (!Dragging) { reason = "nic nie trzymasz"; return false; }
            return Molle.CanPlace(Gear, DragDef, panel, TopLeft(cell), out reason, DragPouch);
        }

        /// <summary>
        /// Upuszcza ładownicę: <paramref name="panel"/> = null to poza siatką (ładownica z siatki zostaje zdjęta, z palety – nic).
        /// W siatce: montaż albo przesunięcie, a gdy nie pasuje – odrzucenie (ładownica z siatki zostaje na starym miejscu).
        /// </summary>
        public MolleDrop Drop(string panel, Vector2Int cell)
        {
            if (!Dragging) return MolleDrop.None;
            var def = DragDef;
            var pouch = DragPouch;
            Cancel();
            if (panel == null)
            {
                if (pouch == null) { Message = ""; return MolleDrop.Cancelled; }
                Molle.Remove(Gear, pouch);
                Message = $"Zdjęta: {def.DisplayName}{Discard(pouch, Removed)}";
                Changed?.Invoke();
                return MolleDrop.Removed;
            }
            var at = cell - Grab;
            Grab = Vector2Int.zero;
            if (!Molle.CanPlace(Gear, def, panel, at, out string reason, pouch))
            {
                Message = $"Nie pasuje: {reason}";
                return MolleDrop.Rejected;
            }
            if (pouch == null)
            {
                pouch = def.CreateItem();
                Molle.TryPlace(Gear, pouch, panel, at);
                Message = $"Przypięta: {def.DisplayName}";
                Changed?.Invoke();
                return MolleDrop.Placed;
            }
            Molle.TryMove(Gear, pouch, panel, at);
            Message = $"Przesunięta: {def.DisplayName}";
            Changed?.Invoke();
            return MolleDrop.Moved;
        }

        /// <summary>Zdejmuje ładownicę z komórki (PPM); false, gdy komórka wolna.</summary>
        public bool RemoveAt(string panel, Vector2Int cell)
        {
            var pouch = Molle.At(Gear, panel, cell);
            if (pouch == null || !Molle.Remove(Gear, pouch)) return false;
            Message = $"Zdjęta: {pouch.Definition.DisplayName}{Discard(pouch, Removed)}";
            Changed?.Invoke();
            return true;
        }

        public MollePreset Capture(string name) => MollePreset.Capture(name, Gear);

        /// <summary>Wczytuje preset na edytowany element (ładownice tej samej definicji zostają z zawartością).</summary>
        public int Apply(MollePreset preset)
        {
            if (preset == null) return 0;
            var left = new List<ItemInstance>();
            int n = preset.ApplyTo(Gear, Resolve, left);
            int kept = 0;
            foreach (var l in left) if (Discard(l, Removed).Length > 0) kept++;
            Message = $"Wczytany: {preset.Name} ({n} ładownic){(kept > 0 ? $", {kept} z zawartością do skrzyni" : "")}";
            Changed?.Invoke();
            return n;
        }

        /// <summary>Definicja ładownicy po id z palety stołu.</summary>
        public PouchDefinition Resolve(string id) => _palette.Find(p => p.Id == id);
    }
}
