using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Devices;
using Strefa.Editor.Hideout;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Rozbieranie do poziomu field strip i czyszczenie części (stacja w hideoucie), dane M4A1.</summary>
    public class CleaningTests
    {
        private WeaponPartCatalog _c;
        private FieldStripProcedure _p;
        private DeviceAssembly _gun;
        private CleaningSession _s;

        [SetUp]
        public void SetUp()
        {
            _c = WeaponPartCatalogBuilder.Build();
            _p = FieldStripCatalogBuilder.Build()[0];
            _gun = _c.Presets[1].Build();
            Soil(_gun, 0.8f);
            _s = new CleaningSession(_p, _gun);
        }

        private static void Soil(DeviceAssembly a, float dirt)
        {
            foreach (var c in Conditions(a)) c.Dirt = dirt;
        }

        private static IEnumerable<PartConditionState> Conditions(DeviceAssembly a) =>
            a.Layout().Select(p => p.Item.GetState<PartConditionState>()).Where(c => c != null);

        private float Dirt(string path) => _gun.Find(path).GetState<PartConditionState>().Dirt;

        private void StripAll()
        {
            foreach (var step in _p.Steps) Assert.IsTrue(_s.Strip.TryDo(step.Id, out var why), $"{step.Id}: {why}");
        }

        /// <summary>Szoruje część ruchami tam i z powrotem w środku jej prostokąta.</summary>
        private void Scrub(CleanJob job, int strokes)
        {
            _s.SelectTool(job.Tool);
            var r = _s.RectOf(job.PartId);
            float half = CleaningSession.StrokeLengthFor(r) * 0.55f;
            Vector2 a = r.center - Vector2.right * half, b = r.center + Vector2.right * half;
            Assert.IsTrue(_s.PressPart(job.PartId, a), $"{job.Id}: {_s.Message}");
            for (int i = 0; i < strokes; i++) _s.Drag(i % 2 == 0 ? b : a, 0.1f);
            _s.Release();
        }

        // ---------- Dane ----------

        [Test]
        public void Procedure_FitsWholeAr15Family_ByItsLowerReceiver()
        {
            foreach (var preset in new[] { _c.Presets[0], _c.Presets[1] })
                Assert.IsTrue(_p.Fits(preset.Build()), preset.DisplayName);
            Assert.IsFalse(_p.Fits(null));
        }

        [Test]
        public void Procedure_ReferencesOnlyExistingPartsStepsAndJobs()
        {
            CollectionAssert.IsEmpty(_p.Validate());
        }

        [Test]
        public void EveryDirtyPartOfM4A1_HasACleaningJob()
        {
            foreach (var p in _gun.Layout())
                if (p.Item.GetState<PartConditionState>() != null)
                    Assert.IsTrue(_p.Jobs.Any(j => j.Path == p.Path), $"Brak czyszczenia dla {p.Path}");
        }

        [Test]
        public void EveryPart_StaysOnTheBoard_AndLooseOnesDoNotOverlap()
        {
            StripAll();
            var board = new Rect(0f, 0f, CleaningSession.BoardWidth, 1f);
            var visible = _p.Parts.Where(p => _s.IsVisible(p.Id)).ToList();
            foreach (var p in visible)
            {
                var r = _s.RectOf(p.Id);
                Assert.IsTrue(board.Contains(r.min) && board.Contains(r.max - Vector2.one * 0.001f), $"{p.Id} poza matą: {r}");
            }
            foreach (var a in visible)
                foreach (var b in visible)
                    if (string.CompareOrdinal(a.Id, b.Id) < 0 && a.Parent != b.Id && b.Parent != a.Id)
                        Assert.IsFalse(_s.RectOf(a.Id).Overlaps(_s.RectOf(b.Id)), $"{a.Id} zasłania {b.Id}");
        }

        // ---------- Kolejność ----------

        [Test]
        public void Step_OutOfOrder_IsRefused_WithTheMissingStepNamed()
        {
            Assert.IsFalse(_s.Strip.TryDo("carrier", out var why));
            StringAssert.Contains(_p.Step("split").Label, why);
            Assert.IsTrue(_s.Strip.IsAssembled);
        }

        [Test]
        public void Reassembly_IsRefused_WhileALaterStepIsStillUndone()
        {
            StripAll();
            Assert.IsFalse(_s.Strip.TryUndo("carrier", out var why));
            Assert.IsNotEmpty(why);
            Assert.IsTrue(_s.Strip.TryUndo("extractor", out _));
            Assert.IsTrue(_s.Strip.TryUndo("bolt", out _));
        }

        [Test]
        public void ReversedOrder_AssemblesTheWholeWeapon()
        {
            StripAll();
            for (int i = _p.Steps.Count - 1; i >= 0; i--)
                Assert.IsTrue(_s.Strip.TryUndo(_p.Steps[i].Id, out var why), why);
            Assert.IsTrue(_s.Strip.IsAssembled);
        }

        [Test]
        public void ChildPart_MovesWithItsParent_UntilTakenOff()
        {
            var home = _s.RectOf("barrel");
            foreach (var id in new[] { "mag", "check", "pin_rear", "pin_front", "split" }) Assert.IsTrue(_s.Strip.TryDo(id, out _));
            Vector2 upper = _s.RectOf("upper").position - _p.Part("upper").Home.position;
            Assert.Greater(upper.magnitude, 0.05f);
            Assert.That(Vector2.Distance(_s.RectOf("barrel").position - home.position, upper), Is.LessThan(1e-4f));
        }

        [Test]
        public void InternalPart_IsHidden_UntilExposed()
        {
            Assert.IsFalse(_s.IsVisible("bolt"));
            foreach (var id in new[] { "mag", "check", "pin_rear", "pin_front", "split", "carrier" }) Assert.IsTrue(_s.Strip.TryDo(id, out _));
            Assert.IsTrue(_s.IsVisible("bolt"));
        }

        // ---------- Gesty ----------

        [Test]
        public void Push_NeedsHoldingToTheEnd()
        {
            var g = new StripGesture(new StripStep { Motion = StripMotion.Push, Amount = 0.5f }, Vector2.zero, false);
            g.Advance(Vector2.zero, Vector2.zero, 0.3f);
            Assert.IsFalse(g.Done);
            g.Release();
            Assert.AreEqual(0f, g.Progress);
            g.Advance(Vector2.zero, Vector2.zero, 0.3f);
            g.Advance(Vector2.zero, Vector2.zero, 0.3f);
            Assert.IsTrue(g.Done);
        }

        [Test]
        public void Slide_CountsOnlyMovementAlongItsDirection_AndReversesWhenAssembling()
        {
            var step = new StripStep { Motion = StripMotion.Slide, Direction = Vector2.left, Amount = 0.2f };
            var g = new StripGesture(step, Vector2.zero, false);
            g.Advance(Vector2.zero, new Vector2(0f, 0.5f), 0.1f);
            Assert.AreEqual(0f, g.Progress, 1e-5f);
            g.Advance(Vector2.zero, new Vector2(-0.1f, 0f), 0.1f);
            Assert.AreEqual(0.5f, g.Progress, 1e-4f);
            var back = new StripGesture(step, Vector2.zero, true);
            back.Advance(Vector2.zero, new Vector2(0.2f, 0f), 0.1f);
            Assert.IsTrue(back.Done);
        }

        [Test]
        public void Turn_CountsAngleAroundThePart()
        {
            var g = new StripGesture(new StripStep { Motion = StripMotion.Turn, Amount = 90f }, Vector2.zero, false);
            g.Advance(new Vector2(0.1f, 0f), new Vector2(0.0707f, 0.0707f), 0.1f);
            Assert.AreEqual(0.5f, g.Progress, 0.01f);
            g.Advance(new Vector2(0.0707f, 0.0707f), new Vector2(0f, 0.1f), 0.1f);
            Assert.Greater(g.Progress, 0.98f);
        }

        [Test]
        public void Spring_PulledTooFast_SlipsBack_WithoutDamage()
        {
            var step = new StripStep { Motion = StripMotion.Spring, Direction = Vector2.left, Amount = 0.3f };
            var g = new StripGesture(step, Vector2.zero, false);
            g.Advance(Vector2.zero, new Vector2(-0.05f, 0f), 0.2f);
            Assert.Greater(g.Progress, 0f);
            g.Advance(new Vector2(-0.05f, 0f), new Vector2(-0.25f, 0f), 0.02f);
            Assert.IsTrue(g.Slipped);
            Assert.AreEqual(0f, g.Progress);
        }

        [Test]
        public void MouseGesture_TakesTheMagazineOut_AndPutsItBack()
        {
            var step = _p.Step("mag");
            Vector2 at = _s.RectOf("mag").center;
            Assert.IsTrue(_s.Press(at), _s.Message);
            _s.Drag(at + step.Direction * step.Amount * 1.1f, 0.2f);
            Assert.IsTrue(_s.Strip.IsDone("mag"));
            _s.Release();

            _s.Assembling = true;
            at = _s.RectOf("mag").center;
            Assert.IsTrue(_s.Press(at), _s.Message);
            _s.Drag(at - step.Direction * step.Amount * 1.1f, 0.2f);
            Assert.IsFalse(_s.Strip.IsDone("mag"));
        }

        [Test]
        public void EveryStep_IsReachableWithTheMouse_InOrder()
        {
            foreach (var step in _p.Steps)
            {
                var r = _s.RectOf(step.PartId);
                bool found = false;
                for (int x = 1; x < 10 && !found; x++)
                    for (int y = 1; y < 10 && !found; y++)
                    {
                        found = _s.Press(new Vector2(r.x + r.width * x / 10f, r.y + r.height * y / 10f)) && _s.ActiveStep == step;
                        _s.Release();
                    }
                Assert.IsTrue(found, $"{step.Id}: części {step.PartId} nie da się złapać myszą ({_s.Message})");
                Assert.IsTrue(_s.Strip.TryDo(step.Id, out var why), why);
            }
        }

        // ---------- Czyszczenie ----------

        [Test]
        public void Job_IsRefused_UntilThePartIsExposed()
        {
            _s.SelectTool(_p.Job("bolt").Tool);
            Assert.IsFalse(_s.PressPart("bolt", _s.RectOf("bolt").center));
            Assert.IsNotEmpty(_s.Message);
        }

        [Test]
        public void WrongTool_IsRefused_AndLeavesDirt()
        {
            StripAll();
            _s.SelectTool(CleanTool.BoreBrush);
            Assert.IsFalse(_s.PressPart("spring", _s.RectOf("spring").center));
            Assert.AreEqual(0.8f, Dirt("buffer/spring"), 1e-5f);
        }

        [Test]
        public void Oil_ComesAfterCleaning()
        {
            StripAll();
            _s.SelectTool(CleanTool.Oil);
            Assert.IsFalse(_s.PressPart("carrier", _s.RectOf("carrier").center));
            StringAssert.Contains(_p.Job("carrier").Label, _s.Message);
        }

        [Test]
        public void Strokes_RemoveDirtOfThatPartOnly_BitByBit()
        {
            StripAll();
            var job = _p.Job("pin");
            Scrub(job, 1);
            float after = Dirt(job.Path);
            Assert.That(after, Is.LessThan(0.8f).And.GreaterThan(0f));
            Assert.AreEqual(0.8f, Dirt("buffer/spring"), 1e-5f);
            Scrub(job, job.Strokes);
            Assert.AreEqual(0f, Dirt(job.Path), 1e-4f);
        }

        [Test]
        public void AllJobs_LeaveTheWeaponClean()
        {
            StripAll();
            foreach (var job in _p.Jobs) Scrub(job, job.Strokes + 1);
            foreach (var c in Conditions(_gun)) Assert.AreEqual(0f, c.Dirt, 1e-4f);
        }

        [Test]
        public void EveryJob_CanBeStartedWithTheMouse()
        {
            StripAll();
            foreach (var job in _p.Jobs)
            {
                _s.SelectTool(job.Tool);
                var r = _s.RectOf(job.PartId);
                bool found = false;
                for (int x = 1; x < 20 && !found; x++)
                {
                    found = _s.Press(new Vector2(r.x + r.width * x / 20f, r.center.y)) && _s.ActiveJob == job;
                    _s.Release();
                }
                Assert.IsTrue(found, $"{job.Id}: {_s.Message}");
                Scrub(job, job.Strokes + 1);
            }
        }

        [Test]
        public void HoldingStill_CleansNothing()
        {
            StripAll();
            _s.SelectTool(_p.Job("pin").Tool);
            var at = _s.RectOf("firing_pin").center;
            Assert.IsTrue(_s.PressPart("firing_pin", at), _s.Message);
            for (int i = 0; i < 50; i++) _s.Drag(at, 0.1f);
            Assert.AreEqual(0.8f, Dirt("upper/bolt/firing_pin"), 1e-5f);
        }

        [Test]
        public void OneLongPull_IsOneStroke()
        {
            StripAll();
            var job = _p.Job("bore_brush");
            _s.SelectTool(job.Tool);
            var r = _s.RectOf("barrel");
            Assert.IsTrue(_s.PressPart("barrel", new Vector2(r.xMin, r.center.y)), _s.Message);
            for (int i = 1; i <= 6; i++) _s.Drag(new Vector2(r.xMin + 0.11f * i, r.center.y), 0.05f);
            Assert.AreEqual(1f / job.Strokes, _s.JobProgress(job), 1e-4f);
        }

        [Test]
        public void Finish_AssemblesTheWeapon_AndKeepsWearUntouched()
        {
            _gun.Find("upper/bolt").GetState<PartConditionState>().Wear = 0.3f;
            StripAll();
            Scrub(_p.Job("pin"), 9);
            string result = _s.Finish();
            Assert.IsTrue(_s.Strip.IsAssembled);
            Assert.IsNotEmpty(result);
            Assert.AreEqual(0.3f, _gun.Find("upper/bolt").GetState<PartConditionState>().Wear, 1e-5f);
            Assert.AreEqual(0.8f, Dirt("upper/bolt"), 1e-5f);
        }

        [Test]
        public void CleanAll_WithTheSkill_SkipsTheMinigame()
        {
            StripAll();
            _s.CleanAll();
            Assert.IsTrue(_s.Strip.IsAssembled);
            foreach (var c in Conditions(_gun)) Assert.AreEqual(0f, c.Dirt);
        }
    }
}
