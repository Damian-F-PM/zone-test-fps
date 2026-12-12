using System.Collections.Generic;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Kieszeń na planszy: prostokąt, oznaczenie i opis; <see cref="Payload"/> to obiekt mechaniki (kieszeń), widok go nie czyta.</summary>
    public struct BoardItem
    {
        public BoardRegion Region;
        public string Key, Title, Detail;
        public int Line;
        public bool Veiled;
        public object Payload;
    }

    /// <summary>
    /// Plansza pod H jako dane (bez MonoBehaviour i bez grafiki): kontur sylwetki (odcinki), kieszenie (prostokąty i opisy),
    /// znacznik dłoni i kieszeń pod nim. Kontur liczy się raz (siatki ciała), prostokąty przy zmianie ekwipunku,
    /// a rysuje to wymienialny widok (<see cref="IBoardView"/>).
    /// </summary>
    public sealed class BoardSheet
    {
        public const int GridWidth = 120, GridHeight = 160;

        public float OrthoSize { get; private set; } = 1f;
        public float CenterHeight { get; private set; } = 0.9f;
        public List<Segment> Outline { get; } = new List<Segment>();
        public List<BoardItem> Items { get; } = new List<BoardItem>();
        public Vector2 Cursor { get; private set; } = BoardProjection.CursorStart;
        public int Hover { get; private set; } = -1;
        public BoardItem? HoverItem => Hover >= 0 && Hover < Items.Count ? Items[Hover] : (BoardItem?)null;

        public void SetFrame(float stature) => (OrthoSize, CenterHeight) = BoardProjection.Frame(stature);

        public Vector2 ToSheet(Vector3 local) => BoardProjection.ToSheet(local, OrthoSize, CenterHeight);

        /// <summary>Kontur z trójkątów siatki (punkty w układzie postaci): rzut, wypełnienie siatki komórek, brzeg.</summary>
        public void BuildOutline(IList<Vector3> localPoints, IList<int> triangles)
        {
            var sheet = new List<Vector2>(localPoints.Count);
            foreach (var p in localPoints) sheet.Add(ToSheet(p));
            Outline.Clear();
            Outline.AddRange(SilhouetteMath.Contour(SilhouetteMath.Rasterize(sheet, triangles, GridWidth, GridHeight)));
        }

        /// <summary>Nowe kieszenie; kieszeń pod dłonią zostaje, jeśli dalej jest (po tym samym obiekcie mechaniki).</summary>
        public void SetItems(IEnumerable<BoardItem> items)
        {
            var keep = HoverItem?.Payload;
            Items.Clear();
            Items.AddRange(items);
            Hover = keep != null ? Items.FindIndex(i => Equals(i.Payload, keep)) : -1;
            Hover = Pick();
        }

        /// <summary>Zmienia opis kieszeni (np. zawartość) bez przeliczania położeń.</summary>
        public void SetDetail(int index, string detail)
        {
            if (index < 0 || index >= Items.Count) return;
            var it = Items[index];
            it.Detail = detail;
            Items[index] = it;
        }

        public void Reset() { Cursor = BoardProjection.CursorStart; Hover = -1; Hover = Pick(); }

        /// <summary>Ruch dłoni o ułamek obrazu.</summary>
        public void Move(Vector2 delta) { Cursor = BoardProjection.MoveCursor(Cursor, delta); Hover = Pick(); }

        /// <summary>Dłoń w punkcie obrazu (testy, zrzuty).</summary>
        public void Point(Vector2 uv) { Cursor = BoardProjection.MoveCursor(uv, Vector2.zero); Hover = Pick(); }

        private int Pick()
        {
            var regions = new List<BoardRegion>(Items.Count);
            foreach (var i in Items) regions.Add(i.Region);
            return BoardProjection.RegionAt(regions, Cursor, Hover);
        }
    }

    /// <summary>Wygląd planszy: tylko rysuje dane <see cref="BoardSheet"/> (grafika wymienna, mechanika zostaje).</summary>
    public interface IBoardView
    {
        /// <summary>Rysuje planszę w prostokącie ekranu (współrzędne GUI, y w dół); <paramref name="hint"/> to linijka sterowania.</summary>
        void Draw(Rect screen, BoardSheet sheet, string hint);
    }
}
