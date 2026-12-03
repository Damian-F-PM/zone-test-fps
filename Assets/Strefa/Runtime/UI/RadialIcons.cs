using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Kategoria ikony w menu kołowym (placeholder: kształt + kolor).</summary>
    public enum RadialIcon { Other, Empty, Magazine, Ammo, Grenade, Medical, Document, Tool, Survival, Clothing, Weapon, Gear, Backpack, Remove, Organizer }

    /// <summary>
    /// Ikony menu kołowego rysowane w kodzie (ostre piksele jak <see cref="GazeIcons"/>): kształt i kolor wg kategorii przedmiotu.
    /// Placeholder do podmiany na ikony per przedmiot.
    /// </summary>
    public static class RadialIcons
    {
        private const int Size = 32;
        private static readonly Dictionary<RadialIcon, Texture2D> Cache = new Dictionary<RadialIcon, Texture2D>();

        /// <summary>Kategoria przedmiotu z typu definicji i tagów.</summary>
        public static RadialIcon For(ItemDefinition def)
        {
            if (def == null) return RadialIcon.Other;
            if (def is MagazineDefinition) return RadialIcon.Magazine;
            if (def is OrganizerDefinition) return RadialIcon.Organizer;
            if (def is BackpackDefinition) return RadialIcon.Backpack;
            if (def is GearDefinition) return RadialIcon.Gear;
            if (def is ClothingDefinition) return RadialIcon.Clothing;
            var t = def.Tags;
            if (t.Has("Explosive")) return RadialIcon.Grenade;
            if (t.Has("Consumable.Medical")) return RadialIcon.Medical;
            if (t.Has("Documents")) return RadialIcon.Document;
            if (t.Has("Tool")) return RadialIcon.Tool;
            if (t.Has("Survival") || t.Has("Liquid") || t.Has("Consumable")) return RadialIcon.Survival;
            if (t.Has("Clothing")) return RadialIcon.Clothing;
            if (t.Has("Ammo")) return RadialIcon.Ammo;
            return RadialIcon.Other;
        }

        public static Color ColorOf(RadialIcon icon) => icon switch
        {
            RadialIcon.Magazine => new Color(0.85f, 0.75f, 0.35f),
            RadialIcon.Ammo => new Color(0.85f, 0.65f, 0.30f),
            RadialIcon.Grenade => new Color(0.55f, 0.70f, 0.35f),
            RadialIcon.Medical => new Color(0.90f, 0.30f, 0.30f),
            RadialIcon.Document => new Color(0.85f, 0.85f, 0.80f),
            RadialIcon.Tool => new Color(0.60f, 0.70f, 0.85f),
            RadialIcon.Survival => new Color(0.95f, 0.60f, 0.25f),
            RadialIcon.Clothing => new Color(0.55f, 0.65f, 0.45f),
            RadialIcon.Weapon => new Color(0.75f, 0.75f, 0.80f),
            RadialIcon.Gear => new Color(0.50f, 0.60f, 0.45f),
            RadialIcon.Backpack => new Color(0.65f, 0.55f, 0.40f),
            RadialIcon.Remove => new Color(0.80f, 0.45f, 0.45f),
            RadialIcon.Organizer => new Color(0.55f, 0.75f, 0.80f),
            RadialIcon.Empty => new Color(0.6f, 0.6f, 0.6f, 0.35f),
            _ => new Color(0.75f, 0.75f, 0.75f),
        };

        public static Texture2D Texture(RadialIcon icon)
        {
            if (Cache.TryGetValue(icon, out var tex) && tex != null) return tex;
            tex = Make($"Radial_{icon}", Shape(icon));
            Cache[icon] = tex;
            return tex;
        }

        private static System.Func<float, float, bool> Shape(RadialIcon icon) => icon switch
        {
            // Magazynek: wygięta pionowa kostka.
            RadialIcon.Magazine => (x, y) => { float shift = (y - 4f) * 0.18f; return x >= 11f + shift && x <= 20f + shift && y >= 3f && y <= 28f; },
            // Naboje: trzy łuski.
            RadialIcon.Ammo => (x, y) => y >= 5f && y <= 27f && (Mathf.Abs(x - 8.5f) <= 2.5f || Mathf.Abs(x - 15.5f) <= 2.5f || Mathf.Abs(x - 22.5f) <= 2.5f),
            // Granat: koło z łyżką u góry.
            RadialIcon.Grenade => (x, y) => Circle(x, y, 15.5f, 13f, 10f) || (x >= 14f && x <= 18f && y >= 22f && y <= 29f) || (x >= 18f && x <= 24f && y >= 25f && y <= 28f),
            // Lek: krzyż.
            RadialIcon.Medical => (x, y) => (x >= 12f && x <= 19f && y >= 4f && y <= 27f) || (x >= 4f && x <= 27f && y >= 12f && y <= 19f),
            // Dokument: kartka z linijkami (dziurki w środku).
            RadialIcon.Document => (x, y) => x >= 7f && x <= 24f && y >= 3f && y <= 28f && !(x >= 10f && x <= 21f && (Mathf.Abs(y - 9f) < 1f || Mathf.Abs(y - 14f) < 1f || Mathf.Abs(y - 19f) < 1f)),
            // Narzędzie: ukośny pręt z hakiem.
            RadialIcon.Tool => (x, y) => Mathf.Abs((x - y)) <= 3f && x >= 4f && x <= 26f || (x >= 22f && x <= 28f && y >= 22f && y <= 26f),
            // Przetrwanie: płomień (trójkąt).
            RadialIcon.Survival => (x, y) => y >= 3f && y <= 28f && Mathf.Abs(x - 15.5f) <= 11f * (1f - (y - 3f) / 25f),
            // Ubranie: koszulka (T).
            RadialIcon.Clothing => (x, y) => (x >= 9f && x <= 22f && y >= 3f && y <= 24f) || (x >= 3f && x <= 28f && y >= 18f && y <= 25f),
            // Broń: długi poziomy pręt z chwytem i magazynkiem.
            RadialIcon.Weapon => (x, y) => (x >= 2f && x <= 29f && y >= 16f && y <= 20f) || (x >= 18f && x <= 22f && y >= 8f && y <= 16f) || (x >= 10f && x <= 13f && y >= 9f && y <= 16f),
            // Oporządzenie: kamizelka z trzema ładownicami.
            RadialIcon.Gear => (x, y) => x >= 5f && x <= 26f && y >= 4f && y <= 27f && !(x >= 12f && x <= 19f && y >= 21f) && !(y >= 9f && y <= 10f && x >= 7f && x <= 24f),
            // Plecak: zaokrąglony prostokąt z kieszenią.
            RadialIcon.Backpack => (x, y) => (Circle(x, y, 15.5f, 15.5f, 12f) && x >= 6f && x <= 25f) && !(x >= 11f && x <= 20f && y >= 6f && y <= 7f),
            // Zdejmij: krzyżyk.
            RadialIcon.Remove => (x, y) => (Mathf.Abs(x - y) <= 2.5f || Mathf.Abs(x - (31f - y)) <= 2.5f) && x >= 5f && x <= 26f,
            // Organizer: saszetka z zamkiem (prostokąt z kreską u góry i uchwytem).
            RadialIcon.Organizer => (x, y) => (x >= 4f && x <= 27f && y >= 5f && y <= 22f && !(y >= 18f && y <= 19f && x >= 7f && x <= 24f)) || (x >= 12f && x <= 19f && y >= 22f && y <= 26f && !(x >= 14f && x <= 17f && y <= 24f)),
            // Puste miejsce: sam okrąg.
            RadialIcon.Empty => (x, y) => Circle(x, y, 15.5f, 15.5f, 12f) && !Circle(x, y, 15.5f, 15.5f, 9.5f),
            _ => (x, y) => Circle(x, y, 15.5f, 15.5f, 10f),
        };

        private static bool Circle(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;

        private static Texture2D Make(string name, System.Func<float, float, bool> inside)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = inside(x, y) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
