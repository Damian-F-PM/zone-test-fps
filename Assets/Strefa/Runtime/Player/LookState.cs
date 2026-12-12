using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Stan trzech niezależnych osi. Pitch dodatni = w górę.
    /// Ciało: BodyYaw. Celowanie (oś widoku): AimYaw, AimPitch; broń: celowanie + WeaponOffset (swobodne celowanie). Kamera: celowanie + przesunięcie freelooka.
    /// </summary>
    public struct LookState
    {
        public float BodyYaw;
        public float AimYaw;
        public float AimPitch;
        public float FreeYaw;
        public float FreePitch;
        public bool Freelook;
        /// <summary>Swobodne celowanie: odchyłka broni od osi kamery (°, x = yaw, y = pitch). Zero = broń w środku ekranu.</summary>
        public Vector2 WeaponOffset;

        public float CameraYaw => AimYaw + FreeYaw;
        public float CameraPitch => AimPitch + FreePitch;

        public Quaternion BodyRotation => Quaternion.Euler(0f, BodyYaw, 0f);
        public Quaternion AimRotation => Quaternion.Euler(-AimPitch, AimYaw, 0f);
        public Quaternion CameraRotation => Quaternion.Euler(-CameraPitch, CameraYaw, 0f);
        /// <summary>Kierunek broni: oś celowania z odchyłką swobodnego celowania.</summary>
        public Quaternion WeaponRotation => AimRotation * FreeAimSolver.Rotation(WeaponOffset);
    }

    public static class LookSolver
    {
        private const float SnapEpsilon = 0.01f;

        /// <param name="deltaDegrees">Obrót z myszy w stopniach (x = w prawo, y = w górę).</param>
        /// <param name="moving">Czy postać się porusza (wtedy ciało dogania kierunek celowania).</param>
        /// <param name="holdBody">Ciało stoi w miejscu (np. patrzenie na własne kieszenie): bez obrotu w miejscu, celowanie (głowa) nie odchodzi od ciała dalej niż HoldBodyYawLimit.</param>
        public static void Step(ref LookState s, Vector2 deltaDegrees, bool freelook, bool moving, float dt, LookSettings settings, bool holdBody = false)
        {
            s.Freelook = freelook;
            if (freelook)
            {
                s.FreeYaw = Mathf.Clamp(s.FreeYaw + deltaDegrees.x, -settings.FreelookYawLimit, settings.FreelookYawLimit);
                float minPitch = Mathf.Max(-settings.FreelookPitchLimit, -settings.MaxPitch - s.AimPitch);
                float maxPitch = Mathf.Min(settings.FreelookPitchLimit, settings.MaxPitch - s.AimPitch);
                s.FreePitch = Mathf.Clamp(s.FreePitch + deltaDegrees.y, minPitch, maxPitch);
            }
            else
            {
                s.AimYaw = Mathf.Repeat(s.AimYaw + deltaDegrees.x + 180f, 360f) - 180f;
                s.AimPitch = Mathf.Clamp(s.AimPitch + deltaDegrees.y, -settings.MaxPitch, settings.MaxPitch);

                float decay = Mathf.Exp(-settings.FreelookReturnSpeed * dt);
                s.FreeYaw *= decay;
                s.FreePitch *= decay;
                if (Mathf.Abs(s.FreeYaw) < SnapEpsilon) s.FreeYaw = 0f;
                if (Mathf.Abs(s.FreePitch) < SnapEpsilon) s.FreePitch = 0f;
            }

            float diff = Mathf.DeltaAngle(s.BodyYaw, s.AimYaw);
            if (moving)
            {
                s.BodyYaw = Mathf.MoveTowardsAngle(s.BodyYaw, s.AimYaw, settings.BodyTurnSpeed * dt);
            }
            else if (Mathf.Abs(diff) > settings.TurnInPlaceThreshold)
            {
                if (holdBody) { if (Mathf.Abs(diff) > settings.HoldBodyYawLimit) s.AimYaw = Mathf.Repeat(s.BodyYaw + Mathf.Sign(diff) * settings.HoldBodyYawLimit + 180f, 360f) - 180f; }
                else s.BodyYaw = s.AimYaw - Mathf.Sign(diff) * settings.TurnInPlaceThreshold;
            }
            s.BodyYaw = Mathf.Repeat(s.BodyYaw + 180f, 360f) - 180f;
        }
    }
}
