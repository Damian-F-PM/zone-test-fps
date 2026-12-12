using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Enemies;
using Strefa.Enemies;
using Strefa.World;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Etap 5: morale, złamanie (ucieczka, poddanie), odwrót, ranny na ziemi i ratunek, zasadzka w symulacji.</summary>
    public class MoraleTests
    {
        private static readonly Vector3 Threat = new Vector3(0f, 0f, 20f);

        /// <summary>Czterech w linii przy (0,0,0), dowódca to indeks 0.</summary>
        private static readonly Vector3[] Line =
        {
            new Vector3(-1.5f, 0f, 0f), new Vector3(1.5f, 0f, 0f), new Vector3(4f, 0f, -1f), new Vector3(-4f, 0f, -1f),
        };

        private static SquadBrain Squad(SquadDoctrine doctrine, List<CoverPoint> cover = null, int seed = 1)
        {
            var brain = new SquadBrain(doctrine, Line.Length, 0, null, cover, null, null, seed);
            for (int i = 0; i < Line.Length; i++) brain.Members[i].Position = Line[i];
            return brain;
        }

        private static void Fight(SquadBrain brain, float now, bool underFire = false)
        {
            foreach (var m in brain.Members)
            {
                if (!m.Alive) continue;
                m.InCombat = true;
                m.SeesEnemy = true;
                m.UnderFire = underFire;
                m.HasContact = true;
                m.ContactPosition = Threat;
                m.ContactUncertainty = 0.5f;
                m.ContactTime = now;
            }
        }

        private static bool Barked(SquadBrain brain, string text) => brain.Barks.Exists(b => b.Text == text);

        // ---------- model ----------

        [Test]
        public void Morale_ThresholdsWithHysteresis_BreakIsFinal()
        {
            var s = new MoraleSettings { Start = 0.8f, ShakenBelow = 0.6f, RetreatBelow = 0.4f, BreakBelow = 0.2f, Hysteresis = 0.05f };
            var m = new MoraleModel(s);
            Assert.AreEqual(MoraleState.Steady, m.State);
            m.Shift(-0.25f, 0f);
            Assert.AreEqual(MoraleState.Shaken, m.State, "0,55: ostrożny");
            m.Shift(0.07f, 0f);
            Assert.AreEqual(MoraleState.Shaken, m.State, "0,62: jeszcze w histerezie");
            m.Shift(0.05f, 0f);
            Assert.AreEqual(MoraleState.Steady, m.State, "0,67: z powrotem");
            m.Shift(-0.3f, 1f);
            Assert.AreEqual(MoraleState.Retreat, m.State);
            m.Shift(-0.2f, 2f);
            Assert.IsTrue(m.Broken);
            Assert.AreEqual(2f, m.BrokeAt, 1e-4f);
            m.Shift(0.6f, 3f);
            Assert.IsTrue(m.Broken, "złamanie na stałe");
        }

        [Test]
        public void Morale_SuppressionDrains_CalmRecoversToStart()
        {
            var s = new MoraleSettings { Start = 0.7f, SuppressionPerSecond = 0.02f, RecoveryPerSecond = 0.01f, CalmSeconds = 10f };
            var m = new MoraleModel(s);
            for (int i = 0; i < 10; i++) m.Tick(1f, i, underFire: true, lossBalance: 0f);
            Assert.AreEqual(0.5f, m.Value, 1e-3f, "10 s pod ostrzałem");
            m.Tick(1f, 15f, false, 0f);
            Assert.AreEqual(0.5f, m.Value, 1e-3f, "spokój dopiero po CalmSeconds od ostatniej złej wiadomości");
            for (int i = 0; i < 100; i++) m.Tick(1f, 20f + i, false, 0f);
            Assert.AreEqual(0.7f, m.Value, 1e-3f, "wraca najwyżej do startu");
        }

        [Test]
        public void Surrender_LikelierWhenWoundedAloneCornered()
        {
            var bandits = SquadDoctrineBuilder.BuildBandits().Morale;
            var army = SquadDoctrineBuilder.BuildArmy().Morale;
            float fresh = MoraleRules.SurrenderChance(bandits, false, false, false);
            float desperate = MoraleRules.SurrenderChance(bandits, true, true, true);
            Assert.Less(fresh, 0.2f, "bandyta w sile raczej ucieka");
            Assert.Greater(desperate, 0.6f, "ranny, sam i przyparty raczej się poddaje");
            Assert.Less(fresh, MoraleRules.SurrenderChance(army, false, false, false) + 0.2f);
            Assert.AreEqual(BreakKind.Surrender, MoraleRules.ChooseBreak(bandits, true, true, true, 0.5f));
            Assert.AreEqual(BreakKind.Flee, MoraleRules.ChooseBreak(bandits, false, false, false, 0.5f));
        }

        // ---------- zdarzenia w oddziale ----------

        [Test]
        public void Losses_BanditsBreakAfterTwo_ArmyHolds()
        {
            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            foreach (var brain in new[] { bandits, army })
            {
                Fight(brain, 0f);
                brain.Tick(0f);
                brain.Members[2].Alive = false;
                brain.Tick(0.4f);
                brain.Members[3].Alive = false;
                brain.Tick(0.8f);
            }
            Assert.Greater(bandits.Flights + bandits.Surrenders, 0, "bandyci: dwie straty obok łamią oddział");
            Assert.GreaterOrEqual(bandits.FirstBreakTime, 0f);
            Assert.AreEqual(0, army.Flights + army.Surrenders, "wojsko trzyma się po dwóch stratach");
            Assert.LessOrEqual((int)army.Members[0].MoraleState, (int)MoraleState.Shaken);
            Assert.AreEqual(2, army.OwnLosses);
        }

        [Test]
        public void Losses_CommanderDeathHitsHarder_EnemyDownLifts()
        {
            var a = Squad(SquadDoctrineBuilder.BuildArmy());
            var b = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(a, 0f); Fight(b, 0f);
            a.Tick(0f); b.Tick(0f);
            a.Members[0].Alive = false; // dowódca
            b.Members[3].Alive = false; // szeregowy, ta sama odległość od #1 rzędu kilku metrów
            a.Tick(0.4f); b.Tick(0.4f);
            Assert.Less(a.Members[1].Morale.Value, b.Members[1].Morale.Value - 0.1f, "śmierć dowódcy boli bardziej");

            float before = b.Members[1].Morale.Value;
            b.NoteEnemyDown(0.5f);
            Assert.Greater(b.Members[1].Morale.Value, before, "wróg padł: otucha");
            Assert.AreEqual(1, b.EnemyLosses);
        }

        [Test]
        public void Wound_LowersOwnMorale()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(army, 0f);
            army.Tick(0f);
            float before = army.Members[1].Morale.Value;
            army.Members[1].Wounded = 0.6f;
            army.Tick(0.4f);
            Assert.AreEqual(before - 0.6f * army.Doctrine.Morale.WoundScale, army.Members[1].Morale.Value, 0.01f);
            Assert.AreEqual(before, army.Members[2].Morale.Value, 0.01f, "rana kolegi nie (dopiero gdy padnie)");
        }

        // ---------- odwrót ----------

        [Test]
        public void Retreat_ArmyBoundsBack_BanditsRunTogether()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            foreach (var m in army.Members) m.Morale.Shift(-0.4f, 0f); // 0,4: chcą się wycofać
            Fight(army, 0f);
            army.Tick(0f);
            Assert.AreEqual(SquadPlan.Retreat, army.Plan, "wiersz odwrotu: kontakt i większość chce się wycofać");
            Assert.AreEqual(1, army.Retreats);
            Assert.Less(army.RetreatPoint.z, 0f, "punkt odwrotu z dala od zagrożenia");
            int movers = 0, overwatch = 0;
            foreach (var m in army.Members)
            {
                if (m.Role == SquadRole.Mover) { movers++; Assert.Less(m.MoveTo.z, m.Position.z, "cofa się"); }
                if (m.Role == SquadRole.Overwatch) overwatch++;
            }
            Assert.AreEqual(2, movers, "skoki: połowa idzie");
            Assert.AreEqual(2, overwatch, "połowa osłania");
            Assert.IsTrue(Barked(army, "Wycofujemy się!"));

            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            foreach (var m in bandits.Members) m.Morale.Shift(-0.25f, 0f); // 0,35: chcą się wycofać, jeszcze nie złamani
            Fight(bandits, 0f);
            bandits.Tick(0f);
            Assert.AreEqual(SquadPlan.Retreat, bandits.Plan);
            foreach (var m in bandits.Members) Assert.AreEqual(SquadRole.Mover, m.Role, "bandyci: wszyscy biegiem");
        }

        [Test]
        public void Retreat_NotChosenWhileMoraleHolds()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            Fight(army, 0f);
            army.Tick(0f);
            Assert.AreNotEqual(SquadPlan.Retreat, army.Plan);
            Assert.AreEqual(0f, army.Fact(SquadFact.WantsRetreat, 0f));
        }

        // ---------- złamani ----------

        [Test]
        public void Broken_FleeRunsAway_SurrenderStays_NotInPlan()
        {
            var doctrine = SquadDoctrineBuilder.BuildBandits();
            doctrine.Morale.SurrenderBase = 0f; doctrine.Morale.SurrenderWounded = 0f; doctrine.Morale.SurrenderAlone = 0f; doctrine.Morale.SurrenderCornered = 0f;
            var brain = Squad(doctrine);
            Fight(brain, 0f);
            brain.Tick(0f);
            brain.Members[1].Morale.Shift(-1f, 0.2f);
            brain.Tick(0.5f);
            var fleeing = brain.Members[1];
            Assert.AreEqual(BreakKind.Flee, fleeing.Break);
            Assert.AreEqual(SquadRole.Fleeing, fleeing.Role);
            Assert.IsTrue(fleeing.HasMove && fleeing.Run);
            Assert.Less(fleeing.MoveTo.z, -20f, "ucieka daleko od zagrożenia");
            Assert.AreEqual(3, brain.AbleCount);
            Assert.IsTrue(Barked(brain, "Spadam stąd!"));

            var always = SquadDoctrineBuilder.BuildArmy();
            always.Morale.SurrenderBase = 1f;
            var army = Squad(always);
            Fight(army, 0f);
            army.Tick(0f);
            army.Members[2].Morale.Shift(-1f, 0.2f);
            army.Tick(0.5f);
            Assert.AreEqual(BreakKind.Surrender, army.Members[2].Break);
            Assert.AreEqual(SquadRole.Surrendered, army.Members[2].Role);
            Assert.IsFalse(army.Members[2].HasMove);
            Assert.AreEqual(1, army.Surrenders);
            Assert.IsTrue(Barked(army, "Poddaję się!"));
        }

        [Test]
        public void SoldierBrain_BreakAndShakenAsConsiderations()
        {
            var w = SoldierProfileBuilder.Build().Weights;
            var c = new SoldierContext
            {
                Alertness = Alertness.Combat, SeesPlayer = true, HasContact = true, DistanceToAssumed = 15f, CoverAvailable = true,
                Rounds = 30, Capacity = 30, SpareMagazines = 2,
            };
            Assert.AreEqual(SoldierAction.Shoot, new SoldierBrain(w).Decide(c, 0f), "w sile: strzela");
            c.Shaken = true;
            Assert.AreEqual(SoldierAction.TakeCover, new SoldierBrain(w).Decide(c, 0f), "ostrożny: najpierw osłona");

            var brain = new SoldierBrain(w);
            c.Shaken = false;
            brain.Decide(c, 0f);
            c.Break = BreakKind.Surrender;
            Assert.AreEqual(SoldierAction.Surrender, brain.Decide(c, 0.1f), "złamany przerywa walkę od razu");
            Assert.IsFalse(brain.Gate(SoldierAction.Shoot, c, 0.2f));

            c.Break = BreakKind.Flee;
            c.HasOrder = true; c.DistanceToOrder = 20f;
            Assert.AreEqual(SoldierAction.Flee, new SoldierBrain(w).Decide(c, 0f));
            c.DistanceToOrder = 0.5f;
            Assert.AreEqual(SoldierAction.Guard, new SoldierBrain(w).Decide(c, 0f), "dobiegł: kryje się w miejscu");
        }

        // ---------- ranny i ratunek ----------

        [Test]
        public void Rescue_ArmySendsRescuer_DragsToCover()
        {
            var doctrine = SquadDoctrineBuilder.BuildArmy();
            foreach (var row in doctrine.Plans) if (row.Plan == SquadPlan.Rescue) row.Weight = 1f; // pewny los w teście
            var brain = Squad(doctrine);
            Fight(brain, 0f);
            brain.Tick(0f);
            var downed = brain.Members[3];
            downed.Downed = true;
            downed.SeesEnemy = false;
            brain.Tick(0.4f);
            Assert.AreEqual(1, brain.DownedCount);
            Assert.AreEqual(SquadRole.Downed, downed.Role);
            Assert.IsTrue(Barked(brain, "Pomocy!"), "ranny woła");
            Assert.AreEqual(1, brain.RescuesStarted);
            var rescuer = brain.Members[brain.RescuerIndex];
            Assert.IsFalse(rescuer.IsLeader, "ratownik raczej nie dowódca");
            Assert.AreEqual(SquadRole.Rescuer, rescuer.Role);
            Assert.AreEqual(downed.Position, rescuer.MoveTo);
            Assert.IsTrue(rescuer.Run);

            rescuer.Position = downed.Position + new Vector3(0.5f, 0f, 0f);
            brain.Tick(0.8f);
            Assert.AreEqual(rescuer.Index, downed.DraggedBy);
            Assert.AreEqual(downed.Index, rescuer.Dragging);
            Assert.IsTrue(Barked(brain, "Ciągnę go!"));
            Assert.IsFalse(rescuer.Run, "z rannym idzie");
            Assert.Less(rescuer.MoveTo.z, downed.Position.z, "do osłony z dala od zagrożenia");

            rescuer.Position = rescuer.MoveTo;
            brain.Tick(1.2f);
            Assert.AreEqual(1, brain.RescuesCompleted);
            Assert.IsTrue(downed.Rescued);
            Assert.AreEqual(-1, downed.DraggedBy);
            Assert.AreEqual(-1, brain.RescuerIndex);
        }

        [Test]
        public void Rescue_ArmyLikelierThanBandits()
        {
            var army = Squad(SquadDoctrineBuilder.BuildArmy());
            var bandits = Squad(SquadDoctrineBuilder.BuildBandits());
            foreach (var brain in new[] { army, bandits })
            {
                Fight(brain, 0f);
                brain.Tick(0f);
                brain.Members[3].Downed = true;
            }
            Assert.Greater(army.ScorePlan(SquadPlan.Rescue, 0f), 0.5f);
            Assert.Less(bandits.ScorePlan(SquadPlan.Rescue, 0f), 0.3f);
            Assert.Greater(army.ScorePlan(SquadPlan.Rescue, 0f), bandits.ScorePlan(SquadPlan.Rescue, 0f) * 2f);
        }

        // ---------- inne ----------

        [Test]
        public void ShotTrace_NearMissDistance()
        {
            var trace = new ShotTrace(new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 30f), "strzał");
            Assert.IsTrue(trace.PassesNear(new Vector3(1.5f, 1f, 15f), 2f));
            Assert.IsFalse(trace.PassesNear(new Vector3(3f, 1f, 15f), 2f));
            Assert.IsFalse(trace.PassesNear(new Vector3(0f, 1f, 35f), 2f), "za miejscem, w którym kula się zatrzymała");
        }

        [Test]
        public void Prisoner_OptionsPlaceholder()
        {
            var fresh = PrisonerChoices.For("Bandyta", PrisonerFate.None);
            Assert.AreEqual(3, fresh.Count);
            Assert.IsTrue(fresh.Exists(o => o.Fate == PrisonerFate.Released));
            Assert.IsTrue(fresh.Exists(o => o.Fate == PrisonerFate.Bound));
            var bound = PrisonerChoices.For("Bandyta", PrisonerFate.Bound);
            Assert.AreEqual(1, bound.Count, "związany: tylko zostaw");
            Assert.AreEqual(PrisonerFate.None, bound[0].Fate);
        }

        // ---------- zasadzka w symulacji ----------

        [Test]
        public void Scenario_AmbushBreaksBandits_ArmyRetreatsInOrder()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var bandits = CombatSimulation.Ambush(seed, SquadDoctrineBuilder.BuildBandits()).Run(120f).Sides[0];
                Assert.Greater(bandits.Flights + bandits.Surrenders, 0, $"ziarno {seed}: bandyci łamią się po dwóch szybkich stratach");
                Assert.AreEqual(0, bandits.Retreats, "bandyci nie wycofują się w porządku");

                var army = CombatSimulation.Ambush(seed, SquadDoctrineBuilder.BuildArmy()).Run(120f).Sides[0];
                Assert.Greater(army.Retreats, 0, $"ziarno {seed}: wojsko wycofuje się");
                Assert.IsTrue(army.FirstBreakTime < 0f || army.FirstBreakTime > army.FirstRetreatTime, "najpierw odwrót, złamanie najwyżej później");
            }
            StringAssert.Contains("\"odwroty\"", CombatSimulation.ToJson(new[] { CombatSimulation.Ambush(1, SquadDoctrineBuilder.BuildArmy()).Run(30f) }));
        }
    }
}
