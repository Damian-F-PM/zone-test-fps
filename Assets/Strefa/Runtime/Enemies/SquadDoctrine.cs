using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Plan oddziału. Kolejność = indeks w tablicach wyników; <see cref="Individual"/> nie ma wiersza (brak koordynacji).</summary>
    public enum SquadPlan
    {
        Patrol = 0,
        Investigate = 1,
        SuppressAndFlank = 2,
        Bound = 3,
        Hold = 4,
        /// <summary>Odwrót (morale): skokami (albo biegiem) do punktu odwrotu z dala od zagrożenia.</summary>
        Retreat = 5,
        /// <summary>Bez dowódcy albo przy znikomej koordynacji: każdy walczy sam.</summary>
        Individual = 6,
        /// <summary>
        /// Zadanie, nie plan całego oddziału: ktoś ciągnie rannego do osłony, reszta robi swoje. Wiersze z tym planem
        /// dają szansę (0–1) wysłania ratownika, losowaną raz dla każdego rannego.
        /// </summary>
        Rescue = 7,
    }

    /// <summary>Rola żołnierza w planie oddziału; przesuwa wyniki akcji w <see cref="SoldierBrain"/>.</summary>
    public enum SquadRole
    {
        None = 0,
        Mover = 1,
        Overwatch = 2,
        Suppressor = 3,
        Flanker = 4,
        /// <summary>Idzie po rannego i ciągnie go do osłony.</summary>
        Rescuer = 5,
        /// <summary>Złamany: ucieka.</summary>
        Fleeing = 6,
        /// <summary>Złamany: poddał się.</summary>
        Surrendered = 7,
        /// <summary>Ranny na ziemi.</summary>
        Downed = 8,
    }

    /// <summary>Szyk w marszu.</summary>
    public enum FormationShape
    {
        Column = 0,
        Wedge = 1,
        /// <summary>Luźna gromada idąca łukiem (bandyci).</summary>
        LooseArc = 2,
    }

    /// <summary>Fakty oddziału (0–1) czytane przez wiersze planów.</summary>
    public enum SquadFact
    {
        Always = 0,
        /// <summary>Oddział ma zakładaną pozycję wroga.</summary>
        Contact = 1,
        /// <summary>Ktoś z oddziału walczy.</summary>
        Combat = 2,
        /// <summary>1 − niepewność / maksimum.</summary>
        Certainty = 3,
        /// <summary>Żywi / stan początkowy.</summary>
        Strength = 4,
        Coordination = 5,
        /// <summary>Jest punkt osłony z boku zagrożenia.</summary>
        FlankAvailable = 6,
        /// <summary>Odległość środka oddziału od zagrożenia / 50 m.</summary>
        Distance = 7,
        UnderFire = 8,
        /// <summary>Oddział ma trasę patrolu.</summary>
        HasRoute = 9,
        /// <summary>Część żywych, która widzi wroga.</summary>
        MembersSeeing = 10,
        /// <summary>Średnie morale zdolnych do walki.</summary>
        Morale = 11,
        /// <summary>Część zdolnych do walki, która chce się wycofać (morale poniżej progu odwrotu).</summary>
        WantsRetreat = 12,
        /// <summary>Jest ranny na ziemi, którego nikt jeszcze nie odciągnął.</summary>
        Downed = 13,
    }

    /// <summary>Okrzyk (na razie napis nad mówiącym; dźwięki Damian nagra sam).</summary>
    public enum BarkKind
    {
        Contact = 0,
        FlankLeft = 1,
        FlankRight = 2,
        Suppressing = 3,
        Moving = 4,
        Investigating = 5,
        Holding = 6,
        CommanderDown = 7,
        TakingCommand = 8,
        Flanked = 9,
        Retreating = 10,
        Covering = 11,
        /// <summary>Ranny na ziemi woła.</summary>
        Help = 12,
        Surrender = 13,
        Dragging = 14,
        Fleeing = 15,
    }

    /// <summary>Jedno kryterium wiersza planu: liniowa rampa faktu od <see cref="From"/> do <see cref="To"/> (równe: próg).</summary>
    [Serializable]
    public sealed class PlanConsideration
    {
        public SquadFact Fact;
        public float From;
        public float To = 1f;
        [Tooltip("Odwrócona rampa: 1 przy małej wartości.")]
        public bool Invert;

        public PlanConsideration() { }

        public PlanConsideration(SquadFact fact, float from, float to, bool invert = false)
        {
            Fact = fact; From = from; To = to; Invert = invert;
        }

        /// <summary>Wartość 0–1 dla faktu <paramref name="value"/>.</summary>
        public float Evaluate(float value)
        {
            float t = Mathf.Abs(To - From) < 1e-5f ? (value >= From ? 1f : 0f) : Mathf.Clamp01((value - From) / (To - From));
            return Invert ? 1f - t : t;
        }

        /// <summary>Próg: fakt ≥ 0,5 (np. „jest kontakt”).</summary>
        public static PlanConsideration Is(SquadFact fact) => new PlanConsideration(fact, 0.5f, 0.5f);
        /// <summary>Próg odwrócony: fakt &lt; 0,5 (np. „nie ma kontaktu”).</summary>
        public static PlanConsideration Not(SquadFact fact) => new PlanConsideration(fact, 0.5f, 0.5f, true);
    }

    /// <summary>Wiersz tabeli planów: plan, waga i kryteria (iloczyn). Nowe zachowanie = nowy wiersz w doktrynie.</summary>
    [Serializable]
    public sealed class PlanRow
    {
        public SquadPlan Plan;
        public float Weight = 1f;
        public List<PlanConsideration> Considerations = new List<PlanConsideration>();

        public PlanRow() { }

        public PlanRow(SquadPlan plan, float weight, params PlanConsideration[] considerations)
        {
            Plan = plan; Weight = weight; Considerations = new List<PlanConsideration>(considerations);
        }
    }

    [Serializable]
    public sealed class BarkLine
    {
        public BarkKind Kind;
        public string Text;

        public BarkLine() { }
        public BarkLine(BarkKind kind, string text) { Kind = kind; Text = text; }
    }

    /// <summary>
    /// Doktryna oddziału jako asset (generator: <c>SquadDoctrineBuilder</c>): koordynacja, dyscyplina ognia, czujność, szyk,
    /// reakcja na utratę dowódcy, tabela planów i okrzyki. Bandyci i wojsko to ten sam kod z inną doktryną.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Przeciwnicy/Doktryna oddziału", fileName = "Doctrine")]
    public sealed class SquadDoctrine : ScriptableObject
    {
        public string DisplayName = "Oddział";
        public FactionId Faction = FactionId.Army;
        [Tooltip("Profil żołnierza (percepcja, wagi akcji, ogień) dla członków oddziału.")]
        public SoldierProfile Profile;

        [Header("Charakter")]
        [Tooltip("Koordynacja przy żywym dowódcy (0–1): opóźnienie wspólnej wiedzy, dostęp do planów zespołowych.")]
        [Range(0f, 1f)] public float Coordination = 0.8f;
        [Tooltip("Dyscyplina ognia (0–1): krótsze serie, dłuższe celowanie, celniej do innych przeciwników.")]
        [Range(0f, 1f)] public float FireDiscipline = 0.8f;
        [Tooltip("Czujność (0–1): szybciej zauważa (mnożnik tempa zauważania 0,6–1,4).")]
        [Range(0f, 1f)] public float Alertness = 0.7f;
        [Tooltip("Strzela od biodra (broń nisko także w walce).")]
        public bool HipFire;

        [Header("Szyk")]
        public FormationShape Formation = FormationShape.Wedge;
        [Min(0.5f)] public float Spacing = 4f;
        [Tooltip("Rozrzut miejsc w szyku (m), stały dla miejsca.")]
        [Min(0f)] public float FormationJitter;
        [Tooltip("Szpica (pierwszy w szyku) trzyma broń wysoko także w spokoju.")]
        public bool PointManHighReady = true;
        [Tooltip("Szpica przechodzi do następnego punktu trasy bliżej niż tyle (m).")]
        [Min(0.3f)] public float WaypointRadius = 1.5f;

        [Header("Wspólna wiedza")]
        [Tooltip("Opóźnienie przekazania kontaktu reszcie przy koordynacji 1 (s).")]
        [Min(0f)] public float ShareDelayMin = 0.3f;
        [Tooltip("Opóźnienie przy koordynacji 0 (s).")]
        [Min(0f)] public float ShareDelayMax = 4f;
        [Tooltip("Wiedza starsza niż tyle (s) jest nowym kontaktem (znów z opóźnieniem).")]
        [Min(1f)] public float StaleContactSeconds = 12f;
        [Min(0f)] public float UncertaintyGrowth = 1.2f;
        [Min(0.1f)] public float UncertaintyMax = 12f;

        [Header("Dowódca")]
        [Tooltip("Chaos po śmierci dowódcy (s): koordynacja 0, każdy walczy sam.")]
        [Min(0f)] public float LossChaosSeconds = 6f;
        [Tooltip("Następca dowodzi z koordynacją pomnożoną przez tyle.")]
        [Range(0f, 1f)] public float SuccessorCoordination = 0.6f;
        [Tooltip("Poniżej tej koordynacji oddział nie ma planu (każdy sam).")]
        [Range(0f, 1f)] public float IndividualBelow = 0.15f;

        [Header("Plany")]
        [Tooltip("Ile razy na sekundę myśli mózg oddziału.")]
        [Min(0.5f)] public float ThinkRate = 3f;
        [Tooltip("Bieżący plan dostaje tyle do wyniku.")]
        public float PlanHysteresis = 0.1f;
        [Min(0f)] public float MinPlanSeconds = 3f;
        [Tooltip("Tłumiących w planie ognia i oskrzydlenia (1–2).")]
        [Range(1, 2)] public int Suppressors = 1;
        [Tooltip("Oskrzydlenie: kąt punktu względem osi oddział–zagrożenie (°).")]
        public float FlankMinAngle = 45f;
        public float FlankMaxAngle = 130f;
        [Tooltip("Oskrzydlenie: punkt najdalej tyle od zagrożenia (m).")]
        public float FlankMaxDistance = 25f;
        [Tooltip("Flankujący jest na miejscu bliżej niż tyle (m).")]
        public float FlankArriveDistance = 1.2f;
        [Tooltip("Skoki: zmiana grup po tylu sekundach albo gdy idący dotrą.")]
        public float BoundSeconds = 5f;
        [Tooltip("Skoki: najdalszy skok (m).")]
        public float BoundStep = 8f;
        public List<PlanRow> Plans = new List<PlanRow>();

        [Header("Morale")]
        [Tooltip("Jedna ukryta liczba na żołnierza: start, progi zachowań, siła zdarzeń, ucieczka czy poddanie.")]
        public MoraleSettings Morale = new MoraleSettings();
        [Tooltip("Odwrót: punkt tyle metrów od zagrożenia dalej niż środek oddziału (najdalsza osłona w tym zasięgu).")]
        [Min(2f)] public float RetreatDistance = 20f;
        [Tooltip("Odwrót skokami (dwie grupy na zmianę, jedna osłania). Bez tego wszyscy biegną naraz.")]
        public bool RetreatByBounds = true;
        [Tooltip("Uciekający biegnie tyle metrów od zagrożenia.")]
        [Min(2f)] public float FleeDistance = 35f;
        [Tooltip("Ratownik łapie rannego bliżej niż tyle (m).")]
        [Min(0.3f)] public float RescueReach = 1.3f;
        [Tooltip("Ranny woła o pomoc co tyle sekund.")]
        [Min(1f)] public float HelpBarkSeconds = 6f;

        [Header("Okrzyki")]
        [Tooltip("Ten sam żołnierz krzyczy najwyżej co tyle sekund (poza „Dowódca padł!”).")]
        public float BarkCooldown = 4f;
        public List<BarkLine> Barks = new List<BarkLine>();

        /// <summary>Opóźnienie przekazania kontaktu przy koordynacji <paramref name="coordination"/>.</summary>
        public float ShareDelay(float coordination) => Mathf.Lerp(ShareDelayMax, ShareDelayMin, Mathf.Clamp01(coordination));

        /// <summary>Mnożnik tempa zauważania z czujności.</summary>
        public float NoticeScale => Mathf.Lerp(0.6f, 1.4f, Alertness);

        /// <summary>Mnożnik długości serii: niska dyscyplina strzela dłużej.</summary>
        public float BurstScale => Mathf.Lerp(2f, 1f, FireDiscipline);

        /// <summary>Mnożnik czasu celowania przed pierwszym strzałem.</summary>
        public float AimDelayScale => Mathf.Lerp(0.5f, 1f, FireDiscipline);

        /// <summary>Mnożnik celności do innych przeciwników (gracza rozstrzyga dyrektor walki).</summary>
        public float AccuracyScale => Mathf.Lerp(0.5f, 1.2f, FireDiscipline);

        /// <summary>Tekst okrzyku (z doktryny albo domyślny).</summary>
        public string Bark(BarkKind kind)
        {
            foreach (var b in Barks)
                if (b != null && b.Kind == kind && !string.IsNullOrEmpty(b.Text)) return b.Text;
            return DefaultBark(kind);
        }

        public static string DefaultBark(BarkKind kind) => kind switch
        {
            BarkKind.Contact => "Kontakt!",
            BarkKind.FlankLeft => "Flankuję z lewej!",
            BarkKind.FlankRight => "Flankuję z prawej!",
            BarkKind.Suppressing => "Osłaniam!",
            BarkKind.Moving => "Ruszam!",
            BarkKind.Investigating => "Sprawdzam.",
            BarkKind.Holding => "Trzymać pozycje!",
            BarkKind.CommanderDown => "Dowódca padł!",
            BarkKind.TakingCommand => "Przejmuję dowodzenie!",
            BarkKind.Flanked => "Jestem na skrzydle!",
            BarkKind.Retreating => "Wycofujemy się!",
            BarkKind.Help => "Pomocy!",
            BarkKind.Surrender => "Poddaję się!",
            BarkKind.Dragging => "Ciągnę go!",
            BarkKind.Fleeing => "Uciekam!",
            _ => "Kryję!",
        };
    }
}
