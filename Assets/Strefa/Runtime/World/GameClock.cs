using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Czas gry (czysty C#): godzina doby 0–24, płynie <see cref="Scale"/> razy szybciej niż czas rzeczywisty.
    /// Jeden zegar na grę (<see cref="Current"/>), napędzany przez <see cref="GameTime"/> w scenie.
    /// </summary>
    public sealed class GameClock
    {
        public const float SecondsPerDay = 24f * 3600f;

        /// <summary>Sekunda doby (0 … 86400).</summary>
        public float SecondOfDay { get; private set; }
        /// <summary>Ile sekund gry na sekundę rzeczywistą.</summary>
        public float Scale = 10f;
        /// <summary>Liczba pełnych dób od startu.</summary>
        public int Day { get; private set; }

        public GameClock(float startHour = 10f, float scale = 10f)
        {
            Scale = scale;
            SetHour(startHour);
        }

        public float Hours => SecondOfDay / 3600f;
        public int Hour => Mathf.FloorToInt(Hours) % 24;
        public int Minute => Mathf.FloorToInt(SecondOfDay / 60f) % 60;

        public void SetHour(float hour) => SecondOfDay = Mathf.Repeat(hour * 3600f, SecondsPerDay);

        /// <summary>Przesuwa zegar o czas rzeczywisty <paramref name="realSeconds"/> (razy <see cref="Scale"/>).</summary>
        public void Advance(float realSeconds)
        {
            float s = SecondOfDay + Mathf.Max(0f, realSeconds) * Scale;
            while (s >= SecondsPerDay) { s -= SecondsPerDay; Day++; }
            SecondOfDay = s;
        }

        /// <summary>Przesuwa zegar o czas gry (sen, czynności w obozie), bez mnożnika.</summary>
        public void AdvanceGame(float gameSeconds)
        {
            float s = SecondOfDay + Mathf.Max(0f, gameSeconds);
            while (s >= SecondsPerDay) { s -= SecondsPerDay; Day++; }
            SecondOfDay = s;
        }

        /// <summary>Ustawia dzień i sekundę doby (wczytanie zapisu).</summary>
        public void Set(int day, float secondOfDay) { Day = Mathf.Max(0, day); SecondOfDay = Mathf.Repeat(secondOfDay, SecondsPerDay); }

        public override string ToString() => $"{Hour:00}:{Minute:00}";

        private static GameClock _current;
        /// <summary>Zegar gry (tworzony przy pierwszym użyciu, 10:00).</summary>
        public static GameClock Current => _current ??= new GameClock();
        public static void Reset(GameClock clock = null) => _current = clock;
    }
}
