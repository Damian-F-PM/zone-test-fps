using System;
using Strefa.Player;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Parametry pola ze szkłem (dane).</summary>
    [Serializable]
    public sealed class GlassSpec
    {
        [Tooltip("Szansa skaleczenia na metr przy marszu; rośnie z kwadratem prędkości.")]
        [Range(0f, 1f)] public float CutChancePerMeter = 0.12f;
        [Tooltip("Do tej prędkości (m/s) w kucaniu szkło nie tnie.")]
        public float SafeCrouchSpeed = 1.4f;
        [Tooltip("Hałas chrzęszczącego szkła na metr przy marszu (m); w kucaniu ostrożnie dużo ciszej.")]
        public float WalkNoise = 9f;
        public float CrouchNoise = 2f;
        public string WoundId = "laceration";
    }

    public static class GlassHazardMath
    {
        /// <summary>Szansa skaleczenia na metr: 0 w ostrożnym kucaniu, przy marszu bazowa, w biegu dużo większa.</summary>
        public static float CutChancePerMeter(float speed, bool crouched, float walkSpeed, GlassSpec s)
        {
            if (speed < 0.05f || (crouched && speed <= s.SafeCrouchSpeed)) return 0f;
            float k = speed / Mathf.Max(0.01f, walkSpeed);
            return Mathf.Clamp01(s.CutChancePerMeter * k * k);
        }

        /// <summary>Szansa skaleczenia na odcinku <paramref name="meters"/> (niezależne próby na metr).</summary>
        public static float CutChance(float perMeter, float meters) => 1f - Mathf.Pow(1f - Mathf.Clamp01(perMeter), Mathf.Max(0f, meters));

        public static float Noise(bool crouched, float speed, float walkSpeed, GlassSpec s) =>
            speed < 0.05f ? 0f : crouched ? s.CrouchNoise : s.WalkNoise * Mathf.Max(1f, speed / Mathf.Max(0.01f, walkSpeed));
    }

    /// <summary>
    /// Pole ze szkłem (prostopadłościan <see cref="Size"/> wokół obiektu): idąc normalnie można się skaleczyć w stopę
    /// i słychać chrzęst; w kucaniu, powoli, przejdzie się cicho i bezpiecznie.
    /// </summary>
    public sealed class GlassHazard : MonoBehaviour
    {
        public Vector3 Size = new Vector3(2f, 1f, 8f);
        public GlassSpec Spec = new GlassSpec();

        private PlayerMotor _motor;
        private PlayerWounds _wounds;
        private Vector3 _last;
        private bool _inside;
        private float _noiseMeters;

        private void Update()
        {
            if (_motor == null)
            {
                _motor = FindAnyObjectByType<PlayerMotor>();
                if (_motor != null) _wounds = _motor.GetComponent<PlayerWounds>();
                if (_motor == null) return;
            }
            var p = _motor.transform.position;
            var local = transform.InverseTransformPoint(p);
            bool inside = Mathf.Abs(local.x) <= Size.x / 2f && Mathf.Abs(local.z) <= Size.z / 2f && local.y >= -0.5f && local.y <= Size.y;
            if (!inside || !_inside || _motor.ExternalControl) { _inside = inside; _last = p; return; }
            var d = p - _last;
            _last = p;
            d.y = 0f;
            float meters = Mathf.Min(d.magnitude, 1f);
            if (meters <= 0f) return;

            float walk = _motor.Settings.WalkSpeed;
            float perMeter = GlassHazardMath.CutChancePerMeter(_motor.Speed, _motor.Crouched, walk, Spec);
            if (perMeter > 0f && UnityEngine.Random.value < GlassHazardMath.CutChance(perMeter, meters) && _wounds != null)
                _wounds.Inflict(Spec.WoundId, PlayerWounds.RandomLeg());

            _noiseMeters += meters;
            if (_noiseMeters < 0.75f) return;
            _noiseMeters = 0f;
            float noise = GlassHazardMath.Noise(_motor.Crouched, _motor.Speed, walk, Spec);
            if (noise > 0f) NoiseBus.Emit(p, noise, "szkło pod butami");
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.6f, 0.9f, 1f, 0.4f);
            Gizmos.DrawWireCube(new Vector3(0f, Size.y / 2f, 0f), Size);
        }
    }
}
