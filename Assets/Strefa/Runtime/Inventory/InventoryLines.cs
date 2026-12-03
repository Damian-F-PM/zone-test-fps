using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Trzy linie ekwipunku: 1 ubranie (cała pod V, bez cyfr), 2 oporządzenie (cyfry 1–9/0), 3 plecak (zdejmowany).</summary>
    public enum InventoryLine { Clothing = 1, Combat = 2, Backpack = 3 }

    public static class InventoryLines
    {
        /// <summary>Id kieszeni ubrania, która może być większa niż mała (apteczka IFAK).</summary>
        public const string IfakPocketId = "ifak";
        /// <summary>Największa kieszeń ubrania (komórki siatki), poza wyjątkami.</summary>
        public const int ClothingPocketMaxCells = 2;

        /// <summary>Linia kieszeni wg tego, do czego jest przypięta: plecak → 3, oporządzenie (kamizelka, rig, ładownice na nim) → 2, reszta (ubranie) → 1.</summary>
        public static InventoryLine LineOf(WearableDefinition owner) =>
            owner is BackpackDefinition ? InventoryLine.Backpack
            : owner is GearDefinition ? InventoryLine.Combat
            : InventoryLine.Clothing;

        public static string Label(InventoryLine line) => line switch
        {
            InventoryLine.Combat => "Linia 2: oporządzenie",
            InventoryLine.Backpack => "Linia 3: plecak",
            _ => "Linia 1: ubranie",
        };

        /// <summary>Linia wskazywana wzrokiem w trybie kieszeni: w trakcie freelooka (lewy Alt przytrzymany) oporządzenie, poza nim ubranie.</summary>
        public static InventoryLine LineFor(bool freelook) => freelook ? InventoryLine.Combat : InventoryLine.Clothing;

        /// <summary>Druga z linii 1 i 2 (np. ta, której kropki rysujemy przygaszone); linia 3 (plecak) ma własną obsługę.</summary>
        public static InventoryLine Toggle(InventoryLine line) => line == InventoryLine.Combat ? InventoryLine.Clothing : InventoryLine.Combat;

        /// <summary>Kieszeń ubrania ma być mała (do <see cref="ClothingPocketMaxCells"/> komórek), wyjątek: IFAK.</summary>
        public static bool ClothingPocketAllowed(PocketSpec spec) =>
            spec != null && (spec.Id == IfakPocketId || spec.Grid.x * spec.Grid.y <= ClothingPocketMaxCells);

        /// <summary>Czy punkt ekranu (piksele) leży w kręgu wokół środka; promień jako ułamek wysokości ekranu.</summary>
        public static bool InNumberCircle(Vector2 point, Vector2 screenSize, float radiusFractionOfHeight) =>
            (point - screenSize * 0.5f).magnitude <= radiusFractionOfHeight * screenSize.y;
    }
}
