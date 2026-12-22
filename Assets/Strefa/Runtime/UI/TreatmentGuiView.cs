using Strefa.Vitals;
using Strefa.World;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Placeholder IMGUI leczenia: lista zabiegów albo plansza minigry z prostokątów.</summary>
    public sealed class TreatmentGuiView : ITreatmentView
    {
        private static readonly Color Panel = new Color(0.07f, 0.075f, 0.08f, 0.97f);
        private static readonly Color Skin = new Color(0.62f, 0.45f, 0.36f), Flesh = new Color(0.42f, 0.09f, 0.08f), Dark = new Color(0.22f, 0.03f, 0.03f);
        private static readonly Color Metal = new Color(0.82f, 0.84f, 0.86f), Mark = new Color(0.98f, 0.85f, 0.3f);

        private GUIStyle _title, _text, _button;
        private bool _held;

        public TreatmentInput Draw(TreatmentSession s)
        {
            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
                _text = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
                _button = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(12, 12, 8, 8) };
            }
            var input = new TreatmentInput { Choice = -1 };
            float w = Mathf.Min(720f, Screen.width - 20f), h = Mathf.Min(660f, Screen.height - 20f);
            var area = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Fill(area, Panel);
            var inner = new Rect(area.x + 24f, area.y + 20f, area.width - 48f, area.height - 40f);
            if (s.Active == null) { _held = false; DrawList(s, inner, ref input); }
            else DrawGame(s, inner, ref input);
            return input;
        }

        private void DrawList(TreatmentSession s, Rect inner, ref TreatmentInput input)
        {
            GUILayout.BeginArea(inner);
            GUILayout.Label($"Leczenie   {s.Time}", _title);
            GUILayout.Label(s.Rows.Count > 0 ? "Wybierz zabieg." : "Nie ma już nic do zrobienia przy ranach.", _text);
            GUILayout.Space(10f);
            for (int i = 0; i < s.Rows.Count; i++)
            {
                var row = s.Rows[i];
                bool was = GUI.enabled;
                GUI.enabled = row.Enabled;
                if (GUILayout.Button(row.Text, _button, GUILayout.MinHeight(38f))) input.Choice = i;
                GUI.enabled = was;
                if (!row.Enabled) GUILayout.Label("    " + row.Reason, _text);
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(s.Message, _text);
            if (GUILayout.Button("Skończ  (Esc)", _button, GUILayout.Height(40f))) input.Back = true;
            GUILayout.EndArea();
        }

        private void DrawGame(TreatmentSession s, Rect inner, ref TreatmentInput input)
        {
            GUI.Label(new Rect(inner.x, inner.y, inner.width, 32f), s.ActiveTitle, _title);
            GUI.Label(new Rect(inner.x, inner.y + 34f, inner.width, 28f), s.Active.Hint, _text);
            float size = Mathf.Min(inner.width, inner.height - 120f);
            var board = new Rect(inner.x + (inner.width - size) * 0.5f, inner.y + 68f, size, size);
            if (GUI.Button(new Rect(inner.x, inner.yMax - 40f, inner.width, 40f), "Przerwij  (Esc)", _button)) input.Back = true;

            var e = Event.current;
            input.Cursor = new Vector2((e.mousePosition.x - board.x) / size, (e.mousePosition.y - board.y) / size);
            if (e.type == EventType.MouseDown && e.button == 0 && board.Contains(e.mousePosition)) { input.Pressed = true; _held = true; }
            if (e.rawType == EventType.MouseUp && e.button == 0) _held = false;
            input.Held = _held;
            if (e.type != EventType.Repaint) return;

            Fill(board, Skin);
            Rect At(Vector2 p, float pw, float ph) => new Rect(board.x + (p.x - pw * 0.5f) * size, board.y + (p.y - ph * 0.5f) * size, pw * size, ph * size);
            switch (s.Active)
            {
                case BulletGame g:
                    const int slices = 60;
                    float dy = (BulletGame.BottomY + 0.04f - BulletGame.MouthY) / slices;
                    for (int i = 0; i < slices; i++)
                    {
                        float y = BulletGame.MouthY + (i + 0.5f) * dy;
                        var c = new Vector2(g.CenterX(y), y);
                        Fill(At(c, BulletGame.HalfWidth * 2f + 0.03f, dy * 1.1f), g.Touching ? new Color(0.75f, 0.12f, 0.1f) : Flesh);
                        Fill(At(c, BulletGame.HalfWidth * 2f, dy * 1.1f), Dark);
                    }
                    Fill(At(g.Bullet, 0.035f, 0.05f), new Color(0.72f, 0.5f, 0.25f));
                    float close = g.Grabbed ? 0.022f : 0.032f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float top = Mathf.Max(0f, g.Tip.y - 0.3f);
                        Fill(At(new Vector2(g.Tip.x + side * close, (g.Tip.y + top) * 0.5f), 0.01f, g.Tip.y - top + 0.02f), Metal);
                    }
                    break;
                case StitchGame g:
                    for (int i = 0; i < 40; i++)
                    {
                        float x = Mathf.Lerp(0.12f, 0.88f, (i + 0.5f) / 40f);
                        Fill(At(new Vector2(x, g.WoundY(x)), 0.021f, 0.045f), Flesh);
                    }
                    for (int i = 0; i < g.Targets.Count; i++)
                    {
                        if (i < g.Index)
                        {
                            Fill(At(g.Targets[i], 0.012f, 0.012f), Color.black);
                            if (i % 2 == 1) Fill(At((g.Targets[i] + g.Targets[i - 1]) * 0.5f, 0.006f, StitchGame.SideOffset * 2f), Color.black);
                        }
                        else if (i == g.Index) { Fill(At(g.Targets[i], 0.04f, 0.04f), Mark); Fill(At(g.Targets[i], 0.012f, 0.012f), Color.black); }
                        else Fill(At(g.Targets[i], 0.012f, 0.012f), new Color(0f, 0f, 0f, 0.35f));
                    }
                    Fill(At(g.Tip, 0.008f, 0.03f), Metal);
                    Fill(At(g.Tip, 0.03f, 0.008f), Metal);
                    break;
                case TimedProcedure g:
                    Fill(At(new Vector2(0.5f, 0.5f), 0.7f, 0.05f), Dark);
                    Fill(new Rect(board.x + 0.15f * size, board.y + 0.475f * size, 0.7f * size * g.Progress, 0.05f * size), Metal);
                    break;
            }
        }

        private static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
