using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Magazynek widziany przez broń: liczba naboi, którą broń czyta i zmniejsza przy dosyłaniu.</summary>
    public interface IMagazine
    {
        int Rounds { get; set; }
        int Capacity { get; }
        /// <summary>Tag amunicji w magazynku (np. Ammo.556x45.FMJ); null = nieznany.</summary>
        string AmmoTag { get; }
    }

    /// <summary>Zgodność amunicji z kalibrem broni: tag kalibru albo tag pod nim (Ammo.545x39.PS pasuje do Ammo.545x39).</summary>
    public static class AmmoCaliber
    {
        public static bool Matches(string ammoTag, string caliber) =>
            string.IsNullOrEmpty(caliber) || ammoTag == caliber || (ammoTag != null && ammoTag.StartsWith(caliber + "."));
    }

    /// <summary>
    /// Źródło magazynków dla przeładowania (np. ładownice ekwipunku). Bez źródła przeładowanie działa jak dawniej:
    /// zawsze pełny magazynek bez limitu.
    /// </summary>
    public interface IMagazineSupply
    {
        /// <summary>Najlepszy magazynek na wymianę: zgodny, najwięcej naboi i więcej niż <paramref name="currentRounds"/>. Nie wyjmuje go. Null = brak.</summary>
        IMagazine PickReplacement(int capacity, int currentRounds, string caliber = null);
        /// <summary>Poza lewej dłoni przy kieszeni ostatnio wybranego magazynka (tam też trafia stary przy wymianie).</summary>
        bool TryGetPouchPose(out Vector3 position, out Quaternion rotation);
        /// <summary>Wyjmuje magazynek z kieszeni.</summary>
        bool Take(IMagazine magazine);
        /// <summary>Chowa magazynek: najpierw do kieszeni, z której wzięto nowy, potem do innej pod ręką. False = brak miejsca.</summary>
        bool Store(IMagazine magazine);
        /// <summary>Chowa magazynek gdziekolwiek przy sobie, także w plecaku (zmiana broni w testach). Opis miejsca albo null = brak miejsca.</summary>
        string StoreAnywhere(IMagazine magazine) => Store(magazine) ? "kieszeń" : null;
        /// <summary>Magazynek spada na ziemię jako przedmiot w świecie. <paramref name="visual"/> to wzór wyglądu (kopiowany).</summary>
        void Drop(IMagazine magazine, Transform visual, Vector3 velocity);
    }
}
