using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Co mierzy klucz korekcyjny ubrania.</summary>
    public enum GarmentShapeKind { ArmDown, ArmForward, Elbow, Knee, Hip, HipBoth }

    /// <summary>Klucz korekcyjny rozpoznany po nazwie, np. <c>Knee_Left_060</c>, <c>Arm_Right_Down</c>, <c>Hip_Both_085</c>.</summary>
    public readonly struct GarmentShape
    {
        public readonly GarmentShapeKind Kind;
        public readonly bool Left;
        /// <summary>Kąt pełnej wagi (stopnie); 0 dla kluczy ramienia.</summary>
        public readonly int Angle;

        public GarmentShape(GarmentShapeKind kind, bool left, int angle) { Kind = kind; Left = left; Angle = angle; }
    }

    /// <summary>Zgięcia jednej strony ciała: ramię w dół i w przód (0..1), łokieć, kolano i biodro w stopniach.</summary>
    public struct GarmentBend
    {
        public float ArmDown, ArmForward, Elbow, Knee, Hip;
    }

    /// <summary>
    /// Klucze korekcyjne ubrań z wtyczki kroju (repo nowy_generator_ubran: <c>korekty.py</c>, <c>dopasowanie.py</c>): wagi
    /// z kątów stawów tymi samymi wzorami, którymi klucze powstały w Blenderze. Czysty C#.
    /// </summary>
    public static class GarmentCorrectives
    {
        /// <summary>sin²(78°): opuszczenie ramienia, przy którym klucz „Down” ma pełną wagę.</summary>
        private const float FullDown = 0.95677f;
        private const float MaxBend = 120f;

        public static bool TryParse(string name, out GarmentShape shape)
        {
            shape = default;
            if (string.IsNullOrEmpty(name)) return false;
            var f = name.Substring(name.LastIndexOf('.') + 1).Split('_');
            if (f.Length != 3) return false;
            bool left = f[1] == "Left", both = f[1] == "Both";
            if (!left && !both && f[1] != "Right") return false;
            if (f[0] == "Arm")
            {
                if (both || (f[2] != "Down" && f[2] != "Forward")) return false;
                shape = new GarmentShape(f[2] == "Down" ? GarmentShapeKind.ArmDown : GarmentShapeKind.ArmForward, left, 0);
                return true;
            }
            if (!int.TryParse(f[2], out int angle) || angle <= 0) return false;
            switch (f[0])
            {
                case "Elbow" when !both: shape = new GarmentShape(GarmentShapeKind.Elbow, left, angle); return true;
                case "Knee" when !both: shape = new GarmentShape(GarmentShapeKind.Knee, left, angle); return true;
                case "Hip": shape = new GarmentShape(both ? GarmentShapeKind.HipBoth : GarmentShapeKind.Hip, left, angle); return true;
                default: return false;
            }
        }

        /// <summary>Waga klucza 0..1 przy bieżących zgięciach.</summary>
        public static float Weight(GarmentShape shape, GarmentBend left, GarmentBend right)
        {
            var side = shape.Left ? left : right;
            switch (shape.Kind)
            {
                case GarmentShapeKind.ArmDown: return side.ArmDown;
                case GarmentShapeKind.ArmForward: return side.ArmForward;
                case GarmentShapeKind.Elbow: return Mathf.Clamp01(1f - Mathf.Abs(side.Elbow - shape.Angle) / 60f);
                case GarmentShapeKind.Knee: return Mathf.Clamp01(1f - Mathf.Abs(side.Knee - shape.Angle) / 30f);
                default:
                    float t = Mathf.Clamp01((shape.Kind == GarmentShapeKind.HipBoth ? Mathf.Min(left.Hip, right.Hip) : side.Hip) / shape.Angle);
                    return t * t;
            }
        }

        /// <summary>
        /// Zgięcia z kierunków kości. <paramref name="armInShoulder"/>: ramię w układzie obojczyka, <paramref name="thighInHips"/>:
        /// udo w układzie miednicy (oba w T-pozie: przód +Z, góra +Y); reszta w dowolnym wspólnym układzie.
        /// </summary>
        public static GarmentBend Measure(Vector3 armInShoulder, Vector3 upperArm, Vector3 forearm, Vector3 thighInHips, Vector3 thigh, Vector3 shin)
        {
            var a = armInShoulder.normalized;
            float down = Mathf.Max(0f, -a.y), forward = Mathf.Max(0f, a.z);
            return new GarmentBend
            {
                ArmDown = Mathf.Clamp01(down * down / FullDown),
                ArmForward = forward * forward,
                Elbow = Mathf.Min(MaxBend, Vector3.Angle(upperArm, forearm)),
                Knee = Mathf.Min(MaxBend, Vector3.Angle(thigh, shin)),
                Hip = Mathf.Max(0f, Mathf.Atan2(thighInHips.z, -thighInHips.y) * Mathf.Rad2Deg),
            };
        }
    }
}
