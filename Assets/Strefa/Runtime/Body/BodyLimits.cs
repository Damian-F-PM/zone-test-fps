using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Limity stawów (stopnie). Uzgodnione 29.11: kręgosłup ±60° skrętu, +50°/−40° pochylenia; szyja i głowa ±75° / ±60°.</summary>
    [Serializable]
    public class BodyLimits
    {
        public float SpineYaw = 60f;
        public float SpinePitchUp = 50f;
        public float SpinePitchDown = 40f;
        public float NeckYaw = 75f;
        public float NeckPitch = 60f;
        [Tooltip("Udział kolejnych kręgów (Spine, Chest, UpperChest) w skręcie tułowia. Suma = 1.")]
        public float[] SpineWeights = { 0.25f, 0.35f, 0.40f };
        [Tooltip("Udział szyi w skręcie głowy; reszta przypada na głowę.")]
        public float NeckShare = 0.4f;
    }

    public static class SpineSolver
    {
        /// <summary>Rotacja tułowia względem bioder: skręt i pochylenie przycięte do limitów.</summary>
        public static Quaternion TorsoRotation(float yawRelativeToHips, float pitchUp, BodyLimits limits)
        {
            float yaw = Mathf.Clamp(yawRelativeToHips, -limits.SpineYaw, limits.SpineYaw);
            float pitch = Mathf.Clamp(pitchUp, -limits.SpinePitchDown, limits.SpinePitchUp);
            return YawPitch(yaw, pitch);
        }

        /// <summary>Reszta obrotu głowy (po tułowiu) przycięta do limitów szyi.</summary>
        public static Quaternion NeckRotation(Quaternion remaining, BodyLimits limits)
        {
            var (yaw, pitch) = ToYawPitch(remaining);
            return YawPitch(Mathf.Clamp(yaw, -limits.NeckYaw, limits.NeckYaw), Mathf.Clamp(pitch, -limits.NeckPitch, limits.NeckPitch));
        }

        public static Quaternion YawPitch(float yaw, float pitchUp) =>
            Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitchUp, Vector3.right);

        public static (float yaw, float pitchUp) ToYawPitch(Quaternion q)
        {
            Vector3 f = q * Vector3.forward;
            return (Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// Obraca łańcuch kości (od dołu) tak, żeby łącznie dały <paramref name="total"/> w układzie <paramref name="frame"/>.
        /// Każda kość dostaje ułamek obrotu według wag, wokół własnego stawu. Niezależne od osi kości modelu.
        /// </summary>
        public static void ApplyChain(Transform[] bones, float[] weights, Quaternion frame, Quaternion total)
        {
            Quaternion inverseFrame = Quaternion.Inverse(frame);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                Quaternion part = Quaternion.Slerp(Quaternion.identity, total, weights[i]);
                bones[i].rotation = frame * part * inverseFrame * bones[i].rotation;
            }
        }
    }
}
