using System;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Postawa: stoi, kuca albo leży.</summary>
    public enum Stance { Stand, Crouch, Prone }

    [Serializable]
    public class MotorSettings
    {
        public float WalkSpeed = 2.5f;
        public float SprintSpeed = 5.0f;
        [Tooltip("Sprint taktyczny (dwa razy Shift): broń w górze, szybciej, tętno rośnie mocniej.")]
        public float TacticalSprintSpeed = 6.5f;
        public float CrouchSpeed = 1.3f;
        [Tooltip("Czołganie (m/s).")]
        public float ProneSpeed = 0.6f;
        public float Gravity = -9.81f;

        [Header("Inercja")]
        [Tooltip("Rozpędzanie bez obciążenia (m/s²).")]
        public float Acceleration = 10f;
        [Tooltip("Hamowanie i wytracanie prędkości w bok przy skręcie, bez obciążenia (m/s²).")]
        public float Deceleration = 14f;
        [Tooltip("O ile pełne obciążenie (masa komfortowa) wydłuża rozpędzanie i hamowanie: przyspieszenie / (1 + k · obciążenie).")]
        public float LoadInertia = 0.6f;
        [Tooltip("Bieg z obciążeniem: od tego obciążenia (1 = masa komfortowa) prędkość biegu spada.")]
        public float SprintLoadStart = 0.5f;
        [Tooltip("Najmniejszy mnożnik prędkości biegu przy dużym obciążeniu (drobna kara).")]
        [Range(0.5f, 1f)] public float SprintLoadMinScale = 0.85f;
        [Tooltip("Ułamek przyspieszenia w powietrzu.")]
        [Range(0f, 1f)] public float AirControl = 0.15f;

        [Header("Skok")]
        [Tooltip("Wysokość skoku bez obciążenia (m).")]
        public float JumpHeight = 0.45f;
        [Tooltip("Najmniejszy mnożnik wysokości skoku przy dużym obciążeniu.")]
        [Range(0.2f, 1f)] public float JumpLoadMinScale = 0.6f;

        [Header("Postawa")]
        public float StandHeight = 1.8f;
        public float CrouchHeight = 1.2f;
        [Tooltip("Kapsuła w leżeniu: wysokość i promień (m). Dokładny obrys ciała ze sprzętem sprawdza GearEnvelope.")]
        public float ProneHeight = 0.34f;
        public float ProneRadius = 0.17f;
        [Tooltip("O ile obniżają się biodra w pełnym przysiadzie (m).")]
        public float CrouchHipDrop = 0.55f;
        public float CrouchTransitionSpeed = 8f;
        [Tooltip("Czas położenia się albo wstania z leżenia (s).")]
        public float ProneTransitionTime = 0.8f;

        public float StepFrequency = 1.8f;
        [Tooltip("Pionowe bujanie bioder przy chodzie (m); kamera w oczach buja się razem z ciałem.")]
        public float HipBob = 0.02f;
    }

    public static class MotorMath
    {
        /// <summary>Docelowa prędkość. Bieg tylko przy ruchu do przodu i na stojąco.</summary>
        public static float TargetSpeed(float inputMagnitude, bool sprint, bool crouched, float forwardInput, MotorSettings s, bool tactical = false)
            => TargetSpeed(inputMagnitude, sprint, crouched ? Stance.Crouch : Stance.Stand, forwardInput, s, tactical);

        public static float TargetSpeed(float inputMagnitude, bool sprint, Stance stance, float forwardInput, MotorSettings s, bool tactical = false)
        {
            if (inputMagnitude < 0.01f) return 0f;
            float speed = stance == Stance.Prone ? s.ProneSpeed
                : stance == Stance.Crouch ? s.CrouchSpeed
                : (sprint && forwardInput > 0.1f ? (tactical ? s.TacticalSprintSpeed : s.SprintSpeed) : s.WalkSpeed);
            return speed * Mathf.Clamp01(inputMagnitude);
        }

        /// <summary>Czy docelowa prędkość (przed mnożnikami) to bieg, a nie chód ani kucanie.</summary>
        public static bool IsRunning(float targetSpeed, MotorSettings s) => targetSpeed > s.WalkSpeed + 0.01f;

        /// <summary>
        /// Sprint taktyczny: zaczyna się po dwukrotnym Shift przy ruchu do przodu, trwa, póki Shift jest wciśnięty i gracz biegnie
        /// do przodu; kończy go kucnięcie, celowanie, zablokowany ruch albo za wysokie tętno (<paramref name="allowed"/>).
        /// </summary>
        public static bool TacticalSprint(bool active, bool doubleTapped, bool sprintHeld, bool crouched, float forwardInput, bool aiming, bool locked, bool allowed)
        {
            bool canRun = sprintHeld && !crouched && forwardInput > 0.1f && !aiming && !locked && allowed;
            return canRun && (active || doubleTapped);
        }

        /// <summary>Mnożnik przyspieszenia i hamowania od obciążenia (1 bez obciążenia, mniej z ciężkim szpejem).</summary>
        public static float LoadAccelerationScale(float load, MotorSettings s) => 1f / (1f + Mathf.Max(0f, s.LoadInertia) * Mathf.Max(0f, load));

        /// <summary>Mnożnik prędkości biegu od obciążenia: 1 do <see cref="MotorSettings.SprintLoadStart"/>, potem liniowo do minimum przy obciążeniu o 1 większym.</summary>
        public static float LoadSprintScale(float load, MotorSettings s) =>
            Mathf.Lerp(1f, s.SprintLoadMinScale, Mathf.Clamp01(load - s.SprintLoadStart));

        /// <summary>Mnożnik wysokości skoku od obciążenia (pełne obciążenie: połowa drogi do minimum, podwójne: minimum).</summary>
        public static float LoadJumpScale(float load, MotorSettings s) => Mathf.Lerp(1f, s.JumpLoadMinScale, Mathf.Clamp01(load * 0.5f));

        /// <summary>Prędkość pionowa na wybicie, żeby wznieść się o <paramref name="height"/> (m) przy grawitacji <paramref name="gravity"/> (&lt; 0).</summary>
        public static float JumpVelocity(float height, float gravity) => Mathf.Sqrt(2f * Mathf.Max(0f, height) * Mathf.Abs(gravity));

        /// <summary>
        /// Inercja w poziomie: składowa wzdłuż kierunku docelowego rośnie z przyspieszeniem <paramref name="accel"/>, nadmiar i składowa w bok
        /// spadają z <paramref name="decel"/>. Ostry skręt w biegu najpierw wytraca prędkość, potem rozpędza w nowym kierunku.
        /// </summary>
        public static Vector3 Accelerate(Vector3 current, Vector3 target, float accel, float decel, float dt)
        {
            float targetSpeed = target.magnitude;
            if (targetSpeed < 1e-4f) return Vector3.MoveTowards(current, Vector3.zero, decel * dt);
            Vector3 dir = target / targetSpeed;
            float along = Vector3.Dot(current, dir);
            Vector3 side = current - dir * along;
            float rate = along < targetSpeed ? accel : decel;
            along = Mathf.MoveTowards(along, targetSpeed, rate * dt);
            side = Vector3.MoveTowards(side, Vector3.zero, decel * dt);
            return dir * along + side;
        }

        /// <summary>Kolejna postawa po klawiszu: C przełącza kucanie (z leżenia na kucanie), Z przełącza leżenie, spacja z leżenia na kucanie, z kucania na stojąco.</summary>
        public static Stance NextStance(Stance current, bool crouchKey, bool proneKey, bool jumpKey)
        {
            if (proneKey) return current == Stance.Prone ? Stance.Crouch : Stance.Prone;
            if (crouchKey) return current == Stance.Crouch ? Stance.Stand : Stance.Crouch;
            if (jumpKey && current == Stance.Prone) return Stance.Crouch;
            if (jumpKey && current == Stance.Crouch) return Stance.Stand;
            return current;
        }

        /// <summary>Wysokość kapsuły dla postawy.</summary>
        public static float Height(Stance stance, MotorSettings s) =>
            stance == Stance.Prone ? s.ProneHeight : stance == Stance.Crouch ? s.CrouchHeight : s.StandHeight;
    }
}
