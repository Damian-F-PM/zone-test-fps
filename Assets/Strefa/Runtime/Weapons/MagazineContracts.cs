using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Magazynek widziany przez broń: liczba naboi, którą broń czyta i zmniejsza przy dosyłaniu.</summary>
    public interface IMagazine
    {
        int Rounds { get; set; }
        int Capacity { get; }
    }

    /// <summary>
    /// Źródło magazynków dla przeładowania (np. ładownice ekwipunku). Bez źródła przeładowanie działa jak dawniej:
    /// zawsze pełny magazynek bez limitu.
    /// </summary>
    public interface IMagazineSupply
    {
        /// <summary>Najlepszy magazynek na wymianę: zgodny, najwięcej naboi i więcej niż <paramref name="currentRounds"/>. Nie wyjmuje go. Null = brak.</summary>
        IMagazine PickReplacement(int capacity, int currentRounds);
        /// <summary>Poza lewej dłoni przy kieszeni ostatnio wybranego magazynka (tam też trafia stary przy wymianie).</summary>
        bool TryGetPouchPose(out Vector3 position, out Quaternion rotation);
        /// <summary>Wyjmuje magazynek z kieszeni.</summary>
        bool Take(IMagazine magazine);
        /// <summary>Chowa magazynek: najpierw do kieszeni, z której wzięto nowy, potem do innej pod ręką. False = brak miejsca.</summary>
        bool Store(IMagazine magazine);
        /// <summary>Magazynek spada na ziemię jako przedmiot w świecie. <paramref name="visual"/> to wzór wyglądu (kopiowany).</summary>
        void Drop(IMagazine magazine, Transform visual, Vector3 velocity);
    }
}
