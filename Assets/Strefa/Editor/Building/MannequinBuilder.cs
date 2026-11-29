using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Buduje manekina z klocków na hierarchii kości nazwanych jak HumanBodyBones (T-poza, przód = +Z).
    /// Kamera NIE jest dzieckiem głowy: CameraRoot wisi bezpośrednio pod korzeniem postaci.
    /// </summary>
    public static class MannequinBuilder
    {
        public const string CameraRootName = "CameraRoot";
        public const float EyeHeight = 1.72f;
        public const float EyeForward = 0.12f;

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
                new BoneDef(HumanBodyBones.Spine, HumanBodyBones.Hips, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.20f, 0f), 0.26f),
                new BoneDef(HumanBodyBones.Chest, HumanBodyBones.Spine, new Vector3(0f, 0.20f, 0f), new Vector3(0f, 0.22f, 0f), 0.32f),
                new BoneDef(HumanBodyBones.Neck, HumanBodyBones.Chest, new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.10f, 0f), 0.10f),
                new BoneDef(HumanBodyBones.Head, HumanBodyBones.Neck, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.24f, 0f), 0.20f),
            };
            AddSide(b, -1f);
            AddSide(b, +1f);
            return b;
        }

        private static void AddSide(List<BoneDef> b, float s)
        {
            bool left = s < 0f;
            HumanBodyBones Pick(HumanBodyBones l, HumanBodyBones r) => left ? l : r;

            var shoulder = Pick(HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder);
            var upperArm = Pick(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            var lowerArm = Pick(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
            var hand = Pick(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
            var upperLeg = Pick(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
            var lowerLeg = Pick(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg);
            var foot = Pick(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot);
            var toes = Pick(HumanBodyBones.LeftToes, HumanBodyBones.RightToes);

            b.Add(new BoneDef(shoulder, HumanBodyBones.Chest, new Vector3(0.04f * s, 0.18f, 0f), new Vector3(0.10f * s, 0f, 0f), 0.10f));
            b.Add(new BoneDef(upperArm, shoulder, new Vector3(0.14f * s, 0f, 0f), new Vector3(0.28f * s, 0f, 0f), 0.09f));
            b.Add(new BoneDef(lowerArm, upperArm, new Vector3(0.28f * s, 0f, 0f), new Vector3(0.26f * s, 0f, 0f), 0.08f));
            b.Add(new BoneDef(hand, lowerArm, new Vector3(0.26f * s, 0f, 0f), new Vector3(0.16f * s, 0f, 0f), 0.07f));
            b.Add(new BoneDef(upperLeg, HumanBodyBones.Hips, new Vector3(0.10f * s, -0.05f, 0f), new Vector3(0f, -0.45f, 0f), 0.14f));
            b.Add(new BoneDef(lowerLeg, upperLeg, new Vector3(0f, -0.45f, 0f), new Vector3(0f, -0.42f, 0f), 0.11f));
            b.Add(new BoneDef(foot, lowerLeg, new Vector3(0f, -0.42f, 0f), new Vector3(0f, -0.06f, 0.10f), 0.10f));
            b.Add(new BoneDef(toes, foot, new Vector3(0f, -0.06f, 0.10f), new Vector3(0f, 0f, 0.08f), 0.09f));
        }

        public static GameObject Build(string name, Material material)
        {
            var root = new GameObject(name);
            var armature = new GameObject("Armature");
            armature.transform.SetParent(root.transform, false);

            var created = new Dictionary<HumanBodyBones, Transform>();
            foreach (var def in Bones)
            {
                var bone = new GameObject(def.Bone.ToString()).transform;
                bone.SetParent(def.Parent.HasValue ? created[def.Parent.Value] : armature.transform, false);
                bone.localPosition = def.LocalPosition;
                created[def.Bone] = bone;

                float length = def.Segment.magnitude;
                if (length > 0.0001f)
                {
                    var rotation = Quaternion.FromToRotation(Vector3.up, def.Segment / length);
                    GreyboxFactory.VisualBox(def.Bone + "_Visual", bone, def.Segment * 0.5f,
                        new Vector3(def.Thickness, length, def.Thickness), rotation, material);
                }
            }

            var cameraRoot = new GameObject(CameraRootName).transform;
            cameraRoot.SetParent(root.transform, false);
            cameraRoot.localPosition = new Vector3(0f, EyeHeight, EyeForward);
            return root;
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
