using NUnit.Framework;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Tests
{
    public class TwoBoneIKTests
    {
        private GameObject _root;
        private Transform _a, _b, _c;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("IKTest");
            _a = new GameObject("Upper").transform; _a.SetParent(_root.transform, false);
            _b = new GameObject("Lower").transform; _b.SetParent(_a, false); _b.localPosition = new Vector3(0.3f, 0f, 0f);
            _c = new GameObject("Hand").transform; _c.SetParent(_b, false); _c.localPosition = new Vector3(0.28f, 0f, 0f);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void ReachableTarget_TipReachesIt()
        {
            var target = new Vector3(0.2f, -0.2f, 0.3f);
            TwoBoneIK.Solve(_a, _b, _c, target, new Vector3(0f, -1f, -1f), 1f);
            Assert.That(Vector3.Distance(_c.position, target), Is.LessThan(0.001f));
        }

        [Test]
        public void SegmentLengths_Preserved()
        {
            TwoBoneIK.Solve(_a, _b, _c, new Vector3(0.1f, 0.3f, 0.2f), Vector3.down, 1f);
            Assert.AreEqual(0.3f, Vector3.Distance(_a.position, _b.position), 0.0001f);
            Assert.AreEqual(0.28f, Vector3.Distance(_b.position, _c.position), 0.0001f);
        }

        [Test]
        public void UnreachableTarget_ArmPointsAtIt()
        {
            var target = new Vector3(0f, 0f, 2f);
            TwoBoneIK.Solve(_a, _b, _c, target, Vector3.down, 1f);
            Assert.Less(Vector3.Angle(_c.position - _a.position, target - _a.position), 0.5f);
            Assert.AreEqual(0.58f, Vector3.Distance(_a.position, _c.position), 0.002f);
        }

        [Test]
        public void Elbow_BendsTowardHint()
        {
            var target = new Vector3(0f, 0f, 0.4f);
            var hint = new Vector3(0f, -1f, 0.2f);
            TwoBoneIK.Solve(_a, _b, _c, target, hint, 1f);
            Assert.Less(_b.position.y, -0.05f);
        }

        [Test]
        public void ZeroWeight_NoChange()
        {
            var before = _c.position;
            TwoBoneIK.Solve(_a, _b, _c, new Vector3(0f, 0f, 0.4f), Vector3.down, 0f);
            Assert.That(Vector3.Distance(before, _c.position), Is.LessThan(0.00001f));
        }
    }
}
