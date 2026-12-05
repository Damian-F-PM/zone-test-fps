using Strefa.Debugging;
using Strefa.Vitals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Rendering
{
    /// <summary>
    /// Obraz retro na kamerze gracza: co klatkę liczy <see cref="RetroModel"/> z ran (ból, utrata krwi, leki) i ustawia
    /// globalne parametry shadera <c>Strefa/RetroScreen</c> (pełnoekranowy przebieg w osobnym rendererze URP kamery gracza,
    /// więc pierścień 3D i lustro zostają ostre). F1 włącza i wyłącza efekt (porównanie).
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class RetroScreen : MonoBehaviour
    {
        public RetroSettings Settings;
        [SerializeField] private PlayerVitals vitals;
        [Tooltip("Efekt włączony na starcie.")]
        public bool Enabled = true;

        private static readonly int On = Shader.PropertyToID("_StrefaRetroOn");
        private static readonly int Res = Shader.PropertyToID("_StrefaRetroRes");
        private static readonly int Params = Shader.PropertyToID("_StrefaRetroParams");

        public RetroState State { get; private set; }

        public void Configure(PlayerVitals playerVitals, RetroSettings settings) { vitals = playerVitals; Settings = settings; }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) Enabled = !Enabled;
            if (Settings == null) { Shader.SetGlobalFloat(On, 0f); return; }

            var wounds = vitals != null ? vitals.Get<WoundsStatus>() : null;
            float pain = vitals != null ? vitals.Get(WoundChannels.Pain) : 0f;
            float loss = vitals != null ? vitals.Get(WoundChannels.BloodLoss) : 0f;
            float pills = wounds != null ? wounds.PainkillerStrength : 0f;
            float death = wounds != null ? 1f - wounds.DeathBlood : 0.45f;
            State = RetroModel.Evaluate(Settings, pain, loss, pills, death);

            var res = State.Resolution(Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f);
            Shader.SetGlobalFloat(On, Enabled ? 1f : 0f);
            Shader.SetGlobalVector(Res, new Vector4(res.x, res.y, 0f, 0f));
            Shader.SetGlobalVector(Params, new Vector4(State.Levels, State.Dither, State.Jitter, State.Smooth));
            DebugOverlay.SetLine("Obraz", Enabled
                ? $"retro {res.x:0}×{res.y:0}, piksel ×{State.Block:0.0}, drżenie {State.Jitter:P0}, gładkość {State.Smooth:P0} (F1: wyłącz)"
                : "retro wyłączone (F1: włącz)");
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(On, 0f);
            DebugOverlay.RemoveLine("Obraz");
        }
    }
}
