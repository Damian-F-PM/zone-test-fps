using System;

namespace Strefa.Player
{
    [Serializable]
    public class MotorSettings
    {
        public float WalkSpeed = 2.5f;
        public float SprintSpeed = 5.0f;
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
        public static float TargetSpeed(float inputMagnitude, bool sprint, bool crouched, float forwardInput, MotorSettings s)
        {
            if (inputMagnitude < 0.01f) return 0f;
            float speed = crouched ? s.CrouchSpeed : (sprint && forwardInput > 0.1f ? s.SprintSpeed : s.WalkSpeed);
            return speed * UnityEngine.Mathf.Clamp01(inputMagnitude);
        }
    }
}
