using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Enemies;
using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Etap 6: relacje frakcji, oddziały poza bańką (żetony, starcia z tabeli, przejścia online ↔ offline).</summary>
    public class OfflineSquadTests
    {
        private static WaypointGraph Line()
        {
            var g = new WaypointGraph();
            g.Nodes.Add(new Vector3(0f, 0f, 0f));
            g.Nodes.Add(new Vector3(0f, 0f, 40f));
            g.Nodes.Add(new Vector3(0f, 0f, 80f));
            g.Nodes.Add(new Vector3(40f, 0f, 80f));
            g.AddEdge(0, 1);
            g.AddEdge(1, 2);
            g.AddEdge(2, 3);
            return g;
        }

        private static (SquadToken army, SquadToken bandits) Pair(WaypointGraph g)
        {
            var army = new SquadToken(0, "Wojsko", SquadDoctrineBuilder.BuildArmy(), 4, 0, 0.6f);
            var bandits = new SquadToken(1, "Bandyci", SquadDoctrineBuilder.BuildBandits(), 4, 0, 0f);
            army.Route.AddRange(new[] { 1, 2 });
            bandits.Route.AddRange(new[] { 1, 0 });
            army.PlaceAtRoute(0);
            bandits.PlaceAtRoute(0);
            return (army, bandits);
        }

        private static string Snapshot(SquadToken t)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var m in t.Members)
                sb.Append(m.Status).Append(m.Gone).Append(m.Wounded.ToString("0.0000")).Append(m.Ammo.ToString("0.0000")).Append(m.Morale.ToString("0.0000"))
                    .Append(m.Leader).Append(m.DiedAt.x.ToString("0.000")).Append('|');
            return sb.ToString();
        }

        // ---------- relacje frakcji ----------

        [Test]
        public void Relations_SymmetricSameFactionAlliedDefaultForMissing()
        {
            var asset = ScriptableObject.CreateInstance<FactionRelations>();
            asset.Default = FactionStance.Hostile;
            asset.Relations.Add(new FactionRelation(FactionId.Army, FactionId.Bandits, FactionStance.Neutral));
            var table = asset.ToTable();
            Assert.AreEqual(FactionStance.Neutral, table.Get(FactionId.Bandits, FactionId.Army));
            Assert.AreEqual(FactionStance.Neutral, table.Get(FactionId.Army, FactionId.Bandits));
            Assert.AreEqual(FactionStance.Allied, table.Get(FactionId.Army, FactionId.Army));
            Assert.IsTrue(table.Hostile(FactionId.Player, FactionId.Army), "para bez wpisu: domyślnie wrogowie");
            Assert.IsFalse(table.Hostile(FactionId.Army, FactionId.Bandits));
        }

        [Test]
        public void Relations_FactionsHostileUsesTable()
        {
            try
            {
                Factions.Use(null);
                Assert.IsTrue(Factions.Hostile(FactionId.Army, FactionId.Bandits), "bez assetu: każda inna frakcja wroga");
                Assert.IsFalse(Factions.Hostile(FactionId.Army, FactionId.Army));
                var table = new FactionRelationTable();
                table.Set(FactionId.Army, FactionId.Bandits, FactionStance.Allied);
                Factions.Use(table);
                Assert.IsFalse(Factions.Hostile(FactionId.Bandits, FactionId.Army));
                Assert.IsTrue(Factions.Hostile(FactionId.Player, FactionId.Bandits));
            }
            finally { Factions.Use(null); }
        }

        [Test]
        public void Relations_GeneratedAssetArmyAndBanditsHostile()
        {
            var table = FactionRelationsBuilder.Build().ToTable();
            Assert.IsTrue(table.Hostile(FactionId.Army, FactionId.Bandits));
            Assert.IsTrue(table.Hostile(FactionId.Player, FactionId.Army));
            Assert.IsFalse(table.Hostile(FactionId.Bandits, FactionId.Bandits));
        }

        [Test]
        public void World_NeutralFactionsDoNotFight()
        {
            var g = Line();
            var table = new FactionRelationTable();
            table.Set(FactionId.Army, FactionId.Bandits, FactionStance.Neutral);
            var world = new OfflineWorld(g, null, table, 1);
            world.Add("Wojsko", SquadDoctrineBuilder.BuildArmy(), 4, 0, new[] { 1 }, 0, 0.6f);
            world.Add("Bandyci", SquadDoctrineBuilder.BuildBandits(), 4, 0, new[] { 1 }, 0, 0f);
            for (int i = 1; i <= 30; i++) world.Tick(i, 1f);
            Assert.AreEqual(0, world.Fights.Count);
            table.Set(FactionId.Army, FactionId.Bandits, FactionStance.Hostile);
            world.Tick(31f, 1f);
            Assert.AreEqual(1, world.Fights.Count, "wrodzy w tym samym węźle walczą");
        }

        // ---------- graf i marsz ----------

        [Test]
        public void Token_WalksAlongGraphAtWalkingSpeed()
        {
            var g = Line();
            var t = new SquadToken(0, "Wojsko", SquadDoctrineBuilder.BuildArmy(), 4, 0);
            t.Route.AddRange(new[] { 0, 3 });
            t.PlaceAtRoute(0);
            for (int i = 0; i < 10; i++) t.Advance(g, 1f, i);
            Assert.AreEqual(t.Speed * 10f, t.Position(g).z, 0.01f);
            int arrive = Mathf.CeilToInt(120f / t.Speed) + 2;
            for (int i = 10; i < arrive; i++) t.Advance(g, 1f, i);
            Assert.AreEqual(3, t.Node(g), "po drodze przez 1 i 2 dochodzi do węzła 3 (najkrótsza droga)");
            CollectionPath(g.Path(0, 3), 1, 2, 3);
        }

        private static void CollectionPath(List<int> path, params int[] expected)
        {
            Assert.AreEqual(expected.Length, path.Count);
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], path[i]);
        }

        // ---------- starcia poza bańką ----------

        [Test]
        public void OfflineFight_SameSeedSameOutcome()
        {
            var g = Line();
            string first = null;
            for (int run = 0; run < 2; run++)
            {
                var (army, bandits) = Pair(g);
                var r = OfflineCombat.Resolve(army, bandits, g, new OfflineCombatSettings(), new System.Random(42), 100f);
                string snap = r.Describe() + Snapshot(army) + Snapshot(bandits);
                if (first == null) first = snap;
                else Assert.AreEqual(first, snap, "to samo ziarno: ten sam wynik");
            }
            bool differs = false;
            for (int seed = 1; seed <= 10 && !differs; seed++)
            {
                var (army, bandits) = Pair(g);
                var r = OfflineCombat.Resolve(army, bandits, g, new OfflineCombatSettings(), new System.Random(seed), 100f);
                differs = r.Describe() + Snapshot(army) + Snapshot(bandits) != first;
            }
            Assert.IsTrue(differs, "inne ziarna dają inne starcia");
        }

        [Test]
        public void OfflineFight_LossesAmmoMoraleAndCorpsesNearNode()
        {
            var g = Line();
            int armyWins = 0, banditWins = 0, casualties = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var (army, bandits) = Pair(g);
                var s = new OfflineCombatSettings();
                var r = OfflineCombat.Resolve(army, bandits, g, s, new System.Random(seed), 100f);
                if (r.Winner == 0) armyWins++;
                if (r.Winner == 1) banditWins++;
                casualties += r.Losses(0) + r.Losses(1);
                Assert.Greater(r.AmmoUsed[0], 0f);
                Assert.Greater(r.AmmoUsed[1], 0f);
                Assert.IsTrue(r.Rounds >= 1 && r.Rounds <= s.MaxRounds);
                foreach (var t in new[] { army, bandits })
                foreach (var m in t.Members)
                {
                    if (m.Status == TokenMemberStatus.Dead)
                    {
                        Assert.IsFalse(m.CorpseInScene, "ciało czeka na wejście w bańkę");
                        Assert.LessOrEqual(WaypointGraph.Flat(m.DiedAt - g.Nodes[1]), s.CorpseSpread + 0.01f);
                    }
                    if (m.Active) Assert.Less(m.Ammo, 1f);
                }
                if (army.ActiveCount > 0) Assert.IsTrue(army.Leader >= 0, "żywy oddział ma dowódcę");
            }
            Assert.Greater(casualties, 20, "starcia mają skutki");
            Assert.Greater(armyWins, banditWins, "wojsko (płyty, koordynacja, celność) wygrywa częściej");
        }

        [Test]
        public void OfflineFight_LoserRetreatsToNeighborNode()
        {
            var g = Line();
            bool sawRetreat = false;
            for (int seed = 1; seed <= 40 && !sawRetreat; seed++)
            {
                var (army, bandits) = Pair(g);
                var r = OfflineCombat.Resolve(army, bandits, g, new OfflineCombatSettings(), new System.Random(seed), 0f);
                for (int side = 0; side < 2; side++)
                {
                    var t = side == 0 ? army : bandits;
                    if (!r.Retreated[side] || t.Destroyed) continue;
                    sawRetreat = true;
                    Assert.IsTrue(t.Moving, "odwrót: idzie do sąsiedniego węzła");
                    for (int i = 0; i < 60; i++) t.Advance(g, 1f, i);
                    Assert.AreNotEqual(1, t.Node(g));
                }
            }
            Assert.IsTrue(sawRetreat);
        }

        // ---------- przejścia online ↔ offline ----------

        [Test]
        public void CollapseAndMaterialize_PreserveMemberState()
        {
            var g = Line();
            var t = new SquadToken(0, "Wojsko", SquadDoctrineBuilder.BuildArmy(), 4, 0, 0.6f);
            t.Route.AddRange(new[] { 0, 1, 2 });
            var states = new[]
            {
                new OnlineMemberState { Kind = OnlineMemberKind.Dead, Position = new Vector3(1f, 0f, 38f), Leader = true },
                new OnlineMemberState { Kind = OnlineMemberKind.Able, Wounded = 0.4f, Ammo = 0.55f, Morale = 0.62f, Position = new Vector3(2f, 0f, 41f) },
                new OnlineMemberState { Kind = OnlineMemberKind.Left, Reason = GoneReason.Surrendered, Position = new Vector3(0f, 0f, 30f) },
                new OnlineMemberState { Kind = OnlineMemberKind.Able, Wounded = 0f, Ammo = 0.9f, Morale = 0.7f, Position = new Vector3(-2f, 0f, 39f) },
            };
            t.Online = true;
            t.Collapse(states, g, 0.6f);
            Assert.IsFalse(t.Online);
            Assert.AreEqual(1, t.Node(g), "żeton w węźle najbliżej zdolnych");
            Assert.AreEqual(1, t.RouteIndex);
            Assert.AreEqual(TokenMemberStatus.Dead, t.Members[0].Status);
            Assert.IsTrue(t.Members[0].CorpseInScene, "zabity online już leży w scenie");
            Assert.AreEqual(GoneReason.Surrendered, t.Members[2].Gone);
            Assert.AreEqual(1, t.Leader, "dowódca padł: przejmuje pierwszy zdolny");
            Assert.AreEqual(0.6f * SquadDoctrineBuilder.BuildArmy().SuccessorCoordination, t.CoordinationScale, 1e-4f);

            var spawns = t.Materialize(g);
            Assert.IsTrue(t.Online);
            Assert.AreEqual(2, spawns.Count);
            Assert.AreEqual(1, spawns[0].Index);
            Assert.AreEqual(0.4f, spawns[0].Wounded, 1e-5f);
            Assert.AreEqual(0.55f, spawns[0].Ammo, 1e-5f);
            Assert.AreEqual(0.62f, spawns[0].Morale, 1e-5f);
            Assert.IsTrue(spawns[0].Leader);
            Assert.AreEqual(3, spawns[1].Index);
            Assert.AreEqual(0.9f, spawns[1].Ammo, 1e-5f);
            foreach (var s in spawns) Assert.LessOrEqual(WaypointGraph.Flat(s.Position - g.Nodes[1]), 6f);
            Assert.Greater(WaypointGraph.Flat(spawns[0].Position - spawns[1].Position), 1f, "rozstawieni, nie w jednym punkcie");
            Assert.AreEqual(0, new List<TokenMember>(t.PendingCorpses()).Count);
        }

        [Test]
        public void OfflineDeaths_BecomeCorpsesNotSpawns()
        {
            var g = Line();
            for (int seed = 1; seed <= 20; seed++)
            {
                var (army, bandits) = Pair(g);
                OfflineCombat.Resolve(army, bandits, g, new OfflineCombatSettings(), new System.Random(seed), 0f);
                int dead = 0;
                foreach (var m in bandits.Members) if (m.Status == TokenMemberStatus.Dead) dead++;
                if (dead == 0 || bandits.Destroyed) continue;
                var spawns = bandits.Materialize(g);
                Assert.AreEqual(bandits.ActiveCount, spawns.Count);
                var corpses = new List<TokenMember>(bandits.PendingCorpses());
                Assert.AreEqual(dead, corpses.Count);
                foreach (var s in spawns) Assert.AreEqual(TokenMemberStatus.Active, bandits.Members[s.Index].Status);
                return;
            }
            Assert.IsTrue(false, "żadne ziarno nie dało zabitych bandytów w niezniszczonym oddziale");
        }

        [Test]
        public void Bubble_HysteresisAndCombatBlocksGoingOffline()
        {
            Assert.IsTrue(BubbleRules.ShouldBeOnline(false, 79f, 80f, 10f, false));
            Assert.IsFalse(BubbleRules.ShouldBeOnline(false, 85f, 80f, 10f, false), "poza promieniem zostaje offline");
            Assert.IsTrue(BubbleRules.ShouldBeOnline(true, 85f, 80f, 10f, false), "histereza: online do 90 m");
            Assert.IsFalse(BubbleRules.ShouldBeOnline(true, 91f, 80f, 10f, false));
            Assert.IsTrue(BubbleRules.ShouldBeOnline(true, 300f, 80f, 10f, true), "w walce zostaje online");
            Assert.IsTrue(BubbleRules.InCombat(false, 5f, 20f), "świeży kontakt to jeszcze walka");
            Assert.IsFalse(BubbleRules.InCombat(false, 25f, 20f));
            Assert.IsTrue(BubbleRules.InCombat(true, float.PositiveInfinity, 20f));
        }

        [Test]
        public void OnlineTokensDoNotFightOffline()
        {
            var world = new OfflineWorld(Line(), null, null, 3);
            var a = world.Add("Wojsko", SquadDoctrineBuilder.BuildArmy(), 4, 0, new[] { 1 }, 0, 0.6f);
            world.Add("Bandyci", SquadDoctrineBuilder.BuildBandits(), 4, 0, new[] { 1 }, 0, 0f);
            a.Online = true;
            world.Tick(1f, 1f);
            Assert.AreEqual(0, world.Fights.Count, "oddział w bańce walczy naprawdę, nie z tabeli");
        }

        [Test]
        public void SquadBrain_ApplyOffline_QuietLossesAndRestoredMorale()
        {
            var doctrine = SquadDoctrineBuilder.BuildArmy();
            var brain = new SquadBrain(doctrine, 4, 0, null, null, null, null, 1);
            for (int i = 0; i < 4; i++) brain.Members[i].Position = new Vector3(i * 2f, 0f, 0f);
            brain.ApplyOffline(new[] { false, true, true, false }, new[] { 0f, 0.5f, 0.65f, 0f }, new[] { 0f, 0.3f, 0f, 0f }, 0, 0.51f, 10f);
            brain.Tick(10f);
            brain.Tick(10.4f);
            Assert.AreEqual(1, brain.Leader, "dowódca zginął poza bańką: następca bez chaosu");
            Assert.IsFalse(brain.InChaos);
            Assert.AreEqual(0, brain.OwnLosses, "straty już policzone offline");
            Assert.AreEqual(2, brain.AliveCount);
            Assert.AreEqual(0.51f, brain.Coordination, 1e-4f);
            Assert.AreEqual(0.5f, brain.Members[1].Morale.Value, 0.02f);
            Assert.AreEqual(0.65f, brain.Members[2].Morale.Value, 0.02f);
        }

        // ---------- pustkowie w scenie testowej ----------

        [Test]
        public void Wasteland_BeyondOtherRoomsAndOutsideStartBubble()
        {
            var origin = Strefa.Editor.Building.TestGymLayout.WastelandOrigin;
            float floorStart = origin.z + WastelandLayout.FloorStart;
            float mainFloorEnd = 30f + Strefa.Editor.Building.TestGymLayout.FloorSize / 2f;
            Assert.GreaterOrEqual(floorStart, mainFloorEnd - 0.01f, "pustkowie nie zachodzi na podłogę sceny");
            Assert.Greater(floorStart, Strefa.Editor.Building.TestGymLayout.SkirmishOrigin.z + SkirmishLayout.Depth, "za polem starcia");
            Assert.Greater(floorStart, Strefa.Editor.Building.TestGymLayout.SquareOrigin.z + Strefa.Editor.Building.TestGymLayout.SquareDepth, "za placem");
            var graph = WastelandLayout.Graph(p => p + origin);
            foreach (var n in graph.Nodes) Assert.Greater(WaypointGraph.Flat(n), 90f, "na starcie gracza wszystkie oddziały poza bańką");
            foreach (var s in WastelandLayout.Squads)
                for (int i = 0; i < s.Route.Length; i++)
                    Assert.IsTrue(graph.Path(s.Route[i], s.Route[(i + 1) % s.Route.Length]).Count > 0, $"{s.Name}: trasa spójna");
            foreach (var b in WastelandLayout.Ruins())
                foreach (var n in WastelandLayout.Nodes)
                    Assert.Greater(WaypointGraph.Flat(b.Center - n.at), 3.5f, "środek węzła wolny na rozstawienie oddziału");
        }

        // ---------- scenariusz poza bańką ----------

        [Test]
        public void OfflineScenario_DeterministicAndSquadsClash()
        {
            var a = OfflineSimulation.Run(7, 1800f);
            var b = OfflineSimulation.Run(7, 1800f);
            Assert.AreEqual(OfflineSimulation.ToJson(new List<OfflineMetrics> { a }), OfflineSimulation.ToJson(new List<OfflineMetrics> { b }));
            int fights = 0;
            for (int seed = 1; seed <= 5; seed++) fights += OfflineSimulation.Run(seed, 1800f).Fights.Count;
            Assert.Greater(fights, 0, "w 30 min oddziały wojska i bandytów się spotykają");
        }
    }
}
