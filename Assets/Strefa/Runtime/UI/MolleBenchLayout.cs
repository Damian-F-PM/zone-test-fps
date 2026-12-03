using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.UI
{
    public enum MolleHitKind { None, Cell, Palette, Save, Take, Exit, Preset, Background, Point, ItemTile, TurnLeft, TurnRight }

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
        /// <summary>Punkty zewnętrzne (karabińczyki, troki) w rzędzie pod panelami.</summary>
        public readonly List<Rect> Points = new List<Rect>();
        /// <summary>Kafelki przedmiotów do przypięcia (w palecie pod ładownicami).</summary>
        public readonly List<Rect> ItemTiles = new List<Rect>();
        public Rect ItemsHeader;
        public Rect Frame, Palette, SaveButton, TakeButton, ExitButton, Header, Footer;
        /// <summary>Widok 3D (stół): obszar modelu na blacie (bez tła, kursor trafia w model) i strzałki obrotu.</summary>
        public Rect ModelArea, TurnLeft, TurnRight;
        public bool ModelView;

        /// <summary>
        /// Układ przy modelu 3D na stole: paleta po prawej jak zwykle, siatki rysuje model, więc paneli nie ma;
        /// punkty zewnętrzne, przyciski i presety idą na dół, środek zostaje na model, po bokach strzałki obrotu.
        /// </summary>
        public static MolleBenchLayout ComputeModelView(Vector2 screen, int paletteCount, int presetCount, int pointCount = 0, int itemCount = 0)
        {
            var l = Compute(screen, null, paletteCount, presetCount, pointCount, itemCount);
            l.ModelView = true;
            float top = float.MaxValue, bottom = float.MinValue;
            void Span(Rect r, float header = 0f) { top = Mathf.Min(top, r.y - header); bottom = Mathf.Max(bottom, r.yMax); }
            foreach (var r in l.Points) Span(r, 22f); // nad punktami podpis
            Span(l.SaveButton);
            foreach (var r in l.PresetButtons) Span(r);
            float shift = (l.Footer.y - 8f) - bottom;
            if (shift > 0f)
            {
                for (int i = 0; i < l.Points.Count; i++) l.Points[i] = Move(l.Points[i], shift);
                for (int i = 0; i < l.PresetButtons.Count; i++) l.PresetButtons[i] = Move(l.PresetButtons[i], shift);
                l.SaveButton = Move(l.SaveButton, shift); l.TakeButton = Move(l.TakeButton, shift); l.ExitButton = Move(l.ExitButton, shift);
                top += shift;
            }
            float left = l.Frame.x, right = l.Palette.x - 10f;
            l.ModelArea = new Rect(left, l.Header.yMax + 4f, right - left, Mathf.Max(40f, top - 8f - (l.Header.yMax + 4f)));
            float aw = 48f, ah = 60f, ay = l.ModelArea.y + 6f; // w górnych rogach: nie zasłaniają modelu ani kratownicy
            l.TurnLeft = new Rect(l.ModelArea.x + 8f, ay, aw, ah);
            l.TurnRight = new Rect(l.ModelArea.xMax - aw - 8f, ay, aw, ah);
            return l;
        }

        private static Rect Move(Rect r, float dy) => new Rect(r.x, r.y + dy, r.width, r.height);
        public float Cell;

        public static MolleBenchLayout Compute(Vector2 screen, IReadOnlyList<MolleGridSpec> grids, int paletteCount, int presetCount,
            int pointCount = 0, int itemCount = 0)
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

            float panelsBottom = count > 0 ? top + maxRows * l.Cell : gridArea.y;
            float by = panelsBottom + 24f;
            if (pointCount > 0)
            {
                // Rząd punktów: karabińczyki i troki (kafelek na jeden przedmiot).
                float pw = Mathf.Min(150f, (gridArea.width - 10f * (pointCount - 1)) / pointCount);
                float px = gridArea.x + (gridArea.width - (pw * pointCount + 10f * (pointCount - 1))) * 0.5f;
                for (int i = 0; i < pointCount; i++) l.Points.Add(new Rect(px + i * (pw + 10f), by + 22f, pw, 64f));
                by += 22f + 64f + 20f;
            }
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
            int pouchRows = (paletteCount + PaletteColumns - 1) / PaletteColumns;
            float iy = l.Palette.y + 36f + pouchRows * (tileHeight + 8f) + 6f;
            l.ItemsHeader = new Rect(l.Palette.x + 10f, iy, l.Palette.width - 20f, 24f);
            const float itemHeight = 44f;
            for (int i = 0; i < itemCount; i++)
            {
                int col = i % PaletteColumns, row = i / PaletteColumns;
                l.ItemTiles.Add(new Rect(l.Palette.x + 10f + col * (tileWidth + 10f), iy + 28f + row * (itemHeight + 6f), tileWidth, itemHeight));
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
            for (int i = 0; i < Points.Count; i++)
                if (Points[i].Contains(point)) return new MolleHit(MolleHitKind.Point, index: i);
            for (int i = 0; i < ItemTiles.Count; i++)
                if (ItemTiles[i].Contains(point)) return new MolleHit(MolleHitKind.ItemTile, index: i);
            if (ModelView && TurnLeft.Contains(point)) return new MolleHit(MolleHitKind.TurnLeft);
            if (ModelView && TurnRight.Contains(point)) return new MolleHit(MolleHitKind.TurnRight);
            if (SaveButton.Contains(point)) return new MolleHit(MolleHitKind.Save);
            if (TakeButton.Contains(point)) return new MolleHit(MolleHitKind.Take);
            if (ExitButton.Contains(point)) return new MolleHit(MolleHitKind.Exit);
            for (int i = 0; i < PresetButtons.Count; i++)
                if (PresetButtons[i].Contains(point)) return new MolleHit(MolleHitKind.Preset, index: i);
            return new MolleHit(Frame.Contains(point) ? MolleHitKind.Background : MolleHitKind.None);
        }
    }
}
