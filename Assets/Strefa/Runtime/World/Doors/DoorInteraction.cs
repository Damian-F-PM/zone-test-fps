using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Gracz przy drzwiach. Patrzysz na drzwi: F otwiera/zamyka niezamknięte; przy zamkniętych na klucz F przytrzymane
    /// pracuje narzędziem z lewej dłoni (wytrych albo łom, wyjęte z kieszeni). K to kopniak.
    /// Czynność blokuje ruch, przerwanie wytrycha zeruje jego postęp. Hałas idzie do <see cref="NoiseBus"/>.
    /// </summary>
    public sealed class DoorInteraction : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerVitals vitals;

        [Tooltip("Zasięg ręki do drzwi (m).")]
        public float Reach = 1.6f;
        [Tooltip("Siła kopniaka zdrowej, stojącej postaci (później: rany nóg ją obniżą).")]
        public float KickPower = 1f;
        public float KickCooldown = 0.9f;
        [Tooltip("Skok tętna po kopniaku (BPM) i czas jego trwania (s).")]
        public float KickHeartSpike = 18f;
        public float KickHeartSeconds = 8f;
        [Tooltip("Co ile sekund ciągła czynność (łom) zgłasza hałas.")]
        public float NoiseInterval = 0.5f;
        [Header("Animacja narzędzia (placeholder)")]
        [Tooltip("Łom: odległość dłoni od końca pazura wsuniętego w szczelinę (m) i wychylenie dźwigni (°) z okresem (s).")]
        public float PryReach = 0.36f;
        public float PryLeverDegrees = 16f;
        public float PryLeverPeriod = 0.9f;
        [Tooltip("Wytrych: odległość dłoni od zamka (m) i drgania przy pracy (°).")]
        public float PickReach = 0.12f;
        public float PickJiggleDegrees = 5f;
        [Tooltip("Czas podejścia dłoni z narzędziem do zamka (s); w tym czasie postęp jeszcze nie rośnie.")]
        public float ToolApproachTime = 0.35f;

        private Door _focus, _working;
        private DoorMethod _method;
        private bool _lockedMovement;
        private float _kickTimer, _noiseTimer, _messageTimer, _workTime;
        private string _message;
        private GUIStyle _style;

        public Door Focus => _focus;
        public bool Working => _working != null;

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, PlayerMotor playerMotor, PlayerVitals playerVitals)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; motor = playerMotor; vitals = playerVitals;
        }

        private void OnEnable() => NoiseBus.Emitted += OnNoise;
        private void OnDisable() { NoiseBus.Emitted -= OnNoise; Stop(); }

        private void Update()
        {
            float dt = Time.deltaTime;
            _kickTimer -= dt;
            _messageTimer -= dt;
            if (input == null || eye == null) return;

            // Z narzędziem w dłoni drzwi działają też przy patrzeniu w dół (zamek z bliska jest nisko, włącza się tryb kieszeni).
            bool pocketsBusy = pockets != null && ((pockets.ModeActive && !pockets.HoldsTool) || pockets.Busy || pockets.ExternalBusy);
            _focus = pocketsBusy ? null : FindDoor();
            if (_working != null && (_working != _focus || !input.InteractHeld)) Stop();
            if (_focus == null) { DebugOverlay.RemoveLine("Drzwi"); return; }

            var model = _focus.Model;
            if (input.KickPressedThisFrame && _working == null) Kick(model);
            else if (input.InteractPressedThisFrame && _working == null) Interact(model);
            if (_working != null) Work(dt);
            DebugOverlay.SetLine("Drzwi", $"{_focus.Label}: {model.Describe()}");
        }

        private Door FindDoor()
        {
            var hits = Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            Door best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = Door.FromCollider(h.collider);
            }
            return best;
        }

        private void Interact(DoorModel model)
        {
            if (model.CanOpen) { model.ToggleOpen(); return; }
            var tool = HeldTool();
            if (tool == null)
            {
                Show("Zamknięte na klucz. Weź łom albo wytrych do ręki: Y (szybki dostęp) albo cyfrą z kieszeni. Albo kopnij (K).", 4f);
                return;
            }
            if (tool.Kind == DoorToolKind.Key)
            {
                var step = model.UseKey(tool.KeyId);
                if (step.Message != null) Show(step.Message);
                if (step.Opened) model.ToggleOpen();
                return;
            }
            if (tool.Kind == DoorToolKind.Crowbar && !model.Spec.CanPry)
            {
                Show("Łom nie ma tu zaczepienia.");
                return;
            }
            _working = _focus;
            _method = tool.Kind == DoorToolKind.Lockpick ? DoorMethod.Pick : DoorMethod.Pry;
            _noiseTimer = 0f;
            _workTime = 0f;
            if (motor != null && !motor.MovementLocked) { motor.MovementLocked = true; _lockedMovement = true; }
        }

        private void Work(float dt)
        {
            var tool = HeldTool();
            var model = _working.Model;
            if (tool == null) { Stop(); return; }
            _workTime += dt;
            if (pockets != null) pockets.SetToolPose(ToolPose(_working, _method, _workTime));
            if (_workTime < ToolApproachTime) { Show(_method == DoorMethod.Pick ? "Wytrych do zamka…" : "Łom w szczelinę…", 0.2f); return; }
            DoorStep step;
            if (_method == DoorMethod.Pick)
            {
                float tremor = vitals != null ? vitals.Get(VitalChannels.Tremor) : 0f;
                step = model.Pick(dt, tool.Quality, tremor);
                Show($"Wytrych: {model.PickProgress:P0} (puszczenie F zeruje postęp)", 0.2f);
            }
            else
            {
                step = model.Pry(dt, tool.Quality);
                Show($"Łom: {model.PryProgress:P0}", 0.2f);
            }

            if ((_noiseTimer -= dt) <= 0f || step.Opened)
            {
                if (step.Noise > 0f) { NoiseBus.Emit(_working.transform.position, step.Noise, _method == DoorMethod.Pick ? "wytrych" : "łom"); _noiseTimer = NoiseInterval; }
            }
            if (step.Opened)
            {
                Show(step.Message);
                var door = _working;
                Stop();
                door.Model.ToggleOpen();
            }
        }

        private void Kick(DoorModel model)
        {
            if (_kickTimer > 0f) return;
            if (motor != null && motor.Low) { Show(motor.Prone ? "Leżąc nie kopniesz." : "Z kucnięcia nie kopniesz."); return; }
            float legs = vitals != null ? vitals.Get(WoundChannels.KickPowerScale) : 1f;
            if (legs < 0.2f) { Show("Z tą nogą nie kopniesz."); return; }
            _kickTimer = KickCooldown;
            var step = model.Kick(KickPower * legs, Random.value);
            NoiseBus.Emit(_focus.transform.position, step.Noise, "kopniak");
            if (vitals != null) vitals.Model.AddModifier(this, VitalChannels.HeartRateOffset, KickHeartSpike, KickHeartSeconds);
            if (step.Message != null) Show(step.Message);
        }

        /// <summary>
        /// Placeholder animacji: dłoń z narzędziem przy zamku. Łom: pazur w szczelinie, dłoń odsunięta o długość pręta i kołysze nim
        /// jak dźwignią (wokół pionu, coraz mocniej z postępem). Wytrych: dłoń tuż przy zamku, drobne drgania.
        /// Narzędzie wychodzi wzdłuż osi Z dłoni (<see cref="Strefa.Inventory.HeldVisuals"/>).
        /// </summary>
        private (Vector3, Quaternion) ToolPose(Door door, DoorMethod method, float time)
        {
            Vector3 lockPos = door.LockPosition;
            Vector3 into = lockPos - eye.position;
            into.y = 0f;
            into = into.sqrMagnitude > 1e-4f ? into.normalized : door.transform.forward;
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / Mathf.Max(0.01f, ToolApproachTime)));
            if (method == DoorMethod.Pry)
            {
                float progress = door.Model.PryProgress;
                float lever = approach * Mathf.Sin(time * Mathf.PI * 2f / PryLeverPeriod) * PryLeverDegrees * (0.6f + 0.4f * progress);
                Vector3 dir = Quaternion.AngleAxis(lever, Vector3.up) * Quaternion.AngleAxis(-8f, Vector3.Cross(Vector3.up, into)) * into;
                Vector3 pos = lockPos - dir * Mathf.Lerp(PryReach + 0.12f, PryReach, approach);
                return (pos, Quaternion.LookRotation(dir, Vector3.up));
            }
            float jiggle = Mathf.Sin(time * 23f) * PickJiggleDegrees * approach;
            Vector3 pickDir = Quaternion.AngleAxis(jiggle * 0.3f, Vector3.up) * into;
            Vector3 pickPos = lockPos + Vector3.down * 0.05f - pickDir * Mathf.Lerp(PickReach + 0.1f, PickReach, approach);
            return (pickPos, Quaternion.LookRotation(pickDir, Vector3.up) * Quaternion.AngleAxis(jiggle, Vector3.forward));
        }

        private DoorToolComponent HeldTool() => pockets != null ? pockets.Held?.Definition?.FindComponent<DoorToolComponent>() : null;

        private void Stop()
        {
            if (_working != null && _method == DoorMethod.Pick && _working.Model.Lock == DoorLock.Locked && _working.Model.PickProgress > 0f)
            {
                _working.Model.InterruptPick();
                Show("Wytrych wypadł z zamka. Postęp stracony.");
            }
            _working = null;
            if (pockets != null) pockets.SetToolPose(null);
            if (_lockedMovement && motor != null) motor.MovementLocked = false;
            _lockedMovement = false;
        }

        private void OnNoise(NoiseEvent e) => DebugOverlay.SetLine("Hałas", $"{e.Source}, słychać na {e.Radius:0} m");

        private void Show(string text, float seconds = 2.5f) { _message = text; _messageTimer = seconds; }

        private string Hint()
        {
            if (_focus == null) return null;
            var model = _focus.Model;
            if (_working != null) return null;
            if (model.CanOpen) return $"{_focus.Label}: F {(model.IsOpen ? "zamknij" : "otwórz")}";
            var tool = HeldTool();
            string withTool = tool == null ? "potrzebny łom albo wytrych w ręce (Y: szybki dostęp)" : tool.Kind == DoorToolKind.Lockpick ? "F (trzymaj): wytrych, cicho i wolno"
                : tool.Kind == DoorToolKind.Key ? "F: klucz" : "F (trzymaj): łom, głośno, zostaje ślad";
            return $"{_focus.Label} (zamknięte)   {withTool}   K: kopniak, bardzo głośno";
        }

        private void OnGUI()
        {
            string hint = Hint();
            string message = _messageTimer > 0f ? _message : null;
            if (hint == null && message == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            float y = Screen.height * 0.62f;
            if (hint != null) GUI.Label(new Rect(0, y, Screen.width, 24), hint, _style);
            if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style);
        }
    }
}
