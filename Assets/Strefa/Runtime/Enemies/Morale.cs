using System;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Stan morale żołnierza z jednej liczby (progi w <see cref="MoraleSettings"/>). Kolejność = coraz gorzej.</summary>
    public enum MoraleState
    {
        /// <summary>Walczy normalnie.</summary>
        Steady = 0,
        /// <summary>Ostrożny: woli osłonę, mniej się wystawia.</summary>
        Shaken = 1,
        /// <summary>Chce się wycofać (oddział: plan odwrotu).</summary>
        Retreat = 2,
        /// <summary>Złamany: ucieka albo się poddaje (na stałe).</summary>
        Broken = 3,
    }

    /// <summary>Co robi złamany żołnierz.</summary>
    public enum BreakKind
    {
        None = 0,
        Flee = 1,
        Surrender = 2,
    }

    /// <summary>
    /// Morale jako dane doktryny: start, progi zachowań i siła zdarzeń. Gracz nie widzi liczby, tylko zachowanie i okrzyki.
    /// </summary>
    [Serializable]
    public sealed class MoraleSettings
    {
        [Header("Start i progi")]
        [Range(0f, 1f)] public float Start = 0.7f;
        [Tooltip("Poniżej: ostrożny (woli osłonę, mniej się wystawia).")]
        [Range(0f, 1f)] public float ShakenBelow = 0.55f;
        [Tooltip("Poniżej: chce się wycofać (fakt oddziału WantsRetreat).")]
        [Range(0f, 1f)] public float RetreatBelow = 0.4f;
        [Tooltip("Poniżej: złamany (ucieczka albo poddanie, na stałe).")]
        [Range(0f, 1f)] public float BreakBelow = 0.25f;
        [Tooltip("Powrót do lepszego stanu dopiero tyle ponad progiem.")]
        [Min(0f)] public float Hysteresis = 0.05f;

        [Header("Zdarzenia (spadek)")]
        [Tooltip("Kolega padł (zabity albo ranny na ziemi) bliżej niż NearDistance.")]
        public float SquadmateDownNear = 0.12f;
        [Tooltip("Kolega padł dalej.")]
        public float SquadmateDownFar = 0.06f;
        [Min(0f)] public float NearDistance = 12f;
        [Tooltip("Dodatkowo, gdy padł dowódca.")]
        public float CommanderDown = 0.15f;
        [Tooltip("Kolega uciekł albo się poddał.")]
        public float SquadmateBroke = 0.05f;
        [Tooltip("Własna rana: przyrost ciężkości (0–1) × tyle.")]
        public float WoundScale = 0.3f;
        [Tooltip("Pod ostrzałem (kule obok): spadek na sekundę.")]
        public float SuppressionPerSecond = 0.015f;
        [Tooltip("Bilans strat w walce (wrogowie − swoi, ±2): zmiana na sekundę na jedną stratę różnicy.")]
        public float BalancePerSecond = 0.004f;

        [Header("Zdarzenia (wzrost)")]
        [Tooltip("Wróg padł.")]
        public float EnemyDown = 0.05f;
        [Tooltip("Spokój (bez ostrzału i bez złych wieści przez CalmSeconds): powrót do startu na sekundę.")]
        public float RecoveryPerSecond = 0.01f;
        [Min(0f)] public float CalmSeconds = 10f;

        [Header("Złamanie: ucieczka czy poddanie")]
        [Range(0f, 1f)] public float SurrenderBase = 0.1f;
        [Tooltip("Dodatek, gdy ranny (ciężkość ≥ WoundedFrom).")]
        public float SurrenderWounded = 0.3f;
        [Tooltip("Dodatek, gdy sam (nikt zdolny do walki bliżej niż AloneDistance).")]
        public float SurrenderAlone = 0.2f;
        [Tooltip("Dodatek, gdy przyparty (wróg bliżej niż CorneredDistance).")]
        public float SurrenderCornered = 0.3f;
        [Range(0f, 1f)] public float WoundedFrom = 0.3f;
        [Min(0f)] public float AloneDistance = 15f;
        [Min(0f)] public float CorneredDistance = 10f;
    }

    /// <summary>
    /// Morale jednego żołnierza (czysty C#): jedna ukryta liczba 0–1, zdarzenia ją przesuwają, spokój powoli odbudowuje.
    /// Stan z progów z histerezą; złamanie jest na stałe (o rodzaju decyduje mózg oddziału, <see cref="MoraleRules.ChooseBreak"/>).
    /// </summary>
    public sealed class MoraleModel
    {
        public readonly MoraleSettings Settings;

        public MoraleModel(MoraleSettings settings)
        {
            Settings = settings ?? new MoraleSettings();
            Value = Mathf.Clamp01(Settings.Start);
            State = MoraleRules.StateFor(Value, MoraleState.Steady, Settings);
        }

        public float Value { get; private set; }
        public MoraleState State { get; private set; }
        public BreakKind Break { get; private set; }
        /// <summary>Ostatnia zła wiadomość (spokój liczy się od niej).</summary>
        public float LastShock { get; private set; } = float.NegativeInfinity;
        /// <summary>Kiedy się złamał (-1: nie).</summary>
        public float BrokeAt { get; private set; } = -1f;
        public bool Broken => State == MoraleState.Broken;

        /// <summary>Zdarzenie: zmiana o <paramref name="delta"/> (ujemna = zła wiadomość). Złamanego nic już nie zmienia.</summary>
        public void Shift(float delta, float now)
        {
            if (Broken || Mathf.Abs(delta) < 1e-6f) return;
            Value = Mathf.Clamp01(Value + delta);
            if (delta < 0f) LastShock = now;
            Refresh(now);
        }

        /// <summary>Upływ czasu: ostrzał i bilans strat zmieniają liczbę, w spokoju wraca do startu.</summary>
        /// <param name="lossBalance">Straty wroga − własne (tylko w walce; ±2).</param>
        public void Tick(float dt, float now, bool underFire, float lossBalance)
        {
            if (Broken || dt <= 0f) return;
            var s = Settings;
            float change = Mathf.Clamp(lossBalance, -2f, 2f) * s.BalancePerSecond;
            if (underFire) { change -= s.SuppressionPerSecond; LastShock = now; }
            // Przewaga dodaje otuchy, ale najwyżej trochę ponad start.
            float next = Value + change * dt;
            Value = Mathf.Clamp01(change > 0f ? Mathf.Min(next, Mathf.Max(Value, s.Start + 0.2f)) : next);
            if (!underFire && now - LastShock >= s.CalmSeconds && Value < s.Start)
                Value = Mathf.Min(s.Start, Value + s.RecoveryPerSecond * dt);
            Refresh(now);
        }

        /// <summary>
        /// Przywraca liczbę zapisaną poza bańką (żeton oddziału) bez złej wiadomości; stan z progów od nowa. Złamanego nic nie zmienia.
        /// </summary>
        public void Restore(float value, float now)
        {
            if (Broken) return;
            Value = Mathf.Clamp01(value);
            State = MoraleState.Steady;
            Refresh(now);
        }

        /// <summary>Rodzaj złamania (raz, przy złamaniu).</summary>
        public void SetBreak(BreakKind kind)
        {
            if (!Broken || Break != BreakKind.None || kind == BreakKind.None) return;
            Break = kind;
        }

        private void Refresh(float now)
        {
            var next = MoraleRules.StateFor(Value, State, Settings);
            if (next == MoraleState.Broken && State != MoraleState.Broken) BrokeAt = now;
            State = next;
        }

        public static string DisplayName(MoraleState state, BreakKind kind) => state switch
        {
            MoraleState.Shaken => "ostrożny",
            MoraleState.Retreat => "chce się wycofać",
            MoraleState.Broken => kind == BreakKind.Surrender ? "poddał się" : kind == BreakKind.Flee ? "ucieka" : "złamany",
            _ => "walczy",
        };
    }

    /// <summary>Reguły morale (czysty C#): stan z progów i wybór ucieczki albo poddania.</summary>
    public static class MoraleRules
    {
        /// <summary>Stan dla liczby <paramref name="value"/>: w dół od razu, w górę dopiero <see cref="MoraleSettings.Hysteresis"/> ponad progiem.</summary>
        public static MoraleState StateFor(float value, MoraleState current, MoraleSettings s)
        {
            if (current == MoraleState.Broken) return MoraleState.Broken;
            MoraleState raw = value < s.BreakBelow ? MoraleState.Broken
                : value < s.RetreatBelow ? MoraleState.Retreat
                : value < s.ShakenBelow ? MoraleState.Shaken
                : MoraleState.Steady;
            if (raw >= current) return raw;
            // Poprawa: każdy próg w górę z histerezą.
            var state = current;
            while (state > raw)
            {
                float threshold = state == MoraleState.Retreat ? s.RetreatBelow : state == MoraleState.Shaken ? s.ShakenBelow : s.BreakBelow;
                if (value < threshold + s.Hysteresis) break;
                state--;
            }
            return state;
        }

        /// <summary>Szansa poddania (reszta: ucieczka): wyżej, gdy ranny, sam i przyparty.</summary>
        public static float SurrenderChance(MoraleSettings s, bool wounded, bool alone, bool cornered) =>
            Mathf.Clamp01(s.SurrenderBase + (wounded ? s.SurrenderWounded : 0f) + (alone ? s.SurrenderAlone : 0f) + (cornered ? s.SurrenderCornered : 0f));

        /// <summary>Ucieczka albo poddanie dla losu <paramref name="roll"/> (0–1).</summary>
        public static BreakKind ChooseBreak(MoraleSettings s, bool wounded, bool alone, bool cornered, float roll) =>
            roll < SurrenderChance(s, wounded, alone, cornered) ? BreakKind.Surrender : BreakKind.Flee;
    }
}
