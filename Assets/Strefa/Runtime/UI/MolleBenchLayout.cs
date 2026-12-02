using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.UI
{
    public enum MolleHitKind { None, Cell, Palette, Save, Take, Exit, Preset, Background }

    /// <summary>Co jest pod kursorem na ekranie stołu MOLLE.</summary>
    public readonly struct MolleHit
    {
        public readonly MolleHitKind Kind;
        public readonly string Panel;
        public readonly Vector2Int Cell;
        public readonly int Index;
        public MolleHit(MolleHitKind kind, string panel = null, Vector2Int cell = default, int index = -1) { Kind = kind; Panel = panel; Cell = cell; Index = index; }
        public override string ToString() => Kind == MolleHitKind.Cell ? $"{Panel}@{Cell.x},{Cell.y}" : $"{Kind}{(Index >= 0 ? $" {Index}" : "")}";
    }

    /// <summary>
    /// Układ ekranu stołu MOLLE (współrzędne GUI: y w dół, bez MonoBehaviour, testowalny): panele siatek obok siebie po lewej,
    /// paleta kafelków ładownic po prawej, pod siatkami przyciski (zapisz preset, weź, wyjdź) i lista zapisanych presetów.
    /// </summary>
    public sealed class MolleBenchLayout
    {
        public sealed class PanelArea
        {
            public MolleGridSpec Spec;
            public Rect Area;
            public Rect Title;
        }

        public const float MaxCell = 64f;
        public const int PaletteColumns = 2;

        public readonly List<PanelArea> Panels = new List<PanelArea>();
        public readonly List<Rect> Tiles = new List<Rect>();
        public readonly List<Rect> PresetButtons = new List<Rect>();
        public Rect Frame, Palette, SaveButton, TakeButton, ExitButton, Header, Footer;
        public float Cell;

        public static MolleBenchLayout Compute(Vector2 screen, IReadOnlyList<MolleGridSpec> grids, int paletteCount, int presetCount)
        {
            var l = new MolleBenchLayout();
            float margin = Mathf.Clamp(screen.y * 0.04f, 12f, 40f);
            l.Frame = new Rect(margin, margin, screen.x - margin * 2f, screen.y - margin * 2f);
            float paletteWidth = Mathf.Clamp(l.Frame.width * 0.3f, 220f, 380f);
            l.Palette = new Rect(l.Frame.xMax - paletteWidth, l.Frame.y + 50f, paletteWidth, l.Frame.height - 50f);
            l.Header = new Rect(l.Frame.x + 16f, l.Frame.y + 8f, l.Frame.width - 32f, 36f);
            l.Footer = new Rect(l.Frame.x + 16f, l.Frame.yMax - 34f, l.Frame.width - paletteWidth - 32f, 28f);

            var gridArea = new Rect(l.Frame.x + 16f, l.Frame.y + 70f, l.Frame.width - paletteWidth - 40f, l.Frame.height - 70f - 220f);
            int totalColumns = 0, maxRows = 1, count = 0;
            if (grids != null)
                foreach (var g in grids)
                {
                    if (g == null) continue;
                    totalColumns += g.Columns; maxRows = Mathf.Max(maxRows, g.Rows); count++;
                }
            int gaps = Mathf.Max(0, count - 1);
            float cell = MaxCell;
            if (totalColumns > 0) cell = Mathf.Min(cell, gridArea.width / (totalColumns + gaps));
            cell = Mathf.Min(cell, (gridArea.height - 30f) / maxRows);
            l.Cell = Mathf.Max(12f, Mathf.Floor(cell));

            float width = (totalColumns + gaps) * l.Cell;
            float x = gridArea.x + Mathf.Max(0f, (gridArea.width - width) * 0.5f);
            float top = gridArea.y + 30f;
            if (grids != null)
                foreach (var g in grids)
                {
                    if (g == null) continue;
                    var area = new Rect(x, top, g.Columns * l.Cell, g.Rows * l.Cell);
                    l.Panels.Add(new PanelArea { Spec = g, Area = area, Title = new Rect(area.x - l.Cell * 0.5f, area.y - 26f, area.width + l.Cell, 22f) });
                    x += (g.Columns + 1) * l.Cell;
                }

            float panelsBottom = top + maxRows * l.Cell;
            float by = panelsBottom + 24f;
            float bw = Mathf.Min(190f, (gridArea.width - 20f) / 3f);
            float bx = gridArea.x + (gridArea.width - (bw * 3f + 20f)) * 0.5f;
            l.SaveButton = new Rect(bx, by, bw, 36f);
            l.TakeButton = new Rect(bx + bw + 10f, by, bw, 36f);
            l.ExitButton = new Rect(bx + (bw + 10f) * 2f, by, bw, 36f);
            float py = by + 50f;
            for (int i = 0; i < presetCount; i++)
            {
                int col = i % 2, row = i / 2;
                var r = new Rect(bx + col * (bw * 1.5f + 10f), py + row * 30f, bw * 1.5f, 26f);
                if (r.yMax > l.Footer.y) break;
                l.PresetButtons.Add(r);
            }

            float tileWidth = (l.Palette.width - 30f) / PaletteColumns;
            const float tileHeight = 92f;
            for (int i = 0; i < paletteCount; i++)
            {
                int col = i % PaletteColumns, row = i / PaletteColumns;
                l.Tiles.Add(new Rect(l.Palette.x + 10f + col * (tileWidth + 10f), l.Palette.y + 36f + row * (tileHeight + 8f), tileWidth, tileHeight));
            }
            return l;
        }

        public PanelArea Panel(string id) => Panels.Find(p => p.Spec.Id == id);

        /// <summary>Prostokąt na ekranie dla komórek panelu (lewy górny róg + rozmiar).</summary>
        public Rect CellRect(string panel, Vector2Int cell, Vector2Int size)
        {
            var p = Panel(panel);
            if (p == null) return Rect.zero;
            return new Rect(p.Area.x + cell.x * Cell, p.Area.y + cell.y * Cell, size.x * Cell, size.y * Cell);
        }

        /// <summary>Środek komórki na ekranie (do testów i przeciągania).</summary>
        public Vector2 CellCenter(string panel, Vector2Int cell) => CellRect(panel, cell, Vector2Int.one).center;

        public MolleHit HitTest(Vector2 point)
        {
            foreach (var p in Panels)
                if (p.Area.Contains(point))
                {
                    int c = Mathf.Clamp(Mathf.FloorToInt((point.x - p.Area.x) / Cell), 0, p.Spec.Columns - 1);
                    int r = Mathf.Clamp(Mathf.FloorToInt((point.y - p.Area.y) / Cell), 0, p.Spec.Rows - 1);
                    return new MolleHit(MolleHitKind.Cell, p.Spec.Id, new Vector2Int(c, r));
                }
            for (int i = 0; i < Tiles.Count; i++)
                if (Tiles[i].Contains(point)) return new MolleHit(MolleHitKind.Palette, index: i);
            if (SaveButton.Contains(point)) return new MolleHit(MolleHitKind.Save);
            if (TakeButton.Contains(point)) return new MolleHit(MolleHitKind.Take);
            if (ExitButton.Contains(point)) return new MolleHit(MolleHitKind.Exit);
            for (int i = 0; i < PresetButtons.Count; i++)
                if (PresetButtons[i].Contains(point)) return new MolleHit(MolleHitKind.Preset, index: i);
            return new MolleHit(Frame.Contains(point) ? MolleHitKind.Background : MolleHitKind.None);
        }
    }
}
