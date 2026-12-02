using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Rysowanie menu kołowego (IMGUI, placeholder wyglądu): ciemne tło koła, ikony na okręgu, podświetlona pozycja większa
    /// i jasna, jej nazwa w środku koła. Promień rośnie z liczbą pozycji (np. 21 w skrzynce), bez stron.
    /// </summary>
    public static class RadialMenuView
    {
        private static GUIStyle _center, _title;
        private static Texture2D _disc;

        public static float RadiusFor(int count) => Mathf.Clamp(70f + count * 7f, 90f, 230f);

        /// <param name="title">Nagłówek nad kołem (np. nazwa kieszeni albo stanowiska).</param>
        /// <param name="hint">Podpowiedź pod kołem.</param>
        public static void Draw(RadialMenu menu, string title, string hint = "LPM / E: wybierz   PPM / Esc: zamknij")
        {
            if (menu == null || menu.Count == 0) return;
            _center ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, wordWrap = true, normal = { textColor = Color.white } };
            _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = new Color(0.9f, 0.9f, 0.85f) } };
            _disc ??= MakeDisc();

            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float radius = RadiusFor(menu.Count);
            float icon = Mathf.Clamp(260f / Mathf.Max(1, menu.Count), 28f, 48f);
            var old = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            float disc = (radius + icon) * 2f;
            GUI.DrawTexture(new Rect(center.x - disc * 0.5f, center.y - disc * 0.5f, disc, disc), _disc);

            int lit = menu.Highlighted;
            for (int i = 0; i < menu.Count; i++)
            {
                var e = menu.Entries[i];
                var dir = RadialMenu.DirectionOf(i, menu.Count);
                var p = center + new Vector2(dir.x, -dir.y) * radius;
                bool on = i == lit;
                float size = on ? icon * 1.45f : icon;
                var color = RadialIcons.ColorOf(e.Icon);
                if (!e.Enabled) color.a = Mathf.Min(color.a, 0.35f);
                if (on) color = e.Enabled ? Color.Lerp(color, Color.white, 0.45f) : new Color(0.7f, 0.7f, 0.7f, 0.6f);
                if (on)
                {
                    GUI.color = new Color(1f, 0.92f, 0.55f, e.Enabled ? 0.55f : 0.25f);
                    GUI.DrawTexture(new Rect(p.x - size * 0.75f, p.y - size * 0.75f, size * 1.5f, size * 1.5f), _disc);
                }
                GUI.color = color;
                GUI.DrawTexture(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), RadialIcons.Texture(e.Icon));
            }

            // Kierunek wskaźnika (mała kropka od środka).
            if (menu.Pointer.sqrMagnitude > 1f)
            {
                var pd = menu.Pointer / menu.MaxLength * (radius * 0.45f);
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                GUI.DrawTexture(new Rect(center.x + pd.x - 4f, center.y - pd.y - 4f, 8f, 8f), _disc);
            }

            GUI.color = old;
            string label = lit >= 0 ? menu.Entries[lit].Label : "";
            float w = radius * 1.4f;
            GUI.Label(new Rect(center.x - w * 0.5f, center.y - 40f, w, 80f), label, _center);
            if (!string.IsNullOrEmpty(title)) GUI.Label(new Rect(0, center.y - radius - icon - 34f, Screen.width, 24f), title, _title);
            if (!string.IsNullOrEmpty(hint)) GUI.Label(new Rect(0, center.y + radius + icon + 8f, Screen.width, 24f), hint, _title);
        }

        private static Texture2D MakeDisc()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "RadialDisc", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - 31.5f, dy = y - 31.5f;
                    px[y * s + x] = dx * dx + dy * dy <= 31f * 31f ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
