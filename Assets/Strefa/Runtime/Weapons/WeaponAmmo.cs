using System;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Amunicja broni: naboje w magazynku i nabój w komorze. Bez zapasu w ładownicach (na razie bez limitu magazynków).</summary>
    [Serializable]
    public sealed class WeaponAmmo
    {
        [SerializeField] private int capacity = 30;
        [SerializeField] private int magazine = 30;
        [SerializeField] private bool magazineInserted = true;
        [SerializeField] private bool chambered = true;

        public WeaponAmmo() { }
        public WeaponAmmo(int capacity, int magazine, bool chambered, bool magazineInserted = true)
        {
            this.capacity = capacity; this.magazine = magazine; this.chambered = chambered; this.magazineInserted = magazineInserted;
        }

        public int Capacity => capacity;
        /// <summary>Naboje w magazynku (także wyjętym, póki jest w dłoni).</summary>
        public int Magazine => magazine;
        public bool MagazineInserted => magazineInserted;
        public bool Chambered => chambered;
        public int Total => (magazineInserted ? magazine : 0) + (chambered ? 1 : 0);

        /// <summary>Przeładowanie ma sens, gdy magazynek nie jest pełny albo komora pusta.</summary>
        public bool CanReload => !magazineInserted || magazine < capacity || !chambered;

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

        /// <summary>Dosłanie naboju z magazynka do pustej komory (cykl zamka po strzale). Zacięcie może je pominąć.</summary>
        public bool Feed()
        {
            if (chambered || !magazineInserted || magazine <= 0) return false;
            magazine--;
            chambered = true;
            return true;
        }

        /// <summary>Wyjęcie magazynka; zwraca liczbę naboi, które w nim zostały.</summary>
        public int RemoveMagazine()
        {
            magazineInserted = false;
            int left = magazine;
            magazine = 0;
            return left;
        }

        public void InsertMagazine(int rounds)
        {
            magazine = Mathf.Clamp(rounds, 0, capacity);
            magazineInserted = true;
        }

        /// <summary>Zwolnienie zamka: dosyła nabój, jeśli komora pusta, a magazynek ma naboje.</summary>
        public void ReleaseBolt() => Feed();

        public void Configure(int newCapacity)
        {
            capacity = Mathf.Max(1, newCapacity);
            magazine = Mathf.Min(magazine, capacity);
        }

        public override string ToString() => magazineInserted ? $"{magazine}+{(chambered ? 1 : 0)}" : $"brak magazynka +{(chambered ? 1 : 0)}";
    }
}
