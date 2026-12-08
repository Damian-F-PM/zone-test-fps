using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Player;
using UnityEngine;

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
            // W T-pozie (przed pozą z bronią): środek wierzchołków z wagą LeftHand przy kości LeftHand (manekin: lewa = -X).
            var root = MannequinBuilder.Build("Fit", null, boxes: false);
            try
            {
                var result = BodyMeshBinder.Attach(root, _model, null, saveAssets: false);
                var body = result.Renderers.Find(r => !r.name.EndsWith(BodyMeshBinder.HeadSuffix));
                var mesh = body.sharedMesh;
                int left = System.Array.FindIndex(body.bones, b => b.name == nameof(HumanBodyBones.LeftHand) + Strefa.Body.SkeletonLayout.ShapeSuffix);
                Assert.GreaterOrEqual(left, 0);
                Vector3 sum = Vector3.zero; int n = 0;
                var weights = mesh.boneWeights;
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    if (weights[i].boneIndex0 == left && weights[i].weight0 > 0.5f) { sum += verts[i]; n++; }
                Assert.Greater(n, 0);
                var hand = MannequinBuilder.FindBone(root, HumanBodyBones.LeftHand).position;
                Assert.Less(Vector3.Distance(sum / n, hand), 0.10f);
                foreach (var smr in result.Renderers) Object.DestroyImmediate(smr.sharedMesh);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void HeadMesh_HiddenFromOwnCamera()
        {
            // BodyRigController w Start ustawia ShadowsOnly wszystkim rendererom z listy; tu sprawdzamy, że głowa na niej jest.
            var head = System.Array.Find(_player.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name.EndsWith(BodyMeshBinder.HeadSuffix));
            Assert.IsNotNull(head);
            var hidden = new UnityEditor.SerializedObject(_player.GetComponent<BodyRigController>()).FindProperty("hiddenFromCamera");
            bool found = false;
            for (int i = 0; i < hidden.arraySize; i++)
                if (hidden.GetArrayElementAtIndex(i).objectReferenceValue == head.transform) found = true;
            Assert.IsTrue(found, "Głowa z modelu nie jest ukrywana przed kamerą");
        }
    }
}
