using NUnit.Framework;
using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    public class ReachPathTests
    {
        private ReachSettings _s;

        [SetUp]
        public void SetUp() => _s = new ReachSettings();

        [Test]
        public void Opening_IsOnTopEdge_OutsideOfPouch()
        {
            // Ładownica na prawym boku: +Z klocka w prawo (od ciała), +Y w górę.
            var rot = Quaternion.LookRotation(Vector3.right, Vector3.up);
            var o = ReachPath.OpeningOf(new Vector3(0.2f, 1.1f, 0f), rot, new Vector3(0.1f, 0.16f, 0.06f));
            Assert.AreEqual(1.18f, o.Point.y, 1e-4f, "górna krawędź");
            Assert.AreEqual(0.23f, o.Point.x, 1e-4f, "zewnętrzna ścianka");
            Assert.That(Vector3.Dot(o.Normal, Vector3.right), Is.GreaterThan(0.99f));
            Vector3 approach = ReachPath.Approach(o, _s), wrist = ReachPath.WristAt(o, _s);
            Assert.That(approach.x, Is.GreaterThan(wrist.x + 0.05f), "podejście z zewnątrz, nie od ciała");
            Assert.That(wrist.y, Is.GreaterThan(o.Point.y), "nadgarstek nad otworem (palce w kieszeni)");
        }

        [Test]
        public void Path_StartsAndEndsAtGivenPoints()
        {
            var start = new Vector3(-0.05f, 1.3f, 0.45f);
            var approach = new Vector3(-0.3f, 1.05f, 0.05f);
            var goal = new Vector3(-0.22f, 1.0f, 0.02f);
            Assert.That(Vector3.Distance(ReachPath.Evaluate(start, approach, goal, 0f, _s), start), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(ReachPath.Evaluate(start, approach, goal, _s.ApproachShare, _s), approach), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(ReachPath.Evaluate(start, approach, goal, 1f, _s), goal), Is.LessThan(1e-5f));
        }

        [Test]
        public void Path_ToKidneyPouch_GoesAroundTorso_NotThroughIt()
        {
            // Lewa dłoń z łoża (przód) do ładownicy na lewej nerce: prosta przeszłaby przez tułów.
            var start = new Vector3(-0.05f, 1.3f, 0.45f);
            var o = ReachPath.OpeningAt(new Vector3(-0.14f, 1.0f, -0.17f));
            Vector3 approach = ReachPath.Approach(o, _s), goal = ReachPath.WristAt(o, _s);
            Vector3 straightMid = (start + approach) * 0.5f;
            Assert.That(new Vector2(straightMid.x, straightMid.z).magnitude, Is.LessThan(_s.BodyRadius), "prosta tnie tułów");
            float minRadius = float.MaxValue;
            for (int i = 4; i <= 16; i++)
            {
                var p = ReachPath.Evaluate(start, approach, goal, i / 24f, _s);
                minRadius = Mathf.Min(minRadius, new Vector2(p.x, p.z).magnitude);
            }
            Assert.That(minRadius, Is.GreaterThan(_s.BodyRadius * 0.9f), "łuk omija tułów");
        }

        [Test]
        public void Duration_GrowsWithDistance_WithinLimits()
        {
            var o = ReachPath.OpeningAt(new Vector3(-0.15f, 1.15f, 0.16f));
            Vector3 approach = ReachPath.Approach(o, _s), goal = ReachPath.WristAt(o, _s);
            float near = ReachPath.Length(new Vector3(-0.15f, 1.3f, 0.4f), approach, goal, _s);
            float far = ReachPath.Length(new Vector3(0.1f, 1.45f, 0.6f), approach, goal, _s);
            Assert.That(far, Is.GreaterThan(near));
            Assert.That(ReachPath.Duration(far, _s), Is.GreaterThan(ReachPath.Duration(near, _s)));
            Assert.AreEqual(_s.MinTime, ReachPath.Duration(0f, _s), 1e-5f);
            Assert.AreEqual(_s.MaxTime, ReachPath.Duration(10f, _s), 1e-5f);
        }

        [Test]
        public void Check_FrontSideKidneyAndOutOfReach()
        {
            var shoulder = new Vector3(-0.18f, 1.45f, 0f);
            const float arm = 0.62f;
            Assert.AreEqual(ReachVerdict.Front, ReachPath.Check(new Vector3(-0.1f, 1.2f, 0.2f), shoulder, arm, Hand.Left, _s), "przód");
            Assert.AreEqual(ReachVerdict.Front, ReachPath.Check(new Vector3(-0.24f, 1.0f, 0f), shoulder, arm, Hand.Left, _s), "bok");
            Assert.AreEqual(ReachVerdict.Behind, ReachPath.Check(new Vector3(-0.14f, 1.02f, -0.18f), shoulder, arm, Hand.Left, _s), "nerka");
            Assert.AreEqual(ReachVerdict.OutOfReach, ReachPath.Check(new Vector3(-0.08f, 1.35f, -0.18f), shoulder, arm, Hand.Left, _s), "łopatka");
            Assert.AreEqual(ReachVerdict.OutOfReach, ReachPath.Check(new Vector3(0.12f, 1.0f, -0.18f), shoulder, arm, Hand.Left, _s), "druga strona kręgosłupa");
            Assert.AreEqual(ReachVerdict.OutOfReach, ReachPath.Check(new Vector3(-0.1f, 0.6f, 0.2f), shoulder, arm, Hand.Left, _s), "za nisko (kostka)");
        }

        [Test]
        public void ElbowHint_BehindPouch_OutAndBack_FrontPouch_NoWeight()
        {
            var shoulder = new Vector3(0.18f, 1.45f, 0f);
            var (hint, weight) = ReachPath.ElbowHint(shoulder, new Vector3(0.14f, 1.0f, -0.18f), Hand.Right, _s);
            Assert.That(weight, Is.GreaterThan(0.9f));
            Assert.That(hint.x, Is.GreaterThan(shoulder.x + 0.15f), "łokieć w bok");
            Assert.That(hint.y, Is.LessThan(shoulder.y), "łokieć poniżej barku");
            Assert.That(hint.z, Is.LessThan(shoulder.z - 0.2f), "łokieć do tyłu");
            Assert.AreEqual(0f, ReachPath.ElbowHint(shoulder, new Vector3(0.1f, 1.1f, 0.2f), Hand.Right, _s).weight, 1e-5f);
        }

        [Test]
        public void ChooseHand_BusyClockHand_GivesOtherFreeHand()
        {
            Assert.AreEqual(Hand.Left, ReachPath.ChooseHand(Hand.Left, false, false));
            Assert.AreEqual(Hand.Right, ReachPath.ChooseHand(Hand.Left, true, false));
            Assert.AreEqual(Hand.Left, ReachPath.ChooseHand(Hand.Right, false, true));
            Assert.IsNull(ReachPath.ChooseHand(Hand.Right, true, true));
        }

        [Test]
        public void HandRotation_FrontPouch_MatchesPalmToBody()
        {
            var o = new PocketOpening(Vector3.zero, Vector3.forward, Vector3.up);
            var r = ReachPath.HandRotation(o, HandPoses.Palm(Hand.Left));
            Assert.That(Quaternion.Angle(r, HandPoses.Palm(Hand.Left)), Is.LessThan(0.01f));
        }
    }

    public class BodyTouchTests
    {
        private BodyTouchSettings _s;
        private const float Stature = 1.8f;

        [SetUp]
        public void SetUp() => _s = new BodyTouchSettings();

        [Test]
        public void SurfacePoint_RoundTrips()
        {
            var p = new SurfacePoint(-60f, 1.1f);
            var (point, normal) = BodyTouch.PointOf(p, Stature, 0.05f);
            var back = BodyTouch.ToSurface(point);
            Assert.AreEqual(p.Angle, back.Angle, 2f);
            Assert.AreEqual(p.Height, back.Height, 1e-4f);
            Assert.That(Vector3.Dot(normal, new Vector3(point.x, 0f, point.z).normalized), Is.GreaterThan(0.9f), "normalna od ciała");
            Assert.That(new Vector2(point.x, point.z).magnitude, Is.GreaterThan(0.15f));
        }

        [Test]
        public void Step_MovesAroundAndUp_AndClamps()
        {
            var p = new SurfacePoint(0f, 1.1f);
            var right = BodyTouch.Step(p, new Vector2(50f, 0f), Stature, _s);
            Assert.That(right.Angle, Is.GreaterThan(5f), "mysz w prawo: dłoń w prawo");
            var up = BodyTouch.Step(p, new Vector2(0f, 40f), Stature, _s);
            Assert.That(up.Height, Is.GreaterThan(p.Height));
            var far = BodyTouch.Step(p, new Vector2(100000f, -100000f), Stature, _s);
            Assert.AreEqual(_s.MaxAngle, far.Angle, 1e-3f);
            Assert.AreEqual(_s.MinHeight * Stature, far.Height, 1e-3f);
        }

        [Test]
        public void PocketUnder_StackedPouches_HeightDecides()
        {
            // Dwie ładownice jedna nad drugą na lewym boku klatki.
            var pockets = new[] { new SurfacePoint(-70f, 1.20f), new SurfacePoint(-70f, 1.06f) };
            Assert.AreEqual(0, BodyTouch.PocketUnder(new SurfacePoint(-70f, 1.21f), pockets, -1, Stature, _s));
            Assert.AreEqual(1, BodyTouch.PocketUnder(new SurfacePoint(-70f, 1.05f), pockets, -1, Stature, _s));
            Assert.AreEqual(-1, BodyTouch.PocketUnder(new SurfacePoint(60f, 1.1f), pockets, -1, Stature, _s), "dłoń daleko: nic");
        }

        [Test]
        public void PocketUnder_Hysteresis_KeepsCurrentNearEdge()
        {
            var pockets = new[] { new SurfacePoint(0f, 1.2f) };
            float justOutside = 1.2f + _s.PickRadius * 1.15f;
            Assert.AreEqual(-1, BodyTouch.PocketUnder(new SurfacePoint(0f, justOutside), pockets, -1, Stature, _s));
            Assert.AreEqual(0, BodyTouch.PocketUnder(new SurfacePoint(0f, justOutside), pockets, 0, Stature, _s));
        }

        [Test]
        public void HandFor_UsesClockWithHysteresis()
        {
            Assert.AreEqual(Hand.Left, BodyTouch.HandFor(0f, Hand.Left, 45f, 10f));
            Assert.AreEqual(Hand.Left, BodyTouch.HandFor(50f, Hand.Left, 45f, 10f), "przy granicy zostaje lewa");
            Assert.AreEqual(Hand.Right, BodyTouch.HandFor(60f, Hand.Left, 45f, 10f));
            Assert.AreEqual(Hand.Right, BodyTouch.HandFor(40f, Hand.Right, 45f, 10f), "przy granicy zostaje prawa");
            Assert.AreEqual(Hand.Left, BodyTouch.HandFor(-120f, Hand.Right, 45f, 10f), "tył lewej strony");
        }
    }

    public class BoardCursorTests
    {
        private static List<SchematicMarker> Markers() => new List<SchematicMarker>
        {
            new SchematicMarker { Point = new Vector2(-0.1f, 0.70f) }, // ładownica wyżej
            new SchematicMarker { Point = new Vector2(-0.1f, 0.62f) }, // ładownica niżej, ta sama kolumna
            new SchematicMarker { Point = new Vector2(0.12f, 0.55f) },
        };

        [Test]
        public void MarkerAt_PicksNearestWithinRadius_StackedPouchesSeparate()
        {
            var m = Markers();
            Assert.AreEqual(0, BodySchematic.MarkerAt(m, new Vector2(-0.1f, 0.71f), -1));
            Assert.AreEqual(1, BodySchematic.MarkerAt(m, new Vector2(-0.1f, 0.61f), -1));
            Assert.AreEqual(-1, BodySchematic.MarkerAt(m, new Vector2(0.3f, 0.3f), -1));
        }

        [Test]
        public void MarkerAt_KeepsCurrentNearEdge()
        {
            var m = Markers();
            var p = new Vector2(0.12f + BodySchematic.CursorRadius * 1.2f, 0.55f);
            Assert.AreEqual(-1, BodySchematic.MarkerAt(m, p, -1));
            Assert.AreEqual(2, BodySchematic.MarkerAt(m, p, 2));
        }

        [Test]
        public void MoveCursor_StaysOnBoard()
        {
            var c = BodySchematic.MoveCursor(BodySchematic.CursorStart, new Vector2(5f, -5f));
            Assert.AreEqual(0.5f, c.x, 1e-5f);
            Assert.AreEqual(0f, c.y, 1e-5f);
        }
    }
}
