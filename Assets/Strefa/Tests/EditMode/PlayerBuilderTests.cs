using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Tests
{
    public class PlayerBuilderTests
    {
        private GameObject _player;

        [SetUp] public void SetUp() => _player = PlayerBuilder.Build(null);
        [TearDown] public void TearDown() => Object.DestroyImmediate(_player);

        /// <summary>Nadgarstek, przy którym dłoń obejmuje chwyt broni trzymanej w pozie (holder = korzeń broni).</summary>
        private Vector3 Wrist(WeaponRig weapon, Transform grip, HumanBodyBones hand, Vector3 holderPos, Quaternion holderRot)
        {
            var solver = _player.GetComponent<FirstPersonBodySolver>();
            bool right = hand == HumanBodyBones.RightHand;
            var fingers = right ? solver.RightFingers : solver.LeftFingers;
            float radius = right ? weapon.RightGripRadius : weapon.SupportGripRadius;
            var h = MannequinBuilder.FindBone(_player, hand);
            return HandGripMath.WristPose(fingers, h, holderPos + holderRot * grip.localPosition, holderRot * grip.localRotation, radius).position;
        }

        [Test]
        public void HasControlComponents()
        {
            Assert.IsNotNull(_player.GetComponent<CharacterController>());
            Assert.IsNotNull(_player.GetComponent<PlayerInputReader>());
            Assert.IsNotNull(_player.GetComponent<PlayerMotor>());
            Assert.IsNotNull(_player.GetComponent<LookController>());
            Assert.IsNotNull(_player.GetComponent<BodyRigController>());
            Assert.IsNotNull(_player.GetComponent<WeaponHandler>());
            Assert.IsNotNull(_player.GetComponent<FirstPersonBodySolver>());
            Assert.IsNotNull(_player.GetComponent<WeaponShooter>());
            Assert.IsNotNull(_player.GetComponent<ReloadController>());
            Assert.IsNotNull(_player.GetComponent<MalfunctionSystem>());
        }

        [Test]
        public void Animator_HasHumanoidAvatar()
        {
            var animator = _player.GetComponent<Animator>();
            Assert.IsNotNull(animator.avatar);
            Assert.IsTrue(animator.avatar.isHuman);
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
        public void Points_AttachedToHumanoidBones()
        {
            var eye = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.EyePointName);
            var pocket = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.ShoulderPocketName);
            Assert.AreSame(MannequinBuilder.FindBone(_player, HumanBodyBones.Head), eye.parent);
            Assert.AreSame(MannequinBuilder.FindBone(_player, HumanBodyBones.UpperChest), pocket.parent);
            Assert.Greater(pocket.position.x, 0.05f, "Dołek strzelecki powinien być po prawej stronie");
            Assert.Less(pocket.position.y, eye.position.y, "Dołek poniżej oka");
        }

        [Test]
        public void FingerBones_AllFound()
        {
            foreach (var b in PlayerBuilder.FingerBones(_player, true)) Assert.IsNotNull(b);
            foreach (var b in PlayerBuilder.FingerBones(_player, false)) Assert.IsNotNull(b);
        }

        [Test]
        public void Hands_CanReachGrips_InAllStances()
        {
            // Zasięg ramienia (bark → nadgarstek) musi pokryć odległość do chwytów z kolbą w dołku, w każdej pozie.
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            var def = weapon.Definition;
            var pocket = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.ShoulderPocketName).position;
            foreach (var stance in new[] { ReadyStance.LowReady, ReadyStance.Forward, ReadyStance.HighReady })
            {
                var pose = def.PoseFor(stance);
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
                    var gripWorld = Wrist(weapon, grip, hand, pocket + pose.Position, pose.Rotation);
                    Assert.LessOrEqual(Vector3.Distance(u.position, gripWorld), reach, $"{hand} nie sięga chwytu w pozie {stance}");
                }
            }
        }

        [Test]
        public void Hands_CanReachGrips_WhenAiming()
        {
            // Pełne celowanie: oko z przesunięciem policzka, punkt oka przyrządów w oku, broń wzdłuż wzroku.
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            var def = weapon.Definition;
            var eye = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.EyePointName).position + def.AdsCheekOffset;
            var (pos, rot) = AdsMath.HolderPoseForSight(eye, Quaternion.identity, weapon.SightEye.localPosition, weapon.SightEye.localRotation);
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
                var gripWorld = Wrist(weapon, grip, hand, pos, rot);
                Assert.LessOrEqual(Vector3.Distance(u.position, gripWorld), reach * 0.97f, $"{hand} nie sięga chwytu w celowaniu");
            }
        }

        [Test]
        public void Aiming_StockStaysNearShoulder()
        {
            // Kolba w celowaniu nie może uciec daleko od dołka (podniesiona do policzka, ale wciąż przy barku).
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            var def = weapon.Definition;
            var eye = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.EyePointName).position + def.AdsCheekOffset;
            var pocket = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.ShoulderPocketName).position;
            var (pos, _) = AdsMath.HolderPoseForSight(eye, Quaternion.identity, weapon.SightEye.localPosition, weapon.SightEye.localRotation);
            Assert.Less(Vector3.Distance(pos, pocket), 0.18f);
            Assert.GreaterOrEqual(pos.z, pocket.z - 0.03f, "Stopka kolby nie może wchodzić w bark");
        }

        [Test]
        public void LeftHand_CanReachReloadPoints()
        {
            // Przeładowanie: broń w prawej dłoni (HandHeldPose względem dołka, układ tułowia = korzeń w T-pozie).
            var weapon = _player.GetComponentInChildren<WeaponRig>();
            var held = weapon.Definition.HandHeldPose;
            var pocket = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.ShoulderPocketName).position;
            var pouch = MannequinBuilder.FindDeep(_player.transform, PlayerBuilder.MagazinePouchName).position;
            var u = MannequinBuilder.FindBone(_player, HumanBodyBones.LeftUpperArm);
            var l = MannequinBuilder.FindBone(_player, HumanBodyBones.LeftLowerArm);
            var h = MannequinBuilder.FindBone(_player, HumanBodyBones.LeftHand);
            float reach = Vector3.Distance(u.position, l.position) + Vector3.Distance(l.position, h.position);
            Vector3 holder = pocket + held.Position;
            foreach (var point in new[] { weapon.MagazineGrip, weapon.MagazineOut, weapon.BoltCatch })
            {
                var world = holder + held.Rotation * point.localPosition;
                Assert.LessOrEqual(Vector3.Distance(u.position, world), reach * 0.97f, $"Lewa dłoń nie sięga {point.name}");
            }
            Assert.LessOrEqual(Vector3.Distance(u.position, pouch), reach * 0.97f, "Lewa dłoń nie sięga ładownicy");

            var ru = MannequinBuilder.FindBone(_player, HumanBodyBones.RightUpperArm);
            var rl = MannequinBuilder.FindBone(_player, HumanBodyBones.RightLowerArm);
            var rh = MannequinBuilder.FindBone(_player, HumanBodyBones.RightHand);
            float rReach = Vector3.Distance(ru.position, rl.position) + Vector3.Distance(rl.position, rh.position);
            Assert.LessOrEqual(Vector3.Distance(ru.position, Wrist(weapon, weapon.RightGrip, HumanBodyBones.RightHand, holder, held.Rotation)), rReach * 0.97f,
                "Prawa dłoń nie sięga chwytu przy broni trzymanej jedną ręką");
        }
    }
}
