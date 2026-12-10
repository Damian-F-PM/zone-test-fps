using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Wymiary postaci (metry, jak w CAD). Domyślne wartości dają szkielet manekina 1:1 (skala kształtu 1).
    /// <see cref="BoneScales"/> zamienia je na skale odcinków kości; z nich <see cref="SkeletonLayout.Evaluate"/>
    /// liczy stawy, a <see cref="BodyShape"/> rozciąga wszystkie skórowane siatki (ciało, ubrania, szpej).
    /// </summary>
    [Serializable]
    public class BodyProportions
    {
        public const float DefaultTorsoLength = 0.55f, DefaultChestWidth = 0.34f, DefaultTorsoDepth = 0.221f, DefaultHipWidth = 0.20f;
        public const float DefaultNeckLength = 0.107f, DefaultHeadHeight = 0.22f, DefaultShoulderWidth = 0.32f;
        public const float DefaultUpperArm = 0.30f, DefaultForearm = 0.28f, DefaultThigh = 0.45f, DefaultShin = 0.42f;
        private const float ClavicleInset = 0.04f, ClavicleLength = 0.12f;

        [Header("Tułów")]
        [Tooltip("Biodra → nasada szyi (m).")] [Range(0.40f, 0.75f)] public float TorsoLength = DefaultTorsoLength;
        [Tooltip("Szerokość klatki (m).")] [Range(0.24f, 0.48f)] public float ChestWidth = DefaultChestWidth;
        [Tooltip("Głębokość tułowia przód–tył (m).")] [Range(0.15f, 0.34f)] public float TorsoDepth = DefaultTorsoDepth;
        [Tooltip("Rozstaw stawów biodrowych (m).")] [Range(0.14f, 0.30f)] public float HipWidth = DefaultHipWidth;
        [Tooltip("Rozstaw stawów barkowych (m).")] [Range(0.26f, 0.46f)] public float ShoulderWidth = DefaultShoulderWidth;

        [Header("Głowa")]
        [Range(0.06f, 0.16f)] public float NeckLength = DefaultNeckLength;
        [Tooltip("Wysokość głowy (m); skaluje głowę równo we wszystkich osiach.")] [Range(0.18f, 0.27f)] public float HeadHeight = DefaultHeadHeight;

        [Header("Ręce")]
        [Tooltip("Bark → łokieć (m).")] [Range(0.22f, 0.40f)] public float UpperArmLength = DefaultUpperArm;
        [Tooltip("Łokieć → nadgarstek (m).")] [Range(0.20f, 0.36f)] public float ForearmLength = DefaultForearm;
        [Tooltip("Grubość ramion i przedramion (×).")] [Range(0.6f, 1.6f)] public float ArmGirth = 1f;
        [Tooltip("Wielkość dłoni z palcami (×).")] [Range(0.75f, 1.3f)] public float HandSize = 1f;

        [Header("Nogi")]
        [Tooltip("Biodro → kolano (m).")] [Range(0.34f, 0.58f)] public float ThighLength = DefaultThigh;
        [Tooltip("Kolano → kostka (m).")] [Range(0.32f, 0.54f)] public float ShinLength = DefaultShin;
        [Tooltip("Grubość ud i łydek (×).")] [Range(0.6f, 1.6f)] public float LegGirth = 1f;
        [Tooltip("Wielkość stopy (×).")] [Range(0.8f, 1.3f)] public float FootSize = 1f;

        public static BodyProportions Default => new BodyProportions();

        public BodyProportions Clone() => (BodyProportions)MemberwiseClone();

        /// <summary>Wzrost: od podeszwy do czubka głowy (m).</summary>
        public float Stature
        {
            get
            {
                var pose = SkeletonLayout.Evaluate(this);
                return SkeletonLayout.HeadTop(pose) - SkeletonLayout.SoleHeight(pose);
            }
        }

        /// <summary>Skala kształtu każdej kości: x = szerokość, y = długość odcinka, z = głębokość.</summary>
        public Dictionary<HumanBodyBones, Vector3> BoneScales()
        {
            var s = new Dictionary<HumanBodyBones, Vector3>();
            float torsoL = TorsoLength / DefaultTorsoLength;
            float chestW = ChestWidth / DefaultChestWidth;
            float depth = TorsoDepth / DefaultTorsoDepth;
            s[HumanBodyBones.Hips] = new Vector3(HipWidth / DefaultHipWidth, torsoL, depth);
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
                s[b] = new Vector3(chestW, torsoL, depth);
            s[HumanBodyBones.Neck] = new Vector3(1f, NeckLength / DefaultNeckLength, 1f);
            s[HumanBodyBones.Head] = Vector3.one * (HeadHeight / DefaultHeadHeight);

            // Staw barkowy = wcięcie obojczyka w klatce (skaluje szerokość klatki) + długość obojczyka.
            float clavicle = Mathf.Max(0.2f, (ShoulderWidth * 0.5f - ClavicleInset * chestW) / ClavicleLength);
            foreach (var side in new[] { true, false })
            {
                HumanBodyBones P(HumanBodyBones l, HumanBodyBones r) => side ? l : r;
                s[P(HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder)] = new Vector3(1f, clavicle, 1f);
                s[P(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm)] = new Vector3(ArmGirth, UpperArmLength / DefaultUpperArm, ArmGirth);
                s[P(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm)] = new Vector3(ArmGirth, ForearmLength / DefaultForearm, ArmGirth);
                var hand = P(HumanBodyBones.LeftHand, HumanBodyBones.RightHand);
                s[hand] = Vector3.one * HandSize;
                var first = side ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
                for (int i = 0; i < 15; i++) s[(HumanBodyBones)((int)first + i)] = Vector3.one * HandSize;
                s[P(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg)] = new Vector3(LegGirth, ThighLength / DefaultThigh, LegGirth);
                s[P(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg)] = new Vector3(LegGirth, ShinLength / DefaultShin, LegGirth);
                s[P(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot)] = Vector3.one * FootSize;
                s[P(HumanBodyBones.LeftToes, HumanBodyBones.RightToes)] = Vector3.one * FootSize;
            }
            return s;
        }
    }
}
