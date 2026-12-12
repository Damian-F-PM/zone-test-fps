using System;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Czujność przeciwnika: spokój, podejrzenie, walka. Widać ją po pozycji broni (<see cref="AlertnessLogic.Stance"/>).</summary>
    public enum Alertness
    {
        Calm = 0,
        Suspicious = 1,
        Combat = 2,
    }

    public static class AlertnessLogic
    {
        /// <summary>Widoczna wskazówka dla gracza: spokojny trzyma broń nisko, podejrzliwy wysoko, w walce przed siebie.</summary>
        public static ReadyStance Stance(Alertness alertness) => alertness switch
        {
            Alertness.Calm => ReadyStance.LowReady,
            Alertness.Suspicious => ReadyStance.HighReady,
            _ => ReadyStance.Forward,
        };

        public static string DisplayName(Alertness alertness) => alertness switch
        {
            Alertness.Calm => "spokój",
            Alertness.Suspicious => "podejrzenie",
            _ => "walka",
        };
    }

    /// <summary>Linia wzroku (w komponencie raycast, w testach atrapa): true, gdy nic nie zasłania odcinka (albo pierwszy jest gracz).</summary>
    public interface ISightProbe
    {
        bool Clear(Vector3 from, Vector3 to);
    }

    /// <summary>Wzrok, słuch i pamięć przeciwnika jako dane (część profilu, <see cref="SoldierProfile"/>).</summary>
    [Serializable]
    public sealed class PerceptionSettings
    {
        [Tooltip("Zasięg wzroku na stojącego gracza (m).")]
        [Min(1f)] public float SightRange = 35f;
        [Tooltip("Pole widzenia (cały kąt w poziomie, °).")]
        [Range(10f, 360f)] public float FieldOfView = 120f;
        [Tooltip("Bliżej niż tyle (m) zauważa niezależnie od kierunku patrzenia.")]
        [Min(0f)] public float CloseRange = 2.5f;
        [Tooltip("Kucający albo leżący gracz: mnożnik zasięgu wzroku.")]
        [Range(0.1f, 1f)] public float LowStanceRangeScale = 0.55f;
        [Tooltip("Czas od pierwszego widzenia do walki z bliska (s).")]
        [Min(0.05f)] public float NoticeSecondsNear = 0.8f;
        [Tooltip("Czas od pierwszego widzenia do walki na granicy zasięgu (s).")]
        [Min(0.05f)] public float NoticeSecondsFar = 5f;
        [Tooltip("Gracz biegnie (prędkość powyżej FastSpeed): zauważa szybciej tyle razy.")]
        [Min(1f)] public float FastNoticeScale = 1.8f;
        [Min(0f)] public float FastSpeed = 2.5f;
        [Tooltip("Próg podejrzenia (świadomość 0–1).")]
        [Range(0.01f, 0.99f)] public float SuspiciousAt = 0.3f;
        [Tooltip("Walka trwa, dopóki świadomość nie spadnie poniżej tego progu.")]
        [Range(0.01f, 0.99f)] public float CombatHoldAt = 0.6f;
        [Tooltip("Po ostatnim kontakcie walka trwa co najmniej tyle (s), potem świadomość opada.")]
        [Min(0f)] public float CombatMemorySeconds = 15f;
        [Tooltip("Spadek świadomości od 1 do 0 bez kontaktu (s).")]
        [Min(0.1f)] public float CalmDownSeconds = 30f;
        [Tooltip("Hałas przy samym słuchaczu dodaje tyle świadomości (słabnie z odległością do zera na granicy zasięgu hałasu).")]
        [Min(0f)] public float HearingAwareness = 0.45f;
        [Tooltip("Niepewność zakładanej pozycji tuż po zobaczeniu (m).")]
        [Min(0f)] public float UncertaintyBase = 0.5f;
        [Tooltip("Niepewność po usłyszeniu (m, rośnie z odległością od hałasu).")]
        [Min(0f)] public float HeardUncertainty = 3f;
        [Tooltip("Przyrost niepewności z czasem od ostatniego kontaktu (m/s).")]
        [Min(0f)] public float UncertaintyGrowth = 1.2f;
        [Min(0f)] public float UncertaintyMax = 12f;
        [Tooltip("Po tylu sekundach bez kontaktu zapomina, gdzie był gracz.")]
        [Min(1f)] public float ForgetSeconds = 60f;
    }

    /// <summary>Co przeciwnik ma w zasięgu wzroku w tej chwili (pozycje świata).</summary>
    public struct SightInput
    {
        public Vector3 Eye;
        public Vector3 Forward;
        /// <summary>Punkty na graczu do sprawdzenia linii wzroku: głowa (barki) i środek postaci.</summary>
        public Vector3 PlayerHead;
        public Vector3 PlayerCenter;
        /// <summary>Stopy gracza: to zapamiętuje jako zakładaną pozycję.</summary>
        public Vector3 PlayerFeet;
        public bool PlayerLow;
        public float PlayerSpeed;
    }

    /// <summary>
    /// Percepcja przeciwnika (czysty C#): wzrok (dystans, stożek, linia wzroku przez <see cref="ISightProbe"/>), słuch (hałas z
    /// promieniem, jak w <c>NoiseBus</c>), świadomość 0–1 i czujność z niej, wiedza: zakładana pozycja gracza z promieniem
    /// niepewności rosnącym z czasem od ostatniego kontaktu.
    /// </summary>
    public sealed class PerceptionModel
    {
        public readonly PerceptionSettings Settings;

        public PerceptionModel(PerceptionSettings settings) => Settings = settings ?? new PerceptionSettings();

        public float Awareness { get; private set; }
        public Alertness Alertness { get; private set; } = Alertness.Calm;
        /// <summary>Widzi gracza w tej chwili (niezależnie od tego, czy już go rozpoznał).</summary>
        public bool SeesPlayer { get; private set; }
        /// <summary>Ma zakładaną pozycję gracza (zobaczył albo usłyszał, potem z czasem zapomina).</summary>
        public bool HasContact { get; private set; }
        public Vector3 AssumedPosition { get; private set; }
        public float LastContactTime { get; private set; } = float.NegativeInfinity;
        /// <summary>Mnożnik tempa zauważania (czujność z doktryny oddziału; 1 bez oddziału).</summary>
        public float NoticeScale = 1f;
        private float _uncertaintyAtContact;

        /// <summary>Niepewność w chwili ostatniego kontaktu (bez przyrostu z czasem).</summary>
        public float ContactUncertainty => _uncertaintyAtContact;

        /// <summary>Promień niepewności zakładanej pozycji (m): rośnie z czasem od ostatniego kontaktu.</summary>
        public float Uncertainty(float now) => HasContact
            ? Mathf.Min(Settings.UncertaintyMax, _uncertaintyAtContact + Settings.UncertaintyGrowth * Mathf.Max(0f, now - LastContactTime))
            : 0f;

        /// <summary>Zasięg wzroku na gracza w danej postawie.</summary>
        public float SightRange(bool playerLow) => Settings.SightRange * (playerLow ? Settings.LowStanceRangeScale : 1f);

        /// <summary>Tani filtr (dystans, stożek w poziomie), potem linia wzroku do głowy albo środka gracza.</summary>
        public bool CanSee(in SightInput input, ISightProbe probe)
        {
            Vector3 to = input.PlayerCenter - input.Eye;
            float distance = to.magnitude;
            if (distance > SightRange(input.PlayerLow)) return false;
            if (distance > Settings.CloseRange)
            {
                var flatTo = new Vector3(to.x, 0f, to.z);
                var flatForward = new Vector3(input.Forward.x, 0f, input.Forward.z);
                if (flatTo.sqrMagnitude > 1e-6f && flatForward.sqrMagnitude > 1e-6f
                    && Vector3.Angle(flatForward, flatTo) > Settings.FieldOfView * 0.5f) return false;
            }
            return probe == null || probe.Clear(input.Eye, input.PlayerHead) || probe.Clear(input.Eye, input.PlayerCenter);
        }

        /// <summary>Krok percepcji (wołany kilka razy na sekundę): wzrok, narastanie i opadanie świadomości, czujność.</summary>
        public void Tick(in SightInput input, ISightProbe probe, float now, float dt)
        {
            SeesPlayer = CanSee(input, probe);
            if (SeesPlayer)
            {
                float range = SightRange(input.PlayerLow);
                float distance = Vector3.Distance(input.Eye, input.PlayerCenter);
                float seconds = Mathf.Lerp(Settings.NoticeSecondsNear, Settings.NoticeSecondsFar, Mathf.Clamp01(distance / Mathf.Max(0.01f, range)));
                float rate = (input.PlayerSpeed > Settings.FastSpeed ? Settings.FastNoticeScale : 1f) * NoticeScale / seconds;
                Awareness = Alertness == Alertness.Combat ? 1f : Mathf.Min(1f, Awareness + rate * dt);
                if (Awareness >= Settings.SuspiciousAt) Contact(input.PlayerFeet, Settings.UncertaintyBase, now);
            }
            else if (Alertness != Alertness.Combat || now - LastContactTime > Settings.CombatMemorySeconds)
            {
                Awareness = Mathf.Max(0f, Awareness - dt / Settings.CalmDownSeconds);
            }
            if (HasContact && now - LastContactTime > Settings.ForgetSeconds) HasContact = false;
            UpdateAlertness();
        }

        /// <summary>
        /// Hałas w <paramref name="position"/> słyszalny do <paramref name="radius"/> m. <paramref name="alarm"/> mnoży przyrost
        /// świadomości (strzał niepokoi bardziej niż kroki). Zwraca true, gdy usłyszał.
        /// </summary>
        public bool Hear(Vector3 listener, Vector3 position, float radius, float now, float alarm = 1f)
        {
            if (radius <= 0f) return false;
            float distance = Vector3.Distance(listener, position);
            if (distance > radius) return false;
            float closeness = 1f - distance / radius;
            Awareness = Mathf.Min(1f, Awareness + Settings.HearingAwareness * alarm * closeness);
            // Słuch nie poprawia tego, co właśnie widzi.
            if (!SeesPlayer && Awareness >= Settings.SuspiciousAt)
                Contact(position, Settings.HeardUncertainty * (0.5f + distance / radius), now);
            UpdateAlertness();
            return true;
        }

        /// <summary>Trafiony albo zaalarmowany: od razu walka, gracz zakładany w <paramref name="position"/>.</summary>
        public void Alert(Vector3 position, float uncertainty, float now)
        {
            Awareness = 1f;
            if (!SeesPlayer) Contact(position, uncertainty, now);
            UpdateAlertness();
        }

        /// <summary>
        /// Wiedza od oddziału: wróg widziany w <paramref name="position"/> o czasie <paramref name="seenAt"/>. Nadpisuje własną
        /// wiedzę tylko, gdy jest nowsza; czujność co najmniej podejrzenie (walka, gdy oddział walczy). Nie zmienia tego, co sam widzi.
        /// </summary>
        public void Inform(Vector3 position, float uncertainty, float seenAt, bool combat)
        {
            if (SeesPlayer) return;
            if (!HasContact || seenAt > LastContactTime) Contact(position, uncertainty, seenAt);
            float floor = combat ? 1f : Settings.SuspiciousAt;
            if (Awareness < floor) Awareness = floor;
            UpdateAlertness();
        }

        private void Contact(Vector3 position, float uncertainty, float now)
        {
            HasContact = true;
            AssumedPosition = position;
            LastContactTime = now;
            _uncertaintyAtContact = uncertainty;
        }

        private void UpdateAlertness()
        {
            if (Awareness >= 1f) Alertness = Alertness.Combat;
            else if (Alertness == Alertness.Combat && Awareness >= Settings.CombatHoldAt) Alertness = Alertness.Combat;
            else if (Awareness >= Settings.SuspiciousAt) Alertness = Alertness.Suspicious;
            else Alertness = Alertness.Calm;
        }
    }

    /// <summary>
    /// Myślenie co <see cref="Interval"/> s z przesunięciem fazy na przeciwnika (żeby nie liczyli wszyscy w jednej klatce).
    /// </summary>
    public sealed class StaggeredTimer
    {
        public readonly float Interval;
        private float _next, _last;

        /// <summary>Czas od poprzedniego myślenia (s), ustawiany przez <see cref="Due"/>.</summary>
        public float Elapsed { get; private set; }

        public StaggeredTimer(float interval, float offset)
        {
            Interval = Mathf.Max(0.01f, interval);
            _next = offset;
            _last = offset - Interval;
        }

        /// <summary>Przesunięcie fazy dla przeciwnika <paramref name="index"/> z <paramref name="slots"/> miejsc w jednym interwale.</summary>
        public static float Offset(int index, int slots, float interval)
        {
            slots = Mathf.Max(1, slots);
            int slot = ((index % slots) + slots) % slots;
            return interval * slot / slots;
        }

        public bool Due(float now)
        {
            if (now < _next) return false;
            Elapsed = Mathf.Clamp(now - _last, 0f, Interval * 4f);
            _last = now;
            _next += Interval;
            if (_next <= now) _next = now + Interval;
            return true;
        }
    }
}
