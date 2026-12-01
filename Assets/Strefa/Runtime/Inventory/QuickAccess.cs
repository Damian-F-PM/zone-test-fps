using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>Narzędzia: przedmioty z tagiem „Tool” (wytrych, łom, lina). W dłoni zajmują obie ręce, więc broń idzie na pas.</summary>
    public static class ToolRules
    {
        public const string ToolTag = "Tool";

        public static bool IsTool(ItemDefinition definition) => definition != null && definition.Tags.Has(ToolTag);
        public static bool IsTool(ItemInstance item) => item != null && IsTool(item.Definition);
    }

    /// <summary>
    /// Jeden punkt szybkiego dostępu: przełącza broń ↔ wybrane narzędzie. Wybrane jest ostatnie narzędzie, które gracz
    /// wziął do ręki (z dowolnej kieszeni na ciele); bez wyboru pierwsze narzędzie w kieszeniach w kolejności numerów.
    /// </summary>
    public sealed class QuickAccess
    {
        /// <summary>Wybrane narzędzie (ten egzemplarz) albo null.</summary>
        public ItemInstance Tool { get; private set; }
        /// <summary>Kieszeń, z której narzędzie wzięto ostatnio (tam wraca).</summary>
        public Pocket Home { get; private set; }

        /// <summary>Narzędzie wzięte do ręki z kieszeni: staje się wybranym, kieszeń staje się jego miejscem.</summary>
        public void Remember(ItemInstance tool, Pocket from)
        {
            if (!ToolRules.IsTool(tool)) return;
            Tool = tool;
            if (from != null) Home = from;
        }

        public void Forget() { Tool = null; Home = null; }

        /// <summary>
        /// Skąd wziąć narzędzie: kieszeń z wybranym egzemplarzem, a bez niego (albo gdy zniknął) pierwsza kieszeń z jakimkolwiek narzędziem.
        /// Zwraca indeks kieszeni z listy albo -1.
        /// </summary>
        public int FindSource(IReadOnlyList<Pocket> pockets, out ItemInstance item)
        {
            item = null;
            if (Tool != null)
                for (int i = 0; i < pockets.Count; i++)
                    if (pockets[i] != null && pockets[i].Contains(Tool)) { item = Tool; return i; }
            for (int i = 0; i < pockets.Count; i++)
            {
                if (pockets[i] == null) continue;
                foreach (var candidate in pockets[i].Items)
                    if (ToolRules.IsTool(candidate)) { item = candidate; return i; }
            }
            return -1;
        }

        /// <summary>Gdzie schować narzędzie z ręki: jego kieszeń, jeśli jest na liście i ma miejsce, inaczej pierwsza, która je pomieści.</summary>
        public int FindHome(IReadOnlyList<Pocket> pockets, ItemInstance tool)
        {
            if (tool == null) return -1;
            if (Home != null)
                for (int i = 0; i < pockets.Count; i++)
                    if (pockets[i] == Home && Home.CanAdd(tool)) return i;
            for (int i = 0; i < pockets.Count; i++)
                if (pockets[i] != null && pockets[i].CanAdd(tool)) return i;
            return -1;
        }
    }
}
