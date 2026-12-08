using System.Collections.Generic;

namespace Strefa.Weapons
{
    /// <summary>Tryb ognia: pojedynczy (strzał na naciśnięcie), seria (kilka strzałów na naciśnięcie), ciągły (póki trzymasz).</summary>
    public enum FireMode
    {
        Semi = 0,
        Burst = 1,
        Auto = 2,
    }

    /// <summary>
    /// Przełącznik rodzaju ognia jednej broni (X): tryby w kolejności jak na przełączniku, bieżąca pozycja.
    /// Pozycja zostaje przy broni, więc po zmianie broni i powrocie przełącznik stoi tam, gdzie był.
    /// </summary>
    public sealed class FireSelector
    {
        private readonly List<FireMode> _modes = new List<FireMode> { FireMode.Semi };

        public IReadOnlyList<FireMode> Modes => _modes;
        public int Index { get; private set; }
        public FireMode Current => _modes[Index];
        /// <summary>Strzały w serii (tylko tryb Burst).</summary>
        public int BurstLength { get; private set; } = 3;
        public bool CanSwitch => _modes.Count > 1;

        /// <summary>Ustawia tryby (puste = tylko pojedynczy). Bieżący tryb zostaje, jeśli nadal jest dostępny.</summary>
        public void SetModes(IReadOnlyList<FireMode> modes, int burstLength = 3)
        {
            var keep = _modes.Count > 0 ? Current : FireMode.Semi;
            _modes.Clear();
            if (modes != null)
                foreach (var m in modes)
                    if (!_modes.Contains(m)) _modes.Add(m);
            if (_modes.Count == 0) _modes.Add(FireMode.Semi);
            int i = _modes.IndexOf(keep);
            Index = i >= 0 ? i : 0;
            BurstLength = burstLength > 1 ? burstLength : 3;
        }

        /// <summary>Następna pozycja przełącznika (po ostatniej wraca na pierwszą). Fałsz, gdy broń ma jeden tryb.</summary>
        public bool Cycle()
        {
            if (!CanSwitch) return false;
            Index = (Index + 1) % _modes.Count;
            return true;
        }

        public string CurrentName => DisplayName(Current, BurstLength);

        public static string DisplayName(FireMode mode, int burstLength = 3) => mode switch
        {
            FireMode.Auto => "ciągły",
            FireMode.Burst => $"seria {burstLength}",
            _ => "pojedynczy",
        };
    }

    /// <summary>
    /// Spust: z naciśnięć i trzymania LPM robi chęć strzału zgodnie z trybem. Odstęp strzałów pilnuje strzelec;
    /// chęć czeka, aż strzał wyjdzie (<see cref="OnShot"/>) albo zostanie przerwana (<see cref="Interrupt"/>, np. pusta komora).
    /// Po przerwaniu i po pojedynczym strzale trzeba puścić spust.
    /// </summary>
    public sealed class TriggerLogic
    {
        private bool _queued;
        private int _burstLeft;
        private bool _needsRelease;
        private FireMode _mode;

        /// <summary>Strzał czeka na wyjście.</summary>
        public bool Wants { get; private set; }

        public void Tick(FireMode mode, int burstLength, bool pressed, bool held)
        {
            if (mode != _mode) { _mode = mode; _queued = false; _burstLeft = 0; }
            if (pressed || !held) _needsRelease = false;

            switch (mode)
            {
                case FireMode.Semi:
                    if (pressed) _queued = true;
                    Wants = _queued;
                    break;
                case FireMode.Burst:
                    if (pressed && _burstLeft == 0) _burstLeft = burstLength > 1 ? burstLength : 3; // seria idzie do końca, nawet po puszczeniu
                    Wants = _burstLeft > 0;
                    break;
                default:
                    Wants = held && !_needsRelease;
                    break;
            }
        }

        /// <summary>Strzał wyszedł.</summary>
        public void OnShot()
        {
            switch (_mode)
            {
                case FireMode.Semi: _queued = false; break;
                case FireMode.Burst: if (_burstLeft > 0) _burstLeft--; break;
            }
            Wants = _mode == FireMode.Auto ? !_needsRelease : _mode == FireMode.Burst ? _burstLeft > 0 : _queued;
        }

        /// <summary>Strzał nie może wyjść (pusta komora, zacięcie, broń nie przed siebie): koniec serii, trzeba puścić spust.</summary>
        public void Interrupt()
        {
            _queued = false;
            _burstLeft = 0;
            _needsRelease = true;
            Wants = false;
        }
    }
}
