using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Zgięcie palców (stopnie na człon: proksymalny, środkowy, dystalny).</summary>
    [Serializable]
    public class HandPose
    {
        public Vector3 Thumb = new Vector3(20f, 15f, 10f);
        public Vector3 Index = new Vector3(15f, 10f, 5f);
        public Vector3 Middle = new Vector3(75f, 80f, 50f);
        public Vector3 Ring = new Vector3(75f, 80f, 50f);
        public Vector3 Little = new Vector3(75f, 80f, 50f);

        public Vector3 For(int finger) => finger switch
        {
            0 => Thumb, 1 => Index, 2 => Middle, 3 => Ring, _ => Little,
        };

        public static HandPose RightGrip() => new HandPose();

        public static HandPose LeftSupport() => new HandPose
        {
            Thumb = new Vector3(25f, 10f, 5f),
            Index = new Vector3(50f, 50f, 30f),
            Middle = new Vector3(50f, 50f, 30f),
            Ring = new Vector3(50f, 50f, 30f),
            Little = new Vector3(50f, 50f, 30f),
        };
    }

    /// <summary>Nakłada pozę palców na kości jednej dłoni (pozy spoczynkowe zapamiętane przy starcie).</summary>
    [Serializable]
    public class FingerRig
    {
        [Tooltip("Oś zgięcia palców w lokalnym układzie kości palca.")]
        public Vector3 CurlAxis = new Vector3(0f, 0f, -1f);
        [Tooltip("5 palców × 3 człony: kciuk, wskazujący, środkowy, serdeczny, mały.")]
        public Transform[] Bones = new Transform[15];

        private Quaternion[] _rest;

        public void CaptureRest()
        {
            _rest = new Quaternion[Bones.Length];
            for (int i = 0; i < Bones.Length; i++) _rest[i] = Bones[i] != null ? Bones[i].localRotation : Quaternion.identity;
        }

        public void Apply(HandPose pose, float weight)
        {
            if (_rest == null) CaptureRest();
            for (int f = 0; f < 5; f++)
            {
                Vector3 curl = pose.For(f) * weight;
                for (int j = 0; j < 3; j++)
                {
                    var bone = Bones[f * 3 + j];
                    if (bone == null) continue;
                    bone.localRotation = _rest[f * 3 + j] * Quaternion.AngleAxis(curl[j], CurlAxis);
                }
            }
        }
    }
}
