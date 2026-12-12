using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Magazynek-przedmiot widziany przez broń: naboje czytane i zapisywane wprost w <see cref="MagazineState"/>.</summary>
    public sealed class ItemMagazine : IMagazine
    {
        public readonly ItemInstance Item;
        private readonly MagazineState _state;

        public ItemMagazine(ItemInstance item)
        {
            Item = item;
            _state = item.GetState<MagazineState>();
        }

        public int Rounds
        {
            get => _state != null ? _state.Rounds : 0;
            set { if (_state != null) _state.Rounds = Mathf.Clamp(value, 0, _state.Capacity); }
        }

        public int Capacity => _state != null ? _state.Capacity : 0;
        public string AmmoTag => _state?.AmmoTag;
        public override string ToString() => Item.ToString();
    }

    /// <summary>Reguły wyboru i chowania magazynków (czysty C#, testowalne bez sceny).</summary>
    public static class MagazineRules
    {
        /// <param name="caliber">Kaliber broni (np. Ammo.545x39); null albo pusty = dowolny.</param>
        public static bool Compatible(ItemInstance item, int capacity, string caliber = null)
        {
            var state = item?.GetState<MagazineState>();
            return state != null && (capacity <= 0 || state.Capacity == capacity) && AmmoCaliber.Matches(state.AmmoTag, caliber);
        }

        /// <summary>Rodzaje magazynków pasujące do broni (pojemność i kaliber jak w <see cref="Compatible"/>), w kolejności z listy.</summary>
        public static List<MagazineDefinition> Matching(IEnumerable<MagazineDefinition> definitions, int capacity, string caliber = null)
        {
            var result = new List<MagazineDefinition>();
            if (definitions == null) return result;
            foreach (var d in definitions)
                if (d != null && (capacity <= 0 || d.Capacity == capacity) && AmmoCaliber.Matches(d.DefaultAmmo, caliber) && !result.Contains(d))
                    result.Add(d);
            return result;
        }

        /// <summary>
        /// Najpełniejszy zgodny magazynek w podanych kieszeniach, z większą liczbą naboi niż obecny (i co najmniej jednym).
        /// Przy remisie wygrywa kieszeń wcześniej na liście.
        /// </summary>
        public static (Pocket pocket, ItemInstance item) PickFullest(IEnumerable<Pocket> pockets, int capacity, int currentRounds, string caliber = null)
        {
            Pocket bestPocket = null;
            ItemInstance best = null;
            int bestRounds = Mathf.Max(currentRounds, 0);
            foreach (var pocket in pockets)
                foreach (var item in pocket.Items)
                {
                    if (!Compatible(item, capacity, caliber)) continue;
                    int rounds = item.GetState<MagazineState>().Rounds;
                    if (rounds <= bestRounds) continue;
                    best = item; bestPocket = pocket; bestRounds = rounds;
                }
            return (bestPocket, best);
        }

        /// <summary>Chowa magazynek: najpierw do kieszeni preferowanej, potem do pierwszej, która go przyjmie. Zwraca kieszeń albo null.</summary>
        public static Pocket Store(ItemInstance magazine, Pocket preferred, IEnumerable<Pocket> pockets)
        {
            if (preferred != null && preferred.CanAdd(magazine) && preferred.TryAdd(magazine)) return preferred;
            foreach (var p in pockets)
                if (p != preferred && p.CanAdd(magazine) && p.TryAdd(magazine)) return p;
            return null;
        }

        public static (int count, int rounds) Count(IEnumerable<Pocket> pockets, int capacity, string caliber = null)
        {
            int count = 0, rounds = 0;
            foreach (var p in pockets)
                foreach (var item in p.Items)
                    if (Compatible(item, capacity, caliber)) { count++; rounds += item.GetState<MagazineState>().Rounds; }
            return (count, rounds);
        }
    }

    /// <summary>
    /// Ekwipunek jako źródło magazynków dla <see cref="ReloadController"/>. Przy starcie wpina do broni magazynek-przedmiot,
    /// R bierze najpełniejszy z kieszeni pod ręką (plecak się nie liczy), częściowy wraca do kieszeni, pusty spada jako przedmiot.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public sealed class MagazineSupply : MonoBehaviour, IMagazineSupply
    {
        [SerializeField] private Equipment equipment;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private ReloadController reload;
        [Tooltip("Magazynek wpięty w broń na starcie (dostaje naboje, które broń ma w magazynku).")]
        [SerializeField] private MagazineDefinition startMagazine;

        private readonly Dictionary<ItemInstance, ItemMagazine> _wrappers = new Dictionary<ItemInstance, ItemMagazine>();
        private Pocket _lastPocket;

        public void Configure(Equipment playerEquipment, WeaponHandler weaponHandler, ReloadController reloadController, MagazineDefinition magazine)
        {
            equipment = playerEquipment; handler = weaponHandler; reload = reloadController; startMagazine = magazine;
        }

        private void Awake() { if (reload != null) reload.Supply = this; }

        private void Start()
        {
            var ammo = handler != null ? handler.Ammo : null;
            if (ammo == null || startMagazine == null || !ammo.MagazineInserted || ammo.InsertedMagazine != null) return;
            ammo.InsertMagazine(Wrap(startMagazine.CreateMagazine(ammo.Magazine)));
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Magazynki");

        public ItemMagazine Wrap(ItemInstance item)
        {
            if (item == null) return null;
            if (!_wrappers.TryGetValue(item, out var w)) _wrappers[item] = w = new ItemMagazine(item);
            return w;
        }

        private IEnumerable<Pocket> Reachable()
        {
            if (equipment == null) yield break;
            foreach (var (_, p) in equipment.Worn.Pockets()) yield return p;
        }

        private IEnumerable<Pocket> AllCarried()
        {
            if (equipment == null) yield break;
            foreach (var (_, p) in equipment.Worn.Pockets(true, true)) yield return p;
        }

        public IMagazine PickReplacement(int capacity, int currentRounds, string caliber = null)
        {
            var (pocket, item) = MagazineRules.PickFullest(Reachable(), capacity, currentRounds, caliber);
            if (item == null) return null;
            _lastPocket = pocket;
            return Wrap(item);
        }

        /// <summary>Wybór konkretnego magazynka (np. cyfrą z ładownicy): zapamiętuje jego kieszeń (tam wróci stary). Null = niezgodny.</summary>
        public IMagazine Select(Pocket pocket, ItemInstance item)
        {
            if (pocket == null || !pocket.Contains(item) || handler == null || !MagazineRules.Compatible(item, handler.Ammo.Capacity, handler.Ammo.Caliber)) return null;
            _lastPocket = pocket;
            return Wrap(item);
        }

        public bool TryGetPouchPose(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            var anchor = _lastPocket != null && equipment != null ? equipment.AnchorOf(_lastPocket) : null;
            if (anchor == null) return false;
            (position, rotation) = HandPoses.AtPocket(anchor, transform.forward);
            return true;
        }

        public bool Take(IMagazine magazine)
        {
            if (!(magazine is ItemMagazine m)) return false;
            foreach (var p in AllCarried())
                if (p.Remove(m.Item)) return true;
            return false;
        }

        public bool Store(IMagazine magazine) =>
            magazine is ItemMagazine m && MagazineRules.Store(m.Item, _lastPocket, Reachable()) != null;

        public string StoreAnywhere(IMagazine magazine)
        {
            if (!(magazine is ItemMagazine m)) return null;
            var pocket = MagazineRules.Store(m.Item, _lastPocket, Reachable());
            if (pocket != null) return pocket.Spec.DisplayName;
            pocket = Armory.StoreOnBody(equipment, m.Item, out var line);
            return pocket != null ? Armory.Describe(pocket, line) : null;
        }

        public void Drop(IMagazine magazine, Transform visual, Vector3 velocity)
        {
            if (!(magazine is ItemMagazine m)) return;
            // Bez wzoru wyglądu (np. magazynek poprzedniej broni) spada przed stopami gracza.
            var pos = visual != null ? visual.position : transform.position + transform.forward * 0.4f + Vector3.up * 0.3f;
            var rot = visual != null ? visual.rotation : transform.rotation;
            WorldItem.Spawn(m.Item, pos, rot, equipment != null ? equipment.GreyboxMaterial : null, visual, velocity);
        }

        private void Update()
        {
            if (handler == null || equipment == null) return;
            int capacity = handler.Ammo.Capacity;
            var (n, rounds) = MagazineRules.Count(Reachable(), capacity, handler.Ammo.Caliber);
            var (all, _) = MagazineRules.Count(AllCarried(), capacity, handler.Ammo.Caliber);
            DebugOverlay.SetLine("Magazynki", $"{n} pod ręką ({rounds} naboi), {all - n} w plecaku lub zakrytych");
        }
    }
}
