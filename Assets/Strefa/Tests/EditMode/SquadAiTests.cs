using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Enemies;
using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Tests
{
    public class SquadAiTests
    {
        private static readonly Vector3 Threat = new Vector3(0f, 0f, 20f);

        /// <summary>Czterech w linii przy (0,0,0), dowódca to indeks 0.</summary>
        private static readonly Vector3[] Line =
        {
            new Vector3(-1.5f, 0f, 0f), new Vector3(1.5f, 0f, 0f), new Vector3(4f, 0f, -1f), new Vector3(-4f, 0f, -1f),
        };

        /// <summary>Jedna osłona z prawej strony zagrożenia (ok. 72° od osi), przeszkoda w stronę zagrożenia.</summary>
        private static List<CoverPoint> FlankCover() => new List<CoverPoint>
        {
            new CoverPoint(new Vector3(12f, 0f, 16f), new Vector3(-1f, 0f, 0f), false),
        };

        private static SquadBrain Squad(SquadDoctrine doctrine, List<CoverPoint> cover = null, IReadOnlyList<Vector3> route = null)
        {
            var brain = new SquadBrain(doctrine, Line.Length, 0, route, cover, null, null, 1);
            for (int i = 0; i < Line.Length; i++) brain.Members[i].Position = Line[i];
            return brain;
        }

        /// <summary>Wszyscy widzą wroga w <see cref="Threat"/> i walczą.</summary>
        private static void Fight(SquadBrain brain, float now)
        {
            foreach (var m in brain.Members)
            {
                if (!m.Alive) continue;
                m.InCombat = true;
                m.SeesEnemy = true;
                m.HasContact = true;
                m.ContactPosition = Threat;
                m.ContactUncertainty = 0.5f;
                m.ContactTime = now;
            }
        }

        private static bool Barked(SquadBrain brain, string text) => brain.Barks.Exists(b => b.Text == text);

        // ---------- plany ----------

        [Test]
        public void Plan_NoContactPatrols()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            army.Tick(0f);
            Assert.AreEqual(SquadPlan.Patrol, army.Plan);
            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            bandits.Tick(0f);
            Assert.AreEqual(SquadPlan.Patrol, bandits.Plan);
        }

        [Test]
        public void Plan_InCombatArmyFlanks_BanditsHold()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy(), FlankCover());
            Fight(army, 0f);
            army.Tick(0f);
            Assert.AreEqual(SquadPlan.SuppressAndFlank, army.Plan, "wojsko: ogień i oskrzydlenie");

            var bandits = Squad(SquadDoctrineBuilder.BuildBandits(), FlankCover());
            Fight(bandits, 0f);
            bandits.Tick(0f);
            Assert.AreEqual(SquadPlan.Hold, bandits.Plan, "bandyci: słaba koordynacja, każdy trzyma swoje");
        }

        [Test]
        public void Plan_ArmyWithoutFlankPointHolds_AndBoundsWhenNobodySees()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(army, 0f);
            army.Tick(0f);
            Assert.AreEqual(SquadPlan.Hold, army.Plan, "brak punktu z boku");

            var bound = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(bound, 0f);
            foreach (var m in bound.Members) m.SeesEnemy = false;
            bound.Tick(0f);
            Assert.AreEqual(SquadPlan.Bound, bound.Plan, "nikt nie widzi: skoki do przodu");
        }

        [Test]
        public void Plan_ArmyBoundsTowardHiddenThreat_AndUnderFireFromAfar()
        {
            // Wróg znany sprzed 8 s, nikt go nie widzi: skoki, mimo punktu do oskrzydlenia (wiedza nieświeża).
            var hidden = Squad(SquadDoctrineBuilder.BuildArmy(), FlankCover());
            Fight(hidden, 0f);
            foreach (var m in hidden.Members) m.SeesEnemy = false;
            hidden.Tick(8f);
            Assert.AreEqual(SquadPlan.Bound, hidden.Plan, "wróg za zasłoną: podejście skokami");
            Assert.Greater(hidden.PlanScores[(int)SquadPlan.Bound], hidden.PlanScores[(int)SquadPlan.SuppressAndFlank]);

            // Ostrzał z 20 m, wszyscy widzą, brak punktu z boku: skoki zamiast stania w miejscu.
            var fire = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(fire, 0f);
            foreach (var m in fire.Members) m.UnderFire = true;
            fire.Tick(0f);
            Assert.AreEqual(SquadPlan.Bound, fire.Plan, "pod ogniem z daleka: zbliżanie skokami");

            // Bandyci w tej samej sytuacji nie skaczą (nie mają wiersza skoków).
            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            Fight(bandits, 0f);
            foreach (var m in bandits.Members) m.UnderFire = true;
            bandits.Tick(0f);
            Assert.AreNotEqual(SquadPlan.Bound, bandits.Plan);
        }

        [Test]
        public void Plan_ArmyBoundsInSimulatedSkirmish()
        {
            float bound = 0f;
            for (int seed = 1; seed <= 5; seed++)
                bound += CombatSimulation.Skirmish(seed).Run(180f).Sides[0].PlanSeconds[(int)SquadPlan.Bound];
            Assert.Greater(bound, 0f, "wojsko choć raz podchodzi skokami");
        }

        [Test]
        public void Plan_RowsAreData_NewRowChangesChoice()
        {
            var doctrine = SquadDoctrineBuilder.BuildBandits();
            doctrine.Plans.Add(new PlanRow(SquadPlan.Retreat, 5f, PlanConsideration.Is(SquadFact.Combat)));
            var brain = Squad(doctrine);
            Fight(brain, 0f);
            brain.Tick(0f);
            Assert.AreEqual(SquadPlan.Retreat, brain.Plan);
            Assert.IsTrue(brain.Members[1].HasMove);
            Assert.Less(brain.Members[1].MoveTo.z, Line[1].z, "odwrót: od zagrożenia");
        }

        [Test]
        public void Consideration_RampAndThreshold()
        {
            var ramp = new PlanConsideration(SquadFact.Coordination, 0.3f, 0.7f);
            Assert.AreEqual(0f, ramp.Evaluate(0.2f), 1e-4f);
            Assert.AreEqual(0.5f, ramp.Evaluate(0.5f), 1e-4f);
            Assert.AreEqual(1f, ramp.Evaluate(0.9f), 1e-4f);
            Assert.AreEqual(1f, PlanConsideration.Is(SquadFact.Contact).Evaluate(1f));
            Assert.AreEqual(0f, PlanConsideration.Not(SquadFact.Contact).Evaluate(1f));
        }

        // ---------- role ----------

        [Test]
        public void Roles_SuppressAndFlank_FlankerSuppressorsOverwatch()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy(), FlankCover());
            Fight(army, 0f);
            army.Tick(0f);
            var m = army.Members;
            Assert.AreEqual(SquadRole.Flanker, m[2].Role, "najbliższy punktowi, nie dowódca");
            Assert.IsTrue(m[2].HasMove && m[2].Run);
            Assert.AreEqual(new Vector3(12f, 0f, 16f), m[2].MoveTo);
            Assert.AreEqual(SquadRole.Suppressor, m[0].Role);
            Assert.AreEqual(SquadRole.Suppressor, m[1].Role);
            Assert.AreEqual(SquadRole.Overwatch, m[3].Role);
            Assert.IsTrue(Barked(army, "Flankuję z prawej!"), "okrzyk po decyzji");
            Assert.IsTrue(Barked(army, "Osłaniam!"));

            // Flankujący dociera do punktu: oskrzydlenie zaliczone, dalej osłania.
            m[2].Position = new Vector3(12f, 0f, 15.5f);
            Fight(army, 0.5f);
            army.Tick(0.5f);
            Assert.AreEqual(1, army.FlanksCompleted);
            Assert.AreEqual(SquadRole.Overwatch, m[2].Role);
            Assert.IsTrue(Barked(army, "Jestem na skrzydle!"));
        }

        [Test]
        public void Roles_BiasSoldierBrain()
        {
            var w = SoldierProfileBuilder.Build().Weights;
            var brain = new SoldierBrain(w);
            var c = new SoldierContext
            {
                Alertness = Alertness.Combat, SeesPlayer = false, HasContact = true, DistanceToAssumed = 20f,
                Rounds = 30, Capacity = 30, SpareMagazines = 2,
            };
            Assert.IsFalse(brain.Gate(SoldierAction.Shoot, c, 0f), "bez roli: nie strzela, gdy nie widzi");
            c.Role = SquadRole.Suppressor;
            Assert.IsTrue(brain.Gate(SoldierAction.Shoot, c, 0f), "tłumiący strzela w zakładaną pozycję");

            var flanker = new SoldierBrain(w);
            var f = new SoldierContext
            {
                Alertness = Alertness.Combat, SeesPlayer = true, HasContact = true, DistanceToAssumed = 15f,
                Rounds = 30, Capacity = 30, SpareMagazines = 2, Role = SquadRole.Flanker, HasOrder = true, DistanceToOrder = 10f,
            };
            Assert.AreEqual(SoldierAction.FollowOrder, flanker.Decide(f, 0f), "flankujący idzie zamiast strzelać");
            f.Role = SquadRole.Overwatch;
            var overwatch = new SoldierBrain(w);
            Assert.AreEqual(SoldierAction.Shoot, overwatch.Decide(f, 0f), "osłaniający strzela");
            f.HasOrder = false;
            Assert.IsFalse(overwatch.Gate(SoldierAction.FollowOrder, f, 0f));
        }

        // ---------- dowódca ----------

        [Test]
        public void Commander_DeathCausesChaos_ThenSuccessorWithLowerCoordination()
        {
            var doctrine = SquadDoctrineBuilder.BuildArmy();
            var army = Squad(doctrine);
            army.Tick(0f);
            Assert.AreEqual(doctrine.Coordination, army.Coordination, 1e-4f);
            Assert.AreEqual(0, army.Leader);

            army.Members[0].Alive = false;
            army.Tick(1f);
            Assert.AreEqual(0f, army.Coordination, "chaos: brak koordynacji");
            Assert.IsTrue(army.InChaos);
            Assert.AreEqual(SquadPlan.Individual, army.Plan, "każdy sam");
            Assert.AreEqual(1f, army.CommanderDeathTime, 1e-4f);
            Assert.IsTrue(Barked(army, "Dowódca padł!"));

            army.Tick(1f + doctrine.LossChaosSeconds - 0.5f);
            Assert.IsTrue(army.InChaos);
            army.Tick(1f + doctrine.LossChaosSeconds + 0.1f);
            Assert.IsFalse(army.InChaos);
            Assert.AreEqual(1, army.Leader, "następca: pierwszy żywy");
            Assert.IsTrue(army.Members[1].IsLeader);
            Assert.AreEqual(doctrine.Coordination * doctrine.SuccessorCoordination, army.Coordination, 1e-4f);
            Assert.AreNotEqual(SquadPlan.Individual, army.Plan);
            Assert.IsTrue(Barked(army, "Przejmuję dowodzenie!"));
        }

        [Test]
        public void Commander_BanditsFallApartAfterLosingBoss()
        {
            var doctrine = SquadDoctrineBuilder.BuildBandits();
            var bandits = Squad(doctrine);
            bandits.Tick(0f);
            bandits.Members[0].Alive = false;
            bandits.Tick(1f);
            bandits.Tick(1f + doctrine.LossChaosSeconds + 0.1f);
            Assert.AreEqual(1, bandits.Successions);
            Assert.Less(bandits.Coordination, doctrine.IndividualBelow);
            Assert.AreEqual(SquadPlan.Individual, bandits.Plan, "następca herszta nie trzyma ich razem");
        }

        // ---------- szyk i patrol ----------

        [Test]
        public void Formation_ColumnWedgeAndLooseArc()
        {
            var slots = new List<Vector3>();
            var anchor = new Vector3(10f, 0f, 10f);
            SquadFormation.Slots(FormationShape.Column, 3, 4f, anchor, Vector3.forward, 0f, 0, slots);
            Assert.AreEqual(anchor, slots[0]);
            Assert.AreEqual(new Vector3(10f, 0f, 6f), slots[1]);
            Assert.AreEqual(new Vector3(10f, 0f, 2f), slots[2]);

            SquadFormation.Slots(FormationShape.Wedge, 3, 4f, anchor, Vector3.forward, 0f, 0, slots);
            Assert.Less(slots[1].x, anchor.x, "pierwszy z lewej");
            Assert.Greater(slots[2].x, anchor.x, "drugi z prawej");
            Assert.AreEqual(slots[1].z, slots[2].z, 1e-4f);
            Assert.Less(slots[1].z, anchor.z, "za szpicą");
            Assert.AreEqual(anchor.x - slots[1].x, slots[2].x - anchor.x, 1e-4f);

            SquadFormation.Slots(FormationShape.LooseArc, 4, 3f, anchor, Vector3.right, 1f, 7, slots);
            var again = new List<Vector3>();
            SquadFormation.Slots(FormationShape.LooseArc, 4, 3f, anchor, Vector3.right, 1f, 7, again);
            for (int i = 0; i < 4; i++) Assert.AreEqual(slots[i], again[i], "rozrzut stały, bez drgania");
            Assert.Greater(Mathf.Abs(slots[3].z - anchor.z), 4f, "łuk szeroko na boki");
        }

        [Test]
        public void Patrol_PointManLeadsInFormation_LeaderNotOnPoint()
        {
            var route = new List<Vector3> { new Vector3(0f, 0f, 10f), new Vector3(10f, 0f, 10f) };
            var army = Squad(SquadDoctrineBuilder.BuildArmy(), null, route);
            army.Tick(0f);
            var m = army.Members;
            Assert.AreEqual(SquadPlan.Patrol, army.Plan);
            Assert.IsTrue(m[1].HasMove);
            Assert.AreEqual(route[0], m[1].MoveTo, "szpica (nie dowódca) idzie do najbliższego punktu trasy");
            Assert.IsTrue(m[1].HighReady, "szpica wojska w high ready");
            Assert.IsFalse(m[0].HighReady);
            Assert.IsTrue(m[0].HasMove && m[2].HasMove && m[3].HasMove, "reszta do miejsc w szyku");
            Assert.IsFalse(army.Barks.Count > 0, "patrol bez okrzyków");

            m[1].Position = new Vector3(0f, 0f, 9.5f);
            army.Tick(0.5f);
            Assert.AreEqual(route[1], m[1].MoveTo, "następny punkt trasy");
        }

        // ---------- wspólna wiedza ----------

        [Test]
        public void Knowledge_SharedAfterDelay_LongerWithLowCoordination()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            foreach (var brain in new[] { army, bandits })
            {
                var scout = brain.Members[2];
                scout.HasContact = true;
                scout.ContactPosition = Threat;
                scout.ContactUncertainty = 0.5f;
                scout.ContactTime = 0f;
                brain.Tick(0f);
                Assert.IsTrue(scout.Informed, "zgłaszający wie od razu");
                Assert.IsFalse(brain.Members[0].Informed, "reszta jeszcze nie");
                Assert.IsTrue(brain.HasContact);
                Assert.AreEqual(Threat, brain.AssumedPosition);
            }
            army.Tick(1f);
            bandits.Tick(1f);
            Assert.IsTrue(army.Members[0].Informed, "wojsko: krótkie opóźnienie");
            Assert.AreEqual(Threat, army.Members[0].InformedPosition);
            Assert.IsFalse(bandits.Members[0].Informed, "bandyci: długie opóźnienie");
            bandits.Tick(4.5f);
            Assert.IsTrue(bandits.Members[0].Informed);
            Assert.AreEqual(SquadPlan.Investigate, army.Plan, "kontakt bez walki: sprawdzenie");
        }

        [Test]
        public void Knowledge_NewerReportWins_PerceptionTakesOnlyNewer()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            var a = army.Members[1];
            var b = army.Members[2];
            a.HasContact = true; a.ContactPosition = new Vector3(0f, 0f, 20f); a.ContactTime = 1f; a.ContactUncertainty = 0.5f;
            b.HasContact = true; b.ContactPosition = new Vector3(5f, 0f, 20f); b.ContactTime = 2f; b.ContactUncertainty = 3f;
            army.Tick(2f);
            Assert.AreEqual(new Vector3(5f, 0f, 20f), army.AssumedPosition, "nowsza wiedza");
            Assert.AreEqual(2, army.ContactSource);

            var p = new PerceptionModel(new PerceptionSettings());
            p.Inform(new Vector3(1f, 0f, 1f), 2f, 5f, false);
            Assert.IsTrue(p.HasContact);
            Assert.AreEqual(Alertness.Suspicious, p.Alertness, "wiedza od oddziału: co najmniej podejrzenie");
            p.Inform(new Vector3(9f, 0f, 9f), 2f, 4f, true);
            Assert.AreEqual(new Vector3(1f, 0f, 1f), p.AssumedPosition, "starsza wiedza nie nadpisuje");
            Assert.AreEqual(Alertness.Combat, p.Alertness, "oddział walczy: walka");
        }

        // ---------- scenariusz bez gracza ----------

        [Test]
        public void Scenario_SkirmishMakesContactAndLosses()
        {
            var m = CombatSimulation.Skirmish(1).Run(180f);
            Assert.GreaterOrEqual(m.FirstContact, 0f, "oddziały się spotykają");
            Assert.Greater(m.Sides[0].Losses + m.Sides[1].Losses, 0, "ktoś pada");
            Assert.Greater(m.Sides[0].MaxShooters, 0);
            Assert.Greater(m.Sides[1].MaxShooters, 0);
            Assert.Greater(m.Timeline.Count, 0);
            StringAssert.Contains("\"przebiegi\"", CombatSimulation.ToJson(new[] { m }));
        }

        [Test]
        public void Scenario_GridWorldSightAndCover()
        {
            var world = new GridWorld(new Vector3(-5f, 0f, -5f), new Vector3(5f, 0f, 5f));
            world.AddBox(new Vector3(0f, 0.55f, 0f), new Vector3(2f, 1.1f, 0.5f));
            Assert.IsTrue(world.Blocked(new Vector3(0f, 0.9f, -3f), new Vector3(0f, 0.9f, 3f)), "niska skrzynia zasłania kucającego");
            Assert.IsFalse(world.Blocked(new Vector3(0f, 1.6f, -3f), new Vector3(0f, 1.6f, 3f)), "stojący widzi ponad nią");
            Assert.Greater(world.BakeCover().Count, 0);
            var path = world.Path(new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 3f));
            Assert.Greater(path.Count, 0, "obejście skrzyni");
        }
    }
}
