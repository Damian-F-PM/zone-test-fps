using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Debugging
{
    /// <summary>
    /// Nakładka debugowa w lewym górnym rogu. Inne systemy wpisują linie przez SetLine/RemoveLine.
    /// F3 przełącza widoczność.
    /// </summary>
    public sealed class DebugOverlay : MonoBehaviour
    {
        private static readonly DebugLineStore Store = new DebugLineStore();

        [SerializeField] private bool visible = true;
        [SerializeField] private int fontSize = 14;

        private readonly StringBuilder _text = new StringBuilder(512);
        private float _smoothedDelta;
        private GUIStyle _style;

        public static void SetLine(string key, string value) => Store.Set(key, value);
        public static void RemoveLine(string key) => Store.Remove(key);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Store.Clear();

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) visible = !visible;

            float dt = Time.unscaledDeltaTime;
            _smoothedDelta = _smoothedDelta <= 0f ? dt : Mathf.Lerp(_smoothedDelta, dt, 0.1f);
        }

        private void OnGUI()
        {
            if (!visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = fontSize,
                    richText = false,
                    padding = new RectOffset(8, 8, 6, 6)
                };
            }

            _text.Clear();
            float fps = _smoothedDelta > 0f ? 1f / _smoothedDelta : 0f;
            _text.Append("FPS: ").Append(fps.ToString("0")).Append("   (F3 ukrywa)");
            var lines = Store.Lines;
            for (int i = 0; i < lines.Count; i++)
                _text.Append('\n').Append(lines[i].Key).Append(": ").Append(lines[i].Value);

            var content = new GUIContent(_text.ToString());
            Vector2 size = _style.CalcSize(content);
            GUI.Box(new Rect(10, 10, size.x, size.y), content, _style);
        }
    }
}
