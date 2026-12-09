using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Układ szkieletu postaci (T-poza, przód = +Z, nazwy kości = HumanBodyBones) i jego przeliczenie z wymiarów
    /// (<see cref="BodyProportions"/>). Każda kość ma dziecko „kształtu” (<see cref="ShapeSuffix"/>), na które
    /// skórowane są siatki: jego skala (szerokość, długość, głębokość odcinka) rozciąga ciało, ubrania i szpej,
    /// a nie przechodzi na kości potomne. Stawy dzieci przesuwają się tak samo jak punkt siatki w tym miejscu,
    /// więc siatka i szkielet zawsze się zgadzają.
    /// </summary>
    public static class SkeletonLayout
    {
        public const string ShapeSuffix = "_Shape";

        public readonly struct BoneDef
        {
            public readonly HumanBodyBones Bone;
            public readonly HumanBodyBones? Parent;
            /// <summary>Staw względem stawu rodzica (T-poza, obroty kości = identyczność).</summary>
            public readonly Vector3 LocalPosition;
            /// <summary>Odcinek kości od jej stawu (kierunek i długość).</summary>
            public readonly Vector3 Segment;
            public readonly float Thickness;

            public BoneDef(HumanBodyBones bone, HumanBodyBones? parent, Vector3 localPosition, Vector3 segment, float thickness)
            {
                Bone = bone; Parent = parent; LocalPosition = localPosition; Segment = segment; Thickness = thickness;
            }
        }

        /// <summary>Przeliczony szkielet: pozycje stawów i skale kształtu, w kolejności <see cref="Bones"/>.</summary>
        public sealed class Pose
        {
            public readonly Vector3[] Positions;
            /// <summary>Skala dziecka kształtu w jego układzie: x = szerokość, y = długość odcinka, z = głębokość.</summary>
            public readonly Vector3[] Scales;
            /// <summary>Pozycje stawów w układzie szkieletu (T-poza).</summary>
            public readonly Vector3[] World;

            public Pose(int n) { Positions = new Vector3[n]; Scales = new Vector3[n]; World = new Vector3[n]; }

            public Vector3 Joint(HumanBodyBones bone) => World[IndexOf(bone)];
        }

        public static readonly IReadOnlyList<BoneDef> Bones = CreateBones();
        private static Dictionary<HumanBodyBones, int> _index;

        public static int IndexOf(HumanBodyBones bone)
        {
            if (_index == null)
            {
                _index = new Dictionary<HumanBodyBones, int>();
                for (int i = 0; i < Bones.Count; i++) _index[Bones[i].Bone] = i;
            }
            return _index.TryGetValue(bone, out int i2) ? i2 : -1;
        }

        public static string ShapeName(HumanBodyBones bone) => bone + ShapeSuffix;

        /// <summary>
        /// Obrót dziecka kształtu względem stawu: oś Y wzdłuż odcinka, Z = głębokość (przód postaci, a dla odcinków
        /// skierowanych do przodu, jak stopa, góra), X = szerokość.
        /// </summary>
        public static Quaternion ShapeFrame(Vector3 segment)
        {
            var d = segment.sqrMagnitude > 1e-8f ? segment.normalized : Vector3.up;
            var depth = Vector3.forward - Vector3.Dot(Vector3.forward, d) * d;
            if (depth.sqrMagnitude < 0.04f) depth = Vector3.up - Vector3.Dot(Vector3.up, d) * d;
            return Quaternion.LookRotation(depth.normalized, d);
        }

        /// <summary>Punkt w układzie stawu przekształcony skalą kształtu tej kości (tak jak wierzchołek siatki).</summary>
        public static Vector3 Deform(Vector3 local, Quaternion frame, Vector3 scale)
        {
            var q = Quaternion.Inverse(frame) * local;
            return frame * Vector3.Scale(q, scale);
        }

        /// <summary>Szkielet dla wymiarów; stopy zostają na tej samej wysokości (podłoga).</summary>
        public static Pose Evaluate(BodyProportions proportions)
        {
            var scales = (proportions ?? BodyProportions.Default).BoneScales();
            var pose = Build(scales);
            var reference = Build(null);
            float lift = SoleHeight(reference) - SoleHeight(pose);
            int hips = IndexOf(HumanBodyBones.Hips);
            pose.Positions[hips] += new Vector3(0f, lift, 0f);
            for (int i = 0; i < pose.World.Length; i++) pose.World[i] += new Vector3(0f, lift, 0f);
            return pose;
        }

        private static Pose Build(IReadOnlyDictionary<HumanBodyBones, Vector3> scales)
        {
            var pose = new Pose(Bones.Count);
            for (int i = 0; i < Bones.Count; i++)
            {
                var def = Bones[i];
                pose.Scales[i] = scales != null && scales.TryGetValue(def.Bone, out var s) ? s : Vector3.one;
                if (def.Parent.HasValue)
                {
                    int p = IndexOf(def.Parent.Value);
                    var parent = Bones[p];
                    pose.Positions[i] = Deform(def.LocalPosition, ShapeFrame(parent.Segment), pose.Scales[p]);
                    pose.World[i] = pose.World[p] + pose.Positions[i];
                }
                else
                {
                    pose.Positions[i] = def.LocalPosition;
                    pose.World[i] = def.LocalPosition;
                }
            }
            return pose;
        }

        /// <summary>Najniższy punkt stóp (koniec odcinka stopy) w układzie szkieletu.</summary>
        public static float SoleHeight(Pose pose)
        {
            float min = float.PositiveInfinity;
            foreach (var foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                int i = IndexOf(foot);
                var tip = pose.World[i] + Deform(Bones[i].Segment, ShapeFrame(Bones[i].Segment), pose.Scales[i]);
                min = Mathf.Min(min, tip.y);
            }
            return min;
        }

        /// <summary>Czubek głowy (koniec odcinka głowy) w układzie szkieletu.</summary>
        public static float HeadTop(Pose pose)
        {
            int i = IndexOf(HumanBodyBones.Head);
            return (pose.World[i] + Deform(Bones[i].Segment, ShapeFrame(Bones[i].Segment), pose.Scales[i])).y;
        }

        private static List<BoneDef> CreateBones()
        {
            var b = new List<BoneDef>
            {
                new BoneDef(HumanBodyBones.Hips, null, new Vector3(0f, 1.00f, 0f), new Vector3(0f, 0.10f, 0f), 0.30f),
                new BoneDef(HumanBodyBones.Spine, HumanBodyBones.Hips, new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.15f, 0f), 0.26f),
                new BoneDef(HumanBodyBones.Chest, HumanBodyBones.Spine, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.15f, 0f), 0.30f),
                new BoneDef(HumanBodyBones.UpperChest, HumanBodyBones.Chest, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.15f, 0f), 0.34f),
                // Szyja i głowa jak w ciele MPFB: staw głowy (podstawa czaszki) ok. 5 cm przed osią tułowia i za oczami,
                // więc kamera obraca się na mimośrodzie, jak u człowieka. Czubek głowy zostaje na 1,87 m.
                new BoneDef(HumanBodyBones.Neck, HumanBodyBones.UpperChest, new Vector3(0f, 0.213f, 0.016f), new Vector3(0f, 0.102f, 0.032f), 0.10f),
                new BoneDef(HumanBodyBones.Head, HumanBodyBones.Neck, new Vector3(0f, 0.102f, 0.032f), new Vector3(0f, 0.155f, 0f), 0.20f),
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

            // Palce: knykieć względem dłoni (z fałd siatki MPFB), kierunek, długości członów.
            AddFinger(b, hand, P(HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal),
                P(HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.RightThumbIntermediate),
                P(HumanBodyBones.LeftThumbDistal, HumanBodyBones.RightThumbDistal),
                new Vector3(0.045f * s, 0.010f, 0.027f), new Vector3(0.6f * s, 0f, 0.8f), 0.035f, 0.030f, 0.025f);
            AddFinger(b, hand, P(HumanBodyBones.LeftIndexProximal, HumanBodyBones.RightIndexProximal),
                P(HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate),
                P(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal),
                new Vector3(0.121f * s, 0.009f, 0.029f), new Vector3(s, 0f, 0f), 0.040f, 0.025f, 0.020f);
            AddFinger(b, hand, P(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal),
                P(HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate),
                P(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal),
                new Vector3(0.120f * s, -0.001f, 0f), new Vector3(s, 0f, 0f), 0.045f, 0.028f, 0.022f);
            AddFinger(b, hand, P(HumanBodyBones.LeftRingProximal, HumanBodyBones.RightRingProximal),
                P(HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate),
                P(HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal),
                new Vector3(0.113f * s, -0.011f, -0.021f), new Vector3(s, 0f, 0f), 0.040f, 0.025f, 0.020f);
            AddFinger(b, hand, P(HumanBodyBones.LeftLittleProximal, HumanBodyBones.RightLittleProximal),
                P(HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate),
                P(HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal),
                new Vector3(0.102f * s, -0.027f, -0.037f), new Vector3(s, 0f, 0f), 0.032f, 0.020f, 0.018f);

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
    }
}
