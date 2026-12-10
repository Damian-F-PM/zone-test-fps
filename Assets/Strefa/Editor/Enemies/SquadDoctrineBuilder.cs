using System.Collections.Generic;
using System.IO;
using Strefa.Enemies;
using UnityEditor;
using UnityEngine;
using C = Strefa.Enemies.PlanConsideration;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Doktryny oddziałów jako assety w <see cref="SoldierProfileBuilder.Folder"/>: <see cref="BanditsPath"/> (słaba koordynacja,
    /// luźny łuk, broń nisko, ogień od biodra, każdy prawie sam) i <see cref="ArmyPath"/> (klin, szpica w high ready, skoki,
    /// ogień i oskrzydlenie). Etap 5: morale (bandyci łamią się po ok. dwóch stratach i częściej uciekają; wojsko trzyma się dłużej,
    /// traci ducha po śmierci dowódcy i wycofuje się skokami), wiersze odwrotu i ratunku. Istniejące są nadpisywane (GUID zostaje). <see cref="BuildBandits"/> / <see cref="BuildArmy"/> bez zapisu
    /// (testy i symulacja) z profilami w pamięci.
    /// </summary>
    public static class SquadDoctrineBuilder
    {
        public const string BanditsPath = SoldierProfileBuilder.Folder + "/Doctrine_Bandits.asset";
        public const string ArmyPath = SoldierProfileBuilder.Folder + "/Doctrine_Army.asset";

        public static SquadDoctrine GenerateBandits() => Generate(BanditsPath, d => FillBandits(d, SoldierProfileBuilder.GenerateBandit()));
        public static SquadDoctrine GenerateArmy() => Generate(ArmyPath, d => FillArmy(d, SoldierProfileBuilder.Generate()));

        public static SquadDoctrine BuildBandits()
        {
            var d = ScriptableObject.CreateInstance<SquadDoctrine>();
            FillBandits(d, SoldierProfileBuilder.BuildBandit());
            return d;
        }

        public static SquadDoctrine BuildArmy()
        {
            var d = ScriptableObject.CreateInstance<SquadDoctrine>();
            FillArmy(d, SoldierProfileBuilder.Build());
            return d;
        }

        private static SquadDoctrine Generate(string path, System.Action<SquadDoctrine> fill)
        {
            Directory.CreateDirectory(SoldierProfileBuilder.Folder);
            var asset = AssetDatabase.LoadAssetAtPath<SquadDoctrine>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SquadDoctrine>();
                AssetDatabase.CreateAsset(asset, path);
            }
            fill(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>Wojsko: klin, szpica wysoko, krótki chaos po stracie dowódcy, ogień i oskrzydlenie, skoki.</summary>
        private static void FillArmy(SquadDoctrine d, SoldierProfile profile)
        {
            d.DisplayName = "Wojsko";
            d.Faction = FactionId.Army;
            d.Profile = profile;
            d.Coordination = 0.85f;
            d.FireDiscipline = 0.85f;
            d.Alertness = 0.75f;
            d.HipFire = false;
            d.Formation = FormationShape.Wedge;
            d.Spacing = 4f;
            d.FormationJitter = 0f;
            d.PointManHighReady = true;
            d.WaypointRadius = 1.5f;
            d.ShareDelayMin = 0.3f;
            d.ShareDelayMax = 4f;
            d.StaleContactSeconds = 12f;
            d.UncertaintyGrowth = 1.2f;
            d.UncertaintyMax = 12f;
            d.LossChaosSeconds = 6f;
            d.SuccessorCoordination = 0.6f;
            d.IndividualBelow = 0.15f;
            d.ThinkRate = 3f;
            d.PlanHysteresis = 0.1f;
            d.MinPlanSeconds = 3f;
            d.Suppressors = 2;
            d.FlankMinAngle = 45f;
            d.FlankMaxAngle = 130f;
            d.FlankMaxDistance = 25f;
            d.FlankArriveDistance = 1.2f;
            d.BoundSeconds = 5f;
            d.BoundStep = 8f;
            d.BarkCooldown = 4f;
            d.Plans = new List<PlanRow>
            {
                new PlanRow(SquadPlan.Patrol, 0.3f, C.Not(SquadFact.Contact)),
                new PlanRow(SquadPlan.Investigate, 0.6f, C.Is(SquadFact.Contact), C.Not(SquadFact.Combat)),
                // Ogień i oskrzydlenie: walka, jest punkt z boku, oddział zgrany i w sile.
                new PlanRow(SquadPlan.SuppressAndFlank, 1.0f, C.Is(SquadFact.Combat), C.Is(SquadFact.FlankAvailable),
                    new C(SquadFact.Coordination, 0.3f, 0.7f), new C(SquadFact.Strength, 0.3f, 0.6f), new C(SquadFact.Certainty, 0f, 0.4f)),
                // Skoki: walka, nikt nie widzi wroga (podejście do znanej, niewidocznej pozycji), oddział zgrany, wróg dalej niż kilka
                // metrów. Ponad trzymaniem pozycji; z oskrzydleniem wygrywa, gdy wiedza o wrogu jest już nieświeża (pewność spada).
                // Dawniej 0,8 z rampą odległości do 15 m: przegrywało prawie zawsze, w scenariuszu skoki nie zdarzały się wcale.
                new PlanRow(SquadPlan.Bound, 0.9f, C.Is(SquadFact.Combat), new C(SquadFact.MembersSeeing, 0f, 0.5f, invert: true),
                    new C(SquadFact.Coordination, 0.3f, 0.6f), new C(SquadFact.Distance, 0.1f, 0.2f)),
                // Skoki pod ogniem: wróg daleko (od ok. 12 m), oddział ostrzeliwany i w sile; zamiast stać, zbliża się parami
                // (jedna para osłania ogniem, druga biegnie do osłony bliżej). Przegrywa z oskrzydleniem, wygrywa z trzymaniem pozycji.
                new PlanRow(SquadPlan.Bound, 0.75f, C.Is(SquadFact.Combat), C.Is(SquadFact.UnderFire),
                    new C(SquadFact.Coordination, 0.3f, 0.6f), new C(SquadFact.Strength, 0.4f, 0.7f), new C(SquadFact.Distance, 0.2f, 0.3f)),
                new PlanRow(SquadPlan.Hold, 0.5f, C.Is(SquadFact.Combat)),
                // Odwrót w porządku (skokami): kontakt i część oddziału chce się wycofać (morale poniżej progu).
                new PlanRow(SquadPlan.Retreat, 1.5f, C.Is(SquadFact.Contact), new C(SquadFact.WantsRetreat, 0.25f, 0.6f)),
                // Ratunek: szansa wysłania kogoś po rannego (często, gdy oddział trzyma się i jest zgrany).
                new PlanRow(SquadPlan.Rescue, 0.7f, C.Is(SquadFact.Downed), new C(SquadFact.Morale, 0.35f, 0.6f), new C(SquadFact.Coordination, 0.2f, 0.5f)),
            };
            d.Morale = new MoraleSettings
            {
                Start = 0.8f, ShakenBelow = 0.6f, RetreatBelow = 0.45f, BreakBelow = 0.2f, Hysteresis = 0.05f,
                SquadmateDownNear = 0.1f, SquadmateDownFar = 0.06f, NearDistance = 12f, CommanderDown = 0.2f, SquadmateBroke = 0.04f,
                WoundScale = 0.25f, SuppressionPerSecond = 0.006f, BalancePerSecond = 0.004f,
                EnemyDown = 0.05f, RecoveryPerSecond = 0.01f, CalmSeconds = 10f,
                SurrenderBase = 0.1f, SurrenderWounded = 0.3f, SurrenderAlone = 0.2f, SurrenderCornered = 0.25f,
                WoundedFrom = 0.3f, AloneDistance = 15f, CorneredDistance = 10f,
            };
            d.RetreatDistance = 20f;
            d.RetreatByBounds = true;
            d.FleeDistance = 35f;
            d.RescueReach = 1.3f;
            d.HelpBarkSeconds = 6f;
            d.Barks = DefaultBarks();
        }

        /// <summary>Bandyci: słaba koordynacja (długie opóźnienie wiedzy, rzadko plan zespołowy), luźny łuk, broń nisko, ogień od biodra.</summary>
        private static void FillBandits(SquadDoctrine d, SoldierProfile profile)
        {
            d.DisplayName = "Bandyci";
            d.Faction = FactionId.Bandits;
            d.Profile = profile;
            d.Coordination = 0.3f;
            d.FireDiscipline = 0.25f;
            d.Alertness = 0.35f;
            d.HipFire = true;
            d.Formation = FormationShape.LooseArc;
            d.Spacing = 3f;
            d.FormationJitter = 1.2f;
            d.PointManHighReady = false;
            d.WaypointRadius = 2f;
            d.ShareDelayMin = 0.8f;
            d.ShareDelayMax = 5f;
            d.StaleContactSeconds = 12f;
            d.UncertaintyGrowth = 1.5f;
            d.UncertaintyMax = 14f;
            d.LossChaosSeconds = 10f;
            d.SuccessorCoordination = 0.5f;
            d.IndividualBelow = 0.2f;
            d.ThinkRate = 2f;
            d.PlanHysteresis = 0.1f;
            d.MinPlanSeconds = 4f;
            d.Suppressors = 1;
            d.FlankMinAngle = 45f;
            d.FlankMaxAngle = 120f;
            d.FlankMaxDistance = 20f;
            d.FlankArriveDistance = 1.5f;
            d.BoundSeconds = 6f;
            d.BoundStep = 6f;
            d.BarkCooldown = 5f;
            d.Plans = new List<PlanRow>
            {
                new PlanRow(SquadPlan.Patrol, 0.3f, C.Not(SquadFact.Contact)),
                new PlanRow(SquadPlan.Investigate, 0.7f, C.Is(SquadFact.Contact), C.Not(SquadFact.Combat)),
                // W walce przeważnie każdy trzyma swoje i strzela; gdy nikt nie widzi, idą gromadą na zakładaną pozycję.
                new PlanRow(SquadPlan.Hold, 0.6f, C.Is(SquadFact.Combat)),
                new PlanRow(SquadPlan.Investigate, 0.65f, C.Is(SquadFact.Combat), new C(SquadFact.MembersSeeing, 0f, 0.25f, invert: true)),
                // Oskrzydlenie tylko wyjątkowo (przy słabej koordynacji wynik spada do zera).
                new PlanRow(SquadPlan.SuppressAndFlank, 0.7f, C.Is(SquadFact.Combat), C.Is(SquadFact.FlankAvailable), new C(SquadFact.Coordination, 0.3f, 0.8f)),
                // Odwrót bezładny (wszyscy biegiem), ale zwykle wcześniej się łamią i uciekają pojedynczo.
                new PlanRow(SquadPlan.Retreat, 1.2f, C.Is(SquadFact.Contact), new C(SquadFact.WantsRetreat, 0.25f, 0.6f)),
                // Ratunek rzadko.
                new PlanRow(SquadPlan.Rescue, 0.25f, C.Is(SquadFact.Downed), new C(SquadFact.Morale, 0.4f, 0.6f)),
            };
            // Łamią się po ok. dwóch stratach; częściej uciekają, niż się poddają.
            d.Morale = new MoraleSettings
            {
                Start = 0.6f, ShakenBelow = 0.45f, RetreatBelow = 0.38f, BreakBelow = 0.3f, Hysteresis = 0.05f,
                SquadmateDownNear = 0.18f, SquadmateDownFar = 0.12f, NearDistance = 12f, CommanderDown = 0.12f, SquadmateBroke = 0.06f,
                WoundScale = 0.35f, SuppressionPerSecond = 0.012f, BalancePerSecond = 0.006f,
                EnemyDown = 0.06f, RecoveryPerSecond = 0.008f, CalmSeconds = 12f,
                SurrenderBase = 0.05f, SurrenderWounded = 0.3f, SurrenderAlone = 0.15f, SurrenderCornered = 0.3f,
                WoundedFrom = 0.3f, AloneDistance = 15f, CorneredDistance = 10f,
            };
            d.RetreatDistance = 18f;
            d.RetreatByBounds = false;
            d.FleeDistance = 35f;
            d.RescueReach = 1.3f;
            d.HelpBarkSeconds = 5f;
            d.Barks = new List<BarkLine>
            {
                new BarkLine(BarkKind.Contact, "Tam jest!"),
                new BarkLine(BarkKind.FlankLeft, "Zachodzę go z lewej!"),
                new BarkLine(BarkKind.FlankRight, "Zachodzę go z prawej!"),
                new BarkLine(BarkKind.Suppressing, "Ognia!"),
                new BarkLine(BarkKind.Moving, "Idę!"),
                new BarkLine(BarkKind.Investigating, "Sprawdzę, co tam."),
                new BarkLine(BarkKind.Holding, "Stać, nie leźć!"),
                new BarkLine(BarkKind.CommanderDown, "Szefa trafili!"),
                new BarkLine(BarkKind.TakingCommand, "Teraz ja tu rządzę!"),
                new BarkLine(BarkKind.Flanked, "Mam go z boku!"),
                new BarkLine(BarkKind.Retreating, "Wycofujemy się!"),
                new BarkLine(BarkKind.Covering, "Kryję cię!"),
                new BarkLine(BarkKind.Help, "Pomocy! Nie zostawiajcie mnie!"),
                new BarkLine(BarkKind.Surrender, "Nie strzelaj! Poddaję się!"),
                new BarkLine(BarkKind.Dragging, "Ciągnę go!"),
                new BarkLine(BarkKind.Fleeing, "Spadam stąd!"),
            };
        }

        private static List<BarkLine> DefaultBarks()
        {
            var list = new List<BarkLine>();
            foreach (BarkKind kind in System.Enum.GetValues(typeof(BarkKind))) list.Add(new BarkLine(kind, SquadDoctrine.DefaultBark(kind)));
            return list;
        }
    }
}
