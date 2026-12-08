using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>
    /// Gdzie wraca przedmiot z ręki (V): do kieszeni, z której go wyjęto, a gdy się tam nie mieści albo jej nie ma
    /// pod ręką (np. plecak został na ziemi), do pierwszej kieszeni na ciele, w której jest miejsce.
    /// </summary>
    public static class HandReturn
    {
        /// <param name="origin">Kieszeń, z której wzięto przedmiot (null, gdy jest poza zasięgiem albo nieznana).</param>
        /// <param name="fallback">Kieszenie na ciele w kolejności pierwszeństwa (mogą zawierać null).</param>
        /// <returns>Kieszeń docelowa albo null, gdy nigdzie się nie mieści.</returns>
        public static Pocket Target(Pocket origin, IReadOnlyList<Pocket> fallback, ItemInstance item)
        {
            if (item == null) return null;
            if (origin != null && origin.CanAdd(item)) return origin;
            if (fallback == null) return null;
            foreach (var pocket in fallback)
                if (pocket != null && pocket != origin && pocket.CanAdd(item)) return pocket;
            return null;
        }
    }
}
