using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Kości skrętu ramienia i przedramienia (poza szkieletem Humanoid). Siatka przedramienia przy nadgarstku
    /// i ramienia przy barku jest skórowana na nich, a ten komponent obraca je wokół osi odcinka o część skrętu:
    /// przedramię idzie za skrętem dłoni (bez tego skręca się jak papierek od cukierka), ramię przy barku kontruje
    /// skręt ramienia względem obojczyka (bark nie wykręca się razem z ręką). Działa po solverach (IK, palce).
    /// </summary>
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class ArmTwist : MonoBehaviour
    {
        public const string Suffix = "Twist";

        /// <summary>Kość skrętu: dziecko kształtu kości <see cref="Bone"/>, staw jak ona, obrót wokół osi Y kształtu (oś odcinka).</summary>
        public readonly struct TwistDef
        {
            public readonly HumanBodyBones Bone;
            /// <summary>Kość, której obrót względem <see cref="Reference"/> daje skręt.</summary>
            public readonly HumanBodyBones Driver;
            public readonly HumanBodyBones Reference;
            /// <summary>Ułamek skrętu przenoszony na kość skrętu (ujemny = kontra).</summary>
            public readonly float Share;
            /// <summary>Środek zakresu ruchu (stopnie): kąt jest liczony w przedziale ±180° wokół niego, więc skręt o ok. 180°
            /// idzie w stronę, w którą staw naprawdę się obraca (przedramię z T-pozy: dłoń w dół, prawie tylko supinacja).</summary>
            public readonly float Center;

            public TwistDef(HumanBodyBones bone, HumanBodyBones driver, HumanBodyBones reference, float share, float center = 0f)
            {
                Bone = bone; Driver = driver; Reference = reference; Share = share; Center = center;
            }

            public string Name => Bone + Suffix;
        }

        public static readonly IReadOnlyList<TwistDef> Bones = new[]
        {
            // Supinacja (dłoń do góry) to dodatni kąt wokół osi lewego przedramienia i ujemny wokół prawego.
            new TwistDef(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm, 0.6f, 80f),
            new TwistDef(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm, 0.6f, -80f),
            new TwistDef(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftShoulder, -0.5f),
            new TwistDef(HumanBodyBones.RightUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightShoulder, -0.5f),
        };

        [SerializeField] private Transform[] twists;
        [SerializeField] private Transform[] drivers;
        [SerializeField] private Transform[] references;
        [Tooltip("Ułamki skrętu w kolejności ArmTwist.Bones (domyślne z definicji).")]
        [SerializeField] private float[] shares;

        public void Configure(Transform[] twistBones, Transform[] driverBones, Transform[] referenceBones)
        {
            twists = twistBones;
            drivers = driverBones;
            references = referenceBones;
            shares = new float[Bones.Count];
            for (int i = 0; i < shares.Length; i++) shares[i] = Bones[i].Share;
        }

        /// <summary>
        /// Kąt skrętu (stopnie, ze znakiem) obrotu <paramref name="rotation"/> wokół osi <paramref name="axis"/>:
        /// rozkład swing–twist, czyli część obrotu, która zostaje po odjęciu najkrótszego wychylenia osi.
        /// </summary>
        public static float TwistAngle(Quaternion rotation, Vector3 axis)
        {
            axis.Normalize();
            var v = new Vector3(rotation.x, rotation.y, rotation.z);
            float proj = Vector3.Dot(v, axis);
            float w = rotation.w;
            if (Mathf.Abs(proj) < 1e-7f && Mathf.Abs(w) < 1e-7f) return 180f; // obrót o 180° prostopadle: skręt nieokreślony
            float angle = 2f * Mathf.Atan2(proj, w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }

        /// <summary>Oś odcinka kości w jej układzie (T-poza: obroty kości = identyczność).</summary>
        public static Vector3 SegmentAxis(HumanBodyBones bone)
        {
            int i = SkeletonLayout.IndexOf(bone);
            return i >= 0 ? SkeletonLayout.Bones[i].Segment.normalized : Vector3.up;
        }

        private void LateUpdate() => Apply();

        /// <summary>Ustawia kości skrętu z bieżącej pozy (wywoływane co klatkę po solverach).</summary>
        public void Apply()
        {
            if (twists == null || drivers == null || references == null) return;
            for (int i = 0; i < twists.Length && i < drivers.Length && i < references.Length && i < Bones.Count; i++)
            {
                var twist = twists[i];
                if (twist == null || drivers[i] == null || references[i] == null) continue;
                var def = Bones[i];
                // Obrót kości napędzającej względem odniesienia, wyrażony w układzie odniesienia (T-poza = identyczność).
                var relative = Quaternion.Inverse(references[i].rotation) * drivers[i].rotation;
                float angle = TwistAngle(relative, SegmentAxis(def.Bone));
                angle = def.Center + Mathf.DeltaAngle(def.Center, angle);
                float share = shares != null && i < shares.Length ? shares[i] : def.Share;
                twist.localRotation = Quaternion.AngleAxis(angle * share, Vector3.up);
            }
        }
    }
}
