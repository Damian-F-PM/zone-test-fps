using UnityEngine;

namespace Strefa.World
{
    /// <summary>Napędza <see cref="GameClock.Current"/> czasem klatki (jeden w scenie, na graczu).</summary>
    public sealed class GameTime : MonoBehaviour
    {
        [Tooltip("Godzina na starcie sceny.")]
        [Range(0f, 24f)] public float StartHour = 10f;
        [Tooltip("Ile sekund gry na sekundę rzeczywistą (10: godzina gry w 6 minut).")]
        [Min(0f)] public float Scale = 10f;

        private void Awake() => GameClock.Reset(new GameClock(StartHour, Scale));

        private void Update()
        {
            var clock = GameClock.Current;
            clock.Scale = Scale;
            clock.Advance(Time.deltaTime);
            Strefa.Debugging.DebugOverlay.SetLine("Czas gry", clock.ToString());
        }
    }
}
