using Strefa.Player;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Oględziny (I przytrzymane): po chwili oglądania się sylwetka z zaznaczonymi częściami ciała i opis ran słowami
    /// (<see cref="WoundInspection"/>). Zamiast paska życia; po lekach przeciwbólowych ból znika z opisu.
    /// IMGUI jako placeholder.
    /// </summary>
    [DefaultExecutionOrder(7)]
    public sealed class WoundInspectionView : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerWounds wounds;
        [Tooltip("Ile trwa obejrzenie się, zanim widać opis (s).")]
        [Min(0f)] public float InspectSeconds = 0.8f;
        public int FontSize = 16;

        private float _held;
        private GUIStyle _text, _title;

        public bool Open => _held >= InspectSeconds && input != null && input.InspectHeld;

        public void Configure(PlayerInputReader reader, PlayerWounds playerWounds) { input = reader; wounds = playerWounds; }

        private void Update()
        {
            _held = input != null && input.InspectHeld ? _held + Time.deltaTime : 0f;
        }

        private static Color ColorOf(PartSeverity s) => s switch
        {
            PartSeverity.Bleeding => new Color(0.9f, 0.1f, 0.08f, 0.85f),
            PartSeverity.Hurt => new Color(0.95f, 0.55f, 0.1f, 0.8f),
            PartSeverity.Treated => new Color(0.95f, 0.9f, 0.55f, 0.7f),
            _ => new Color(0.85f, 0.88f, 0.85f, 0.28f),
        };

        /// <summary>Prostokąt części ciała w <see cref="BodySchematic.Body"/> (głowa osobno).</summary>
        private static int RectOf(BodyPart part) => part switch
        {
            BodyPart.Torso => 0,
            BodyPart.LeftArm => 1,
            BodyPart.RightArm => 2,
            BodyPart.LeftLeg => 3,
            BodyPart.RightLeg => 4,
            _ => -1,
        };

        private void OnGUI()
        {
            if (input == null || !input.InspectHeld || wounds == null || wounds.Status == null) return;
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = true, richText = true, normal = { textColor = new Color(0.92f, 0.92f, 0.88f) } };
            _title ??= new GUIStyle(_text) { fontSize = FontSize + 2, fontStyle = FontStyle.Bold };

            if (_held < InspectSeconds)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.6f, 240f, 30f), "Oglądasz się…", _title);
                return;
            }

            var status = wounds.Status;
            var reports = WoundInspection.Inspect(status);
            float size = Screen.height * 0.55f;
            float cx = Screen.width * 0.32f, feet = Screen.height * 0.5f + size * 0.5f;
            Vector2 Gui(Vector2 p) => new Vector2(cx + p.x * size, feet - p.y * size);
            var old = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(cx - size * 0.55f, feet - size - 10f, size * 1.1f + Screen.width * 0.36f, size + 20f), Texture2D.whiteTexture);

            // Sylwetka jak w schemacie H (lewa strona ciała po lewej): kolor części = najgorsza rana na niej.
            for (int i = 0; i < BodySchematic.Body.Length; i++)
            {
                var r = BodySchematic.Body[i];
                var severity = PartSeverity.None;
                foreach (var rep in reports) if (RectOf(rep.Part) == i) severity = rep.Severity;
                GUI.color = ColorOf(severity);
                var a = Gui(new Vector2(r.xMin, r.yMax));
                GUI.DrawTexture(new Rect(a.x, a.y, r.width * size, r.height * size), Texture2D.whiteTexture);
            }
            var headSeverity = PartSeverity.None;
            foreach (var rep in reports) if (rep.Part == BodyPart.Head) headSeverity = rep.Severity;
            GUI.color = ColorOf(headSeverity);
            var head = Gui(new Vector2(BodySchematic.Head.x, BodySchematic.Head.y));
            float hr = BodySchematic.Head.z * size;
            GUI.DrawTexture(new Rect(head.x - hr, head.y - hr, hr * 2f, hr * 2f), Texture2D.whiteTexture);
            GUI.color = old;

            // Opis słowami po prawej.
            float x = cx + size * 0.6f, y = feet - size, w = Screen.width * 0.34f;
            GUI.Label(new Rect(x, y, w, 26f), "Oględziny", _title);
            y += 28f;
            y += Paragraph(x, y, w, WoundInspection.General(status)) + 8f;
            if (reports.Count == 0) Paragraph(x, y, w, "Żadnych ran.");
            foreach (var rep in reports)
            {
                string hex = ColorUtility.ToHtmlStringRGB(ColorOf(rep.Severity));
                y += Paragraph(x, y, w, $"<b><color=#{hex}>{Capitalize(WoundDefinition.PartName(rep.Part))}</color></b>");
                foreach (var line in rep.Lines) y += Paragraph(x + 12f, y, w - 12f, line);
                y += 6f;
            }
        }

        private float Paragraph(float x, float y, float w, string text)
        {
            float h = _text.CalcHeight(new GUIContent(text), w);
            GUI.Label(new Rect(x, y, w, h), text, _text);
            return h;
        }

        private static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
    }
}
