using System.Collections.Generic;
using Strefa.Inventory;

namespace Strefa.Enemies
{
    /// <summary>Kieszeń na ciele do przeszukania: właściciel (ubranie, kamizelka) i strefa (z niej strona ciała, <see cref="CorpsePoses"/>).</summary>
    public readonly struct SearchSpot
    {
        public readonly ItemInstance Owner;
        public readonly Pocket Pocket;
        public readonly BodyZone Zone;

        public SearchSpot(ItemInstance owner, Pocket pocket, BodyZone zone) { Owner = owner; Pocket = pocket; Zone = zone; }

        public string Label => Pocket.Spec.DisplayName;
    }

    /// <summary>
    /// Przeszukanie ciała bez Unity: które kieszenie są do przeszukania. Każda to osobny cel (spojrzenie na nią i F); czy jest
    /// pod ręką, rozstrzyga poza ciała (<see cref="CorpsePoses"/>: kieszeń po stronie leżącej na ziemi trzeba odsłonić obrotem).
    /// Plecak odpina się i leży obok jak zwykły plecak.
    /// </summary>
    public static class CorpseSearch
    {
        /// <summary>Kieszenie ciała (bez plecaka i komór wymagających zdjęcia), w kolejności założenia.</summary>
        public static List<SearchSpot> Spots(WornSet worn)
        {
            var result = new List<SearchSpot>();
            if (worn == null) return result;
            foreach (var (owner, pocket) in worn.Pockets(false, true))
            {
                var zone = worn.TryLocate(pocket, out _, out var z) ? z : pocket.Spec.Zone;
                result.Add(new SearchSpot(owner, pocket, zone));
            }
            return result;
        }

        /// <summary>Plecak założony na ciało (odpinany przy przeszukaniu); null bez plecaka.</summary>
        public static ItemInstance Backpack(WornSet worn)
        {
            var pack = worn?.WornOn(BodyZone.Back, WearLayer.Back);
            return pack != null && pack.Definition is BackpackDefinition ? pack : null;
        }
    }
}
