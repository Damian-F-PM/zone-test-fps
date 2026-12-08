using System.Collections.Generic;
using System.Text;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Kołysanie broni od statusów gracza: składa warstwy (<see cref="SwayLayer"/>) i złą pozycję strzelecką
    /// w jedną odchyłkę, którą <see cref="WeaponHandler"/> dokłada do pozy. Bezwładność od myszy zostaje w WeaponHandler.
    /// </summary>
    [DefaultExecutionOrder(11)]
    public sealed class WeaponSway : MonoBehaviour
    {
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private PlayerVitals vitals;

        [SerializeReference, SubclassPicker]
        private List<SwayLayer> layers = DefaultLayers();

        [Header("Zła pozycja strzelecka (przy pełnym zmęczeniu długim)")]
        [Tooltip("Przesunięcie kolby w dołku, układ celowania (m): na zewnątrz, w dół, do tyłu.")]
        [SerializeField] private Vector3 posturePosition = new Vector3(0.015f, 0f, -0.01f);
        [Tooltip("Obrót broni (°): lufa w dół, w lewo, przechył.")]
        [SerializeField] private Vector3 postureEuler = new Vector3(1.2f, -0.8f, 6f);
        [Tooltip("W ADS: przyrządy poza osią oka (m).")]
        [SerializeField] private Vector3 postureAdsEyeOffset = new Vector3(0.004f, -0.006f, 0f);
        [Tooltip("Ile obrotu z pozycji zostaje w ADS.")]
        [SerializeField] private float postureAdsScale = 0.5f;

        private float _posture;

        public IReadOnlyList<SwayLayer> Layers => layers;
        /// <summary>Bieżąca odchyłka broni (°), po skalowaniu w ADS.</summary>
        public Vector3 Euler { get; private set; }

        public static List<SwayLayer> DefaultLayers() => new List<SwayLayer>
        {
            new BreathSwayLayer(), new PulseSwayLayer(), new TremorSwayLayer(), new SagSwayLayer(), new DriftSwayLayer(),
        };

        public void Configure(WeaponHandler weaponHandler, PlayerVitals playerVitals) { handler = weaponHandler; vitals = playerVitals; }

        private void Update()
        {
            if (handler == null || vitals == null) return;
            float dt = Time.deltaTime, time = Time.time, ads = handler.AdsWeight;

            Vector3 euler = Vector3.zero;
            foreach (var layer in layers)
            {
                if (layer == null) continue;
                euler += layer.Evaluate(vitals, time, dt) * Mathf.Lerp(1f, layer.AdsScale, ads);
            }

            var def = handler.Weapon != null ? handler.Weapon.Definition : null;
            if (def != null) euler *= handler.GripScale(def.RestedSwayScale, def.TiredSwayScale);
            handler.SetGripFatigue(vitals.Get(VitalChannels.GripFatigue));

            _posture += (vitals.Get(VitalChannels.PostureError) - _posture) * (1f - Mathf.Exp(-dt / 0.5f));
            euler += postureEuler * (_posture * Mathf.Lerp(1f, postureAdsScale, ads));
            Euler = euler;

            handler.SetVitalsSway(Quaternion.Euler(euler), posturePosition * _posture, postureAdsEyeOffset * _posture,
                vitals.Get(VitalChannels.AdsSpeedScale), vitals.Get(VitalChannels.RecoilRecoveryScale));

            var sb = new StringBuilder();
            foreach (var layer in layers)
                if (layer != null) sb.Append($"{layer.DisplayName} {layer.Amplitude:0.00}°, ");
            sb.Append($"pozycja {_posture:0.00}");
            DebugOverlay.SetLine("Kołysanie", sb.ToString());
        }

        private void OnDisable()
        {
            if (handler != null) handler.SetVitalsSway(Quaternion.identity, Vector3.zero, Vector3.zero, 1f, 1f);
        }
    }
}
