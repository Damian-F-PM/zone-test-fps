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

        public MolleEditor(ItemInstance gear, IEnumerable<PouchDefinition> palette)
        {
            Gear = gear;
            if (palette != null) foreach (var p in palette) if (p != null) _palette.Add(p);
        }

        public static Vector2Int DefaultGrab(PouchDefinition def)
        {
            var size = Molle.Footprint(def);
            return new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
        }

        public bool BeginFromPalette(int index)
        {
            if (index < 0 || index >= _palette.Count) return false;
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
            DragDef = pouch.Definition as PouchDefinition;
            DragPouch = pouch;
            Grab = cell - a.Cell;
            return true;
        }

        public void Cancel() { DragDef = null; DragPouch = null; }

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
                Removed.Add(pouch);
                Message = $"Zdjęta: {def.DisplayName}";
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
            Removed.Add(pouch);
            Message = $"Zdjęta: {pouch.Definition.DisplayName}";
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
            Removed.AddRange(left);
            Message = $"Wczytany: {preset.Name} ({n} ładownic)";
            Changed?.Invoke();
            return n;
        }

        /// <summary>Definicja ładownicy po id z palety stołu.</summary>
        public PouchDefinition Resolve(string id) => _palette.Find(p => p.Id == id);
    }
}
