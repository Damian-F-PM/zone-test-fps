using System;

namespace Strefa.Weapons
{
    /// <summary>
    /// PLACEHOLDER (etap 6). Typy zacięć. Na razie nic ich nie wywołuje; zob. docs/design/zaciecia-i-magazynki.md.
    /// </summary>
    public enum MalfunctionType
    {
        None = 0,
        /// <summary>Niewypał: iglica uderza, nabój nie odpala. Przed strzałem.</summary>
        FailureToFire,
        /// <summary>Niedostateczny ładunek, pocisk może utknąć w lufie. Przy strzale.</summary>
        Squib,
        /// <summary>Łuska nie wyleciała, zakleszczona w oknie wyrzutowym („kominek”). Po strzale.</summary>
        FailureToEject,
        /// <summary>Łuska nie wyciągnięta z komory. Po strzale.</summary>
        FailureToExtract,
        /// <summary>Kolejny nabój nie wszedł do komory. Po strzale.</summary>
        FailureToFeed,
        /// <summary>Dwa naboje naraz między magazynkiem a komorą. Po strzale.</summary>
        DoubleFeed,
    }

    /// <summary>Moment cyklu, w którym zacięcie się ujawnia.</summary>
    public enum MalfunctionStage { None, BeforeFire, AfterFire }

    /// <summary>PLACEHOLDER. Przyczyny awarii; później wpływają na prawdopodobieństwo i typ zacięcia.</summary>
    public enum MalfunctionCause
    {
        None = 0,
        Dirt,
        Lubrication,
        Magazine,
        Ammunition,
        Wear,
        Heat,
        /// <summary>Słabe trzymanie broni (np. strzał bez kolby w dołku).</summary>
        Handling,
    }

    public static class MalfunctionCatalog
    {
        public static MalfunctionStage StageOf(MalfunctionType type) => type switch
        {
            MalfunctionType.None => MalfunctionStage.None,
            MalfunctionType.FailureToFire => MalfunctionStage.BeforeFire,
            MalfunctionType.Squib => MalfunctionStage.BeforeFire,
            _ => MalfunctionStage.AfterFire,
        };

        public static string DisplayName(MalfunctionType type) => type switch
        {
            MalfunctionType.None => "brak",
            MalfunctionType.FailureToFire => "niewypał",
            MalfunctionType.Squib => "pocisk w lufie",
            MalfunctionType.FailureToEject => "łuska w oknie wyrzutowym",
            MalfunctionType.FailureToExtract => "łuska w komorze",
            MalfunctionType.FailureToFeed => "brak dosłania",
            MalfunctionType.DoubleFeed => "podwójne podanie",
            _ => type.ToString(),
        };

        public static string DisplayName(MalfunctionCause cause) => cause switch
        {
            MalfunctionCause.None => "—",
            MalfunctionCause.Dirt => "zabrudzenie",
            MalfunctionCause.Lubrication => "smarowanie",
            MalfunctionCause.Magazine => "magazynek",
            MalfunctionCause.Ammunition => "amunicja",
            MalfunctionCause.Wear => "zużycie",
            MalfunctionCause.Heat => "przegrzanie",
            MalfunctionCause.Handling => "chwyt",
            _ => cause.ToString(),
        };
    }

    /// <summary>
    /// Dane jednego strzału przekazywane słuchaczom (jedna instancja na broń, bez alokacji na strzał).
    /// Słuchacz BeforeFire może zablokować odpalenie, słuchacz Fired może zablokować dosłanie kolejnego naboju.
    /// </summary>
    public sealed class ShotEvent
    {
        public int ShotNumber { get; internal set; }
        public WeaponAmmo Ammo { get; internal set; }
        public MalfunctionStage Stage { get; internal set; }
        public MalfunctionType Malfunction { get; private set; }
        public MalfunctionCause Cause { get; private set; }
        public bool Blocked => Malfunction != MalfunctionType.None;

        /// <summary>Blokuje bieżący etap strzału zacięciem. Typ musi pasować do etapu.</summary>
        public void Block(MalfunctionType type, MalfunctionCause cause)
        {
            if (MalfunctionCatalog.StageOf(type) != Stage)
                throw new ArgumentException($"Zacięcie {type} nie występuje na etapie {Stage}.");
            Malfunction = type;
            Cause = cause;
        }

        internal void Reset(MalfunctionStage stage)
        {
            Stage = stage;
            Malfunction = MalfunctionType.None;
            Cause = MalfunctionCause.None;
        }
    }

    /// <summary>
    /// Odliczanie do następnej awarii: losowanie raz, gdy zmieniają się warunki, potem tylko odliczanie przy strzale.
    /// </summary>
    public sealed class MalfunctionSchedule
    {
        /// <summary>Który strzał od teraz ma awarię (1 = najbliższy); -1 = nigdy.</summary>
        public int RoundsUntilNext { get; private set; } = -1;

        public void Set(int rounds) => RoundsUntilNext = rounds < 1 ? -1 : rounds;

        /// <summary>Wywoływane przy każdym strzale. True = ten strzał ma awarię; potem odliczanie stoi do następnego Set.</summary>
        public bool Tick()
        {
            if (RoundsUntilNext < 0) return false;
            if (RoundsUntilNext == 1) { RoundsUntilNext = -1; return true; }
            RoundsUntilNext--;
            return false;
        }
    }
}
