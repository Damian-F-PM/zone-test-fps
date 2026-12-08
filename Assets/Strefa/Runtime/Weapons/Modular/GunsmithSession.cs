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
        private RailPlacement _originalPlacement;
        private bool _hadPlacement;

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
            _hadPlacement = point.Slot.IsZone && point.Current != null;
            _originalPlacement = DeviceAssembly.Placement(point.Parent, point.Slot.Id);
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
                // Inny wariant szyny staje tam, gdzie stała poprzednia (jeśli się mieści).
                if (_hadPlacement) Assembly.SetPlacement(point.Parent, point.Slot.Id, _originalPlacement, out _);
            }
            return true;
        }

        // ---------- Odcinek montażowy (szyny wzdłuż i wokół osi) ----------

        /// <summary>Odcinek wybranego punktu (null, gdy punkt nie jest miejscem na odcinku).</summary>
        public RailZone Zone => Path != null ? DeviceAssembly.ZoneOf(Point.Parent, Point.Slot.Id) : null;

        /// <summary>Położenie części w wybranym punkcie odcinka.</summary>
        public RailPlacement Placement => Path != null ? DeviceAssembly.Placement(Point.Parent, Point.Slot.Id) : default;

        public bool HasPlacement => Zone != null && Point.Current != null;

        private float CurrentLength => DeviceAssembly.PartOf(Point.Current)?.RailFootprint ?? 0f;

        /// <summary>Czy na tej godzinie (przy obecnym położeniu wzdłuż) da się postawić część: dozwolona i wolna.</summary>
        public bool ClockFree(int clock, out string reason)
        {
            reason = null;
            if (!HasPlacement) { reason = "brak części"; return false; }
            var p = Placement;
            p.Clock = clock;
            return DeviceAssembly.CanPlace(Point.Parent, Point.Slot.Id, CurrentLength, p, out reason);
        }

        /// <summary>Przesuwa część wzdłuż odcinka o <paramref name="meters"/> (płynnie). Zatrzymuje się przed inną szyną.</summary>
        public bool MoveAlong(float meters)
        {
            if (!HasPlacement || Mathf.Approximately(meters, 0f)) return false;
            var p = Placement;
            float from = p.Along;
            p.Along = Mathf.Clamp(from + meters, 0f, Zone.MaxAlong(CurrentLength));
            if (!Place(p))
            {
                // Dosuń do przeszkody małymi krokami.
                float step = Mathf.Sign(meters) * 0.001f;
                var q = Placement;
                for (int i = 0; i < 200 && Mathf.Abs(q.Along - from) < Mathf.Abs(meters); i++)
                {
                    var next = q;
                    next.Along += step;
                    if (!DeviceAssembly.CanPlace(Point.Parent, Point.Slot.Id, CurrentLength, next, out _)) break;
                    q = next;
                }
                if (Mathf.Approximately(q.Along, from)) return false;
                Place(q);
            }
            return true;
        }

        /// <summary>Ustawia godzinę (0..11, 0 = 12). Odmowa z powodem, gdy nie wolno albo zajęte.</summary>
        public bool SetClock(int clock)
        {
            if (!HasPlacement) return false;
            var p = Placement;
            p.Clock = RailZone.Wrap(clock);
            return Place(p);
        }

        /// <summary>Obraca część na następną wolną godzinę w kierunku <paramref name="direction"/>.</summary>
        public bool TurnClock(int direction)
        {
            if (!HasPlacement) return false;
            int now = Placement.Clock, step = direction >= 0 ? 1 : -1;
            for (int i = 1; i < RailZone.Clocks; i++)
                if (ClockFree(now + step * i, out _)) return SetClock(now + step * i);
            Message = "Nie ma wolnej godziny";
            return false;
        }

        /// <summary>Następne mocowanie dozwolone na odcinku (śruby, obejmy, trytytki, taśma...).</summary>
        public bool CycleFastener(int direction)
        {
            if (!HasPlacement) return false;
            var kinds = new List<FastenerKind>(Zone.AllowedFasteners());
            if (kinds.Count == 0) return false;
            var p = Placement;
            int i = kinds.IndexOf(p.Fastener);
            p.Fastener = kinds[((i < 0 ? 0 : i + (direction >= 0 ? 1 : -1)) + kinds.Count) % kinds.Count];
            return Place(p);
        }

        public bool SetFastener(FastenerKind kind)
        {
            if (!HasPlacement) return false;
            var p = Placement;
            p.Fastener = kind;
            return Place(p);
        }

        private bool Place(RailPlacement p)
        {
            var point = Point;
            var before = DeviceAssembly.Placement(point.Parent, point.Slot.Id);
            if (!Assembly.SetPlacement(point.Parent, point.Slot.Id, p, out string reason)) { Message = reason; return false; }
            var after = DeviceAssembly.Placement(point.Parent, point.Slot.Id);
            if (!after.Equals(before)) Changed = true;
            _originalPlacement = after;
            _hadPlacement = true;
            Message = after.ToString();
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
