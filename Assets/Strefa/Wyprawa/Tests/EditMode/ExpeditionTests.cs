using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Strefa.Wyprawa.Tests
{
    public class ExpeditionTests
    {
        private TravelMapDefinition _map;
        private ContractDefinition _contract;
        private Dictionary<string, TravelEventDefinition> _events;

        [SetUp]
        public void SetUp()
        {
            _map = MvpContent.CreateMap();
            _contract = MvpContent.CreateContract();
            _events = MvpContent.CreateEvents().ToDictionary(e => e.Id);
        }

        private Expedition New(int seed = 1) => new Expedition(_map, _contract, id => _events.TryGetValue(id, out var e) ? e : null, seed);

        private static TravelRoute RouteTo(Expedition x, string target) => x.Routes().First(r => r.Other(x.NodeId) == target);

        private static void NoEvents(TravelMapDefinition map) { foreach (var r in map.Routes) r.EventChance = 0f; }

        [Test]
        public void Starts_in_briefing_at_base()
        {
            var x = New();
            Assert.AreEqual(ExpeditionPhase.Briefing, x.Phase);
            Assert.AreEqual(MvpContent.BaseId, x.NodeId);
            Assert.IsFalse(x.OpenMap(), "bez przyjętego kontraktu mapa się nie otwiera");
        }

        [Test]
        public void Accept_then_gate_opens_map_and_marks_departure()
        {
            var x = New();
            x.AcceptContract();
            Assert.AreEqual(ExpeditionPhase.Preparing, x.Phase);
            Assert.IsTrue(x.OpenMap());
            Assert.AreEqual(ExpeditionPhase.Map, x.Phase);
            Assert.IsTrue(x.Departed);
        }

        [Test]
        public void Travel_without_event_arrives_and_counts_cost()
        {
            NoEvents(_map);
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            var step = x.Travel(RouteTo(x, MvpContent.CrossroadsId));
            Assert.IsNull(step.Event);
            Assert.AreEqual(MvpContent.CrossroadsId, x.NodeId);
            Assert.AreEqual(ExpeditionPhase.Map, x.Phase, "rozstaje to punkt po drodze: od razu wybór trasy");
            Assert.AreEqual(1.5f, x.TravelHours, 1e-4);
            Assert.AreEqual(0.03f, x.FatigueGained, 1e-4);
        }

        [Test]
        public void Arrival_phase_follows_node_kind()
        {
            NoEvents(_map);
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.Travel(RouteTo(x, MvpContent.GladeId));
            Assert.AreEqual(ExpeditionPhase.Map, x.Phase, "polana to punkt po drodze: od razu wybór trasy");
            x.Travel(RouteTo(x, MvpContent.LocationId));
            Assert.AreEqual(ExpeditionPhase.Location, x.Phase);
            x.OpenMap();
            Assert.IsTrue(x.CloseMap(), "z mapy wraca się do lokacji");
            Assert.AreEqual(ExpeditionPhase.Location, x.Phase);
        }

        [Test]
        public void Return_to_base_ends_with_report()
        {
            NoEvents(_map);
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.Travel(RouteTo(x, MvpContent.CrossroadsId));
            x.Travel(RouteTo(x, MvpContent.BaseId));
            Assert.AreEqual(ExpeditionPhase.Report, x.Phase);
        }

        [Test]
        public void Certain_event_pauses_travel_until_choice()
        {
            foreach (var r in _map.Routes) r.EventChance = 1f;
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            var route = RouteTo(x, MvpContent.CrossroadsId);
            var step = x.Travel(route);
            Assert.IsNotNull(step.Event);
            Assert.AreEqual(ExpeditionPhase.Event, x.Phase);
            Assert.AreEqual(MvpContent.BaseId, x.NodeId, "w połowie drogi jeszcze nie na miejscu");
            int skip = step.Event.Options.FindIndex(o => string.IsNullOrEmpty(o.RequiresItemId));
            var outcome = x.Choose(skip, _ => false);
            Assert.AreEqual(MvpContent.CrossroadsId, x.NodeId);
            Assert.AreEqual(1.5f + outcome.Hours, x.TravelHours, 1e-4);
        }

        [Test]
        public void Event_happens_at_most_once()
        {
            foreach (var r in _map.Routes) { r.EventChance = 1f; r.Events = new List<string> { "porzucony_woz" }; }
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            Assert.IsNotNull(x.Travel(RouteTo(x, MvpContent.CrossroadsId)).Event);
            x.Choose(1, _ => false);
            Assert.IsNull(x.Travel(RouteTo(x, MvpContent.GladeId)).Event);
        }

        [Test]
        public void Option_with_requirement_needs_item_and_reports_consumption()
        {
            var ev = _events["ranny_wloczega"];
            foreach (var r in _map.Routes) { r.EventChance = 1f; r.Events = new List<string> { ev.Id }; }
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.Travel(RouteTo(x, MvpContent.GladeId));
            Assert.IsFalse(Expedition.CanChoose(ev.Options[0], _ => false));
            Assert.Throws<System.InvalidOperationException>(() => x.Choose(0, _ => false));
            var outcome = x.Choose(0, id => id == "bandage");
            Assert.AreEqual("bandage", outcome.ConsumeItemId);
            Assert.AreEqual(ExpeditionPhase.Map, x.Phase);
        }

        [Test]
        public void Report_outcomes()
        {
            NoEvents(_map);
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.TakeObjective();
            x.TakeObjective();
            Assert.AreEqual(1, x.Log.Count(e => e.Text.StartsWith("Zdobyto")));
            Assert.AreEqual(ExpeditionOutcome.Success, x.BuildReport(true, 10f, new[] { "notatnik kuriera" }, null).Outcome);
            Assert.AreEqual(ExpeditionOutcome.Failure, x.BuildReport(false, 10f, null, null).Outcome);
            var late = x.BuildReport(true, 40f, null, new[] { "Draśnięcie" });
            Assert.IsTrue(late.Late);
            StringAssert.Contains("spóźnieniem", late.Headline);
            StringAssert.Contains("Draśnięcie", late.ToText());
            x.Die("wykrwawienie");
            Assert.AreEqual(ExpeditionPhase.Report, x.Phase);
            Assert.AreEqual(ExpeditionOutcome.Died, x.BuildReport(true, 10f, null, null).Outcome);
        }

        [Test]
        public void Mvp_content_is_consistent()
        {
            var ids = new HashSet<string>(_map.Nodes.Select(n => n.Id));
            Assert.IsTrue(ids.Contains(_map.StartNodeId));
            Assert.IsTrue(ids.Contains(_contract.TargetNodeId));
            foreach (var r in _map.Routes)
            {
                Assert.IsTrue(ids.Contains(r.From) && ids.Contains(r.To), $"{r.From}-{r.To}");
                foreach (var e in r.Events) Assert.IsTrue(_events.ContainsKey(e), $"brak zdarzenia {e}");
            }
            foreach (var e in _events.Values)
            {
                Assert.GreaterOrEqual(e.Options.Count, 2, e.Id);
                Assert.IsTrue(e.Options.Any(o => string.IsNullOrEmpty(o.RequiresItemId)), $"{e.Id}: zawsze jest opcja bez warunku");
            }
        }

        [Test]
        public void Phase_changes_are_announced()
        {
            NoEvents(_map);
            var x = New();
            var seen = new List<ExpeditionPhase>();
            x.PhaseChanged += (_, now) => seen.Add(now);
            x.AcceptContract();
            x.OpenMap();
            x.Travel(RouteTo(x, MvpContent.GladeId));
            x.Travel(RouteTo(x, MvpContent.LocationId));
            CollectionAssert.AreEqual(new[] { ExpeditionPhase.Preparing, ExpeditionPhase.Map, ExpeditionPhase.Location }, seen);
        }
    }
}
