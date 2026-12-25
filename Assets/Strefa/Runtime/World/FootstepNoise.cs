using System;
using Strefa.Player;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Parametry hałasu kroków (dane na komponencie gracza).</summary>
    [Serializable]
    public sealed class FootstepSettings
    {
        [Tooltip("Długość kroku (m): co tyle zgłaszany jest hałas.")] public float StepLength = 0.75f;
        [Tooltip("Zasięg hałasu kroku w kucaniu (m).")] public float CrouchRadius = 1.5f;
        [Tooltip("Zasięg przy marszu (m).")] public float WalkRadius = 5f;
        [Tooltip("Zasięg przy biegu (m).")] public float SprintRadius = 12f;
    }

    public static class FootstepMath
    {
        /// <summary>Zasięg hałasu jednego kroku (m). <paramref name="scale"/> z kanału ran (kulejąca noga głośniej).</summary>
        public static float Radius(float speed, bool crouched, float walkSpeed, float sprintSpeed, FootstepSettings s, float scale)
        {
            if (speed < 0.1f) return 0f;
            float r = crouched ? s.CrouchRadius
                : speed <= walkSpeed ? s.WalkRadius * Mathf.Clamp01(speed / Mathf.Max(0.01f, walkSpeed))
                : Mathf.Lerp(s.WalkRadius, s.SprintRadius, Mathf.InverseLerp(walkSpeed, sprintSpeed, speed));
            return r * Mathf.Max(0f, scale);
        }
    }

    /// <summary>Kroki gracza jako hałas w <see cref="NoiseBus"/>: kucanie cicho, bieg głośno, ranna noga głośniej.</summary>
    public sealed class FootstepNoise : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerVitals vitals;
        public FootstepSettings Settings = new FootstepSettings();

        private Vector3 _last;
        private float _distance;

        public void Configure(PlayerMotor playerMotor, PlayerVitals playerVitals) { motor = playerMotor; vitals = playerVitals; }

        private MovementAudio _audio;
        private float _airTime;
        private bool _wasGrounded;

        private void Start()
        {
            _last = transform.position;
            if (motor != null && !TryGetComponent(out _audio)) _audio = gameObject.AddComponent<MovementAudio>();
        }

        private void Update()
        {
            var p = transform.position;
            var d = p - _last;
            _last = p;
            if (motor == null || motor.ExternalControl)
            {
                _distance = _airTime = 0f;
                _wasGrounded = false;
                return;
            }
            if (!motor.Grounded)
            {
                if (_wasGrounded && d.y > .001f && _audio) _audio.Step(_last, 3f, false);
                _wasGrounded = false;
                _airTime += Time.deltaTime;
                _distance = 0f;
                return;
            }
            if (_airTime > .15f && _audio) _audio.Land(p, false);
            _airTime = 0f;
            _wasGrounded = true;
            d.y = 0f;
            _distance += Mathf.Min(d.magnitude, 1f);
            if (_distance < Settings.StepLength) return;
            _distance -= Settings.StepLength;
            float scale = vitals != null ? vitals.Get(WoundChannels.FootstepNoiseScale) : 1f;
            float rattle = vitals != null ? vitals.Get(AttachmentHazards.RattleChannel) : 1f;
            float r = FootstepMath.Radius(motor.Speed, motor.Low, motor.Settings.WalkSpeed, motor.Settings.SprintSpeed, Settings, scale * rattle);
            if (r > 0.05f && _audio) _audio.Step(p, r, rattle > 1.01f);
            if (r > 0.05f) NoiseBus.Emit(p, r, scale > 1.05f ? "kroki (kuleje)" : rattle > 1.01f ? "kroki (brzęk przypiętych rzeczy)" : "kroki");
        }
    }
}
