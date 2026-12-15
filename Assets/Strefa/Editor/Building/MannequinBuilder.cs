using System.Collections.Generic;
using System.Linq;
using Strefa.Body;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Manekin z klocków na pełnym szkielecie Unity Humanoid: 4 kręgi, szyja, głowa, obojczyki, ręce, nogi
    /// i palce po 3 człony (52 kości) plus kości skrętu ramion (<see cref="ArmTwist"/>) i rękawu (<see cref="SleeveRoots"/>), poza Humanoid. T-poza, przód = +Z.
    /// Nazwy kości = nazwy HumanBodyBones.
    /// Dowolny inny model humanoidalny można podmienić, bo kod korzysta tylko z mapowania Humanoid.
    /// </summary>
    public static class MannequinBuilder
    {
        public const string ArmatureName = "Armature";

        /// <summary>Układ kości (wspólny z czasem gry): <see cref="SkeletonLayout.Bones"/>.</summary>
        public static IReadOnlyList<SkeletonLayout.BoneDef> Bones => SkeletonLayout.Bones;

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

                // Dziecko kształtu: na nie skórowane są siatki, jego skala (BodyShape) rozciąga odcinek bez wpływu na kości potomne.
                var frame = SkeletonLayout.ShapeFrame(def.Segment);
                var shape = new GameObject(SkeletonLayout.ShapeName(def.Bone)).transform;
                shape.SetParent(bone, false);
                shape.localRotation = frame;

                float length = def.Segment.magnitude;
                if (boxes && length > 0.0001f)
                {
                    var inverse = Quaternion.Inverse(frame);
                    var rotation = inverse * Quaternion.FromToRotation(Vector3.up, def.Segment / length);
                    GreyboxFactory.VisualBox(def.Bone + "_Visual", shape, inverse * (def.Segment * 0.5f),
                        new Vector3(def.Thickness, length, def.Thickness * DepthScale(def.Bone)), rotation, material);
                }
            }

            // Kości skrętu (ArmTwist): dzieci kształtu ramienia i przedramienia, w stawie, bez obrotu (oś Y = oś odcinka).
            foreach (var twist in ArmTwist.Bones)
            {
                var shape = created[twist.Bone].Find(SkeletonLayout.ShapeName(twist.Bone));
                var t = new GameObject(twist.Name).transform;
                t.SetParent(shape, false);
            }

            // Kości rękawu (SleeveRoots, kontrakt z generatorem ubrań): dzieci stawu obojczyka (nie kształtu, żeby skala
            // obojczyka ich nie ścinała), w stawie ramienia, w T-pozie bez obrotu, jak staw ramienia.
            foreach (var sleeve in SleeveRoots.Bones)
            {
                var s = new GameObject(sleeve.Name).transform;
                s.SetParent(created[sleeve.Shoulder], false);
                s.localPosition = created[sleeve.UpperArm].localPosition;
            }
            return root;
        }

        /// <summary>Komponent kości rękawu skonfigurowany na kościach szkieletu <paramref name="root"/> (wywołać w T-pozie).</summary>
        public static SleeveRoots AddSleeveRoots(GameObject root)
        {
            int n = SleeveRoots.Bones.Count;
            var sleeves = new Transform[n];
            var upper = new Transform[n];
            var lower = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var def = SleeveRoots.Bones[i];
                sleeves[i] = FindDeep(root.transform, def.Name);
                upper[i] = FindBone(root, def.UpperArm);
                lower[i] = FindBone(root, def.LowerArm);
            }
            var component = root.AddComponent<SleeveRoots>();
            component.Configure(sleeves, upper, lower);
            return component;
        }

        /// <summary>Komponent skrętu ramion skonfigurowany na kościach szkieletu <paramref name="root"/>.</summary>
        public static ArmTwist AddArmTwist(GameObject root)
        {
            int n = ArmTwist.Bones.Count;
            var twists = new Transform[n];
            var drivers = new Transform[n];
            var references = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var def = ArmTwist.Bones[i];
                twists[i] = FindDeep(root.transform, def.Name);
                drivers[i] = FindBone(root, def.Driver);
                references[i] = FindBone(root, def.Reference);
            }
            var component = root.AddComponent<ArmTwist>();
            component.Configure(twists, drivers, references);
            return component;
        }

        /// <summary>Kości do <see cref="BodyShape"/>: stawy i dzieci kształtu w kolejności <see cref="Bones"/>.</summary>
        public static (Transform[] joints, Transform[] shapes) ShapeBones(GameObject root)
        {
            var joints = new Transform[Bones.Count];
            var shapes = new Transform[Bones.Count];
            for (int i = 0; i < Bones.Count; i++)
            {
                joints[i] = FindBone(root, Bones[i].Bone);
                shapes[i] = joints[i] != null ? joints[i].Find(SkeletonLayout.ShapeName(Bones[i].Bone)) : null;
            }
            return (joints, shapes);
        }

        /// <summary>Kość, na którą skóruje się siatkę o kości <paramref name="boneName"/>: jej dziecko kształtu, jeśli jest.</summary>
        public static Transform SkinBone(Transform root, string boneName)
        {
            if (boneName.EndsWith(SkeletonLayout.ShapeSuffix)) return FindDeep(root, boneName);
            var joint = FindDeep(root, boneName);
            if (joint == null) return null;
            var shape = joint.Find(boneName + SkeletonLayout.ShapeSuffix);
            return shape != null ? shape : joint;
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
