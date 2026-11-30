using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Manekin z klocków na pełnym szkielecie Unity Humanoid: 4 kręgi, szyja, głowa, obojczyki, ręce, nogi
    /// i palce po 3 człony (52 kości). T-poza, przód = +Z. Nazwy kości = nazwy HumanBodyBones.
    /// Dowolny inny model humanoidalny można podmienić, bo kod korzysta tylko z mapowania Humanoid.
    /// </summary>
    public static class MannequinBuilder
    {
        public const string ArmatureName = "Armature";

        public readonly struct BoneDef
        {
            public readonly HumanBodyBones Bone;
            public readonly HumanBodyBones? Parent;
            public readonly Vector3 LocalPosition;
            public readonly Vector3 Segment;
            public readonly float Thickness;

            public BoneDef(HumanBodyBones bone, HumanBodyBones? parent, Vector3 localPosition, Vector3 segment, float thickness)
            {
                Bone = bone; Parent = parent; LocalPosition = localPosition; Segment = segment; Thickness = thickness;
            }
        }

        public static readonly IReadOnlyList<BoneDef> Bones = CreateBones();

        private static List<BoneDef> CreateBones()
        {
            var b = new List<BoneDef>
            {
                new BoneDef(HumanBodyBones.Hips, null, new Vector3(0f, 1.00f, 0f), new Vector3(0f, 0.10f, 0f), 0.30f),
                new BoneDef(HumanBodyBones.Spine, HumanBodyBones.Hips, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.15f, 0f), 0.26f),
                new BoneDef(HumanBodyBones.Chest, HumanBodyBones.Spine, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.15f, 0f), 0.30f),
                new BoneDef(HumanBodyBones.UpperChest, HumanBodyBones.Chest, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.15f, 0f), 0.34f),
                new BoneDef(HumanBodyBones.Neck, HumanBodyBones.UpperChest, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.10f, 0f), 0.10f),
                new BoneDef(HumanBodyBones.Head, HumanBodyBones.Neck, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.22f, 0f), 0.20f),
            };
            AddSide(b, -1f);
            AddSide(b, +1f);
            return b;
        }

        private static void AddSide(List<BoneDef> b, float s)
        {
            bool left = s < 0f;
            HumanBodyBones P(HumanBodyBones l, HumanBodyBones r) => left ? l : r;

            var shoulder = P(HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder);
            var upperArm = P(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            var lowerArm = P(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
            var hand = P(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);

            b.Add(new BoneDef(shoulder, HumanBodyBones.UpperChest, new Vector3(0.04f * s, 0.10f, 0f), new Vector3(0.10f * s, 0f, 0f), 0.10f));
            b.Add(new BoneDef(upperArm, shoulder, new Vector3(0.12f * s, 0f, 0f), new Vector3(0.30f * s, 0f, 0f), 0.09f));
            b.Add(new BoneDef(lowerArm, upperArm, new Vector3(0.30f * s, 0f, 0f), new Vector3(0.28f * s, 0f, 0f), 0.08f));
            b.Add(new BoneDef(hand, lowerArm, new Vector3(0.28f * s, 0f, 0f), new Vector3(0.08f * s, 0f, 0f), 0.07f));

            // Palce: knykieć względem dłoni, kierunek, długości członów.
            AddFinger(b, hand, P(HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal),
                P(HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.RightThumbIntermediate),
                P(HumanBodyBones.LeftThumbDistal, HumanBodyBones.RightThumbDistal),
                new Vector3(0.02f * s, -0.01f, 0.035f), new Vector3(0.6f * s, 0f, 0.8f), 0.035f, 0.030f, 0.025f);
            AddFinger(b, hand, P(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal),
                P(HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate),
                P(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal),
                new Vector3(0.09f * s, 0f, 0.03f), new Vector3(s, 0f, 0f), 0.040f, 0.025f, 0.020f);
            AddFinger(b, hand, P(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal),
                P(HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate),
                P(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal),
                new Vector3(0.095f * s, 0f, 0.01f), new Vector3(s, 0f, 0f), 0.045f, 0.028f, 0.022f);
            AddFinger(b, hand, P(HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal),
                P(HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate),
                P(HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal),
                new Vector3(0.09f * s, 0f, -0.01f), new Vector3(s, 0f, 0f), 0.040f, 0.025f, 0.020f);
            AddFinger(b, hand, P(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal),
                P(HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate),
                P(HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal),
                new Vector3(0.08f * s, 0f, -0.03f), new Vector3(s, 0f, 0f), 0.032f, 0.020f, 0.018f);

            var upperLeg = P(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
            var lowerLeg = P(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg);
            var foot = P(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot);
            var toes = P(HumanBodyBones.LeftToes, HumanBodyBones.RightToes);
            b.Add(new BoneDef(upperLeg, HumanBodyBones.Hips, new Vector3(0.10f * s, -0.05f, 0f), new Vector3(0f, -0.45f, 0f), 0.14f));
            b.Add(new BoneDef(lowerLeg, upperLeg, new Vector3(0f, -0.45f, 0f), new Vector3(0f, -0.42f, 0f), 0.11f));
            b.Add(new BoneDef(foot, lowerLeg, new Vector3(0f, -0.42f, 0f), new Vector3(0f, -0.06f, 0.10f), 0.10f));
            b.Add(new BoneDef(toes, foot, new Vector3(0f, -0.06f, 0.10f), new Vector3(0f, 0f, 0.08f), 0.09f));
        }

        private static void AddFinger(List<BoneDef> b, HumanBodyBones hand, HumanBodyBones proximal, HumanBodyBones intermediate,
            HumanBodyBones distal, Vector3 knuckle, Vector3 direction, float l1, float l2, float l3)
        {
            var d = direction.normalized;
            const float t = 0.018f;
            b.Add(new BoneDef(proximal, hand, knuckle, d * l1, t));
            b.Add(new BoneDef(intermediate, proximal, d * l1, d * l2, t));
            b.Add(new BoneDef(distal, intermediate, d * l2, d * l3, t * 0.9f));
        }

        /// <summary>Tułów jest płytszy niż szeroki (przód–tył), żeby ładownice na piersi wystawały przed sylwetkę.</summary>
        public static float DepthScale(HumanBodyBones bone) =>
            bone == HumanBodyBones.Hips || bone == HumanBodyBones.Spine || bone == HumanBodyBones.Chest || bone == HumanBodyBones.UpperChest ? 0.65f : 1f;

        /// <param name="boxes">Klocki na kościach; false, gdy ciało daje skórowany mesh (<see cref="BodyMeshBinder"/>).</param>
        public static GameObject Build(string name, Material material, bool boxes = true)
        {
            var root = new GameObject(name);
            var armature = new GameObject(ArmatureName);
            armature.transform.SetParent(root.transform, false);

            var created = new Dictionary<HumanBodyBones, Transform>();
            foreach (var def in Bones)
            {
                var bone = new GameObject(def.Bone.ToString()).transform;
                bone.SetParent(def.Parent.HasValue ? created[def.Parent.Value] : armature.transform, false);
                bone.localPosition = def.LocalPosition;
                created[def.Bone] = bone;

                float length = def.Segment.magnitude;
                if (boxes && length > 0.0001f)
                {
                    var rotation = Quaternion.FromToRotation(Vector3.up, def.Segment / length);
                    GreyboxFactory.VisualBox(def.Bone + "_Visual", bone, def.Segment * 0.5f,
                        new Vector3(def.Thickness, length, def.Thickness * DepthScale(def.Bone)), rotation, material);
                }
            }
            return root;
        }

        /// <summary>Avatar Humanoid z aktualnej (T-)pozy. Wywołać zaraz po Build, przed dodaniem innych dzieci.</summary>
        public static Avatar BuildAvatar(GameObject root)
        {
            var human = Bones.Select(def => new HumanBone
            {
                boneName = def.Bone.ToString(),
                humanName = HumanTrait.BoneName[(int)def.Bone],
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();

            var skeleton = root.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
            {
                name = t.name,
                position = t.localPosition,
                rotation = t.localRotation,
                scale = t.localScale,
            }).ToArray();

            var description = new HumanDescription
            {
                human = human,
                skeleton = skeleton,
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            avatar.name = root.name + "_Avatar";
            return avatar;
        }

        public static Transform FindBone(GameObject root, HumanBodyBones bone) => FindDeep(root.transform, bone.ToString());

        public static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
