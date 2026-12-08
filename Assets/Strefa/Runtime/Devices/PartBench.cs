using System.Collections.Generic;
using Strefa.Inventory;

namespace Strefa.Devices
{
    /// <summary>Punkt montażu na stole: slot części w złożonym urządzeniu (pusty albo zajęty).</summary>
    public readonly struct BenchPoint
    {
        public readonly ItemInstance Parent;
        public readonly PartSlotSpec Slot;
        /// <summary>Ścieżka slotu od korzenia, np. "upper/barrel/handguard".</summary>
        public readonly string Path;
        public readonly ItemInstance Current;

        public BenchPoint(ItemInstance parent, PartSlotSpec slot, string path, ItemInstance current)
        {
            Parent = parent; Slot = slot; Path = path; Current = current;
        }

        public bool Valid => Parent != null && Slot != null;
        public bool Empty => Current == null;
        public string Label => Slot != null ? Slot.DisplayName : "";
    }

    /// <summary>Część ze skrzyni do założenia w punkcie: pasuje albo nie (z powodem po ludzku).</summary>
    public readonly struct BenchOption
    {
        public readonly ItemInstance Item;
        public readonly bool Fits;
        public readonly string Reason;

        public BenchOption(ItemInstance item, bool fits, string reason) { Item = item; Fits = fits; Reason = reason; }
        public PartDefinition Definition => DeviceAssembly.PartOf(Item);
    }

    /// <summary>
    /// Stół do podzespołów (broń, w przyszłości detektor): urządzenie na blacie i skrzynia luźnych części.
    /// Gracz wybiera punkt montażu, widzi części, które w nim pasują (i te same rodzajem, które nie pasują, z powodem),
    /// i zakłada jedną. Podmiana przenosi na nową część wszystko, co na starej siedziało i na nowej też pasuje
    /// (np. lufa zabiera łoże i tłumik płomieni); reszta i stara część wracają do skrzyni, każda osobno.
    /// Bez MonoBehaviour (testy EditMode); scenę spina <c>WeaponBench</c>.
    /// </summary>
    public sealed class PartBench
    {
        private readonly List<ItemInstance> _stash;
        /// <summary>Ząbek na szynie, na którym część stała przed zdjęciem (wraca na ten sam przy <see cref="Refill"/>).</summary>
        private readonly Dictionary<ItemInstance, int> _lastNotch = new Dictionary<ItemInstance, int>();
        /// <summary>Id slotu, w którym część siedziała przed zdjęciem (wraca tylko w slot o tym samym id).</summary>
        private readonly Dictionary<ItemInstance, string> _lastSlot = new Dictionary<ItemInstance, string>();
        /// <summary>Miejsce na odcinku montażowym przed zdjęciem (wraca tam, jeśli wolne).</summary>
        private readonly Dictionary<ItemInstance, RailPlacement> _lastPlacement = new Dictionary<ItemInstance, RailPlacement>();

        public DeviceAssembly Assembly { get; }
        /// <summary>Luźne części w skrzyni (bez dzieci: wszystko, co zdjęte, leży osobno).</summary>
        public IReadOnlyList<ItemInstance> Stash => _stash;

        public PartBench(DeviceAssembly assembly, List<ItemInstance> stash)
        {
            Assembly = assembly;
            _stash = stash ?? new List<ItemInstance>();
        }

        /// <summary>
        /// Punkty montażu w kolejności drzewa (bez mechanizmu wewnętrznego: zamek, iglica, sprężyna). Na odcinku montażowym
        /// (kilka szyn na łożu) zajęte miejsca i jedno wolne („dodaj szynę”), żeby nie mnożyć pustych punktów.
        /// </summary>
        public List<BenchPoint> Points()
        {
            var points = new List<BenchPoint>();
            foreach (var p in Assembly.Layout())
            {
                var emptyZones = new HashSet<string>();
                foreach (var slot in p.Definition.Slots)
                {
                    if (slot == null || slot.Internal) continue;
                    var current = DeviceAssembly.InSlot(p.Item, slot.Id);
                    if (slot.IsZone && current == null && !emptyZones.Add(slot.Zone)) continue;
                    string path = p.Path.Length == 0 ? slot.Id : p.Path + DeviceAssembly.PathSeparator + slot.Id;
                    points.Add(new BenchPoint(p.Item, slot, path, current));
                }
            }
            return points;
        }

        /// <summary>Punkt pod ścieżką, także pusty slot odcinka, którego nie ma w <see cref="Points"/>.</summary>
        private BenchPoint AnyPoint(string path)
        {
            foreach (var p in Assembly.Layout())
                foreach (var slot in p.Definition.Slots)
                {
                    if (slot == null || slot.Internal) continue;
                    string sp = p.Path.Length == 0 ? slot.Id : p.Path + DeviceAssembly.PathSeparator + slot.Id;
                    if (sp == path) return new BenchPoint(p.Item, slot, sp, DeviceAssembly.InSlot(p.Item, slot.Id));
                }
            return default;
        }

        public BenchPoint Point(string path) => AnyPoint(path);

        /// <summary>
        /// Części ze skrzyni dla punktu: najpierw pasujące, potem te z tej samej rodziny złączy, które nie pasują
        /// (łoże długie do krótkiej lufy, hamulec 7,62 na gwint 5,56). Części innego rodzaju się nie pokazuje.
        /// </summary>
        public List<BenchOption> Options(BenchPoint point)
        {
            var fits = new List<BenchOption>();
            var other = new List<BenchOption>();
            if (!point.Valid) return fits;
            // Rodzaj części w tym punkcie (tagi WeaponPart...): z założonej i z pasujących; bez nich tylko filtr slotu.
            var kinds = new HashSet<string>();
            AddKinds(DeviceAssembly.PartOf(point.Current), kinds);
            foreach (var item in _stash)
            {
                var def = DeviceAssembly.PartOf(item);
                if (def == null || string.IsNullOrEmpty(def.Connector)) continue;
                if (point.Slot.Fits(def, out _))
                {
                    AddKinds(def, kinds);
                    if (Assembly.UniqueConflict(def, point.Current, out string why)) other.Add(new BenchOption(item, false, why));
                    else fits.Add(new BenchOption(item, true, null));
                }
            }
            foreach (var item in _stash)
            {
                var def = DeviceAssembly.PartOf(item);
                if (def == null || string.IsNullOrEmpty(def.Connector) || point.Slot.Fits(def, out _)) continue;
                if (!point.Slot.Accepts.Matches(def.Tags) || !SameFamily(def.Connector, point.Slot.Connector)) continue;
                bool sameKind = kinds.Count > 0 ? HasAnyKind(def, kinds) : !point.Slot.Accepts.IsEmpty;
                if (sameKind) other.Add(new BenchOption(item, false, MismatchReason(def.Connector, point.Slot.Connector)));
            }
            fits.AddRange(other);
            return fits;
        }

        private const string KindPrefix = "WeaponPart.";

        private static void AddKinds(PartDefinition def, HashSet<string> kinds)
        {
            if (def == null) return;
            foreach (var t in def.Tags) if (t.StartsWith(KindPrefix)) kinds.Add(t);
        }

        private static bool HasAnyKind(PartDefinition def, HashSet<string> kinds)
        {
            foreach (var t in def.Tags) if (kinds.Contains(t)) return true;
            return false;
        }

        /// <summary>Złącza z jednej rodziny: ten sam rodzic w ścieżce tagu (Handguard.Rifle i Handguard.Carbine, Stock.Rifle i Stock.Carbine, Thread.556 i Thread.762).</summary>
        public static bool SameFamily(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return Parent(a) == Parent(b) && Parent(a).Length > 0;
        }

        private static string Parent(string tag)
        {
            int cut = tag.LastIndexOf('.');
            return cut > 0 ? tag.Substring(0, cut) : "";
        }

        private static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {
            { "Carbine", "krótkie (karabinek)" }, { "Rifle", "długie (karabin)" }, { "556", "gwint 5,56" }, { "545", "gwint 5,45" },
            { "762", "gwint 7,62" },
        };

        private static string Word(string tag)
        {
            string last = tag.Substring(tag.LastIndexOf('.') + 1);
            return Words.TryGetValue(last, out var w) ? w : last;
        }

        public static string MismatchReason(string partConnector, string slotConnector) =>
            $"inne mocowanie: część {Word(partConnector)}, tu {Word(slotConnector)}";

        /// <summary>
        /// Zakłada część ze skrzyni w punkcie. Zajęty punkt: stara część schodzi, jej części przechodzą na nową, jeśli
        /// mają na niej pasujący wolny slot o tym samym id; reszta i stara część wracają do skrzyni.
        /// </summary>
        public bool Install(BenchPoint point, ItemInstance part, out string message)
        {
            message = null;
            if (!point.Valid || part == null) { message = "Nic do założenia"; return false; }
            var def = DeviceAssembly.PartOf(part);
            if (def == null) { message = "To nie jest podzespół"; return false; }
            if (!point.Slot.Fits(def, out string reason))
            {
                message = $"{def.DisplayName}: {(SameFamily(def.Connector, point.Slot.Connector) ? MismatchReason(def.Connector, point.Slot.Connector) : reason)}";
                return false;
            }
            var old = Assembly.Remove(point.Parent, point.Slot.Id);
            if (!Assembly.TryInstall(point.Parent, point.Slot.Id, part, out reason))
            {
                if (old != null) Assembly.TryInstall(point.Parent, point.Slot.Id, old, out _);
                message = $"{def.DisplayName}: {reason}";
                return false;
            }
            _stash.Remove(part);

            var moved = new List<string>();
            var returned = new List<string>();
            if (old != null)
            {
                var oldSlots = old.GetState<PartSlotsState>();
                if (oldSlots != null)
                    foreach (var m in new List<PartSlotsState.Mounted>(oldSlots.All))
                    {
                        var child = m.Part;
                        if (child == null) continue;
                        int notch = m.Notch;
                        var placement = m.Placement;
                        oldSlots.Set(m.SlotId, null);
                        if (Assembly.TryInstall(part, m.SlotId, child, out _))
                        {
                            Assembly.SetNotch(part, m.SlotId, notch);
                            Assembly.SetPlacement(part, m.SlotId, placement, out _);
                            moved.Add(DeviceAssembly.PartOf(child).Label);
                        }
                        else { Remember(child, m); StashTree(child, returned); }
                    }
                StashTree(old, returned);
            }

            message = $"Założone: {def.DisplayName}";
            if (moved.Count > 0) message += $"; przeniesione: {string.Join(", ", moved)}";
            if (returned.Count > 0) message += $"; do skrzyni: {string.Join(", ", returned)}";
            return true;
        }

        /// <summary>
        /// Uzupełnia puste sloty w poddrzewie <paramref name="part"/> częściami z listy (np. tymi, które zeszły przy
        /// przeglądaniu wariantów: wracając do długiej lufy wraca długie łoże). Część wraca tylko w slot o tym samym id,
        /// w którym siedziała (szyna spod łoża nie wskoczy pod lufę), na ten sam ząbek. Zwraca liczbę założonych.
        /// </summary>
        public int Refill(ItemInstance part, IReadOnlyList<ItemInstance> candidates)
        {
            int count = 0;
            var def = DeviceAssembly.PartOf(part);
            if (def == null || candidates == null || !Assembly.Contains(part)) return 0;
            foreach (var slot in def.Slots)
            {
                if (slot == null) continue;
                if (DeviceAssembly.InSlot(part, slot.Id) == null)
                    foreach (var c in candidates)
                    {
                        if (c == null || !_stash.Contains(c) || !slot.Fits(DeviceAssembly.PartOf(c), out _)) continue;
                        if (_lastSlot.TryGetValue(c, out var was) && was != slot.Id) continue;
                        if (!Assembly.TryInstall(part, slot.Id, c, out _)) continue;
                        _stash.Remove(c);
                        if (_lastNotch.TryGetValue(c, out int notch)) Assembly.SetNotch(part, slot.Id, notch);
                        if (_lastPlacement.TryGetValue(c, out var placement)) Assembly.SetPlacement(part, slot.Id, placement, out _);
                        count++;
                        break;
                    }
                var child = DeviceAssembly.InSlot(part, slot.Id);
                if (child != null) count += Refill(child, candidates);
            }
            return count;
        }

        /// <summary>Zdejmuje część z punktu; ona i wszystko, co na niej siedziało, wraca do skrzyni (osobno).</summary>
        public bool Remove(BenchPoint point, out string message)
        {
            if (!point.Valid || point.Current == null) { message = "Tu nic nie ma"; return false; }
            var removed = Assembly.Remove(point.Parent, point.Slot.Id);
            var returned = new List<string>();
            StashTree(removed, returned);
            message = $"Zdjęte do skrzyni: {string.Join(", ", returned)}";
            return true;
        }

        private void Remember(ItemInstance part, PartSlotsState.Mounted m)
        {
            _lastNotch[part] = m.Notch;
            _lastSlot[part] = m.SlotId;
            _lastPlacement[part] = m.Placement;
        }

        /// <summary>Część i jej poddrzewo do skrzyni, każda osobno (bez dzieci).</summary>
        private void StashTree(ItemInstance item, List<string> names)
        {
            if (item == null) return;
            var slots = item.GetState<PartSlotsState>();
            if (slots != null)
                foreach (var m in new List<PartSlotsState.Mounted>(slots.All))
                {
                    if (m.Part != null) Remember(m.Part, m);
                    slots.Set(m.SlotId, null);
                    StashTree(m.Part, names);
                }
            if (!_stash.Contains(item)) _stash.Add(item);
            names?.Add(DeviceAssembly.PartOf(item)?.Label ?? item.Definition.DisplayName);
        }

        /// <summary>Wymagane punkty bez części, nazwami slotów (pusto = urządzenie kompletne).</summary>
        public List<string> MissingLabels()
        {
            var list = new List<string>();
            foreach (var path in Assembly.MissingRequired())
            {
                var found = false;
                foreach (var p in Assembly.Layout())
                    foreach (var slot in p.Definition.Slots)
                    {
                        string sp = p.Path.Length == 0 ? slot.Id : p.Path + DeviceAssembly.PathSeparator + slot.Id;
                        if (sp != path) continue;
                        list.Add(slot.DisplayName);
                        found = true;
                    }
                if (!found) list.Add(path);
            }
            return list;
        }
    }
}
