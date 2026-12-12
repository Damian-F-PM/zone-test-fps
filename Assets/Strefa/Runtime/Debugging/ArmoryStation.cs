using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Debugging
{
    public enum ArmoryStationKind { Wardrobe, Weapons, Kit, Supplies, MolleTable, Mirror, StrapBench, Deposit }

    /// <summary>
    /// Stanowisko zbrojowni testowej (placeholder do szybkiego debugowania): szafa z ubraniami, stojak z bronią,
    /// skrzynia ze sprzętem (zestawy oporządzenia i plecaki) albo skrzynka z narzędziami i przedmiotami.
    /// Gracz podchodzi do stanowiska (strefa wokół bryły) i F otwiera listę (<see cref="ArmoryInteraction"/>). Zdjęte rzeczy wracają do stanowiska.
    /// </summary>
    public sealed class ArmoryStation : MonoBehaviour
    {
        private static readonly List<ArmoryStation> AllStations = new List<ArmoryStation>();
        /// <summary>Włączone stanowiska w scenie.</summary>
        public static IReadOnlyList<ArmoryStation> All => AllStations;

        private void OnEnable() { if (!AllStations.Contains(this)) AllStations.Add(this); }
        private void OnDisable() => AllStations.Remove(this);

        public string Label = "Stanowisko";
        public ArmoryStationKind Kind = ArmoryStationKind.Wardrobe;
        [Tooltip("Szafa: ubrania do założenia. Stół MOLLE: kamizelki i plecaki z MOLLE do ułożenia.")]
        public List<WearableDefinition> Clothing = new List<WearableDefinition>();
        [Tooltip("Skrzynia ze sprzętem: zestawy oporządzenia i plecaki z zawartością.")]
        public List<ArmoryKit> Kits = new List<ArmoryKit>();
        [Tooltip("Skrzynka: przedmioty (narzędzia, leki, dokumenty, przetrwanie). Stół MOLLE: ładownice na paletę.")]
        public List<ItemDefinition> Items = new List<ItemDefinition>();
        [Tooltip("Stół MOLLE: blat (gracz siada przed nim, model elementu stoi na wierzchu).")]
        public Transform Desk;

        /// <summary>Zdjęte egzemplarze (wracają z zawartością kieszeni) według definicji.</summary>
        private readonly Dictionary<WearableDefinition, ItemInstance> _stash = new Dictionary<WearableDefinition, ItemInstance>();

        /// <summary>Egzemplarz z szafy: odłożony wcześniej albo nowy.</summary>
        public ItemInstance Take(WearableDefinition def)
        {
            if (def == null) return null;
            if (_stash.TryGetValue(def, out var kept)) { _stash.Remove(def); return kept; }
            return def.CreateItem();
        }

        /// <summary>Zdjęty element wraca do stanowiska (ten sam egzemplarz, z zawartością).</summary>
        public void Return(ItemInstance item)
        {
            var def = WornSet.WearableOf(item);
            if (def != null) _stash[def] = item;
        }

        public bool Holds(WearableDefinition def) => def != null && _stash.ContainsKey(def);

        private readonly ItemDeposit _deposit = new ItemDeposit();
        /// <summary>Rzeczy odłożone w stanowisku (skrzynia „Zdjęte rzeczy” przy stole MOLLE). Nie zapisuje się ze sceną.</summary>
        public ItemDeposit Deposit => _deposit;

        /// <summary>Skrzynia na zdjęte rzeczy dla stanowiska: najbliższa w scenie stanowisko rodzaju Deposit, a bez niej samo stanowisko.</summary>
        public static ItemDeposit DepositFor(ArmoryStation station)
        {
            ArmoryStation best = null;
            float bestDist = float.MaxValue;
            foreach (var s in AllStations)
            {
                if (s == null || s.Kind != ArmoryStationKind.Deposit) continue;
                float d = station != null ? (s.transform.position - station.transform.position).sqrMagnitude : 0f;
                if (d < bestDist) { bestDist = d; best = s; }
            }
            if (best != null) return best.Deposit;
            return station != null ? station.Deposit : null;
        }
    }

    /// <summary>Wybór stanowiska strefą (logika bez MonoBehaviour): wygrywa najbliższe w zasięgu, przy podobnej odległości to, w które gracz jest zwrócony.</summary>
    public static class StationZone
    {
        /// <summary>
        /// Indeks wybranego stanowiska albo −1. <paramref name="distances"/>: odległość w poziomie od gracza do bryły stanowiska (m),
        /// <paramref name="facing"/>: iloczyn skalarny kierunku patrzenia i kierunku do stanowiska (−1..1, w poziomie).
        /// Stanowisko za plecami (facing poniżej <paramref name="minFacing"/>) nie wchodzi w grę.
        /// </summary>
        public static int Pick(IReadOnlyList<float> distances, IReadOnlyList<float> facing, float radius, float facingWeight = 0.6f, float minFacing = -0.2f)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < distances.Count; i++)
            {
                if (distances[i] > radius || facing[i] < minFacing) continue;
                float score = distances[i] + (1f - facing[i]) * facingWeight;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }
}
