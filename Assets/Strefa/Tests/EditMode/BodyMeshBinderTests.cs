using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Strefa.Tests
{
    public class BodyMeshBinderTests
    {
        private GameObject _model;
        private GameObject _player;

        [SetUp]
        public void SetUp()
        {
            _model = BodyMeshBinder.LoadBaseBody();
            if (_model == null) Assert.Ignore("Brak " + BodyMeshBinder.BaseBodyPath);
            _player = PlayerBuilder.Build(null, bodyModel: _model);
        }

        [TearDown]
        public void TearDown()
        {
            if (_player == null) return;
            foreach (var smr in _player.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(smr.sharedMesh);
            Object.DestroyImmediate(_player);
        }

        [Test]
        public void Mesh_FitsMannequinSkeleton()
        {
            var root = MannequinBuilder.Build("Fit", null, boxes: false);
            try
            {
                var result = BodyMeshBinder.Attach(root, _model, null, saveAssets: false);
                Assert.AreEqual(2, result.Renderers.Count, "Ciało i głowa");
                Assert.Less(result.MeanError, BodyMeshBinder.MaxMeanError);
                foreach (var smr in result.Renderers) Object.DestroyImmediate(smr.sharedMesh);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Renderers_UsePlayerBones_NoBoxes()
        {
            var renderers = _player.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(2, renderers.Length);
            foreach (var smr in renderers)
                foreach (var bone in smr.bones)
                    Assert.IsTrue(bone.IsChildOf(_player.transform), $"{smr.name}: kość {bone.name} spoza gracza");
            Assert.IsNull(MannequinBuilder.FindDeep(_player.transform, "Head_Visual"), "Klocki manekina nie powinny powstać");
        }

        [Test]
        public void Hands_FollowHandBones()
        {
            // Lewa dłoń manekina na -X: środek wierzchołków z wagą LeftHand musi być po tej samej stronie.
            var body = System.Array.Find(_player.GetComponentsInChildren<SkinnedMeshRenderer>(), r => !r.name.EndsWith(BodyMeshBinder.HeadSuffix));
            var mesh = body.sharedMesh;
            int left = System.Array.FindIndex(body.bones, b => b.name == nameof(HumanBodyBones.LeftHand));
            Assert.GreaterOrEqual(left, 0);
            Vector3 sum = Vector3.zero; int n = 0;
            var weights = mesh.boneWeights;
            var verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
                if (weights[i].boneIndex0 == left && weights[i].weight0 > 0.5f) { sum += verts[i]; n++; }
            Assert.Greater(n, 0);
            var hand = MannequinBuilder.FindBone(_player, HumanBodyBones.LeftHand).position;
            Assert.Less(Vector3.Distance(sum / n, hand), 0.10f);
        }

        [Test]
        public void HeadMesh_HiddenFromOwnCamera()
        {
            _player.GetComponent<BodyRigController>().SendMessage("Start");
            var head = System.Array.Find(_player.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name.EndsWith(BodyMeshBinder.HeadSuffix));
            Assert.IsNotNull(head);
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, head.shadowCastingMode);
        }
    }
}
