using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Widok zastępczy planszy (IMGUI) w stylu rysunku technicznego: jednolite tło, kontur sylwetki liniami, kieszenie jako
    /// kontrastowe prostokąty z numerami, znacznik dłoni, opis kieszeni pod dłonią. Bez cieniowania i tekstur; do podmiany.
    /// </summary>
    public sealed class BoardSketchView : IBoardView
    {
        public int FontSize = 16;
        public Color Paper = new Color(0.10f, 0.16f, 0.24f, 0.92f);
        public Color Ink = new Color(0.86f, 0.92f, 1f, 0.95f);
        public Color Line1 = new Color(1f, 0.35f, 0.25f, 1f);
        public Color Line2 = new Color(1f, 0.85f, 0.15f, 1f);
        public float OutlineWidth = 2f;

        private GUIStyle _label, _key, _box;

        public void Draw(Rect screen, BoardSheet sheet, string hint)
        {
            _label ??= new GUIStyle(GUI.skin.box) { fontSize = FontSize, alignment = TextAnchor.MiddleLeft, wordWrap = false, padding = new RectOffset(8, 8, 4, 4), richText = true };
            _key ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(FontSize * 0.85f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _box ??= new GUIStyle(GUI.skin.box) { fontSize = FontSize, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 3, 3) };
            var old = GUI.color;

            Fill(screen, Paper);
            // Ramka arkusza i siatka pomocnicza jak na kalce.
            var grid = new Color(Ink.r, Ink.g, Ink.b, 0.08f);
            for (int i = 1; i < 8; i++)
            {
                float x = screen.x + screen.width * i / 8f, y = screen.y + screen.height * i / 8f;
                Line(new Vector2(x, screen.yMin), new Vector2(x, screen.yMax), grid, 1f);
                Line(new Vector2(screen.xMin, y), new Vector2(screen.xMax, y), grid, 1f);
            }
            Frame(screen, new Color(Ink.r, Ink.g, Ink.b, 0.5f), 1.5f);

            foreach (var s in sheet.Outline) Line(ToGui(screen, s.A), ToGui(screen, s.B), Ink, OutlineWidth);

            for (int i = 0; i < sheet.Items.Count; i++)
            {
                var it = sheet.Items[i];
                bool hover = i == sheet.Hover;
                var a = ToGui(screen, new Vector2(it.Region.Rect.xMin, it.Region.Rect.yMax));
                var r = new Rect(a.x, a.y, it.Region.Rect.width * screen.width, it.Region.Rect.height * screen.height);
                var color = it.Line == 2 ? Line2 : Line1;
                if (it.Region.Behind) color.a = 0.4f; // z tyłu ciała: blady obrys
                if (hover) { Fill(r, new Color(color.r, color.g, color.b, 0.35f)); color = Color.white; }
                else Fill(r, new Color(color.r, color.g, color.b, it.Region.Behind ? 0.06f : 0.16f));
                Frame(r, color, hover ? 3f : 2f);
                _key.normal.textColor = color;
                GUI.Label(r, it.Key, _key);
            }

            var title = new GUIContent(hint);
            Vector2 ts = _box.CalcSize(title);
            GUI.Box(new Rect(screen.x, screen.y - ts.y - 4f, ts.x, ts.y), title, _box);

            var hand = ToGui(screen, sheet.Cursor);
            float m = Mathf.Max(14f, screen.height * 0.025f);
            Line(hand - new Vector2(m, 0f), hand + new Vector2(m, 0f), Color.white, 2f);
            Line(hand - new Vector2(0f, m), hand + new Vector2(0f, m), Color.white, 2f);
            Frame(new Rect(hand.x - m * 0.4f, hand.y - m * 0.4f, m * 0.8f, m * 0.8f), Color.white, 2f);

            if (sheet.HoverItem is { } h)
            {
                string where = h.Region.Behind ? "  <i>(z tyłu)</i>" : "";
                var text = new GUIContent($"<b>{h.Key}</b>  {h.Title}{(h.Veiled ? "  <i>(pod okryciem)</i>" : "")}{where}\n{h.Detail}");
                Vector2 ls = _label.CalcSize(text);
                var rect = new Rect(hand.x + m * 1.5f, hand.y - ls.y * 0.5f, ls.x, ls.y);
                rect.x = Mathf.Min(rect.x, Screen.width - ls.x - 4f);
                Fill(rect, new Color(0.05f, 0.07f, 0.1f, 0.9f));
                GUI.Box(rect, text, _label);
            }
            GUI.color = old;
        }

        /// <summary>Obraz planszy (0..1, y w górę) do współrzędnych GUI.</summary>
        public static Vector2 ToGui(Rect screen, Vector2 uv) => new Vector2(screen.x + uv.x * screen.width, screen.y + (1f - uv.y) * screen.height);

        private static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Frame(Rect r, Color c, float w)
        {
            Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), c, w);
            Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), c, w);
            Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), c, w);
            Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), c, w);
        }

        private static void Line(Vector2 a, Vector2 b, Color color, float width)
        {
            var matrix = GUI.matrix;
            var old = GUI.color;
            GUI.color = color;
            Vector2 d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, d.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = old;
        }
    }
}
