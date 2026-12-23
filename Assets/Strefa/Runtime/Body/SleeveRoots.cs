using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Kości rękawu (<c>LeftSleeveRoot</c>, <c>RightSleeveRoot</c>, poza szkieletem Humanoid). Kontrakt z generatorem ubrań
    /// (generator-ubran, docs/moduly/kosc_rekawu.md): dziecko obojczyka, głowa w stawie ramienia, w T-pozie obrót jak ramię.
    /// Co klatkę po IK i po <see cref="ArmTwist"/> obraca się o <see cref="Share"/> wychylenia ramienia względem obojczyka
    /// (najkrótszy obrót osi bark → łokieć, bez skrętu ramienia), wokół stawu, bez przesunięcia. Okrycia z rękawami
    /// (kurtka, parka, szynel) mają na niej wagi pod pachą: bez niej rozciągają się tam ×4–5,5.
    /// </summary>
    [DefaultExecutionOrder(160)]
    [DisallowMultipleComponent]
    public sealed class SleeveRoots : MonoBehaviour
    {
        public const string Suffix = "SleeveRoot";
        /// <summary>Udział wychylenia ramienia. Wagi okryć są liczone pod tę wartość: zmiana tylko razem z eksportem.</summary>
        public const float Share = 0.5f;

        public readonly struct SleeveDef
        {
            public readonly HumanBodyBones Shoulder;
            public readonly HumanBodyBones UpperArm;
            public readonly HumanBodyBones LowerArm;

            public SleeveDef(HumanBodyBones shoulder, HumanBodyBones upperArm, HumanBodyBones lowerArm)
            {
                Shoulder = shoulder; UpperArm = upperArm; LowerArm = lowerArm;
            }

            /// <summary>Nazwa kości: LeftSleeveRoot / RightSleeveRoot.</summary>
            public string Name => (UpperArm == HumanBodyBones.LeftUpperArm ? "Left" : "Right") + Suffix;
        }

        public static readonly IReadOnlyList<SleeveDef> Bones = new[]
        {
            new SleeveDef(HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm),
            new SleeveDef(HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
        };

        [SerializeField] private Transform[] sleeves;
        [SerializeField] private Transform[] upperArms;
        [SerializeField] private Transform[] lowerArms;
        [Tooltip("Kierunek ramienia (bark → łokieć) w T-pozie, w układzie obojczyka (rodzica kości rękawu).")]
        [SerializeField] private Vector3[] restDirections;
        [SerializeField] private Quaternion[] restRotations;

        /// <summary>Wywołać w T-pozie: zapamiętuje kierunek ramienia i obrót spoczynkowy kości rękawu.</summary>
        public void Configure(Transform[] sleeveBones, Transform[] upperArmBones, Transform[] lowerArmBones)
        {
            sleeves = sleeveBones;
            upperArms = upperArmBones;
            lowerArms = lowerArmBones;
            int n = sleeves.Length;
            restDirections = new Vector3[n];
            restRotations = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                if (!Valid(i)) continue;
                restDirections[i] = ArmDirection(i);
                restRotations[i] = sleeves[i].localRotation;
            }
        }

        /// <summary>Obrót kości rękawu względem spoczynku: <paramref name="share"/> najkrótszego obrotu z
        /// <paramref name="restDirection"/> na <paramref name="direction"/> (oba w układzie obojczyka).</summary>
        public static Quaternion SwingShare(Vector3 restDirection, Vector3 direction, float share = Share) =>
            Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(restDirection, direction), share);

        private bool Valid(int i) =>
            sleeves != null && upperArms != null && lowerArms != null && i < sleeves.Length && i < upperArms.Length && i < lowerArms.Length
            && sleeves[i] != null && upperArms[i] != null && lowerArms[i] != null && sleeves[i].parent != null;

        /// <summary>Kierunek ramienia w układzie rodzica kości rękawu (obojczyka); skala obojczyka nie wchodzi.</summary>
        private Vector3 ArmDirection(int i) =>
            sleeves[i].parent.InverseTransformDirection(lowerArms[i].position - upperArms[i].position);

        private void LateUpdate() => Apply();

        /// <summary>Ustawia kości rękawu z bieżącej pozy (co klatkę po solverach i po <see cref="ArmTwist"/>).</summary>
        public void Apply()
        {
            if (sleeves == null || restDirections == null || restRotations == null) return;
            for (int i = 0; i < sleeves.Length && i < restDirections.Length && i < restRotations.Length; i++)
            {
                if (!Valid(i)) continue;
                var sleeve = sleeves[i];
                sleeve.localRotation = SwingShare(restDirections[i], ArmDirection(i)) * restRotations[i];
                // Głowa w stawie ramienia. Ramię jest rodzeństwem kości rękawu (to samo dziecko obojczyka), więc jego
                // pozycja lokalna uwzględnia też wymiary postaci (BodyShape przesuwa stawy).
                sleeve.position = upperArms[i].position;
            }
        }
    }
}
