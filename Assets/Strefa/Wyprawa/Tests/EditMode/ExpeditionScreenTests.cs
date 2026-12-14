using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Wyprawa.Tests
{
    public class ExpeditionScreenTests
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

        // ---------- Mapa ----------

        [Test]
        public void Route_text_names_kind_target_hours_and_note()
        {
            var forest = _map.Routes.First(r => r.Connects(MvpContent.BaseId) && r.Connects(MvpContent.CampId));
            Assert.AreEqual("Las → Polana nad strugą, 4 h, wolno, cicho", TravelMapScreen.RouteText(_map, MvpContent.BaseId, forest));
            var road = _map.Routes.First(r => r.Connects(MvpContent.BaseId) && r.Connects(MvpContent.CrossroadsId));
            Assert.AreEqual("Droga → Baza organizacji, 1,5 h, szybko, patrole", TravelMapScreen.RouteText(_map, MvpContent.CrossroadsId, road),
                "z drugiej strony odcinka cel to baza");
        }

        [Test]
        public void Map_screen_lists_routes_from_current_node_and_marks_nodes()
        {
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            var s = TravelMapScreen.Build(x, "dzień 1, 10:00");
            Assert.AreEqual(2, s.Rows.Count, "z bazy: droga na rozstaje i las na polanę");
            CollectionAssert.AreEquivalent(new[] { MvpContent.CrossroadsId, MvpContent.CampId }, s.Rows.Select(r => r.TargetId));
            Assert.AreEqual(s.Rows[1].Route, s.RouteAt(1));
            Assert.IsNull(s.RouteAt(2));
            Assert.IsNull(s.RouteAt(-1));
            Assert.IsTrue(s.Nodes.Single(n => n.Id == MvpContent.BaseId).Current);
            Assert.IsTrue(s.Nodes.Single(n => n.Id == MvpContent.CampId).Reachable);
            Assert.IsFalse(s.Nodes.Single(n => n.Id == MvpContent.LocationId).Reachable);
            Assert.AreEqual(_map.Routes.Count, s.Lines.Count);
            Assert.AreEqual(2, s.Lines.Count(l => l.Active));
            Assert.IsTrue(s.CanGoBack, "z bazy można wrócić do pakowania");
            StringAssert.Contains("Baza organizacji", s.Subtitle);
        }

        [Test]
        public void Map_at_waypoint_cannot_go_back()
        {
            foreach (var r in _map.Routes) r.EventChance = 0f;
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.Travel(x.Routes().First(r => r.Other(x.NodeId) == MvpContent.CrossroadsId));
            var s = TravelMapScreen.Build(x, "");
            Assert.IsFalse(s.CanGoBack);
            Assert.AreEqual(3, s.Rows.Count);
            Assert.IsTrue(s.Nodes.Single(n => n.Id == MvpContent.BaseId).Visited);
        }

        [Test]
        public void Layout_fits_rect_preserves_aspect_and_puts_north_up()
        {
            var s = TravelMapScreen.Build(_map, MvpContent.BaseId, null, false, "");
            var area = new BoardRect(100f, 50f, 800f, 400f);
            var p = s.Layout(area, 20f);
            Assert.AreEqual(_map.Nodes.Count, p.Count);
            var inner = new BoardRect(120f, 70f, 760f, 360f);
            foreach (var pt in p.Values) Assert.IsTrue(inner.Contains(pt), $"punkt {pt.X},{pt.Y} poza planszą");

            // Proporcje: stosunek odległości na ekranie równy stosunkowi na mapie w obu osiach.
            var b = _map.Node(MvpContent.BaseId).MapPosition;
            var l = _map.Node(MvpContent.LocationId).MapPosition;
            float sx = (p[MvpContent.LocationId].X - p[MvpContent.BaseId].X) / (l.x - b.x);
            float sy = (p[MvpContent.BaseId].Y - p[MvpContent.LocationId].Y) / (l.y - b.y);
            Assert.AreEqual(sx, sy, 1e-3f, "jedna skala w obu osiach");
            Assert.Greater(sx, 0f);
            Assert.Less(p[MvpContent.LocationId].Y, p[MvpContent.BaseId].Y, "większe Y mapy wyżej na ekranie");

            // Mapa 680×620 w polu 760×360: ogranicza wysokość, plansza wyśrodkowana w poziomie.
            float minX = p.Values.Min(v => v.X), maxX = p.Values.Max(v => v.X);
            float minY = p.Values.Min(v => v.Y), maxY = p.Values.Max(v => v.Y);
            Assert.AreEqual(70f, minY, 1e-2f);
            Assert.AreEqual(430f, maxY, 1e-2f);
            Assert.AreEqual(inner.X + inner.Width * 0.5f, (minX + maxX) * 0.5f, 1e-2f);
        }

        [Test]
        public void Layout_of_single_node_is_centered()
        {
            var map = ScriptableObject.CreateInstance<TravelMapDefinition>();
            map.Nodes = new List<TravelNode> { new TravelNode { Id = "a", Name = "A", MapPosition = new Vector2(500f, 500f) } };
            var p = TravelMapScreen.Build(map, "a", null, false, "").Layout(new BoardRect(0f, 0f, 200f, 100f), 10f);
            Assert.AreEqual(100f, p["a"].X, 1e-3f);
            Assert.AreEqual(50f, p["a"].Y, 1e-3f);
        }

        // ---------- Zdarzenie ----------

        [Test]
        public void Event_rows_disable_options_without_required_item()
        {
            var ev = _events["ranny_wloczega"];
            var names = new Dictionary<string, string> { { "bandage", "Bandaż" }, { "water_bottle", "Butelka wody" } };
            var s = EventScreen.Build(ev, id => id == "water_bottle", id => names.TryGetValue(id, out var n) ? n : null);
            Assert.AreEqual(ev.Title, s.Title);
            Assert.AreEqual(3, s.Rows.Count);
            Assert.IsFalse(s.Rows[0].Enabled);
            Assert.AreEqual("wymaga: Bandaż", s.Rows[0].Reason);
            Assert.IsTrue(s.Rows[1].Enabled);
            Assert.IsNull(s.Rows[1].Reason);
            StringAssert.Contains("zużywa: Butelka wody", s.Rows[1].Text);
            Assert.IsTrue(s.Rows[2].Enabled);
            Assert.AreEqual("3. Odejść", s.Rows[2].Text, "opcja bez kosztu bez dopisku");
            Assert.AreEqual(-1, s.OptionForKey(0), "zablokowana opcja nie reaguje na klawisz");
            Assert.AreEqual(1, s.OptionForKey(1));
            Assert.AreEqual(-1, s.OptionForKey(5));
        }

        [Test]
        public void Event_row_shows_hours_and_falls_back_to_item_id()
        {
            var s = EventScreen.Build(_events["patrol_drogowy"], _ => false, _ => null);
            Assert.AreEqual("wymaga: documents", s.Rows[0].Reason);
            Assert.AreEqual("2. Ominąć polami (+1,5 h)", s.Rows[1].Text);
            Assert.AreEqual("+1,5 h", s.Rows[1].Cost);
        }

        // ---------- Odprawa i raport ----------

        [Test]
        public void Briefing_offers_accept_only_before_acceptance()
        {
            var before = BriefingScreen.Build(_contract, _map, accepted: false);
            Assert.IsTrue(before.CanAccept);
            StringAssert.Contains("Notatnik kuriera", before.Title);
            Assert.AreEqual(_contract.Briefing, before.Body);
            Assert.IsTrue(before.Facts.Any(f => f.Contains("Osiedle przy koszarach")));
            Assert.IsTrue(before.Facts.Any(f => f.Contains("36 h")));
            Assert.IsFalse(BriefingScreen.Build(_contract, _map, accepted: true).CanAccept);
            Assert.IsFalse(BriefingScreen.Build(null, _map, accepted: false).CanAccept);
        }

        [Test]
        public void Report_screen_takes_headline_and_text()
        {
            var x = New();
            x.Die("wykrwawienie");
            var r = x.BuildReport(false, 5f, null, new[] { "Draśnięcie (lewa ręka)" });
            var s = ReportScreen.Build(r);
            Assert.AreEqual(ExpeditionOutcome.Died, s.Outcome);
            Assert.AreEqual(r.Headline, s.Title);
            StringAssert.Contains("Draśnięcie (lewa ręka)", s.Text);
        }

        // ---------- Reguły ----------

        [Test]
        public void Hours_and_fatigue_rules()
        {
            Assert.AreEqual(4f * 3600f, ExpeditionRules.GameSeconds(4f), 1e-3f);
            Assert.AreEqual(0f, ExpeditionRules.GameSeconds(-1f));
            Assert.AreEqual(0.35f, ExpeditionRules.AddFatigue(0.3f, 0.05f), 1e-5f);
            Assert.AreEqual(1f, ExpeditionRules.AddFatigue(0.98f, 0.08f), "niewyspanie nie przekracza 1");
            Assert.AreEqual(0.3f, ExpeditionRules.AddFatigue(0.3f, -0.2f), 1e-5f, "ujemne zmęczenie nie odejmuje");
            Assert.AreEqual("1,5 h", ExpeditionRules.Hours(1.5f));
            Assert.AreEqual("4 h", ExpeditionRules.Hours(4f));
        }

        [Test]
        public void Elapsed_hours_cross_midnight()
        {
            Assert.AreEqual(6f, ExpeditionRules.ElapsedHours(0, 21f * 3600f, 1, 3f * 3600f), 1e-4f);
            Assert.AreEqual(0f, ExpeditionRules.ElapsedHours(1, 0f, 0, 0f), "cofnięty zegar (wczytany nocleg) nie daje ujemnych godzin");
        }

        [Test]
        public void Wound_part_from_name_or_random_limb()
        {
            Assert.IsTrue(ExpeditionRules.TryParsePart("LeftArm", out var p));
            Assert.AreEqual(BodyPart.LeftArm, p);
            Assert.IsTrue(ExpeditionRules.TryParsePart("rightleg", out p));
            Assert.AreEqual(BodyPart.RightLeg, p);
            Assert.IsFalse(ExpeditionRules.TryParsePart("", out _));
            Assert.IsFalse(ExpeditionRules.TryParsePart("Ogon", out _));
            Assert.IsFalse(ExpeditionRules.TryParsePart("3", out _), "liczba to nie nazwa");
            Assert.AreEqual(BodyPart.LeftLeg, ExpeditionRules.WoundPart("LeftLeg", 0.99));
            Assert.AreEqual(BodyPart.LeftArm, ExpeditionRules.RandomLimb(0.0));
            Assert.AreEqual(BodyPart.RightArm, ExpeditionRules.RandomLimb(0.3));
            Assert.AreEqual(BodyPart.LeftLeg, ExpeditionRules.RandomLimb(0.6));
            Assert.AreEqual(BodyPart.RightLeg, ExpeditionRules.RandomLimb(1.0), "1.0 (Random.value bywa równe 1) to ostatnia kończyna");
            Assert.AreEqual(BodyPart.RightArm, ExpeditionRules.WoundPart(null, 0.3));
            var limbs = new[] { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };
            for (int i = 0; i <= 20; i++) CollectionAssert.Contains(limbs, ExpeditionRules.RandomLimb(i / 20.0), "losowo tylko kończyny");
        }

        [Test]
        public void Exit_response_by_phase()
        {
            Assert.AreEqual(ExitResponse.NeedBriefing, ExpeditionRules.OnExit(ExpeditionPhase.Briefing));
            Assert.AreEqual(ExitResponse.OpenMap, ExpeditionRules.OnExit(ExpeditionPhase.Preparing));
            Assert.AreEqual(ExitResponse.OpenMap, ExpeditionRules.OnExit(ExpeditionPhase.Camp));
            Assert.AreEqual(ExitResponse.OpenMap, ExpeditionRules.OnExit(ExpeditionPhase.Location));
            Assert.AreEqual(ExitResponse.None, ExpeditionRules.OnExit(ExpeditionPhase.Map));
            Assert.AreEqual(ExitResponse.None, ExpeditionRules.OnExit(ExpeditionPhase.Report));
        }

        [Test]
        public void Hud_line_shows_phase_node_objective_and_clock()
        {
            var x = New();
            string line = ExpeditionRules.HudLine(x, false, "dzień 1, 10:00");
            StringAssert.Contains("odprawa", line);
            StringAssert.Contains("Baza organizacji", line);
            StringAssert.Contains("notatnik kuriera: do zdobycia", line);
            StringAssert.Contains("dzień 1, 10:00", line);
            x.TakeObjective();
            StringAssert.Contains("notatnik kuriera: przy sobie", ExpeditionRules.HudLine(x, true, ""));
            StringAssert.Contains("notatnik kuriera: zgubiony", ExpeditionRules.HudLine(x, false, ""));
        }

        [Test]
        public void Relocate_after_camp_reload_sets_node_and_phase()
        {
            foreach (var r in _map.Routes) r.EventChance = 0f;
            var x = New();
            x.AcceptContract();
            x.OpenMap();
            x.Travel(x.Routes().First(r => r.Other(x.NodeId) == MvpContent.CampId));
            x.OpenMap();
            x.Travel(x.Routes().First(r => r.Other(x.NodeId) == MvpContent.LocationId));
            Assert.AreEqual(ExpeditionPhase.Location, x.Phase);
            Assert.IsTrue(x.Relocate(MvpContent.CampId, "Śmierć: powrót do ostatniego noclegu."));
            Assert.AreEqual(MvpContent.CampId, x.NodeId);
            Assert.AreEqual(ExpeditionPhase.Camp, x.Phase);
            Assert.AreEqual("Śmierć: powrót do ostatniego noclegu.", x.Log.Last().Text);
            Assert.IsFalse(x.Relocate("nieznany"));
            Assert.IsTrue(x.Relocate(MvpContent.BaseId));
            Assert.AreEqual(ExpeditionPhase.Preparing, x.Phase, "przeniesienie do bazy to nie powrót z raportem");
        }
    
        [Test]
        public void Report_screen_body_has_no_repeated_headline_and_event_warns_about_injury()
        {
            var map = MvpContent.CreateMap();
            var x = new Expedition(map, MvpContent.CreateContract(), _ => null, 1);
            var screen = ReportScreen.Build(x.BuildReport(false, 5f, null, null));
            Assert.IsFalse(screen.Text.Contains(screen.Title), screen.Text);
            var fog = MvpContent.CreateEvents().Find(e => e.Id == "mgla_w_lesie");
            var ev = EventScreen.Build(fog, _ => false, id => id == "wrist_compass" ? "Kompas" : id);
            Assert.IsFalse(ev.Rows[0].Enabled);
            Assert.IsFalse(ev.Rows[0].Text.Contains("Kompas"), "wymóg tylko w powodzie blokady, nie dwa razy");
            StringAssert.Contains("ryzyko urazu", ev.Rows[1].Text);
        }
}
}
