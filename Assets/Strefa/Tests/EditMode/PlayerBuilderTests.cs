using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Player;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace Strefa.Tests
{
    public class PlayerBuilderTests
    {
        private GameObject _player;

        [SetUp] public void SetUp() => _player = PlayerBuilder.Build(null);
        [TearDown] public void TearDown() => Object.DestroyImmediate(_player);

        [Test]
        public void HasControlComponents()
        {
            Assert.IsNotNull(_player.GetComponent<CharacterController>());
            Assert.IsNotNull(_player.GetComponent<PlayerInputReader>());
            Assert.IsNotNull(_player.GetComponent<PlayerMotor>());
            Assert.IsNotNull(_player.GetComponent<LookController>());
            Assert.IsNotNull(_player.GetComponent<BodyRigController>());
            Assert.IsNotNull(_player.GetComponent<RigBuilder>());
        }

        [Test]
        public void Camera_NotUnderHeadBone()
        {
            var cam = _player.GetComponentInChildren<Camera>();
            var head = MannequinBuilder.FindBone(_player, HumanBodyBones.Head);
            Assert.IsNotNull(cam);
            Assert.IsFalse(cam.transform.IsChildOf(head));
        }

        [Test]
        public void SpineChain_HasAimConstraintPerBone()
        {
            var constraints = _player.GetComponentsInChildren<MultiAimConstraint>();
            Assert.AreEqual(PlayerBuilder.SpineChain.Length, constraints.Length);
            foreach (var c in constraints)
            {
                Assert.IsNotNull(c.data.constrainedObject);
                Assert.AreEqual(1, c.data.sourceObjects.Count);
            }
        }
    }
}
