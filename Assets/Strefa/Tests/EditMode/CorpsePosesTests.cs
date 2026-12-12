using System.Linq;
using NUnit.Framework;
using Strefa.Enemies;
using Strefa.Inventory;

namespace Strefa.Tests
{
    /// <summary>Przeszukanie ciała jak plecaka: która kieszeń jest pod ręką w której pozie i miejsca, gdzie gracz klęka.</summary>
    public class CorpsePosesTests
    {
        [Test]
        public void BackPouch_HiddenOnBack_ReachableOnBellyAndSides()
        {
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.Back, 0f, CorpsePose.Back), "na plecach ładownica tylna leży pod ciałem");
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Back, 0f, CorpsePose.Belly));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Back, 0f, CorpsePose.LeftSide));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Back, 0f, CorpsePose.RightSide));
        }

        [Test]
        public void ChestPouch_HiddenOnBelly()
        {
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Chest, 0f, CorpsePose.Back));
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.Chest, 0f, CorpsePose.Belly), "na brzuchu przód leży na ziemi");
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.Abdomen, 0f, CorpsePose.Belly));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Chest, 0f, CorpsePose.LeftSide));
        }

        [Test]
        public void SidePockets_HiddenOnTheirSide()
        {
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.LeftThigh, 0f, CorpsePose.LeftSide));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.LeftThigh, 0f, CorpsePose.RightSide));
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.RightThigh, 0f, CorpsePose.RightSide));
            // Kieszenie na biodrach: boczna wg odsunięcia od osi, środkowa to przód.
            Assert.AreEqual(CorpseFace.Left, CorpsePoses.FaceOf(BodyZone.Hips, -0.15f));
            Assert.AreEqual(CorpseFace.Right, CorpsePoses.FaceOf(BodyZone.Hips, 0.15f));
            Assert.AreEqual(CorpseFace.Front, CorpsePoses.FaceOf(BodyZone.Hips, 0.02f));
            Assert.IsFalse(CorpsePoses.Accessible(BodyZone.Hips, 0.15f, CorpsePose.RightSide));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Hips, 0.15f, CorpsePose.Back));
            Assert.IsTrue(CorpsePoses.Accessible(BodyZone.Head, 0f, CorpsePose.Belly), "głowa zawsze pod ręką");
        }

        [Test]
        public void Rotation_CyclesAllPoses_AndRevealsHidden()
        {
            var seen = new System.Collections.Generic.HashSet<CorpsePose>();
            var pose = CorpsePose.Back;
            for (int i = 0; i < CorpsePoses.Count; i++) { seen.Add(pose); pose = CorpsePoses.Next(pose); }
            Assert.AreEqual(CorpsePoses.Count, seen.Count);
            Assert.AreEqual(CorpsePose.Back, pose, "pełny obrót wraca na plecy");
            Assert.AreEqual(CorpsePose.Back, CorpsePoses.Next(CorpsePoses.Next(CorpsePose.Back), -1));
            Assert.AreEqual(CorpsePose.LeftSide, CorpsePoses.Revealing(BodyZone.Back, 0f, CorpsePose.Back), "pierwszy obrót odsłania plecy");
            Assert.AreEqual(CorpsePose.Back, CorpsePoses.Revealing(BodyZone.Chest, 0f, CorpsePose.Back));
        }

        [Test]
        public void LeanPoints_FourAroundBody_CounterClockwise_Deterministic()
        {
            foreach (CorpsePose pose in System.Enum.GetValues(typeof(CorpsePose)))
            {
                var points = CorpsePoses.LeanPoints(pose);
                Assert.AreEqual(4, points.Count);
                Assert.AreEqual(points.Count, points.Select(p => p.Name).Distinct().Count(), "nazwy miejsc różne");
                var head = points.Single(p => p.Name == "przy głowie");
                var legs = points.Single(p => p.Name == "przy nogach");
                Assert.Greater(head.Along, 0.9f);
                Assert.Less(legs.Along, -0.9f);
                Assert.Greater(points[0].Side, 0.5f);
                Assert.Less(points[2].Side, -0.5f);
                // Kolejność przeciwnie do wskazówek zegara: kąty rosną (punkt przy nogach domyka koło).
                Assert.Less(points[0].Angle, points[1].Angle);
                Assert.Less(points[1].Angle, points[2].Angle);
                Assert.Less(points[3].Angle, points[0].Angle);
                Assert.IsTrue(points.Select(p => p.Side).SequenceEqual(CorpsePoses.LeanPoints(pose).Select(p => p.Side)), "te same miejsca przy kolejnym wywołaniu");
            }
            Assert.AreEqual("przy lewym boku", CorpsePoses.LeanPoints(CorpsePose.Back)[0].Name, "na plecach: w prawo od osi leży jego lewy bok");
            Assert.AreEqual("od przodu", CorpsePoses.LeanPoints(CorpsePose.LeftSide)[0].Name);
            Assert.AreEqual("od przodu", CorpsePoses.LeanPoints(CorpsePose.RightSide)[2].Name);
        }

        [Test]
        public void LeanPoints_NearestAndStepAround()
        {
            var points = CorpsePoses.LeanPoints(CorpsePose.Back);
            Assert.AreEqual(1, CorpsePoses.Nearest(points, 0.1f, 2f), "gracz za głową klęka przy głowie");
            Assert.AreEqual(2, CorpsePoses.Nearest(points, -1.5f, 0f));
            Assert.AreEqual(-1, CorpsePoses.Nearest(new CorpseLeanPoint[0], 0f, 0f));
            Assert.AreEqual(1, CorpsePoses.Step(0, 4, 1));
            Assert.AreEqual(3, CorpsePoses.Step(0, 4, -1));
            Assert.AreEqual(0, CorpsePoses.Step(3, 4, 1));
        }
    }
}
