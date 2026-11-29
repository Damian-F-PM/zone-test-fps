using Strefa.Player;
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

        public static GameObject Build(Material material)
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

            return player;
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
