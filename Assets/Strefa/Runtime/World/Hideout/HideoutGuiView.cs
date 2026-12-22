using System.Collections.Generic;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Placeholder hideoutu w IMGUI: lista stacji i mata z częściami jako podpisane prostokąty. Brud przyciemnia część na brązowo.</summary>
    public sealed class HideoutGuiView : IHideoutView
    {
        private static readonly Color Background = new Color(0.07f, 0.07f, 0.06f, 0.97f), Mat = new Color(0.19f, 0.22f, 0.19f);
        private static readonly Color Metal = new Color(0.50f, 0.52f, 0.54f), Dirt = new Color(0.26f, 0.17f, 0.09f), Active = new Color(1f, 0.8f, 0.25f);
        private const float Side = 250f, Top = 90f, Bottom = 100f, Margin = 16f;

        private static readonly (CleanTool tool, string name)[] Tools =
        {
            (CleanTool.Hands, "Ręce"), (CleanTool.Brush, "Szczotka"), (CleanTool.BoreBrush, "Szczotka do lufy"),
            (CleanTool.ChamberBrush, "Szczotka do komory"), (CleanTool.Patch, "Wycior z przecierakiem"), (CleanTool.Rag, "Szmatka"), (CleanTool.Oil, "Olej"),
        };

        private GUIStyle _title, _text, _center, _part, _button, _buttonOn;
        private readonly List<StripPart> _order = new List<StripPart>();

        private void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.9f, 0.9f, 0.84f) } };
            _center = new GUIStyle(_text) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _part = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, normal = { textColor = Color.white } };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true };
            _buttonOn = new GUIStyle(_button) { fontStyle = FontStyle.Bold, normal = { textColor = Active } };
        }

        public void DrawPrompt(string text)
        {
            Styles();
            GUI.Label(new Rect(0f, Screen.height * 0.5f + 24f, Screen.width, 24f), text, _center);
        }

        // ---------- Lista stacji ----------

        public bool DrawHub(HideoutScreen screen, string message, out HideoutAction action)
        {
            Styles();
            action = default;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Background);
            float w = Mathf.Min(620f, Screen.width - 40f), x = (Screen.width - w) * 0.5f, y = Screen.height * 0.16f;
            GUI.Label(new Rect(x, y, w, 32f), screen.Title, _title);
            y += 48f;
            bool chosen = false;
            for (int i = 0; i < screen.Rows.Count; i++)
            {
                var row = screen.Rows[i];
                GUI.enabled = row.Enabled;
                if (GUI.Button(new Rect(x, y, w, 40f), $"{i + 1}. {row.Text}{(row.Enabled ? "" : $" ({row.Reason})")}", _button)) { action = row.Action; chosen = true; }
                GUI.enabled = true;
                y += 46f;
            }
            GUI.Label(new Rect(x, y + 10f, w, 60f), message, _text);
            return chosen;
        }

        // ---------- Mata ----------

        private static Rect Board()
        {
            float w = Mathf.Max(200f, Screen.width - Side - 3f * Margin), h = Mathf.Max(100f, Screen.height - Top - Bottom);
            float unit = Mathf.Min(w / CleaningSession.BoardWidth, h);
            return new Rect(Margin, Top, unit * CleaningSession.BoardWidth, unit);
        }

        public bool ToBoard(Vector2 screenPoint, out Vector2 board)
        {
            var b = Board();
            board = new Vector2((screenPoint.x - b.x) / b.height, (Screen.height - screenPoint.y - b.y) / b.height);
            return b.Contains(new Vector2(screenPoint.x, Screen.height - screenPoint.y));
        }

        public CleaningCommand DrawCleaning(CleaningSession s, out CleanTool tool)
        {
            Styles();
            tool = s.Tool;
            var command = CleaningCommand.None;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Background);
            GUI.Label(new Rect(Margin, 12f, Screen.width - 2f * Margin, 30f), $"Czyszczenie broni: {s.Procedure.DisplayName}", _title);
            GUI.Label(new Rect(Margin, 46f, Screen.width - 2f * Margin, 40f), s.Message, _text);

            var board = Board();
            Fill(board, Mat);
            DrawParts(s, board);

            float x = Screen.width - Side - Margin, y = Top;
            for (int i = 0; i < Tools.Length; i++)
            {
                if (GUI.Button(new Rect(x, y, Side, 30f), $"{i + 1}. {Tools[i].name}", s.Tool == Tools[i].tool ? _buttonOn : _button))
                {
                    command = CleaningCommand.SelectTool;
                    tool = Tools[i].tool;
                }
                y += 34f;
            }
            y += 6f;
            if (GUI.Button(new Rect(x, y, Side, 30f), s.Assembling ? "R: składam" : "R: rozbieram", _button)) command = CleaningCommand.ToggleDirection;
            y += 34f;
            if (GUI.Button(new Rect(x, y, Side, 30f), "Złóż resztę i odejdź", _button)) command = CleaningCommand.Finish;
            y += 44f;
            foreach (var c in s.Conditions())
            {
                GUI.Label(new Rect(x, y, Side, 20f), $"{c.name}: brud {CleaningSession.Percent(c.dirt)}", _text);
                Fill(new Rect(x, y + 21f, Side, 5f), Mat);
                Fill(new Rect(x, y + 21f, Side * c.dirt, 5f), Color.Lerp(Metal, Active, c.dirt));
                y += 32f;
            }

            GUI.Label(new Rect(Margin, Screen.height - 44f, Screen.width - 2f * Margin, 40f), Hint(s), _text);
            return command;
        }

        private static string Hint(CleaningSession s)
        {
            if (s.ActiveStep != null)
            {
                switch (s.ActiveStep.Motion)
                {
                    case StripMotion.Push: return $"{s.ActiveStep.Label}: trzymaj";
                    case StripMotion.Turn: return $"{s.ActiveStep.Label}: zatocz myszą łuk wokół części";
                    case StripMotion.Spring: return $"{s.ActiveStep.Label}: przeciągnij powoli";
                    default: return $"{s.ActiveStep.Label}: przeciągnij";
                }
            }
            if (s.ActiveJob != null) return $"{s.ActiveJob.Label}: ruszaj tam i z powrotem";
            return s.Tool == CleanTool.Hands
                ? "Ręce: złap część (LPM) i zdejmij ją. 1–7 narzędzie, R rozbieranie / składanie, Esc złóż resztę i odejdź. Nie musisz rozbierać wszystkiego."
                : "Szoruj odsłoniętą część (LPM, tam i z powrotem). Każda część ma swoje narzędzie, olej na końcu.";
        }

        private void DrawParts(CleaningSession s, Rect board)
        {
            _order.Clear();
            foreach (var p in s.Procedure.Parts) if (s.IsVisible(p.Id)) _order.Add(p);
            _order.Sort((a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : string.CompareOrdinal(a.Id, b.Id));
            Vector2 mouse = Event.current.mousePosition;
            StripPart hover = null;
            foreach (var p in _order)
            {
                var r = OnScreen(s, p, board);
                bool active = (s.ActiveStep != null && s.ActiveStep.PartId == p.Id) || (s.ActiveJob != null && s.ActiveJob.PartId == p.Id);
                Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), active ? Active : Color.black);
                Fill(r, Color.Lerp(Metal, Dirt, s.DirtOf(p.Id)));
                if (active) Fill(new Rect(r.x, r.yMax + 3f, r.width * s.ActiveProgress, 4f), Active);
                if (r.Contains(mouse)) hover = p;
                if (r.width > p.Name.Length * 6.5f && r.height > 14f) GUI.Label(r, p.Name, _part);
            }
            // Małe części nie mieszczą podpisu: nazwa pod kursorem.
            if (hover == null) return;
            var tip = new Rect(mouse.x + 14f, mouse.y - 24f, 190f, 22f);
            Fill(tip, Background);
            GUI.Label(tip, hover.Name, _part);
        }

        /// <summary>Prostokąt części na ekranie; trzymana część jedzie za ręką.</summary>
        private static Rect OnScreen(CleaningSession s, StripPart p, Rect board)
        {
            var r = s.RectOf(p.Id);
            var step = s.ActiveStep;
            if (step != null && step.PartId == p.Id && (step.Motion == StripMotion.Slide || step.Motion == StripMotion.Spring))
                r.position += step.Direction * (step.Amount * s.ActiveProgress * (s.Assembling ? -1f : 1f));
            float u = board.height;
            return new Rect(board.x + r.x * u, board.y + r.y * u, r.width * u, r.height * u);
        }

        private static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
