using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Placeholder IMGUI ekranów wyprawy: ciemny panel, czcionka 16–18 px, przyciski klikalne kursorem, cyfry 1–9, Enter i Esc
    /// z Input System. Mapa jako prosta plansza 2D: punkty jako podpisane prostokąty, odcinki jako linie, bieżący punkt wyróżniony.
    /// </summary>
    public sealed class ExpeditionGuiView : IExpeditionView
    {
        private static readonly Color Panel = new Color(0.07f, 0.075f, 0.08f, 0.95f);
        private static readonly Color Board = new Color(0.13f, 0.15f, 0.12f, 1f);
        private static readonly Color LineIdle = new Color(0.45f, 0.45f, 0.42f, 0.8f);
        private static readonly Color LineActive = new Color(0.95f, 0.8f, 0.35f, 1f);
        private static readonly Color NodeIdle = new Color(0.22f, 0.24f, 0.22f, 1f);
        private static readonly Color NodeReach = new Color(0.32f, 0.36f, 0.26f, 1f);
        private static readonly Color NodeCurrent = new Color(0.75f, 0.55f, 0.15f, 1f);

        private GUIStyle _title, _text, _small, _button, _hud, _hint, _node;
        private Vector2 _scroll;
        private ExpeditionScreenKind _lastScreen;

        private void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.95f, 0.9f, 0.8f) } };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = false, normal = { textColor = new Color(0.88f, 0.88f, 0.85f) } };
            _small = new GUIStyle(_text) { fontSize = 16, normal = { textColor = new Color(0.7f, 0.7f, 0.66f) } };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(12, 12, 8, 8) };
            _hud = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 5, 5) };
            _hint = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _node = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Color.white } };
        }

        // ---------- Ekrany ----------

        public ExpeditionCommand DrawBriefing(BriefingScreen s)
        {
            Begin(ExpeditionScreenKind.Briefing);
            var cmd = ExpeditionCommand.None;
            var area = Centered(760f, 640f);
            Fill(area, Panel);
            GUILayout.BeginArea(Inset(area, 24f));
            GUILayout.Label(s.Title, _title);
            GUILayout.Space(8f);
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(s.Body, _text);
            GUILayout.Space(10f);
            foreach (var f in s.Facts) GUILayout.Label(f, _small);
            GUILayout.EndScrollView();
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (s.CanAccept && GUILayout.Button("Przyjmij kontrakt  (Enter)", _button, GUILayout.Height(40f))) cmd = new ExpeditionCommand(ExpeditionCommandKind.Accept);
            if (GUILayout.Button("Zamknij  (Esc)", _button, GUILayout.Height(40f))) cmd = new ExpeditionCommand(ExpeditionCommandKind.Back);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            return cmd;
        }

        public ExpeditionCommand DrawMap(TravelMapScreen s)
        {
            Begin(ExpeditionScreenKind.Map);
            var cmd = ExpeditionCommand.None;
            float w = Mathf.Min(Screen.width - 40f, 1280f), h = Mathf.Min(Screen.height - 80f, 720f);
            var area = Centered(w, h);
            Fill(area, Panel);
            var board = new Rect(area.x + 16f, area.y + 56f, area.width * 0.56f, area.height - 72f);
            GUI.Label(new Rect(area.x + 16f, area.y + 12f, area.width - 32f, 32f), $"{s.Title}   {s.Clock}", _title);
            DrawBoard(s, board);

            var side = new Rect(board.xMax + 16f, area.y + 56f, area.xMax - board.xMax - 32f, area.height - 72f);
            GUILayout.BeginArea(side);
            GUILayout.Label(s.Subtitle, _text);
            GUILayout.Space(10f);
            if (s.Rows.Count == 0) GUILayout.Label("Stąd nie ma dróg.", _small);
            foreach (var row in s.Rows)
                if (GUILayout.Button($"{row.Index + 1}. {row.Text}", _button, GUILayout.MinHeight(40f))) cmd = ExpeditionCommand.Choose(row.Index);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Wybór trasy: klik albo cyfra. Czas i zmęczenie liczą się od razu.", _small);
            if (s.CanGoBack && GUILayout.Button("Wróć  (Esc)", _button, GUILayout.Height(40f))) cmd = new ExpeditionCommand(ExpeditionCommandKind.Back);
            GUILayout.EndArea();
            return cmd;
        }

        private void DrawBoard(TravelMapScreen s, Rect board)
        {
            Fill(board, Board);
            var points = s.Layout(new BoardRect(board.x, board.y, board.width, board.height), 70f);
            if (Event.current.type == EventType.Repaint)
                foreach (var l in s.Lines)
                    if (points.TryGetValue(l.FromId, out var a) && points.TryGetValue(l.ToId, out var b))
                        Line(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), l.Active ? 4f : 2f, l.Active ? LineActive : LineIdle);
            const float nw = 150f, nh = 46f;
            foreach (var n in s.Nodes)
            {
                if (!points.TryGetValue(n.Id, out var p)) continue;
                var r = new Rect(p.X - nw * 0.5f, p.Y - nh * 0.5f, nw, nh);
                Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), n.Current ? Color.white : new Color(0f, 0f, 0f, 0.6f));
                Fill(r, n.Current ? NodeCurrent : n.Reachable ? NodeReach : NodeIdle);
                GUI.Label(r, $"{n.Name}\n({n.KindLabel})", _node);
            }
        }

        public ExpeditionCommand DrawEvent(EventScreen s)
        {
            Begin(ExpeditionScreenKind.Event);
            var cmd = ExpeditionCommand.None;
            var area = Centered(720f, 520f);
            Fill(area, Panel);
            GUILayout.BeginArea(Inset(area, 24f));
            GUILayout.Label(s.Title, _title);
            GUILayout.Space(8f);
            GUILayout.Label(s.Text, _text);
            GUILayout.Space(14f);
            foreach (var row in s.Rows)
            {
                bool was = GUI.enabled;
                GUI.enabled = row.Enabled;
                if (GUILayout.Button(row.Text, _button, GUILayout.MinHeight(40f)) && row.Enabled) cmd = ExpeditionCommand.Choose(row.Index);
                GUI.enabled = was;
                if (!row.Enabled && row.Reason != null) GUILayout.Label("    " + row.Reason, _small);
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Wybór: klik albo cyfra.", _small);
            GUILayout.EndArea();
            return cmd;
        }

        public ExpeditionCommand DrawCamp(CampScreen s)
        {
            Begin(ExpeditionScreenKind.Camp);
            var cmd = ExpeditionCommand.None;
            var area = Centered(720f, 600f);
            Fill(area, Panel);
            GUILayout.BeginArea(Inset(area, 24f));
            GUILayout.Label(s.Title, _title);
            GUILayout.Label(s.Time, _text);
            foreach (var line in s.Body) GUILayout.Label(line, _small);
            GUILayout.Space(14f);
            foreach (var row in s.Rows)
            {
                bool was = GUI.enabled;
                GUI.enabled = row.Enabled;
                if (GUILayout.Button(row.Text, _button, GUILayout.MinHeight(40f)) && row.Enabled) cmd = ExpeditionCommand.Choose(row.Index);
                GUI.enabled = was;
                if (!row.Enabled) GUILayout.Label("    " + row.Reason, _small);
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(s.Message, _text);
            if (GUILayout.Button("Wróć na mapę  (Esc)", _button, GUILayout.Height(40f))) cmd = new ExpeditionCommand(ExpeditionCommandKind.Back);
            GUILayout.EndArea();
            return cmd;
        }

        public ExpeditionCommand DrawReport(ReportScreen s)
        {
            Begin(ExpeditionScreenKind.Report);
            var cmd = ExpeditionCommand.None;
            var area = Centered(780f, Mathf.Min(Screen.height - 60f, 720f));
            Fill(area, Panel);
            GUILayout.BeginArea(Inset(area, 24f));
            GUILayout.Label(s.Title, _title);
            GUILayout.Space(8f);
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(s.Text, _text);
            GUILayout.EndScrollView();
            GUILayout.Space(8f);
            if (GUILayout.Button("Jeszcze raz  (Enter)", _button, GUILayout.Height(44f))) cmd = new ExpeditionCommand(ExpeditionCommandKind.Restart);
            GUILayout.EndArea();
            return cmd;
        }

        public void DrawHud(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            Styles();
            var content = new GUIContent(line);
            var size = _hud.CalcSize(content);
            GUI.Box(new Rect(10f, 10f, size.x, size.y), content, _hud);
        }

        public void DrawHint(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Styles();
            var content = new GUIContent(text);
            var size = _hint.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.5f + 40f, size.x, size.y), content, _hint);
        }

        public void DrawFade(float alpha)
        {
            if (alpha <= 0.001f) return;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, Mathf.Clamp01(alpha)));
        }

        // ---------- Klawisze ----------

        public ExpeditionCommand ReadKeys(ExpeditionScreenKind screen, bool canGoBack)
        {
            var kb = Keyboard.current;
            if (kb == null || screen == ExpeditionScreenKind.None) return ExpeditionCommand.None;
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            bool esc = kb.escapeKey.wasPressedThisFrame;
            int digit = Digit(kb);
            switch (screen)
            {
                case ExpeditionScreenKind.Briefing:
                    if (enter) return new ExpeditionCommand(ExpeditionCommandKind.Accept);
                    if (esc) return new ExpeditionCommand(ExpeditionCommandKind.Back);
                    break;
                case ExpeditionScreenKind.Map:
                case ExpeditionScreenKind.Camp:
                    if (digit >= 0) return ExpeditionCommand.Choose(digit);
                    if (esc && canGoBack) return new ExpeditionCommand(ExpeditionCommandKind.Back);
                    break;
                case ExpeditionScreenKind.Event:
                    if (digit >= 0) return ExpeditionCommand.Choose(digit);
                    break;
                case ExpeditionScreenKind.Report:
                    if (enter) return new ExpeditionCommand(ExpeditionCommandKind.Restart);
                    break;
            }
            return ExpeditionCommand.None;
        }

        private static int Digit(Keyboard kb)
        {
            var top = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
            var pad = new[] { kb.numpad1Key, kb.numpad2Key, kb.numpad3Key, kb.numpad4Key, kb.numpad5Key, kb.numpad6Key, kb.numpad7Key, kb.numpad8Key, kb.numpad9Key };
            for (int i = 0; i < top.Length; i++)
                if (top[i].wasPressedThisFrame || pad[i].wasPressedThisFrame) return i;
            return -1;
        }

        // ---------- Pomocnicze ----------

        private void Begin(ExpeditionScreenKind screen)
        {
            Styles();
            if (_lastScreen != screen) { _scroll = Vector2.zero; _lastScreen = screen; }
        }

        private static Rect Centered(float w, float h)
        {
            w = Mathf.Min(w, Screen.width - 20f);
            h = Mathf.Min(h, Screen.height - 20f);
            return new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        }

        private static Rect Inset(Rect r, float m) => new Rect(r.x + m, r.y + m, r.width - 2f * m, r.height - 2f * m);

        private static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var matrix = GUI.matrix;
            var old = GUI.color;
            GUI.color = c;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = old;
        }
    }
}
