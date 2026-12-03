using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Rodzaj urządzenia naręcznego (do którego slotu przedramienia pasuje).</summary>
    public enum WristDeviceKind
    {
        Watch,
        Compass,
        /// <summary>Panel (HMI) detektora: wyświetlacz z przyciskami na przedramieniu, sam detektor gdzie indziej. Na razie tylko typ slotu.</summary>
        DetectorHmi,
    }

    /// <summary>Slot na lewym przedramieniu: miejsce (od łokcia do nadgarstka) i rodzaje urządzeń, które przyjmuje.</summary>
    [Serializable]
    public sealed class ForearmSlotSpec
    {
        public string Id = "wrist";
        public string DisplayName = "Nadgarstek";
        [Tooltip("Miejsce na przedramieniu: 0 = łokieć, 1 = nadgarstek.")]
        [Range(0f, 1f)] public float Along = 0.9f;
        public List<WristDeviceKind> Accepts = new List<WristDeviceKind>();

        public ForearmSlotSpec() { }
        public ForearmSlotSpec(string id, string name, float along, params WristDeviceKind[] accepts)
        {
            Id = id; DisplayName = name; Along = along; Accepts = new List<WristDeviceKind>(accepts);
        }

        public bool Allows(WristDeviceKind kind) => Accepts != null && Accepts.Contains(kind);
    }

    /// <summary>Urządzenie naręczne: komponent przedmiotu (zegarek, kompas, w przyszłości panel detektora).</summary>
    [Serializable]
    public sealed class WristDevice : ItemComponent
    {
        public WristDeviceKind Kind = WristDeviceKind.Watch;

        public static WristDevice Of(ItemInstance item) => item?.Definition?.FindComponent<WristDevice>();
    }

    /// <summary>
    /// Sloty lewego przedramienia (czysty C#): nadgarstek, środek przedramienia, przy łokciu. Urządzenie trafia do
    /// pierwszego wolnego slotu, który przyjmuje jego rodzaj (kolejność slotów = pierwszeństwo).
    /// </summary>
    public sealed class ForearmSlots
    {
        private readonly List<ForearmSlotSpec> _specs;
        private readonly ItemInstance[] _items;

        public event Action Changed;

        public ForearmSlots(IEnumerable<ForearmSlotSpec> specs)
        {
            _specs = new List<ForearmSlotSpec>(specs ?? DefaultSpecs());
            _items = new ItemInstance[_specs.Count];
        }

        public ForearmSlots() : this(DefaultSpecs()) { }

        /// <summary>Trzy sloty: zegarek na nadgarstku, kompas albo zegarek na środku, panel detektora bliżej łokcia (albo na środku).</summary>
        public static List<ForearmSlotSpec> DefaultSpecs() => new List<ForearmSlotSpec>
        {
            new ForearmSlotSpec("wrist", "Nadgarstek", 0.88f, WristDeviceKind.Watch, WristDeviceKind.Compass),
            new ForearmSlotSpec("forearm", "Przedramię", 0.58f, WristDeviceKind.Compass, WristDeviceKind.Watch, WristDeviceKind.DetectorHmi),
            new ForearmSlotSpec("elbow", "Przedramię przy łokciu", 0.3f, WristDeviceKind.DetectorHmi),
        };

        public int Count => _specs.Count;
        public ForearmSlotSpec Spec(int slot) => _specs[slot];
        public ItemInstance this[int slot] => slot >= 0 && slot < _items.Length ? _items[slot] : null;
        public bool IsEmpty { get { foreach (var i in _items) if (i != null) return false; return true; } }

        /// <summary>Założone urządzenia (slot, przedmiot).</summary>
        public IEnumerable<(int slot, ItemInstance item)> Worn()
        {
            for (int i = 0; i < _items.Length; i++) if (_items[i] != null) yield return (i, _items[i]);
        }

        public bool CanEquip(int slot, ItemInstance item, out string why)
        {
            why = null;
            var device = WristDevice.Of(item);
            if (device == null) { why = $"{item?.Definition?.DisplayName ?? "Przedmiot"} nie zakłada się na przedramię"; return false; }
            if (slot < 0 || slot >= _items.Length) { why = "Brak slotu"; return false; }
            if (Contains(item)) { why = "Już założone"; return false; }
            if (_items[slot] != null) { why = $"{_specs[slot].DisplayName}: zajęte ({_items[slot].Definition.DisplayName})"; return false; }
            if (!_specs[slot].Allows(device.Kind)) { why = $"{_specs[slot].DisplayName}: nie na {item.Definition.DisplayName}"; return false; }
            return true;
        }

        /// <summary>Pierwszy wolny slot dla przedmiotu; −1, gdy żaden.</summary>
        public int FreeSlotFor(ItemInstance item)
        {
            for (int i = 0; i < _items.Length; i++) if (CanEquip(i, item, out _)) return i;
            return -1;
        }

        /// <summary>Zakłada w pierwszym wolnym pasującym slocie; zwraca slot albo −1.</summary>
        public int TryEquip(ItemInstance item)
        {
            int slot = FreeSlotFor(item);
            if (slot >= 0) { _items[slot] = item; Changed?.Invoke(); }
            return slot;
        }

        public bool TryEquip(int slot, ItemInstance item)
        {
            if (!CanEquip(slot, item, out _)) return false;
            _items[slot] = item;
            Changed?.Invoke();
            return true;
        }

        public ItemInstance Remove(int slot)
        {
            var item = this[slot];
            if (item == null) return null;
            _items[slot] = null;
            Changed?.Invoke();
            return item;
        }

        public bool Contains(ItemInstance item)
        {
            if (item == null) return false;
            foreach (var i in _items) if (i == item) return true;
            return false;
        }

        /// <summary>Slot z pierwszym urządzeniem danego rodzaju; −1, gdy brak.</summary>
        public int Find(WristDeviceKind kind)
        {
            for (int i = 0; i < _items.Length; i++)
                if (_items[i] != null && WristDevice.Of(_items[i])?.Kind == kind) return i;
            return -1;
        }
    }

    /// <summary>
    /// Akcja urządzenia naręcznego: z kieszeni (pierścień, cyfra) prosto na przedramię. Dłoń wyjmuje je i zakłada przed sobą;
    /// bez wolnego slotu przedmiot zostaje w kieszeni.
    /// </summary>
    [Serializable]
    public sealed class WearOnForearmAction : ItemAction
    {
        public override string Label => "Załóż na przedramię";
        public override ActionMotion Motion => ActionMotion.ConsumeInHand;
        public override float Duration => 0.8f;

        public override string Apply(ItemInstance item, Pocket pocket) => "Brak przedramienia";

        public override string Apply(ItemInstance item, Pocket pocket, Equipment equipment) => Wear(item, pocket, equipment?.Forearm);

        /// <summary>Przenosi przedmiot z kieszeni na przedramię (logika bez Unity).</summary>
        public static string Wear(ItemInstance item, Pocket pocket, ForearmSlots forearm)
        {
            if (item == null || forearm == null) return null;
            int slot = forearm.FreeSlotFor(item);
            if (slot < 0) return $"{item.Definition.DisplayName}: brak wolnego miejsca na przedramieniu";
            pocket?.Remove(item);
            forearm.TryEquip(slot, item);
            return $"Na przedramieniu ({forearm.Spec(slot).DisplayName}): {item.Definition.DisplayName}";
        }
    }
}
