using System;

namespace Strefa.Player
{
    [Serializable]
    public class MotorSettings
    {
        public float WalkSpeed = 2.5f;
        public float SprintSpeed = 5.0f;
        [UnityEngine.Tooltip("Sprint taktyczny (dwa razy Shift): broń w górze, szybciej, tętno rośnie mocniej.")]
        public float TacticalSprintSpeed = 6.5f;
        public float CrouchSpeed = 1.3f;
        public float Acceleration = 12f;
        public float Gravity = -9.81f;

        public float StandHeight = 1.8f;
        public float CrouchHeight = 1.2f;
        [UnityEngine.Tooltip("O ile obniżają się biodra w pełnym przysiadzie (m).")]
        public float CrouchHipDrop = 0.55f;
        public float CrouchTransitionSpeed = 8f;

        public float StepFrequency = 1.8f;
        [UnityEngine.Tooltip("Pionowe bujanie bioder przy chodzie (m); kamera w oczach buja się razem z ciałem.")]
        public float HipBob = 0.02f;
    }

    public static class MotorMath
    {
        /// <summary>Docelowa prędkość. Bieg tylko przy ruchu do przodu i bez kucania.</summary>
        public static float TargetSpeed(float inputMagnitude, bool sprint, bool crouched, float forwardInput, MotorSettings s, bool tactical = false)
        {
            if (inputMagnitude < 0.01f) return 0f;
            float speed = crouched ? s.CrouchSpeed : (sprint && forwardInput > 0.1f ? (tactical ? s.TacticalSprintSpeed : s.SprintSpeed) : s.WalkSpeed);
            return speed * UnityEngine.Mathf.Clamp01(inputMagnitude);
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
    }
}
