using System;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Amunicja broni: naboje w magazynku i nabój w komorze. Magazynek może być osobnym przedmiotem (<see cref="IMagazine"/>):
    /// wtedy jego naboje są jedynym źródłem prawdy, a dosłanie zmniejsza je wprost w przedmiocie.
    /// </summary>
    [Serializable]
    public sealed class WeaponAmmo
    {
        [SerializeField] private int capacity = 30;
        [SerializeField] private int magazine = 30;
        [SerializeField] private bool magazineInserted = true;
        [SerializeField] private bool chambered = true;
        [Tooltip("Kaliber (tag amunicji bez rodzaju pocisku, np. Ammo.545x39); pusty = dowolny.")]
        [SerializeField] private string caliber = "";
        [NonSerialized] private IMagazine _inserted;

        public WeaponAmmo() { }
        public WeaponAmmo(int capacity, int magazine, bool chambered, bool magazineInserted = true)
        {
            this.capacity = capacity; this.magazine = magazine; this.chambered = chambered; this.magazineInserted = magazineInserted;
        }

        public int Capacity => capacity;
        public string Caliber => caliber ?? "";
        /// <summary>Naboje w magazynku (także wyjętym, póki jest w dłoni).</summary>
        public int Magazine => _inserted != null && magazineInserted ? _inserted.Rounds : magazine;
        /// <summary>Wpięty magazynek-przedmiot; null bez magazynka albo przy magazynku bez przedmiotu.</summary>
        public IMagazine InsertedMagazine => magazineInserted ? _inserted : null;
        public bool MagazineInserted => magazineInserted;
        public bool Chambered => chambered;
        public int Total => (magazineInserted ? Magazine : 0) + (chambered ? 1 : 0);

        /// <summary>Przeładowanie ma sens, gdy magazynek nie jest pełny albo komora pusta.</summary>
        public bool CanReload => !magazineInserted || Magazine < capacity || !chambered;

        /// <summary>Strzał: zużywa nabój z komory i dosyła kolejny z magazynka. False = suchy trzask.</summary>
        public bool TryFire()
        {
            if (!FireChambered()) return false;
            Feed();
            return true;
        }

        /// <summary>Odpalenie naboju z komory (bez dosłania). False = komora pusta.</summary>
        public bool FireChambered()
        {
            if (!chambered) return false;
            chambered = false;
            return true;
        }

        /// <summary>Przeładowanie zamka ręką: nabój z komory wylatuje (np. niewypał), kolejny wchodzi z magazynka.</summary>
        public void RackBolt()
        {
            chambered = false;
            Feed();
        }

        /// <summary>Dosłanie naboju z magazynka do pustej komory (cykl zamka po strzale). Zacięcie może je pominąć.</summary>
        public bool Feed()
        {
            if (chambered || !magazineInserted || Magazine <= 0) return false;
            if (_inserted != null) _inserted.Rounds--;
            else magazine--;
            chambered = true;
            return true;
        }

        /// <summary>Wyjęcie magazynka; zwraca liczbę naboi, które w nim zostały.</summary>
        public int RemoveMagazine()
        {
            int left = Magazine;
            magazineInserted = false;
            _inserted = null;
            magazine = 0;
            return left;
        }

        public void InsertMagazine(int rounds)
        {
            _inserted = null;
            magazine = Mathf.Clamp(rounds, 0, capacity);
            magazineInserted = true;
        }

        /// <summary>Wpina magazynek-przedmiot; naboje liczy odtąd przedmiot.</summary>
        public void InsertMagazine(IMagazine item)
        {
            if (item == null) return;
            _inserted = item;
            magazine = Mathf.Clamp(item.Rounds, 0, capacity);
            magazineInserted = true;
        }

        /// <summary>Zwolnienie zamka: dosyła nabój, jeśli komora pusta, a magazynek ma naboje.</summary>
        public void ReleaseBolt() => Feed();

        /// <param name="newCaliber">Null = bez zmiany.</param>
        public void Configure(int newCapacity, string newCaliber = null)
        {
            capacity = Mathf.Max(1, newCapacity);
            magazine = Mathf.Min(magazine, capacity);
            if (newCaliber != null) caliber = newCaliber;
        }

        /// <summary>Inna broń: nowy pełny magazynek (bez przedmiotu) i nabój w komorze. Wpięty przedmiot przestaje być w broni.</summary>
        public void Rearm(int newCapacity, string newCaliber)
        {
            capacity = Mathf.Max(1, newCapacity);
            caliber = newCaliber ?? "";
            _inserted = null;
            magazine = capacity;
            magazineInserted = true;
            chambered = true;
        }

        public override string ToString() => magazineInserted ? $"{Magazine}+{(chambered ? 1 : 0)}" : $"brak magazynka +{(chambered ? 1 : 0)}";
    }
}
