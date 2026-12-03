using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>
    /// Pozycja pierścienia: napis (pokazywany pod wybraną pozycją), ikona, czy da się ją zatwierdzić, waga (ile obwodu zajmuje,
    /// np. kratki przedmiotu w kieszeni) i opcjonalny egzemplarz przedmiotu (model 3D zamiast ikony, gdy przedmiot go ma).
    /// </summary>
    public readonly struct RadialEntry
    {
        public readonly string Label;
        public readonly RadialIcon Icon;
        public readonly bool Enabled;
        public readonly float Weight;
        public readonly ItemInstance Item;
        public RadialEntry(string label, RadialIcon icon, bool enabled = true, float weight = 1f, ItemInstance item = null)
        {
            Label = label; Icon = icon; Enabled = enabled; Weight = Mathf.Max(0.01f, weight); Item = item;
        }
    }

    /// <summary>
    /// Pierścień wyboru bez MonoBehaviour. Pozycje leżą po obwodzie w kolejności zgodnej z ruchem wskazówek; każda zajmuje łuk
    /// proporcjonalny do wagi, wolne miejsce (<see cref="FreeWeight"/>) to pusty łuk za ostatnią pozycją. Kąt 0 = przód pierścienia
    /// (pozycja wybrana). Obrót skokowy o jedną pozycję trwa <see cref="StepTime"/> (wygładzony); wciśnięcia w trakcie obrotu
    /// czekają w kolejce (najwyżej <see cref="MaxQueued"/>), zatwierdzenie w trakcie obrotu wykona się po jego końcu.
    /// Im więcej rzeczy, tym dłużej się szuka – bez dodatkowych statystyk.
    /// </summary>
    public sealed class RingMenu
    {
        /// <summary>Czas obrotu o jedną pozycję (s); 0 = natychmiast.</summary>
        public float StepTime = 1f;
        /// <summary>Ile kroków może czekać w kolejce w trakcie obrotu.</summary>
        public int MaxQueued = 3;

        private readonly List<RadialEntry> _entries = new List<RadialEntry>();
        private readonly List<Vector2> _arcs = new List<Vector2>();
        private int _index, _pending;
        private float _from, _to, _t;
        private bool _turning, _confirmQueued;

        public IReadOnlyList<RadialEntry> Entries => _entries;
        public int Count => _entries.Count;
        /// <summary>Wolne miejsce (w tych samych jednostkach co wagi pozycji).</summary>
        public float FreeWeight { get; private set; }
        /// <summary>Łuki pozycji: x = początek, y = rozpiętość (stopnie, od przodu zgodnie z ruchem wskazówek, przy zerowym obrocie).</summary>
        public IReadOnlyList<Vector2> Arcs => _arcs;
        /// <summary>Obecny obrót pierścienia (stopnie): pod przodem leży punkt obwodu o tym kącie.</summary>
        public float Rotation { get; private set; }
        /// <summary>Pozycja wybrana po zakończeniu obecnego obrotu (bez kolejki).</summary>
        public int Selected => _index;
        public bool IsTurning => _turning;
        public int Queued => _pending;
        public bool ConfirmQueued => _confirmQueued;
        /// <summary>Postęp obecnego kroku 0..1 (1 bez obrotu).</summary>
        public float StepProgress => _turning && StepTime > 0f ? Mathf.Clamp01(_t / StepTime) : 1f;

        public RingMenu() { }
        public RingMenu(IEnumerable<RadialEntry> entries, float freeWeight = 0f) => SetEntries(entries, freeWeight);

        public void SetEntries(IEnumerable<RadialEntry> entries, float freeWeight = 0f)
        {
            _entries.Clear();
            if (entries != null) _entries.AddRange(entries);
            FreeWeight = Mathf.Max(0f, freeWeight);
            var weights = new List<float>();
            foreach (var e in _entries) weights.Add(e.Weight);
            _arcs.Clear();
            _arcs.AddRange(Layout(weights, FreeWeight));
            _index = 0; _pending = 0; _turning = false; _confirmQueued = false; _t = 0f;
            Rotation = 0f;
        }

        /// <summary>
        /// Łuki dla wag: rozpiętość = 360° · waga / (suma wag + wolne miejsce); pierwsza pozycja wyśrodkowana na przodzie,
        /// kolejne zgodnie z ruchem wskazówek, wolny łuk na końcu (przed pierwszą z lewej strony).
        /// </summary>
        public static List<Vector2> Layout(IReadOnlyList<float> weights, float free)
        {
            var result = new List<Vector2>();
            if (weights == null || weights.Count == 0) return result;
            float total = Mathf.Max(0f, free);
            foreach (var w in weights) total += Mathf.Max(0.01f, w);
            float start = -360f * Mathf.Max(0.01f, weights[0]) / total * 0.5f;
            foreach (var w in weights)
            {
                float sweep = 360f * Mathf.Max(0.01f, w) / total;
                result.Add(new Vector2(start, sweep));
                start += sweep;
            }
            return result;
        }

        /// <summary>Środek łuku pozycji (stopnie, przy zerowym obrocie).</summary>
        public float CenterOf(int index) => index >= 0 && index < _arcs.Count ? _arcs[index].x + _arcs[index].y * 0.5f : 0f;

        /// <summary>Kąt obrotu dla kroku z pozycji <paramref name="from"/> w kierunku <paramref name="dir"/> (+1 dalej, −1 wstecz); dodatni w przód.</summary>
        public float StepAngle(int from, int dir)
        {
            if (Count <= 1) return 0f;
            int to = Wrap(from + dir);
            float delta = Mathf.Repeat(CenterOf(to) - CenterOf(from), 360f);
            if (dir < 0) delta = delta > 0f ? delta - 360f : 0f;
            return delta;
        }

        /// <summary>Pozycja pod przodem przy obecnym obrocie (−1, gdy przód wypada na wolnym łuku).</summary>
        public int FrontIndex
        {
            get
            {
                for (int i = 0; i < _arcs.Count; i++)
                    if (Mathf.Repeat(Rotation - _arcs[i].x, 360f) < _arcs[i].y) return i;
                return -1;
            }
        }

        /// <summary>Krok w przód (+1) albo wstecz (−1). W trakcie obrotu trafia do kolejki. False, gdy nie ma dokąd.</summary>
        public bool Step(int dir)
        {
            if (Count <= 1 || dir == 0) return false;
            dir = dir > 0 ? 1 : -1;
            if (_turning)
            {
                int next = Mathf.Clamp(_pending + dir, -MaxQueued, MaxQueued);
                if (next == _pending) return false;
                _pending = next;
                return true;
            }
            Begin(dir);
            return true;
        }

        private void Begin(int dir)
        {
            float delta = StepAngle(_index, dir);
            _index = Wrap(_index + dir);
            _from = Rotation;
            _to = Rotation + delta;
            _t = 0f;
            _turning = true;
            if (StepTime <= 0f) Finish();
        }

        private void Finish()
        {
            _turning = false;
            Rotation = Mathf.Repeat(_to, 360f);
            if (Rotation > 180f) Rotation -= 360f;
        }

        /// <summary>
        /// Upływ czasu. Zwraca indeks zatwierdzony z kolejki (zatwierdzenie w trakcie obrotu, wykonane po jego końcu) albo −1.
        /// </summary>
        public int Tick(float dt)
        {
            if (_turning)
            {
                _t += Mathf.Max(0f, dt);
                float k = StepTime > 0f ? Mathf.Clamp01(_t / StepTime) : 1f;
                Rotation = Mathf.Lerp(_from, _to, k * k * (3f - 2f * k));
                if (k >= 1f) Finish();
            }
            while (!_turning && _pending != 0)
            {
                int dir = _pending > 0 ? 1 : -1;
                _pending -= dir;
                Begin(dir);
            }
            if (!_turning && _confirmQueued)
            {
                _confirmQueued = false;
                return CanConfirm ? _index : -1;
            }
            return -1;
        }

        public bool CanConfirm => _index >= 0 && _index < Count && _entries[_index].Enabled;

        /// <summary>Zatwierdzenie: indeks od razu (bez obrotu) albo −1 i zatwierdzenie czeka na koniec obrotu (wynik z <see cref="Tick"/>).</summary>
        public int Confirm()
        {
            if (_turning || _pending != 0) { _confirmQueued = true; return -1; }
            return CanConfirm ? _index : -1;
        }

        /// <summary>Ustawia od razu wybraną pozycję (bez animacji), np. przy ponownym otwarciu na poprzednim miejscu.</summary>
        public void Select(int index)
        {
            if (Count == 0) return;
            _index = Wrap(index);
            _pending = 0; _turning = false; _confirmQueued = false;
            Rotation = CenterOf(_index);
        }

        private int Wrap(int i) => Count == 0 ? 0 : ((i % Count) + Count) % Count;
    }
}
