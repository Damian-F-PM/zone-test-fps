using NUnit.Framework;
using Strefa.Editor.Enemies;
using Strefa.Enemies;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class SoldierAiTests
    {
        private sealed class FakeProbe : ISightProbe, ICoverProbe
        {
            public bool ClearResult = true;
            public bool BlockedResult = true;
            public int Calls;
            public bool Clear(Vector3 from, Vector3 to) { Calls++; return ClearResult; }
            public bool Blocked(Vector3 from, Vector3 to) { Calls++; return BlockedResult; }
        }

        /// <summary>Żołnierz w (0,0,0) patrzy w +Z, gracz w (x, 0, z).</summary>
        private static SightInput Sight(float x, float z, bool low = false, float speed = 0f) => new SightInput
        {
            Eye = new Vector3(0f, 1.6f, 0f),
            Forward = Vector3.forward,
            PlayerHead = new Vector3(x, 1.5f, z),
            PlayerCenter = new Vector3(x, 0.9f, z),
            PlayerFeet = new Vector3(x, 0f, z),
            PlayerLow = low,
            PlayerSpeed = speed,
        };

        // ---------- percepcja ----------

        [Test]
        public void Sight_RangeConeAndLineOfSight()
        {
            var p = new PerceptionModel(new PerceptionSettings());
            var probe = new FakeProbe();
            Assert.IsTrue(p.CanSee(Sight(0f, 20f), probe), "przed nim, w zasięgu");
            Assert.IsFalse(p.CanSee(Sight(0f, 40f), probe), "dalej niż 35 m");
            Assert.IsFalse(p.CanSee(Sight(0f, -10f), probe), "za plecami");
            Assert.IsFalse(p.CanSee(Sight(15f, 5f), probe), "poza stożkiem 120°");
            Assert.IsTrue(p.CanSee(Sight(0f, -2f), probe), "tuż za plecami: blisko widzi zawsze");
            Assert.IsFalse(p.CanSee(Sight(0f, 25f, low: true), probe), "kucający: krótszy zasięg");
            Assert.IsTrue(p.CanSee(Sight(0f, 15f, low: true), probe));
            probe.ClearResult = false;
            Assert.IsFalse(p.CanSee(Sight(0f, 10f), probe), "zasłonięty");
        }

        [Test]
        public void Sight_CheapFilterBeforeRaycast()
        {
            var p = new PerceptionModel(new PerceptionSettings());
            var probe = new FakeProbe();
            p.CanSee(Sight(0f, -10f), probe);
            p.CanSee(Sight(0f, 50f), probe);
            Assert.AreEqual(0, probe.Calls);
        }

        [Test]
        public void Awareness_BuildsFasterUpCloseThanFar()
        {
            var s = new PerceptionSettings();
            var near = new PerceptionModel(s);
            var far = new PerceptionModel(s);
            var probe = new FakeProbe();
            for (int i = 0; i < 8; i++) { near.Tick(Sight(0f, 3f), probe, i * 0.2f, 0.2f); far.Tick(Sight(0f, 30f), probe, i * 0.2f, 0.2f); }
            Assert.AreEqual(Alertness.Combat, near.Alertness);
            Assert.AreNotEqual(Alertness.Combat, far.Alertness);
            Assert.Greater(near.Awareness, far.Awareness);
        }

        [Test]
        public void Knowledge_UncertaintyGrowsAfterLosingSight()
        {
            var s = new PerceptionSettings();
            var p = new PerceptionModel(s);
            var probe = new FakeProbe();
            for (int i = 0; i < 10; i++) p.Tick(Sight(0f, 5f), probe, i * 0.2f, 0.2f);
            Assert.IsTrue(p.HasContact);
            Assert.AreEqual(new Vector3(0f, 0f, 5f), p.AssumedPosition);
            float last = p.LastContactTime;
            Assert.AreEqual(s.UncertaintyBase, p.Uncertainty(last), 1e-4f);
            probe.ClearResult = false;
            p.Tick(Sight(3f, 8f), probe, last + 0.2f, 0.2f);
            Assert.AreEqual(new Vector3(0f, 0f, 5f), p.AssumedPosition, "nie widzi: pamięta stare miejsce");
            Assert.AreEqual(s.UncertaintyBase + s.UncertaintyGrowth * 5f, p.Uncertainty(last + 5f), 1e-4f);
            Assert.AreEqual(s.UncertaintyMax, p.Uncertainty(last + 100f), 1e-4f);
            Assert.AreEqual(Alertness.Combat, p.Alertness, "walka trwa po zniknięciu gracza");
        }

        [Test]
        public void Combat_CalmsDownAfterMemory()
        {
            var s = new PerceptionSettings();
            var p = new PerceptionModel(s);
            var probe = new FakeProbe();
            p.Alert(Vector3.forward * 5f, 2f, 0f);
            Assert.AreEqual(Alertness.Combat, p.Alertness);
            probe.ClearResult = false;
            float t = 0f;
            for (; t < s.CombatMemorySeconds; t += 0.2f) p.Tick(Sight(0f, 5f), probe, t, 0.2f);
            Assert.AreEqual(Alertness.Combat, p.Alertness);
            for (; t < s.CombatMemorySeconds + s.CalmDownSeconds * 1.1f; t += 0.2f) p.Tick(Sight(0f, 5f), probe, t, 0.2f);
            Assert.AreEqual(Alertness.Calm, p.Alertness);
        }

        [Test]
        public void Hearing_WithinRadiusMakesSuspiciousAndSetsAssumedPosition()
        {
            var p = new PerceptionModel(new PerceptionSettings());
            Assert.IsFalse(p.Hear(Vector3.zero, new Vector3(0f, 0f, 20f), 10f, 1f), "za daleko");
            Assert.AreEqual(Alertness.Calm, p.Alertness);
            Assert.IsTrue(p.Hear(Vector3.zero, new Vector3(2f, 0f, 2f), 20f, 1f));
            Assert.AreEqual(Alertness.Suspicious, p.Alertness);
            Assert.IsTrue(p.HasContact);
            Assert.AreEqual(new Vector3(2f, 0f, 2f), p.AssumedPosition);
            Assert.Greater(p.Uncertainty(1f), 0f);
        }

        [Test]
        public void Hearing_GunshotCloseByMeansCombat()
        {
            var p = new PerceptionModel(new PerceptionSettings());
            p.Hear(Vector3.zero, new Vector3(0f, 0f, 5f), 60f, 1f, alarm: 2.5f);
            Assert.AreEqual(Alertness.Combat, p.Alertness);
        }

        [Test]
        public void Alertness_MapsToReadyStance()
        {
            Assert.AreEqual(ReadyStance.LowReady, AlertnessLogic.Stance(Alertness.Calm));
            Assert.AreEqual(ReadyStance.HighReady, AlertnessLogic.Stance(Alertness.Suspicious));
            Assert.AreEqual(ReadyStance.Forward, AlertnessLogic.Stance(Alertness.Combat));
        }

        [Test]
        public void StaggeredTimer_OffsetsAndInterval()
        {
            Assert.AreNotEqual(StaggeredTimer.Offset(0, 5, 0.2f), StaggeredTimer.Offset(1, 5, 0.2f));
            Assert.AreEqual(StaggeredTimer.Offset(0, 5, 0.2f), StaggeredTimer.Offset(5, 5, 0.2f), 1e-6f);
            var timer = new StaggeredTimer(0.2f, 0.08f);
            Assert.IsFalse(timer.Due(0.05f));
            Assert.IsTrue(timer.Due(0.08f));
            Assert.IsFalse(timer.Due(0.2f));
            Assert.IsTrue(timer.Due(0.29f));
            Assert.AreEqual(0.21f, timer.Elapsed, 1e-4f);
        }

        // ---------- osłony ----------

        [Test]
        public void Cover_MustFaceThreatAndBeBlocked()
        {
            var s = new CoverSettings();
            var probe = new FakeProbe();
            var facingThreat = new CoverPoint(new Vector3(0f, 0f, 0f), Vector3.forward, false);
            var facingAway = new CoverPoint(new Vector3(0f, 0f, 0f), Vector3.back, false);
            var threat = new Vector3(0f, 0f, 15f);
            Assert.Greater(CoverScorer.Score(facingThreat, Vector3.zero, threat, probe, s), 0f);
            Assert.Less(CoverScorer.Score(facingAway, Vector3.zero, threat, probe, s), 0f);
            probe.BlockedResult = false;
            Assert.Less(CoverScorer.Score(facingThreat, Vector3.zero, threat, probe, s), 0f, "nic nie zasłania");
        }

        [Test]
        public void Cover_PrefersNearerPoint()
        {
            var s = new CoverSettings();
            var points = new[]
            {
                new CoverPoint(new Vector3(8f, 0f, 0f), Vector3.forward, false),
                new CoverPoint(new Vector3(1f, 0f, 0f), Vector3.forward, false),
                new CoverPoint(new Vector3(1f, 0f, 13f), Vector3.forward, false), // za blisko zagrożenia
            };
            int best = CoverScorer.Best(points, Vector3.zero, new Vector3(0f, 0f, 15f), new FakeProbe(), s, out float score);
            Assert.AreEqual(1, best);
            Assert.Greater(score, 0f);
        }

        // ---------- mózg ----------

        private static SoldierContext Calm() => new SoldierContext { Alertness = Alertness.Calm, Rounds = 30, Capacity = 30, SpareMagazines = 3 };

        private static SoldierContext Fight() => new SoldierContext
        {
            Alertness = Alertness.Combat, SeesPlayer = true, HasContact = true, DistanceToAssumed = 15f,
            Rounds = 30, Capacity = 30, SpareMagazines = 3, CoverAvailable = true,
        };

        [Test]
        public void Brain_CalmGuards_CombatShoots()
        {
            var brain = new SoldierBrain(SoldierProfileBuilder.Build().Weights);
            Assert.AreEqual(SoldierAction.Guard, brain.Decide(Calm(), 0f));
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(Fight(), 1f));
        }

        [Test]
        public void Brain_EmptyMagazineReloads_NoSpareNoReload()
        {
            var brain = new SoldierBrain(new SoldierWeights());
            var c = Fight();
            c.Rounds = 0;
            c.CoverAvailable = false;
            Assert.AreEqual(SoldierAction.Reload, brain.Decide(c, 0f));
            var brain2 = new SoldierBrain(new SoldierWeights());
            c.SpareMagazines = 0;
            Assert.IsFalse(brain2.Gate(SoldierAction.Reload, c, 0f));
            Assert.IsFalse(brain2.Gate(SoldierAction.Shoot, c, 0f));
        }

        [Test]
        public void Brain_LostSightUnderFireTakesCover_ThenInvestigatesWithoutCover()
        {
            var brain = new SoldierBrain(new SoldierWeights());
            var c = Fight();
            c.SeesPlayer = false;
            c.UnderFire = true;
            Assert.AreEqual(SoldierAction.TakeCover, brain.Decide(c, 0f));
            var brain2 = new SoldierBrain(new SoldierWeights());
            c.CoverAvailable = false;
            Assert.AreEqual(SoldierAction.Investigate, brain2.Decide(c, 0f));
        }

        [Test]
        public void Brain_SuspiciousInvestigates_UntilArrived()
        {
            var w = new SoldierWeights();
            var brain = new SoldierBrain(w);
            var c = Calm();
            c.Alertness = Alertness.Suspicious;
            c.HasContact = true;
            c.DistanceToAssumed = 10f;
            Assert.AreEqual(SoldierAction.Investigate, brain.Decide(c, 0f));
            c.DistanceToAssumed = w.ArriveDistance * 0.5f;
            Assert.AreEqual(SoldierAction.Guard, brain.Decide(c, 0.2f), "bramka zamknięta: kończy od razu");
        }

        [Test]
        public void Brain_HysteresisKeepsCurrentAction()
        {
            var w = new SoldierWeights { Shoot = 0.8f, TakeCover = 0.7f, CoverUnderFire = 0.2f, ShootExposedUnderFire = 0f, Hysteresis = 0.15f, MinActionSeconds = 0f };
            var brain = new SoldierBrain(w);
            var c = Fight();
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 0f));
            c.UnderFire = true; // osłona 0,9 > strzał 0,8, ale nie o więcej niż histereza
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 1f));
            w.CoverUnderFire = 0.4f; // osłona 1,1 > 0,8 + 0,15
            Assert.AreEqual(SoldierAction.TakeCover, brain.Decide(c, 2f));
        }

        [Test]
        public void Brain_MinActionTimeAndCooldownGate()
        {
            var w = new SoldierWeights { MinActionSeconds = 1f, ShootCooldown = 2f };
            var brain = new SoldierBrain(w);
            var c = Fight();
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 0f));
            c.UnderFire = true;
            c.SeesPlayer = true;
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 0.5f), "za wcześnie na zmianę");
            Assert.AreEqual(SoldierAction.TakeCover, brain.Decide(c, 1.5f));
            Assert.IsTrue(brain.OnCooldown(SoldierAction.Shoot, 2f));
            Assert.IsFalse(brain.Gate(SoldierAction.Shoot, c, 2f));
            Assert.IsTrue(brain.Gate(SoldierAction.Shoot, c, 4f));
        }

        [Test]
        public void Brain_InterruptEndsBurstFromCover()
        {
            var brain = new SoldierBrain(new SoldierWeights { ShootCooldown = 1.2f });
            var c = Fight();
            c.InCover = true;
            c.CoverAvailable = false;
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 0f));
            brain.Interrupt(1f);
            Assert.AreEqual(SoldierAction.Guard, brain.Decide(c, 1.1f), "za osłoną: trzyma pozycję");
            Assert.AreEqual(SoldierAction.Shoot, brain.Decide(c, 2.5f));
        }

        [Test]
        public void Ammo_FireAndReload()
        {
            var ammo = new EnemyAmmo(30, 2, 1);
            Assert.IsTrue(ammo.Fire());
            Assert.IsTrue(ammo.Fire());
            Assert.IsFalse(ammo.Fire());
            Assert.AreEqual(0, ammo.Reload());
            Assert.AreEqual(30, ammo.Rounds);
            Assert.AreEqual(0, ammo.Spare);
            ammo.Fire();
            Assert.AreEqual(-1, ammo.Reload());
        }

        // ---------- dyrektor walki ----------

        private static CombatDirector Director(DirectorSettings s = null, int seed = 1) => new CombatDirector(s ?? new DirectorSettings(), new System.Random(seed));

        [Test]
        public void Director_FirstShotAfterSpottingMisses()
        {
            var s = new DirectorSettings { MinHitChance = 1f, MaxHitChance = 1f, MinFalloff = 1f };
            var d = Director(s);
            int a = d.Register();
            d.NoteSeen(0f);
            Assert.AreEqual(ShotOutcome.Warning, d.Decide(a, 0f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(a, 0.2f, 10f).Outcome);
            d.Spotted(a); // zgubił i znów wypatrzył
            Assert.AreEqual(ShotOutcome.Warning, d.Decide(a, 0.4f, 10f).Outcome);
        }

        [Test]
        public void Director_BreatherAfterHit()
        {
            var s = new DirectorSettings { MinHitChance = 1f, MaxHitChance = 1f, MinFalloff = 1f, HitCooldown = 8f };
            var d = Director(s);
            int a = d.Register();
            d.Decide(a, 0f, 10f);
            d.ReportHit(1f);
            Assert.AreEqual(ShotOutcome.Breather, d.Decide(a, 5f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(a, 9.5f, 10f).Outcome);
        }

        [Test]
        public void Director_AtMostTwoAttackers_OthersSuppress()
        {
            var s = new DirectorSettings { MinHitChance = 1f, MaxHitChance = 1f, MinFalloff = 1f, MaxAttackers = 2 };
            var d = Director(s);
            int a = d.Register(), b = d.Register(), c = d.Register();
            foreach (var id in new[] { a, b, c }) d.Decide(id, 0f, 10f); // ostrzeżenia
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(a, 0.1f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(b, 0.1f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Suppress, d.Decide(c, 0.1f, 10f).Outcome);
            d.Release(a);
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(c, 0.2f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Suppress, d.Decide(a, 0.3f, 10f).Outcome);
            Assert.AreEqual(ShotOutcome.Hit, d.Decide(a, 0.2f + s.TokenLease + 0.5f, 10f).Outcome, "żetony wygasły");
        }

        [Test]
        public void Director_AccuracyRampsWithExposure()
        {
            var s = new DirectorSettings();
            var d = Director(s);
            Assert.AreEqual(0f, d.Exposure(0f));
            for (float t = 0f; t <= 10f; t += 0.2f) d.NoteSeen(t);
            Assert.AreEqual(10f, d.Exposure(10f), 0.21f);
            Assert.AreEqual(s.MaxHitChance, d.HitChance(10f, 5f), 1e-4f);
            var fresh = Director(s);
            fresh.NoteSeen(0f);
            Assert.AreEqual(s.MinHitChance, fresh.HitChance(0f, 5f), 1e-4f);
            Assert.Less(d.HitChance(10f, 50f), d.HitChance(10f, 5f), "daleko trudniej");
            d.NoteSeen(20f); // przerwa dłuższa niż ExposureGap
            Assert.AreEqual(0f, d.Exposure(20f), 1e-4f);
        }

        [Test]
        public void Director_SeededRollsAreRepeatable()
        {
            string Run()
            {
                var d = Director(new DirectorSettings(), seed: 42);
                int a = d.Register();
                var result = "";
                for (int i = 0; i < 40; i++)
                {
                    float t = i * 0.3f;
                    d.NoteSeen(t);
                    result += d.Decide(a, t, 10f).IsHit ? "1" : "0";
                }
                return result;
            }
            string first = Run();
            Assert.AreEqual(first, Run());
            Assert.AreEqual('0', first[0], "pierwszy strzał chybia");
        }

        [Test]
        public void NearMiss_NeverCloserThanMinimum()
        {
            var aim = new Vector3(1f, 1f, 1f);
            Assert.AreEqual(0.45f, Vector3.Distance(aim, NearMiss.Point(aim, Vector3.zero, 0.45f)), 1e-4f);
            Assert.AreEqual(0.45f, Vector3.Distance(aim, NearMiss.Point(aim, new Vector3(0.1f, 0f, 0f), 0.45f)), 1e-4f);
            Assert.AreEqual(0.8f, Vector3.Distance(aim, NearMiss.Point(aim, new Vector3(0f, 0.8f, 0f), 0.45f)), 1e-4f);
        }

        [Test]
        public void Profile_GeneratedHasSaneDefaults()
        {
            var p = SoldierProfileBuilder.Build();
            Assert.Greater(p.ThinkRate, 0f);
            Assert.Greater(p.Weights.Shoot, p.Weights.Guard);
            Assert.Greater(p.Perception.SightRange, p.Perception.CloseRange);
            Object.DestroyImmediate(p);
        }
    }
}
