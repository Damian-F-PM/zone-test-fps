using System;
using System.Collections.Generic;

namespace Strefa.Vitals
{
    /// <summary>
    /// Statusy i modyfikatory bez MonoBehaviour (testowalne w EditMode). Kolejność kroku:
    /// efekty czasowe → statusy po kolei (każdy widzi kanały policzone przed nim) → kanały gotowe dla broni.
    /// </summary>
    public sealed class VitalsModel
    {
        private readonly List<PlayerStatus> _statuses;
        private readonly List<StatModifier> _modifiers = new List<StatModifier>();
        private readonly StatTotals _totals = new StatTotals();

        public VitalsModel(List<PlayerStatus> statuses = null) { _statuses = statuses ?? new List<PlayerStatus>(); }

        public IReadOnlyList<PlayerStatus> Statuses => _statuses;
        public IReadOnlyList<StatModifier> Modifiers => _modifiers;
        public StatTotals Totals => _totals;
        /// <summary>Mnożnik czasu narastania i opadania zmęczenia (do testów i strojenia).</summary>
        public float FatigueTimeScale = 1f;

        public float Get(StatChannel channel) => _totals.Get(channel);

        public T Get<T>() where T : PlayerStatus
        {
            foreach (var s in _statuses) if (s is T t) return t;
            return null;
        }

        public void AddStatus(PlayerStatus status)
        {
            if (status != null && !_statuses.Contains(status)) _statuses.Add(status);
        }

        public bool RemoveStatus(PlayerStatus status) => _statuses.Remove(status);

        /// <summary>Dokłada wkład do kanału; <paramref name="duration"/> w sekundach, nieskończoność = do <see cref="RemoveSource"/>.</summary>
        public StatModifier AddModifier(object source, StatChannel channel, float value, float duration = float.PositiveInfinity)
        {
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            var m = new StatModifier { Source = source, Channel = channel, Value = value, Remaining = duration };
            _modifiers.Add(m);
            return m;
        }

        /// <summary>Zdejmuje wszystkie wkłady danego źródła. Zwraca ich liczbę.</summary>
        public int RemoveSource(object source) => _modifiers.RemoveAll(m => Equals(m.Source, source));

        public void Tick(in ExertionContext context, float dt)
        {
            for (int i = _modifiers.Count - 1; i >= 0; i--)
            {
                _modifiers[i].Remaining -= dt;
                if (_modifiers[i].Remaining <= 0f) _modifiers.RemoveAt(i);
            }

            _totals.Clear();
            foreach (var m in _modifiers) _totals.Add(m.Channel, m.Value);
            // Kopia: status może w kroku dodać lub usunąć inny status.
            foreach (var s in _statuses.ToArray())
            {
                if (s == null) continue;
                s.Tick(this, context, dt);
                s.Contribute(_totals);
            }
        }
    }
}
