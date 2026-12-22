using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Weapons;

namespace Strefa.World
{
    /// <summary>Co można zrobić na ekranie hideoutu. Nowa stacja = nowa akcja i wiersz w <see cref="HideoutScreen.Build"/>.</summary>
    public enum HideoutAction { CleanWeapon, QuickClean, SoilWeapon, ToggleSkill, Leave }

    /// <summary>Broń przyniesiona do hideoutu, tyle ile potrzebuje ekran.</summary>
    public sealed class HideoutWeapon
    {
        public string Name = "";
        public DeviceAssembly Assembly;
        public FieldStripProcedure Procedure;
        public float Dirt;

        public static HideoutWeapon Of(string name, DeviceAssembly assembly, IEnumerable<FieldStripProcedure> procedures)
        {
            var w = new HideoutWeapon { Name = name, Assembly = assembly };
            if (assembly == null) return w;
            w.Dirt = CleaningSession.MaxDirt(assembly);
            foreach (var p in procedures)
                if (p != null && p.Fits(assembly)) { w.Procedure = p; break; }
            return w;
        }
    }

    /// <summary>
    /// Treść ekranu hideoutu bez rysowania: tytuł i wiersze stacji (dostępne albo z powodem, dlaczego nie).
    /// Rysuje go <see cref="IHideoutView"/>; wersja diegetyczna podmieni widok, nie ten model.
    /// </summary>
    public sealed class HideoutScreen
    {
        public sealed class Row
        {
            public HideoutAction Action;
            public string Text;
            public bool Enabled;
            public string Reason = "";
        }

        public string Title;
        public readonly List<Row> Rows = new List<Row>();

        public static HideoutScreen Build(string title, HideoutWeapon weapon, bool cleaningSkill)
        {
            var s = new HideoutScreen { Title = title };
            string blocked = CleaningBlocked(weapon);
            bool hasWeapon = weapon.Assembly != null;
            s.Add(HideoutAction.CleanWeapon, hasWeapon
                ? $"Czyszczenie broni: {weapon.Name} (najbrudniejsza część {CleaningSession.Percent(weapon.Dirt)})"
                : "Czyszczenie broni", blocked);
            s.Add(HideoutAction.QuickClean, "Szybkie czyszczenie, bez rozbierania na macie",
                blocked != "" ? blocked : cleaningSkill ? "" : "Wymaga umiejętności");
            s.Add(HideoutAction.SoilWeapon, "Test: ubrudź broń", hasWeapon ? "" : "Brak broni w rękach");
            s.Add(HideoutAction.ToggleSkill, $"Test: umiejętność szybkiego czyszczenia ({(cleaningSkill ? "jest" : "brak")})", "");
            s.Add(HideoutAction.Leave, "Wyjdź", "");
            return s;
        }

        private static string CleaningBlocked(HideoutWeapon weapon)
        {
            if (weapon.Assembly == null) return "Brak broni w rękach";
            if (weapon.Procedure == null) return $"{weapon.Name}: nie ma jeszcze instrukcji rozbierania";
            return weapon.Assembly.IsComplete ? "" : "Broń niekompletna, najpierw rusznikarz";
        }

        private void Add(HideoutAction action, string text, string reason) =>
            Rows.Add(new Row { Action = action, Text = text, Reason = reason, Enabled = reason == "" });
    }
}
