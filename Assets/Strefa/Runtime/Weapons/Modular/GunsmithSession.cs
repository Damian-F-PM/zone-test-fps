using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Parametry broni pokazywane u rusznikarza (słupki z różnicą).</summary>
    public readonly struct GunsmithStats
    {
        public readonly float Mass, Length, Ergonomics, Recoil, Reliability;

        public GunsmithStats(float mass, float length, float ergonomics, float recoil, float reliability)
        {
            Mass = mass; Length = length; Ergonomics = ergonomics; Recoil = recoil; Reliability = reliability;
        }
    }

    /// <summary>Jeden wariant w punkcie montażu: część (null = nic), czy pasuje i dlaczego nie.</summary>
    public readonly struct GunsmithChoice
    {
        public readonly ItemInstance Item;
        public readonly bool Fits;
        public readonly string Reason;

        public GunsmithChoice(ItemInstance item, bool fits, string reason) { Item = item; Fits = fits; Reason = reason; }
        public bool IsEmpty => Item == null;
        public PartDefinition Definition => DeviceAssembly.PartOf(Item);
        public string Name => Item == null ? "nic" : Definition?.DisplayName ?? Item.Definition.DisplayName;
    }

    /// <summary>
    /// Rusznikarz (wzór: stół z wymianą komponentów): wybierasz punkt montażu, przeglądasz warianty i każdy od razu
    /// zakłada się na broni (podgląd na żywo, z różnicą parametrów względem stanu przed wejściem w punkt).
    /// Zatwierdzenie zostawia wariant, anulowanie wraca do tego, co było. Części, które zeszły przy przeglądaniu
    /// (np. długie łoże przy krótkiej lufie, szyna z chwytem przy zmianie łoża), wracają same w puste miejsca nowej części,
    /// gdy znów pasują (przez całą sesję przy stole). Logika bez MonoBehaviour.
    /// </summary>
    public sealed class GunsmithSession
    {
        private readonly List<GunsmithChoice> _choices = new List<GunsmithChoice>();
        private readonly List<ItemInstance> _displaced = new List<ItemInstance>();
        private ItemInstance _original;
        private int _originalNotch;

        public PartBench Bench { get; }
        public DeviceAssembly Assembly => Bench.Assembly;
        /// <summary>Wybrany punkt (ścieżka slotu) albo null w widoku całej broni.</summary>
        public string Path { get; private set; }
        public IReadOnlyList<GunsmithChoice> Choices => _choices;
        public int Index { get; private set; }
        public GunsmithChoice Choice => Index >= 0 && Index < _choices.Count ? _choices[Index] : default;
        /// <summary>Parametry przed wejściem w punkt (do różnic).</summary>
        public GunsmithStats Before { get; private set; }
        public string Message { get; private set; } = "";
        /// <summary>Czy cokolwiek zmieniono od początku sesji.</summary>
        public bool Changed { get; private set; }

        public GunsmithSession(PartBench bench)
        {
            Bench = bench;
            Before = Measure(bench.Assembly);
        }

        public BenchPoint Point => Path != null ? Bench.Point(Path) : default;
        public GunsmithStats Now => Measure(Assembly);

        // ---------- Punkt ----------

        public bool Open(string path)
        {
            var point = Bench.Point(path);
            if (!point.Valid) return false;
            if (Path != null) Confirm();
            point = Bench.Point(path);
            Path = path;
            _original = point.Current;
            _originalNotch = DeviceAssembly.Notch(point.Parent, point.Slot.Id);
            Before = Measure(Assembly);
            BuildChoices(point);
            Index = 0;
            Message = "";
            return true;
        }

        private void BuildChoices(BenchPoint point)
        {
            _choices.Clear();
            _choices.Add(new GunsmithChoice(point.Current, true, null));
            var options = Bench.Options(point);
            foreach (var o in options) if (o.Fits) _choices.Add(new GunsmithChoice(o.Item, true, null));
            if (point.Current != null)
                _choices.Add(point.Slot.Required
                    ? new GunsmithChoice(null, false, "bez tej części broń nie strzeli")
                    : new GunsmithChoice(null, true, null));
            foreach (var o in options) if (!o.Fits) _choices.Add(new GunsmithChoice(o.Item, false, o.Reason));
        }

        /// <summary>Następny / poprzedni wariant. Pasujący zakłada się od razu; niepasujący tylko się pokazuje (z powodem).</summary>
        public bool Cycle(int direction)
        {
            if (Path == null || _choices.Count == 0) return false;
            return Select((Index + (direction >= 0 ? 1 : -1) + _choices.Count) % _choices.Count);
        }

        public bool Select(int index)
        {
            if (Path == null || index < 0 || index >= _choices.Count) return false;
            Index = index;
            var c = _choices[index];
            if (!c.Fits) { Message = $"{c.Name}: {c.Reason}"; return false; }
            return Apply(c.Item, _originalNotch);
        }

        /// <summary>Zostawia obecny wariant i wraca do widoku broni.</summary>
        public void Confirm()
        {
            if (Path == null) return;
            var point = Point;
            if (point.Current != _original) Changed = true;
            Message = point.Current != null ? $"Założone: {DeviceAssembly.PartOf(point.Current).DisplayName}" : $"{point.Label}: pusto";
            Close();
        }

        /// <summary>Wraca do części sprzed wejścia w punkt.</summary>
        public void Cancel()
        {
            if (Path == null) return;
            Apply(_original, _originalNotch);
            Message = "Bez zmian";
            Close();
        }

        private void Close()
        {
            Path = null;
            _choices.Clear();
            Before = Measure(Assembly);
        }

        private bool Apply(ItemInstance item, int notch)
        {
            var point = Point;
            if (point.Current == item) return true;
            var stashBefore = new HashSet<ItemInstance>(Bench.Stash);
            string message;
            bool ok = item == null ? Bench.Remove(point, out message) : Bench.Install(point, item, out message);
            Message = message;
            if (!ok) return false;
            foreach (var s in Bench.Stash)
            {
                if (stashBefore.Contains(s)) continue;
                // Zdjęte celowo („nic”) nie wracają same; zepchnięte przy wymianie tak.
                if (item == null) _displaced.Remove(s);
                else if (!_displaced.Contains(s)) _displaced.Add(s);
            }
            if (item != null)
            {
                Bench.Refill(item, _displaced);
                Assembly.SetNotch(point.Parent, point.Slot.Id, notch);
            }
            return true;
        }

        /// <summary>Przesuwa część w wybranym punkcie po szynie o <paramref name="delta"/> ząbków.</summary>
        public bool MoveOnRail(int delta)
        {
            var point = Point;
            if (!point.Valid || !point.Slot.IsRail || point.Current == null) return false;
            int now = DeviceAssembly.Notch(point.Parent, point.Slot.Id);
            if (!Assembly.SetNotch(point.Parent, point.Slot.Id, now + delta)) return false;
            int after = DeviceAssembly.Notch(point.Parent, point.Slot.Id);
            if (after != now) Changed = true;
            _originalNotch = after;
            Message = $"Ząbek {after + 1} z {DeviceAssembly.MaxNotch(point.Parent, point.Slot.Id) + 1}";
            return after != now;
        }

        // ---------- Parametry ----------

        public static GunsmithStats Measure(DeviceAssembly assembly)
        {
            if (assembly == null) return default;
            var layout = assembly.Layout();
            var stats = assembly.Stats();
            float mass = WeaponStatIds.Get(stats, WeaponStatIds.Mass, 0f);
            foreach (var p in layout)
                foreach (var m in StrapMounts.On(p.Item))
                    if (m.Item != null) mass += MassOf(m.Item.Definition);
            return new GunsmithStats(mass, LengthOf(layout), WeaponStatIds.Get(stats, WeaponStatIds.Ergonomics, 50f),
                WeaponStatIds.Get(stats, WeaponStatIds.Recoil, 1f), WeaponStatIds.Get(stats, WeaponStatIds.Reliability, 1f));
        }

        /// <summary>Długość broni: od stopki kolby do wylotu (0, gdy brak któregoś punktu).</summary>
        public static float LengthOf(List<PlacedPart> layout)
        {
            if (!DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Muzzle, out var muzzle, out _)) return 0f;
            float butt = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Butt, out var b, out _) ? b.z : 0f;
            return Mathf.Max(0f, muzzle.z - butt);
        }

        public static float MassOf(ItemDefinition def)
        {
            if (def == null) return 0f;
            foreach (var v in def.Properties.Values)
                if (v.Property != null && v.Property.Id == WeaponStatIds.Mass) return v.Value;
            return 0f;
        }
    }
}
