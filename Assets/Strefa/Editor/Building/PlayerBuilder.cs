using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace Strefa.Editor.Building
{
    /// <summary>Składa gracza: manekin, kamera, CharacterController, sterowanie i skręt kręgosłupa/głowy przez Animation Rigging.</summary>
    public static class PlayerBuilder
    {
        public const string AimTargetName = "LookAimTarget";

        /// <summary>Kości skręcane w stronę wzroku: waga i limit kąta (stopnie) dla każdej.</summary>
        public static readonly (HumanBodyBones bone, float weight, float limit)[] SpineChain =
        {
            (HumanBodyBones.Spine, 0.3f, 30f),
            (HumanBodyBones.Chest, 0.3f, 30f),
            (HumanBodyBones.Neck, 0.5f, 50f),
            (HumanBodyBones.Head, 1.0f, 80f),
        };

        public const string WeaponHolderName = "WeaponHolder";

        /// <summary>Kąt obrotu barku do przodu (stopnie), żeby lewa ręka sięgała łoża.</summary>
        public const float LeftShoulderForward = 45f;
        public const float RightShoulderForward = 15f;

        public static GameObject Build(Material material, WeaponDefinition weaponDefinition = null, Material weaponMaterial = null, Material sightsMaterial = null)
        {
            var player = MannequinBuilder.Build("Player", material);
            var root = player.transform;
            var cameraRoot = MannequinBuilder.FindDeep(root, MannequinBuilder.CameraRootName);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(cameraRoot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            camGo.AddComponent<AudioListener>();

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            var input = player.AddComponent<PlayerInputReader>();
            var motor = player.AddComponent<PlayerMotor>();
            var look = player.AddComponent<LookController>();
            motor.Configure(input, look, cameraRoot, MannequinBuilder.EyeForward);
            look.Configure(input, motor, camGo.transform);

            var aimTarget = new GameObject(AimTargetName).transform;
            aimTarget.SetParent(root, false);
            aimTarget.localPosition = new Vector3(0f, MannequinBuilder.EyeHeight, 10f);

            player.AddComponent<Animator>();
            var rigBuilder = player.AddComponent<RigBuilder>();
            var rigGo = new GameObject("BodyRig");
            rigGo.transform.SetParent(root, false);
            var rig = rigGo.AddComponent<Rig>();
            foreach (var (bone, weight, limit) in SpineChain)
                AddAim(rigGo.transform, MannequinBuilder.FindBone(player, bone), aimTarget, weight, limit);
            rigBuilder.layers.Add(new RigLayer(rig, true));

            var body = player.AddComponent<BodyRigController>();
            body.Configure(look, motor, aimTarget, MannequinBuilder.FindDeep(root, "Armature"),
                MannequinBuilder.FindBone(player, HumanBodyBones.LeftUpperLeg),
                MannequinBuilder.FindBone(player, HumanBodyBones.RightUpperLeg),
                MannequinBuilder.FindBone(player, HumanBodyBones.LeftLowerLeg),
                MannequinBuilder.FindBone(player, HumanBodyBones.RightLowerLeg),
                new[] { MannequinBuilder.FindBone(player, HumanBodyBones.Head), MannequinBuilder.FindBone(player, HumanBodyBones.Neck) });

            // Broń: uchwyt ustawiany co klatkę przez WeaponHandler, karabinek w środku.
            var holder = new GameObject(WeaponHolderName).transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0.10f, MannequinBuilder.EyeHeight - 0.17f, 0.14f);
            var definition = weaponDefinition != null ? weaponDefinition : WeaponBuilder.CreateCarbineDefinition();
            var weapon = WeaponBuilder.BuildCarbine(definition, weaponMaterial != null ? weaponMaterial : material, sightsMaterial != null ? sightsMaterial : material);
            weapon.transform.SetParent(holder, false);

            var handler = player.AddComponent<WeaponHandler>();
            handler.Configure(input, look, motor, holder, weapon);

            // Barki lekko do przodu, żeby ręce sięgały broni.
            MannequinBuilder.FindBone(player, HumanBodyBones.LeftShoulder).localRotation = Quaternion.Euler(0f, LeftShoulderForward, 0f);
            MannequinBuilder.FindBone(player, HumanBodyBones.RightShoulder).localRotation = Quaternion.Euler(0f, -RightShoulderForward, 0f);

            // Dłonie przez Two Bone IK do chwytów; podpowiedzi łokci jadą razem z bronią.
            var rightHint = Hint("RightElbowHint", holder, new Vector3(0.25f, -0.25f, 0.05f));
            var leftHint = Hint("LeftElbowHint", holder, new Vector3(-0.35f, -0.30f, 0.35f));
            AddArmIK(rigGo.transform, "IK_RightArm", player, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, weapon.RightGrip, rightHint);
            AddArmIK(rigGo.transform, "IK_LeftArm", player, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, weapon.LeftGrip, leftHint);

            return player;
        }

        private static Transform Hint(string name, Transform parent, Vector3 localPosition)
        {
            var h = new GameObject(name).transform;
            h.SetParent(parent, false);
            h.localPosition = localPosition;
            return h;
        }

        private static void AddArmIK(Transform rig, string name, GameObject player, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand,
            Transform target, Transform hint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            var ik = go.AddComponent<TwoBoneIKConstraint>();
            ik.weight = 1f;
            ik.data.root = MannequinBuilder.FindBone(player, upper);
            ik.data.mid = MannequinBuilder.FindBone(player, lower);
            ik.data.tip = MannequinBuilder.FindBone(player, hand);
            ik.data.target = target;
            ik.data.hint = hint;
            ik.data.targetPositionWeight = 1f;
            ik.data.targetRotationWeight = 0f;
            ik.data.hintWeight = 1f;
            ik.data.maintainTargetPositionOffset = false;
            ik.data.maintainTargetRotationOffset = false;
        }

        private static void AddAim(Transform rig, Transform bone, Transform target, float weight, float limit)
        {
            var go = new GameObject("Aim_" + bone.name);
            go.transform.SetParent(rig, false);
            var c = go.AddComponent<MultiAimConstraint>();
            c.weight = weight;
            c.data.constrainedObject = bone;
            c.data.aimAxis = MultiAimConstraintData.Axis.Z;
            c.data.upAxis = MultiAimConstraintData.Axis.Y;
            c.data.worldUpType = MultiAimConstraintData.WorldUpType.None;
            c.data.constrainedXAxis = true;
            c.data.constrainedYAxis = true;
            c.data.constrainedZAxis = false;
            c.data.limits = new Vector2(-limit, limit);
            c.data.maintainOffset = false;
            var sources = new WeightedTransformArray(0);
            sources.Add(new WeightedTransform(target, 1f));
            c.data.sourceObjects = sources;
        }
    }
}
