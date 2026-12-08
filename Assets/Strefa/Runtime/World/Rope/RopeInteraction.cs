using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Gracz i lina. Kotwiczenie: lina w lewej dłoni, patrzysz na punkt kotwiczny, F przytrzymane. Krótkie F na punkcie
    /// z liną = szarpnięcie (sprawdza, czy trzyma), F przytrzymane = zwinięcie liny. Przy krawędzi F = zjazd (W hamuje,
    /// S puszcza, spacja odbicie od ściany, na końcu liny spacja puszcza). Pod liną E = wspinanie: na przemian LPM i PPM
    /// w rytmie. Na górze E = wyjście na krawędź. Logika w <see cref="RopeModel"/> i <see cref="AnchorModel"/>.
    /// </summary>
    public sealed class RopeInteraction : MonoBehaviour
    {
        private enum Phase { Idle, Anchoring, Coiling, Holding, OnRope, Falling }

        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private Equipment equipment;

        public RopeSettings Settings = new RopeSettings();
        [Tooltip("Zasięg ręki do punktu kotwicznego (m).")]
        public float Reach = 2.2f;
        [Tooltip("Punkt kotwiczny jest wskazany, gdy kierunek do niego odchodzi od wzroku najwyżej o tyle stopni.")]
        public float AnchorGazeAngle = 15f;
        [Tooltip("Wskazany punkt (i kotwiczenie w trakcie) zostaje, dopóki kierunek nie odejdzie dalej niż tyle stopni.")]
        public float AnchorGazeRelease = 30f;
        [Tooltip("Trzymając linę po zawiązaniu: zjazd, gdy stoisz najwyżej tyle od krawędzi (m, w poziomie).")]
        public float HoldEdgeDistance = 1.6f;
        [Tooltip("Wysokość dłoni nad stopami przy wiszeniu (m).")]
        public float HangHeight = 2.0f;
        [Tooltip("Odległość ciała od ściany na linie (m).")]
        public float HangOut = 0.45f;
        [Tooltip("Czas zwijania liny (s).")]
        public float CoilSeconds = 2f;
        [Tooltip("Krótsze wciśnięcie F na punkcie z liną to szarpnięcie (s).")]
        public float TapSeconds = 0.3f;
        [Tooltip("Upadek z większej wysokości (m) to twarde lądowanie; dwa razy wyżej bardzo twarde.")]
        public float HardLanding = 2.5f;

        /// <summary>Upadek, który zadał obrażenia (twarde lądowanie); argument: wysokość (m). Tylko wtedy mogą odpaść przypięte rzeczy.</summary>
        public event System.Action<float> DamagingFall;

        private Phase _phase;
        private RopeAnchor _focus, _target, _ropeAnchor;
        private RopeModel _rope;
        private float _timer, _failTimer, _groundY, _fallStartY, _fallTime, _messageTimer;
        private bool _gloves, _setPocketsBusy, _lockedMovement;
        private string _message;
        private GUIStyle _style;
        private readonly object _pullSource = new object();
        private PlayerWounds _wounds;

        public bool OnRope => _phase == Phase.OnRope;
        /// <summary>Lina obsługuje upadek (zjazd albo spadanie po puszczeniu): obrażenia od upadku liczy ona, nie ruch postaci.</summary>
        public bool HandlesFall => _phase == Phase.OnRope || _phase == Phase.Falling;
        public RopeModel Rope => _rope;

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, PlayerMotor playerMotor,
            PlayerVitals playerVitals, Equipment playerEquipment)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; motor = playerMotor; vitals = playerVitals; equipment = playerEquipment;
        }

        private void OnDisable()
        {
            if (_phase == Phase.OnRope) EndRope();
            Unlock();
            _phase = Phase.Idle;
        }

        private float Load => vitals != null ? Mathf.Max(0f, vitals.Context.LoadRatio) : 0f;

        private void Start() => _wounds = GetComponent<PlayerWounds>();

        private void Update()
        {
            float dt = Time.deltaTime;
            _messageTimer -= dt;
            if (input == null || eye == null || motor == null) return;

            // F przy linie (punkt kotwiczny, lina w rękach, zjazd): bez chowania przedmiotu podwójnym F.
            if (pockets != null && _phase != Phase.Idle) pockets.ClaimInteract();
            if (_phase == Phase.OnRope) { UpdateOnRope(dt); return; }
            if (_phase == Phase.Falling) { UpdateFalling(dt); return; }
            if (_phase == Phase.Holding) { UpdateHolding(); return; }

            // Z liną w dłoni punkt kotwiczny działa też przy patrzeniu w dół (kaloryfer, hak przy podłodze).
            bool pocketsBusy = pockets != null && ((pockets.ModeActive && !pockets.HoldsTool) || pockets.Busy || pockets.ExternalBusy);
            _focus = pocketsBusy ? null : FindAnchor();
            if (_focus != null && pockets != null) pockets.ClaimInteract();
            if (pocketsBusy && _phase != Phase.Idle) Cancel(null);

            if (_phase == Phase.Anchoring) UpdateAnchoring(dt);
            else if (_phase == Phase.Coiling) UpdateCoiling(dt);
            else if (!pocketsBusy && input.InteractPressedThisFrame) Interact();

            if (_focus != null) DebugOverlay.SetLine("Lina", $"{_focus.Label}: {(_focus.Deployed ? _focus.Model.Describe() + $", zwisa {_focus.HangingLength:0.0} m" : $"{_focus.GradeLabel}, bez liny")}");
            else DebugOverlay.RemoveLine("Lina");
        }

        // --- Na ziemi: kotwiczenie, szarpnięcie, zwijanie, wejście na linę ---

        private void Interact()
        {
            if (_focus != null)
            {
                _target = _focus;
                _timer = 0f;
                if (_focus.Deployed) { _phase = Phase.Coiling; return; }
                if (HeldRope() == null)
                {
                    Show($"{_focus.Label} ({_focus.GradeLabel}). Wyjmij linę z plecaka do lewej dłoni.");
                    return;
                }
                _phase = Phase.Anchoring;
                Lock();
                return;
            }
            var top = NearTop();
            if (top != null) { StartRope(top, false); return; }
            var bottom = NearBottom(out bool reachable);
            if (bottom != null)
            {
                if (reachable) StartRope(bottom, true);
                else Show("Koniec liny wisi za wysoko.");
            }
        }

        private void UpdateAnchoring(float dt)
        {
            var rope = HeldRope();
            if (!input.InteractHeld || _focus != _target || rope == null) { Cancel("Kotwiczenie przerwane."); return; }
            _timer += dt;
            Show($"Wiążesz linę: {Mathf.Clamp01(_timer / _target.Spec.AnchorSeconds):P0}", 0.2f);
            if (_timer < _target.Spec.AnchorSeconds) return;
            var item = pockets.TakeHeld(keepSling: true);
            var anchor = _target;
            anchor.Deploy(item, rope.Length, Random.value);
            NoiseBus.Emit(anchor.transform.position, 2f, "lina");
            Cancel(null);
            if (anchor.HangingLength > 0.5f)
            {
                // Po zawiązaniu lina zostaje w rękach: podejdź do krawędzi i F = zjazd.
                _ropeAnchor = anchor;
                _phase = Phase.Holding;
                Show($"Lina zawiązana na: {anchor.Label} ({anchor.GradeLabel}), zwisa {anchor.HangingLength:0.0} m. Trzymasz ją: podejdź do krawędzi, F = zjazd.", 4f);
            }
            else
            {
                if (pockets != null) pockets.EndExternalHold();
                Show("Lina zawiązana, ale nie sięga za krawędź.", 4f);
            }
        }

        private void UpdateCoiling(float dt)
        {
            if (!input.InteractHeld || _focus != _target || !_target.Deployed)
            {
                if (_timer < TapSeconds && _target.Deployed)
                {
                    string result = _target.Model.Tug();
                    NoiseBus.Emit(_target.transform.position, _target.Spec.TugNoise, "szarpnięcie liny");
                    Show($"Szarpiesz linę. {result}", 3f);
                }
                Cancel(null);
                return;
            }
            _timer += dt;
            if (_timer < TapSeconds) return;
            if (!_lockedMovement) Lock();
            Show($"Zwijasz linę: {Mathf.Clamp01((_timer - TapSeconds) / CoilSeconds):P0}", 0.2f);
            if (_timer - TapSeconds < CoilSeconds) return;
            var item = _target.Retrieve();
            Show(Store(item), 3f);
            Cancel(null);
        }

        private string Store(ItemInstance item)
        {
            if (item == null) return null;
            if (equipment != null && Armory.StoreOnBody(equipment, item) is { } pocket)
                return $"Lina zwinięta: {pocket.Spec.DisplayName}";
            WorldItem.Spawn(item, transform.position + transform.forward * 0.4f + Vector3.up * 0.3f, transform.rotation,
                equipment != null ? equipment.GreyboxMaterial : null);
            return "Lina zwinięta, nie ma na nią miejsca: leży u Twoich stóp.";
        }

        private void Cancel(string message)
        {
            if (message != null) Show(message);
            _phase = Phase.Idle;
            _target = null;
            _timer = 0f;
            Unlock();
        }

        private void Lock()
        {
            if (!motor.MovementLocked) { motor.MovementLocked = true; _lockedMovement = true; }
        }

        private void Unlock()
        {
            if (_lockedMovement && motor != null) motor.MovementLocked = false;
            _lockedMovement = false;
        }

        // --- Lina w rękach po zawiązaniu ---

        private void UpdateHolding()
        {
            var anchor = _ropeAnchor;
            if (anchor == null || !anchor.Deployed) { StopHolding(null); return; }
            var hands = eye.position + transform.forward * 0.35f + Vector3.down * 0.45f;
            anchor.ShowLine(hands);
            bool atEdge = Mathf.Abs(transform.position.y - anchor.EdgePoint.y) <= 0.6f && Horizontal(transform.position - anchor.EdgePoint) <= HoldEdgeDistance;
            if (input.DropPressedThisFrame) { StopHolding("Puszczasz linę, zostaje zawiązana."); return; }
            if (input.InteractPressedThisFrame)
            {
                if (atEdge) { StartRope(anchor, false); return; }
                Show($"Podejdź do krawędzi ({Horizontal(transform.position - anchor.EdgePoint):0.0} m). G: puść linę.", 2f);
            }
            float slack = Vector3.Distance(transform.position, anchor.transform.position);
            if (slack > anchor.HangingLength + anchor.Setback + 2f) StopHolding("Lina się napięła, puszczasz ją.");
            DebugOverlay.SetLine("Lina", $"trzymasz linę z: {anchor.Label}, do krawędzi {Horizontal(transform.position - anchor.EdgePoint):0.0} m");
        }

        private void StopHolding(string message)
        {
            if (_ropeAnchor != null) _ropeAnchor.ShowLine(null);
            _ropeAnchor = null;
            _phase = Phase.Idle;
            if (pockets != null) pockets.EndExternalHold();
            if (message != null) Show(message);
        }

        // --- Na linie ---

        private void StartRope(RopeAnchor anchor, bool climbing)
        {
            _ropeAnchor = anchor;
            var lip = anchor.EdgePoint + anchor.Outward * HangOut;
            _groundY = Physics.Raycast(lip + Vector3.down * 0.3f, Vector3.down, out var hit, 500f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y : anchor.EdgePoint.y - 500f;
            float start = climbing ? anchor.EdgePoint.y - HangHeight - transform.position.y : 0f;
            _rope = new RopeModel(Settings, anchor.HangingLength, start, climbing ? RopeMode.Climbing : RopeMode.Descending);
            _gloves = HasGloves();
            _failTimer = anchor.Model.WillFail ? Random.Range(0.6f, 2.5f) : -1f;
            _phase = Phase.OnRope;
            motor.ExternalControl = true;
            input.HandsBusy = true;
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setPocketsBusy = true; }
            if (_phase == Phase.Holding) _phase = Phase.OnRope;
            if (vitals != null) vitals.Model.AddModifier(this, VitalChannels.HeartRateOffset, 12f);
            Show(climbing ? "Wspinanie: na przemian LPM i PPM w rytmie. S: zjazd." :
                _gloves ? "Zjazd w rękawicach. W hamuje, S puszcza, spacja: odbicie." : "Zjazd gołymi dłońmi. W hamuje, S puszcza, spacja: odbicie.", 3f);
            Place();
        }

        private void UpdateOnRope(float dt)
        {
            float load = Load;
            _rope.GripCostScale = vitals != null ? Mathf.Max(0.1f, vitals.Get(WoundChannels.RopeGripDrainScale)) : 1f;
            if (_failTimer > 0f && (_failTimer -= dt) <= 0f) { AnchorFails(); return; }

            RopeStep step;
            if (_rope.Mode == RopeMode.Climbing)
            {
                step = RopeStep.None;
                if (input.LeftClickPressedThisFrame) step = Pull(true, load);
                else if (input.RightClickPressedThisFrame) step = Pull(false, load);
                if (step.Message == null) step = _rope.StepClimb(dt, load);
                if (input.Move.y < -0.5f) _rope.StartDescent();
            }
            else
            {
                if ((input.LeftClickPressedThisFrame || input.RightClickPressedThisFrame) && _rope.StartClimb())
                    step = Pull(input.LeftClickPressedThisFrame, load);
                else
                {
                    if (input.JumpPressedThisFrame)
                    {
                        if (_rope.AtBottom) { Release("Puszczasz linę."); return; }
                        if (_rope.PushOff()) NoiseBus.Emit(transform.position, 3f, "odbicie od ściany");
                    }
                    step = _rope.StepDescent(dt, -input.Move.y, load, _gloves);
                }
            }
            if (step.Fell) { Release(step.Message); return; }
            if (step.Message != null) Show(step.Message);

            float feetY = _ropeAnchor.EdgePoint.y - _rope.Position - HangHeight;
            if (_rope.Mode == RopeMode.Descending && feetY <= _groundY + 0.02f) { Dismount(); return; }
            if (_rope.AtTop && input.InteractPressedThisFrame) { ExitTop(); return; }
            if (_rope.AtBottom && _rope.Mode == RopeMode.Descending)
                Show($"Koniec liny, {feetY - _groundY:0.0} m nad ziemią. Spacja: puść się. LPM/PPM: wspinaj się.", 0.2f);

            Place();
            DebugOverlay.SetLine("Lina", $"{_ropeAnchor.Label} ({_ropeAnchor.Model.Describe()}): {_rope.Describe()}{(_gloves ? ", rękawice" : "")}");
        }

        private RopeStep Pull(bool left, float load)
        {
            var step = _rope.Pull(left, load);
            if (vitals != null) vitals.Model.AddModifier(_pullSource, VitalChannels.HeartRateOffset, 3f, 6f);
            return step.Message != null ? step : new RopeStep(false, null);
        }

        private void Place()
        {
            var hands = _ropeAnchor.EdgePoint + _ropeAnchor.Outward * (HangOut + _rope.PushOffset) + Vector3.down * _rope.Position;
            var feet = hands + Vector3.down * HangHeight;
            feet.y = Mathf.Max(feet.y, _groundY);
            motor.Teleport(feet);
            _ropeAnchor.ShowLine(hands);
        }

        private void AnchorFails()
        {
            var anchor = _ropeAnchor;
            anchor.Model.Fail();
            var item = anchor.Retrieve();
            var drop = anchor.EdgePoint + anchor.Outward * (HangOut + 0.3f);
            drop.y = _groundY + 0.3f;
            WorldItem.Spawn(item, drop, Quaternion.identity, equipment != null ? equipment.GreyboxMaterial : null);
            NoiseBus.Emit(anchor.EdgePoint, 20f, "zerwany punkt kotwiczny");
            Release($"{anchor.Label} puszcza! Lina spada razem z Tobą.");
        }

        private void Release(string message)
        {
            EndRope();
            _phase = Phase.Falling;
            _fallStartY = transform.position.y;
            _fallTime = 0f;
            Show(message, 3f);
        }

        private void Dismount()
        {
            var feet = transform.position;
            feet.y = _groundY + 0.02f;
            EndRope();
            motor.Teleport(feet);
            _phase = Phase.Idle;
        }

        private void ExitTop()
        {
            var feet = _ropeAnchor.EdgePoint - _ropeAnchor.Outward * 0.8f + Vector3.up * 0.05f;
            EndRope();
            motor.Teleport(feet);
            _phase = Phase.Idle;
            Show("Wychodzisz na krawędź.");
        }

        private void EndRope()
        {
            if (_rope != null && _rope.BurnSeconds > 0f)
            {
                Show($"Poparzone dłonie ({_rope.BurnSeconds:0.0} s tarcia).", 4f);
                if (_wounds != null) { _wounds.Inflict("burn_hands", BodyPart.LeftArm); _wounds.Inflict("burn_hands", BodyPart.RightArm); }
            }
            motor.ExternalControl = false;
            input.HandsBusy = false;
            if (_setPocketsBusy && pockets != null) pockets.ExternalBusy = false;
            _setPocketsBusy = false;
            if (pockets != null) pockets.EndExternalHold();
            if (vitals != null) vitals.Model.RemoveSource(this);
            if (_ropeAnchor != null) _ropeAnchor.ShowLine(null);
            _rope = null;
        }

        private void UpdateFalling(float dt)
        {
            _fallTime += dt;
            if (_fallTime < 0.1f || !motor.Grounded) { if (_fallTime > 10f) _phase = Phase.Idle; return; }
            float drop = _fallStartY - transform.position.y;
            _phase = Phase.Idle;
            if (drop < HardLanding) return;
            bool severe = drop >= HardLanding * 2f;
            Show(severe ? $"Bardzo twarde lądowanie z {drop:0.0} m." : $"Twarde lądowanie z {drop:0.0} m.", 4f);
            if (_wounds != null)
                _wounds.Inflict(drop >= HardLanding * 3f ? "fracture" : severe ? "sprain" : "bruise", PlayerWounds.RandomLeg());
            NoiseBus.Emit(transform.position, severe ? 15f : 8f, "upadek");
            DamagingFall?.Invoke(drop);
            if (vitals != null) vitals.Model.AddModifier(_pullSource, VitalChannels.HeartRateOffset, severe ? 35f : 20f, 10f);
        }

        // --- Wyszukiwanie ---

        /// <summary>
        /// Punkt kotwiczny w zasięgu ręki najbliżej kierunku wzroku (do <see cref="AnchorGazeAngle"/>°); wskazany albo wiązany
        /// zostaje do <see cref="AnchorGazeRelease"/>°, więc drobny ruch myszy nie przerywa kotwiczenia.
        /// </summary>
        private RopeAnchor FindAnchor()
        {
            var all = RopeAnchor.All;
            var angles = new float[all.Count];
            int current = -1;
            var keep = _target != null ? _target : _focus;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                angles[i] = float.MaxValue;
                if (a == null) continue;
                Vector3 to = AnchorPoint(a) - eye.position;
                if (to.magnitude > Reach) continue;
                angles[i] = Vector3.Angle(eye.forward, to);
                if (a == keep) current = i;
            }
            int pick = GazePick.Choose(angles, current, AnchorGazeAngle, AnchorGazeRelease);
            return pick >= 0 ? all[pick] : null;
        }

        private static Vector3 AnchorPoint(RopeAnchor a)
        {
            var col = a.GetComponentInChildren<Collider>();
            return col != null ? col.bounds.center : a.transform.position;
        }

        private RopeAnchor NearTop()
        {
            var feet = transform.position;
            foreach (var a in RopeAnchor.All)
            {
                if (!a.Deployed || a.HangingLength < 0.5f) continue;
                var edge = a.EdgePoint;
                if (Mathf.Abs(feet.y - edge.y) <= 0.6f && Horizontal(feet - edge) <= 1.3f) return a;
            }
            return null;
        }

        private RopeAnchor NearBottom(out bool reachable)
        {
            reachable = false;
            var feet = transform.position;
            foreach (var a in RopeAnchor.All)
            {
                if (!a.Deployed || a.HangingLength < 0.5f) continue;
                var line = a.EdgePoint + a.Outward * HangOut;
                if (feet.y > a.EdgePoint.y - 1f || Horizontal(feet - line) > 1.0f) continue;
                reachable = feet.y + HangHeight + 0.3f >= a.EdgePoint.y - a.HangingLength;
                return a;
            }
            return null;
        }

        private static float Horizontal(Vector3 v) { v.y = 0f; return v.magnitude; }

        private RopeGearComponent HeldRope()
        {
            var gear = pockets != null ? pockets.Held?.Definition?.FindComponent<RopeGearComponent>() : null;
            return gear != null && gear.Kind == RopeGearKind.Rope ? gear : null;
        }

        /// <summary>Rękawice liczą się, gdy są na ciele (kieszenie ubrania i kamizelki albo w dłoni), nie w plecaku.</summary>
        private bool HasGloves()
        {
            if (IsGloves(pockets != null ? pockets.Held : null)) return true;
            if (equipment == null) return false;
            foreach (var worn in equipment.Items)
            {
                if (worn.Definition is BackpackDefinition) continue;
                foreach (var item in InventoryQuery.CarriedItems(worn))
                    if (IsGloves(item)) return true;
            }
            return false;
        }

        private static bool IsGloves(ItemInstance item) =>
            item?.Definition?.FindComponent<RopeGearComponent>() is { Kind: RopeGearKind.Gloves };

        // --- Podpowiedzi ---

        private void Show(string text, float seconds = 2.5f) { _message = text; _messageTimer = seconds; }

        private string Hint()
        {
            if (_phase == Phase.OnRope)
            {
                if (_rope.AtTop) return "F: wyjdź na krawędź";
                return _rope.Mode == RopeMode.Climbing
                    ? $"Następna: {(_rope.ExpectLeft ? "LEWA (LPM)" : "PRAWA (PPM)")} {(_rope.InWindow ? "TERAZ" : _rope.SinceLastPull < Settings.WindowMin ? "czekaj" : "ręce słabną")}   siły {_rope.Grip:P0}   S: zjazd"
                    : $"W hamuj, S puść, spacja odbicie   siły {_rope.Grip:P0}, dłonie {_rope.Heat:P0}   LPM/PPM: wspinaj się";
            }
            if (_phase == Phase.Holding && _ropeAnchor != null)
                return Horizontal(transform.position - _ropeAnchor.EdgePoint) <= HoldEdgeDistance
                    ? "Trzymasz linę. F: zjazd   G: puść linę" : "Trzymasz linę: podejdź do krawędzi (F: zjazd)   G: puść linę";
            if (_phase != Phase.Idle) return null;
            if (_focus != null)
                return _focus.Deployed
                    ? $"{_focus.Label}: F szarpnij (sprawdź), F przytrzymaj: zwiń linę"
                    : HeldRope() != null ? $"{_focus.Label} ({_focus.GradeLabel}): F przytrzymaj, zawiąż linę" : $"{_focus.Label} ({_focus.GradeLabel}): punkt kotwiczny";
            if (NearTop() != null) return "F: zjazd na linie";
            if (NearBottom(out bool reachable) != null) return reachable ? "F: złap linę i wspinaj się" : "Koniec liny za wysoko";
            return null;
        }

        private void OnGUI()
        {
            string hint = Hint();
            string message = _messageTimer > 0f ? _message : null;
            if (hint == null && message == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            float y = Screen.height * 0.68f;
            if (hint != null) GUI.Label(new Rect(0, y, Screen.width, 24), hint, _style);
            if (message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), message, _style);
        }
    }
}
