using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Player;
using Strefa.Weapons;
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
            Assert.IsNotNull(_player.GetComponent<WeaponHandler>());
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
    
        [Test]
        public void Hands_IKTargetsAreWeaponGrips()
        {
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            Assert.IsNotNull(weapon);
            var iks = _player.GetComponentsInChildren<TwoBoneIKConstraint>();
            Assert.AreEqual(2, iks.Length);
            CollectionAssert.AreEquivalent(new[] { weapon.RightGrip, weapon.LeftGrip }, new[] { iks[0].data.target, iks[1].data.target });
        }

        [Test]
        public void Hands_CanReachGrips_InForwardPose()
        {
            // Zasięg ramienia (bark → nadgarstek) musi pokryć odległość do chwytów w pozie „przed siebie”.
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            var def = weapon.Definition;
            var eye = new Vector3(0f, MannequinBuilder.EyeHeight, MannequinBuilder.EyeForward);
            var holderPos = eye + def.ForwardPose.Position;
            var holderRot = def.ForwardPose.Rotation;
            foreach (var (upper, lower, hand, grip) in new[]
            {
                (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, weapon.RightGrip),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, weapon.LeftGrip),
            })
            {
                var u = MannequinBuilder.FindBone(_player, upper);
                var l = MannequinBuilder.FindBone(_player, lower);
                var h = MannequinBuilder.FindBone(_player, hand);
                float reach = Vector3.Distance(u.position, l.position) + Vector3.Distance(l.position, h.position);
                var gripWorld = holderPos + holderRot * grip.localPosition;
                Assert.LessOrEqual(Vector3.Distance(u.position, gripWorld), reach, $"{hand} nie sięga chwytu");
            }
        }
    }
}
