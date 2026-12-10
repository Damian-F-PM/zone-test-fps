using System.Collections.Generic;
using Strefa.Inventory;

namespace Strefa.Enemies
{
    /// <summary>Kieszeń na ciele do przeszukania: właściciel (ubranie, kamizelka), strefa i czy leży pod ciałem albo pod inną warstwą.</summary>
    public readonly struct SearchSpot
    {
        public readonly ItemInstance Owner;
        public readonly Pocket Pocket;
        public readonly BodyZone Zone;
        /// <summary>Pod ciałem (plecy) albo zakryta inną warstwą: szuka się w niej wolniej.</summary>
        public readonly bool Hidden;

        public SearchSpot(ItemInstance owner, Pocket pocket, BodyZone zone, bool hidden) { Owner = owner; Pocket = pocket; Zone = zone; Hidden = hidden; }

        public string Label => Hidden ? $"{Pocket.Spec.DisplayName} ({(Zone == BodyZone.Back ? "pod ciałem" : "zakryta")})" : Pocket.Spec.DisplayName;
    }

    /// <summary>
    /// Przeszukanie ciała bez Unity: które kieszenie są do przeszukania i jak długo trwa krok pierścienia. Ciało leży na plecach,
    /// więc ładownice na plecach są „zasłonięte” jak pod okryciem wierzchnim (<see cref="WornSet.VeiledStepFactor"/>, 3× wolniej);
    /// tak samo kieszenie zakryte inną warstwą (koszula pod kamizelką). Plecak odpina się i leży obok jak zwykły plecak.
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
                bool hidden = zone == BodyZone.Back || worn.IsCovered(owner, zone) || worn.IsVeiled(pocket);
                result.Add(new SearchSpot(owner, pocket, zone, hidden));
            }
            return result;
        }

        /// <summary>Czas kroku pierścienia w kieszeni ciała: zwykły albo 3× dłuższy dla ukrytej.</summary>
        public static float StepTime(float baseStep, bool hidden) => hidden ? baseStep * WornSet.VeiledStepFactor : baseStep;

        /// <summary>Plecak założony na ciało (odpinany przy przeszukaniu); null bez plecaka.</summary>
        public static ItemInstance Backpack(WornSet worn)
        {
            var pack = worn?.WornOn(BodyZone.Back, WearLayer.Back);
            return pack != null && pack.Definition is BackpackDefinition ? pack : null;
        }
    }
}
