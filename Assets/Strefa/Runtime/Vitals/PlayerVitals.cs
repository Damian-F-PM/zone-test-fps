using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Vitals
{
    /// <summary>
    /// Statusy gracza na postaci: zbiera wysiłek (ruch, masa ekwipunku, broń), krokuje <see cref="VitalsModel"/>
    /// i wystawia kanały. Broń czyta je przez <see cref="WeaponSway"/>. Klawisze testowe: F10 tętno +30,
    /// F11 zmęczenie długie 0 → 0,4 → 0,8, F12 zmęczone ręce.
    /// </summary>
    [DefaultExecutionOrder(5)]
    public sealed class PlayerVitals : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private WeaponHandler weapon;
        [SerializeField] private Equipment equipment;

        [Tooltip("Masa niesiona, przy której obciążenie = 1 (kg).")]
        [SerializeField] private float comfortableMass = 20f;
        [Tooltip("Mnożnik czasu zmęczenia (do testów i strojenia).")]
        [SerializeField] private float fatigueTimeScale = 1f;
        [Tooltip("Sprint taktyczny kończy się przy tym tętnie; ponownie można zacząć 15 BPM niżej.")]
        [SerializeField] private float tacticalSprintMaxBpm = 178f;
        [SerializeField] private bool debugKeys = true;

        [SerializeReference, SubclassPicker]
        private List<PlayerStatus> statuses = DefaultStatuses();

        private VitalsModel _model;
        private float _carriedMass, _massTimer;

        public VitalsModel Model => _model ??= new VitalsModel(statuses);
        public ExertionContext Context { get; private set; }
        public float Get(StatChannel channel) => Model.Get(channel);
        public T Get<T>() where T : PlayerStatus => Model.Get<T>();

        public static List<PlayerStatus> DefaultStatuses() => new List<PlayerStatus>
        {
            new WoundsStatus(), new HeartRateStatus(), new BreathHoldStatus(), new LongFatigueStatus(), new ArmFatigueStatus(), new SleepDebtStatus(),
        };

        public void Configure(PlayerInputReader reader, PlayerMotor playerMotor, WeaponHandler handler, Equipment gear)
        {
            input = reader; motor = playerMotor; weapon = handler; equipment = gear;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if ((_massTimer -= dt) <= 0f) { _massTimer = 0.5f; _carriedMass = equipment != null ? equipment.CarriedMass : 0f; }
            if (debugKeys) DebugKeys();

            var context = BuildContext();
            Context = context;
            Model.FatigueTimeScale = fatigueTimeScale;
            Model.Tick(context, dt);
            if (motor != null && Get<HeartRateStatus>() is { } heart)
                motor.TacticalSprintAllowed = heart.Value < (motor.TacticalSprint ? tacticalSprintMaxBpm : tacticalSprintMaxBpm - 15f);
            if (motor != null)
            {
                motor.ConditionSpeedScale = Mathf.Clamp(Get(WoundChannels.MoveSpeedScale), 0.15f, 1f);
                motor.LoadRatio = context.LoadRatio;
            }
            ShowDebug(context);
        }

        private ExertionContext BuildContext()
        {
            var c = new ExertionContext
            {
                CarriedMass = _carriedMass,
                LoadRatio = comfortableMass > 0.01f ? _carriedMass / comfortableMass : 0f,
            };
            if (motor != null)
            {
                c.Speed = motor.Speed;
                c.WalkSpeed = motor.Settings.WalkSpeed;
                c.SprintSpeed = motor.Settings.SprintSpeed;
                c.Crouched = motor.Low;
                c.TacticalSprint = motor.TacticalSprint;
            }
            if (weapon != null && weapon.Weapon != null)
            {
                c.Slung = weapon.SlingWeight > 0.5f;
                c.WeaponRaised = !c.Slung && weapon.EffectiveStance == ReadyStance.Forward && !weapon.HipCarry && weapon.ShoulderWeight > 0.5f && weapon.RightHandWeight > 0.5f;
                c.OneHanded = c.WeaponRaised && weapon.LeftHandWeight < 0.5f;
                c.Ads = weapon.AdsWeight;
                c.WeaponMoment = weapon.Weapon.HoldMoment;
                c.HoldBreath = input != null && input.Sprint && weapon.AdsWeight > 0.5f && (motor == null || !motor.IsMoving);
            }
            return c;
        }

        private void DebugKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f10Key.wasPressedThisFrame && Get<HeartRateStatus>() is { } heart) heart.Value += 30f;
            if (keyboard.f11Key.wasPressedThisFrame && Get<LongFatigueStatus>() is { } fatigue)
                fatigue.Value = fatigue.Value < 0.2f ? 0.4f : fatigue.Value < 0.6f ? 0.8f : 0f;
            if (keyboard.f12Key.wasPressedThisFrame && Get<ArmFatigueStatus>() is { } arms) arms.Value = arms.Value < 0.5f ? 1f : 0f;
        }

        private void ShowDebug(in ExertionContext c)
        {
            var parts = new List<string>();
            foreach (var s in Model.Statuses) if (s != null) parts.Add($"{s.DisplayName}: {s.Describe()}");
            DebugOverlay.SetLine("Statusy", string.Join(" | ", parts));
            DebugOverlay.SetLine("Obciążenie", $"{c.CarriedMass:0.0} kg ({c.LoadRatio:0.00}), moment broni {c.WeaponMoment:0.00} kg·m{(c.WeaponRaised ? ", broń w górze" : "")}{(c.OneHanded ? ", jedna ręka" : "")}");
            DebugOverlay.SetLine("Statusy (test)", "F10 tętno +30, F11 zmęczenie długie, F12 ręce, Shift w ADS wstrzymanie oddechu");
        }

        private void OnDestroy()
        {
            foreach (var key in new[] { "Statusy", "Obciążenie", "Statusy (test)", "Kołysanie" }) DebugOverlay.RemoveLine(key);
        }
    }
}
