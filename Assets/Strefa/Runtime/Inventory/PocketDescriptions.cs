using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Opisy kieszeni dla gracza (lustro przy szafie), wyłącznie z danych: nazwa i siatka kieszeni, jej filtr tagów, przedmioty
    /// z katalogu, które by się w niej zmieściły, i nazwy tagów z <see cref="TagRegistry.Labels"/>.
    /// Np. „Kieszeń biodrowa lewa: średnia (2×1) – magazynek, woda, granat, leki i opatrunki”.
    /// </summary>
    public static class PocketDescriptions
    {
        /// <summary>Rozmiar słownie wg liczby kratek: 1 mała, 2 średnia, do 6 duża, więcej bardzo duża.</summary>
        public static string SizeName(Vector2Int grid)
        {
            int cells = Mathf.Max(1, grid.x) * Mathf.Max(1, grid.y);
            return cells <= 1 ? "mała" : cells <= 2 ? "średnia" : cells <= 6 ? "duża" : "bardzo duża";
        }

        /// <summary>
        /// Rodzaje rzeczy, które się zmieszczą (bez ubrań, oporządzenia i ładownic): nazwa tagu przedmiotu z rejestru,
        /// a bez nazwy – krótka nazwa przedmiotu. Bez powtórzeń, w kolejności katalogu, najwyżej <paramref name="max"/>.
        /// </summary>
        public static List<string> Fits(PocketSpec spec, IEnumerable<ItemDefinition> catalog, Func<string, string> tagLabel, int max = 4)
        {
            var result = new List<string>();
            if (spec == null || catalog == null) return result;
            var probe = new Pocket(spec);
            foreach (var def in catalog)
            {
                if (def == null || def is WearableDefinition || def is PouchDefinition) continue;
                var item = def.CreateItem(1);
                if (!probe.Accepts(item)) continue;
                string label = LabelOf(def, tagLabel);
                if (string.IsNullOrEmpty(label) || result.Contains(label)) continue;
                result.Add(label);
                if (result.Count >= max) break;
            }
            return result;
        }

        /// <summary>Nazwa rodzaju przedmiotu: pierwszy tag z nazwą w rejestrze, inaczej krótka nazwa przedmiotu (małą literą).</summary>
        public static string LabelOf(ItemDefinition def, Func<string, string> tagLabel)
        {
            if (def == null) return null;
            if (tagLabel != null && def.Tags != null)
                foreach (var t in def.Tags)
                {
                    var l = tagLabel(t);
                    if (!string.IsNullOrEmpty(l)) return l;
                }
            var name = !string.IsNullOrEmpty(def.ShortName) ? def.ShortName : def.DisplayName;
            return string.IsNullOrEmpty(name) ? null : char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        /// <summary>Pełny opis kieszeni: nazwa, rozmiar (siatka), rodzaj punktu, „tylko” przy filtrze, co się mieści.</summary>
        public static string Describe(PocketSpec spec, IEnumerable<ItemDefinition> catalog, Func<string, string> tagLabel, int max = 4)
        {
            if (spec == null) return "";
            string kind = spec.IsAttachPoint ? $"{Attachments.KindName(spec.Mount)}, jedna rzecz" : $"{SizeName(spec.Grid)} ({spec.Grid.x}×{spec.Grid.y})";
            var fits = Fits(spec, catalog, tagLabel, max);
            string what = fits.Count == 0 ? "nic z katalogu" : string.Join(", ", fits);
            bool filtered = spec.Accepts != null && spec.Accepts.Any.Count > 0 && !spec.IsAttachPoint;
            return $"{spec.DisplayName}: {kind} – {(filtered ? "tylko " : "")}{what}";
        }
    }

    /// <summary>
    /// Menu kołowe ubrań w lustrze (bez MonoBehaviour): najpierw kategorie (<see cref="ClothingDefinition.Category"/>),
    /// potem warianty kategorii (do założenia) i „Zdejmij” dla założonego elementu tej kategorii.
    /// </summary>
    public static class WardrobeMenu
    {
        public readonly struct Variant
        {
            /// <summary>Do założenia (null przy zdejmowaniu).</summary>
            public readonly ClothingDefinition Wear;
            /// <summary>Do zdjęcia (null przy zakładaniu).</summary>
            public readonly ItemInstance TakeOff;
            public readonly bool IsWorn;
            public Variant(ClothingDefinition wear, ItemInstance takeOff, bool isWorn) { Wear = wear; TakeOff = takeOff; IsWorn = isWorn; }
            public string Label => TakeOff != null ? $"Zdejmij: {TakeOff.Definition.DisplayName}" : $"{(IsWorn ? "● " : "")}{Wear.DisplayName}";
        }

        /// <summary>Kategoria przestawiania kolejności ubierania (warstwy dynamiczne): na końcu menu, gdy jest co przestawiać.</summary>
        public const string OrderCategory = "Kolejność warstw";

        /// <summary>Kategorie w kolejności pierwszego wystąpienia w szafie; z założonymi (layered) na końcu „Kolejność warstw”, gdy da się coś przestawić.</summary>
        public static List<string> Categories(IEnumerable<WearableDefinition> wardrobe, IReadOnlyList<ItemInstance> layered = null)
        {
            var result = new List<string>();
            if (wardrobe != null)
                foreach (var d in wardrobe)
                    if (d is ClothingDefinition c && !string.IsNullOrEmpty(c.Category) && !result.Contains(c.Category)) result.Add(c.Category);
            if (OrderEntries(layered).Count >= 2) result.Add(OrderCategory);
            return result;
        }

        /// <summary>
        /// Wpisy przestawiania: założone od ciała na zewnątrz (bez plecaka, który zawsze jest ostatni). Wybór wpisu = element
        /// o jedno miejsce bliżej ciała, ze spodu wraca na wierzch (<see cref="WornSet.CycleInward"/>).
        /// </summary>
        public static List<(ItemInstance Item, string Label)> OrderEntries(IReadOnlyList<ItemInstance> layered)
        {
            var result = new List<(ItemInstance, string)>();
            if (layered == null) return result;
            int n = 0;
            foreach (var item in layered)
            {
                if (WornSet.AlwaysLast(WornSet.WearableOf(item))) continue;
                n++;
                result.Add((item, $"{n}. {item.Definition.DisplayName} ↓"));
            }
            if (result.Count > 0)
            {
                var (first, _) = result[0];
                result[0] = (first, $"1. {first.Definition.DisplayName} ↑ na wierzch");
            }
            return result;
        }

        /// <summary>Wpis przełącznika sposobu dopasowania warstw w lustrze (ostatni w kategorii „Kolejność warstw”).</summary>
        public static string LayerModeLabel(Strefa.Inventory.Layers.LayerFitMode mode) => mode switch
        {
            Strefa.Inventory.Layers.LayerFitMode.Push => "Dopasowanie: wypychanie (zmień na spłaszczanie)",
            Strefa.Inventory.Layers.LayerFitMode.Flatten => "Dopasowanie: spłaszczanie (zmień na nakładanie)",
            _ => "Dopasowanie: nakładanie (zmień na wypychanie)",
        };

        /// <summary>Kolejność jednym napisem, od ciała: „koszula → kurtka → LBV → plecak”.</summary>
        public static string OrderText(IReadOnlyList<ItemInstance> layered)
        {
            var names = new List<string>();
            if (layered != null) foreach (var i in layered) names.Add(i.Definition.DisplayName);
            return string.Join(" → ", names);
        }

        /// <summary>Warianty kategorii: ubrania z szafy (założone oznaczone, nie do wybrania) i zdjęcie założonych z tej kategorii.</summary>
        public static List<Variant> Variants(string category, IEnumerable<WearableDefinition> wardrobe, IEnumerable<ItemInstance> worn)
        {
            var result = new List<Variant>();
            var wornList = worn != null ? new List<ItemInstance>(worn) : new List<ItemInstance>();
            if (wardrobe != null)
                foreach (var d in wardrobe)
                    if (d is ClothingDefinition c && c.Category == category)
                        result.Add(new Variant(c, null, wornList.Exists(w => w.Definition == c)));
            foreach (var w in wornList)
                if (w.Definition is ClothingDefinition c && c.Category == category) result.Add(new Variant(null, w, true));
            return result;
        }
    }

    /// <summary>
    /// Rozkład opisów kieszeni wokół odbicia (bez MonoBehaviour): punkt po lewej połowie ekranu dostaje etykietę w lewej kolumnie,
    /// po prawej – w prawej; w kolumnie etykiety są w kolejności wysokości punktów i nie nachodzą na siebie.
    /// </summary>
    public static class MirrorLabels
    {
        public readonly struct Label
        {
            public readonly int Index;
            public readonly Rect Box;
            public readonly Vector2 Target;
            public Label(int index, Rect box, Vector2 target) { Index = index; Box = box; Target = target; }
            /// <summary>Punkt na brzegu etykiety, z którego wychodzi strzałka do celu.</summary>
            public Vector2 Anchor => Target.x < Box.x ? new Vector2(Box.x, Box.center.y) : new Vector2(Box.xMax, Box.center.y);
        }

        /// <summary>Etykiety dla punktów (współrzędne GUI, y w dół); <paramref name="height"/> jednej etykiety, odstęp 6 px.</summary>
        public static List<Label> Layout(IReadOnlyList<Vector2> targets, Vector2 screen, float width, float height, float margin = 16f)
        {
            var result = new List<Label>();
            if (targets == null) return result;
            foreach (bool left in new[] { true, false })
            {
                var column = new List<int>();
                for (int i = 0; i < targets.Count; i++)
                    if ((targets[i].x < screen.x * 0.5f) == left) column.Add(i);
                column.Sort((a, b) => targets[a].y.CompareTo(targets[b].y));
                float x = left ? margin : screen.x - margin - width;
                float gap = 6f;
                float y = margin;
                var boxes = new List<Rect>();
                foreach (int i in column)
                {
                    float want = Mathf.Clamp(targets[i].y - height * 0.5f, margin, screen.y - margin - height);
                    y = Mathf.Max(y, want);
                    boxes.Add(new Rect(x, y, width, height));
                    y += height + gap;
                }
                // Za nisko: przesunięcie całej kolumny w górę, ile trzeba (bez wyjścia nad górny margines).
                float overflow = boxes.Count > 0 ? boxes[boxes.Count - 1].yMax - (screen.y - margin) : 0f;
                for (int k = 0; k < boxes.Count; k++)
                {
                    var b = boxes[k];
                    if (overflow > 0f) b.y = Mathf.Max(margin + k * (height + gap), b.y - overflow);
                    result.Add(new Label(column[k], b, targets[column[k]]));
                }
            }
            result.Sort((a, b) => a.Index.CompareTo(b.Index));
            return result;
        }
    }
}
