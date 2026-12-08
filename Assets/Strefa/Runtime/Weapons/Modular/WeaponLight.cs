using Strefa.Debugging;
using Strefa.Mounting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Weapons
{
    /// <summary>
    /// Włączanie latarki przypiętej do broni (L). Lewa ręka sięga do włącznika: przy zatyczce puszcza łoże i jedzie do tyłu latarki,
    /// przy padzie żelowym tylko lekko się przesuwa (kciuk). Światło przełącza się w trakcie nacisku, więc zatyczka jest wolniejsza.
    /// W trakcie przeładowania nie działa.
    /// </summary>
    [RequireComponent(typeof(ModularWeapon))]
    public sealed class WeaponLight : MonoBehaviour
    {
        [SerializeField] private ModularWeapon weapon;
        [SerializeField] private WeaponRig rig;
        [Tooltip("Pad: jaką część drogi do padu pokonuje nadgarstek (resztę robi kciuk).")]
        [Range(0f, 1f)] public float PadReach = 0.3f;

        private readonly LightSwitchTimeline _timeline = new LightSwitchTimeline();
        private ReloadController _reload;
        private MountedLight _pressing;
        private Vector3 _gripBase, _gripTarget;

        public LightSwitchTimeline Timeline => _timeline;

        public void Configure(ModularWeapon modular, WeaponRig weaponRig) { weapon = modular; rig = weaponRig; }

        private void Awake()
        {
            if (weapon == null) weapon = GetComponent<ModularWeapon>();
            if (rig == null) rig = GetComponent<WeaponRig>();
        }

        private void OnEnable() { if (weapon != null) weapon.Changed += OnChanged; }
        private void OnDisable()
        {
            if (weapon != null) weapon.Changed -= OnChanged;
            Restore();
        }

        private void Start() => _reload = GetComponentInParent<ReloadController>();

        /// <summary>Przebudowa broni ustawiła punkty od nowa: przerwane naciśnięcie nie przywraca starego chwytu.</summary>
        private void OnChanged()
        {
            _timeline.Cancel();
            _pressing = null;
        }

        /// <summary>Zaczyna naciśnięcie włącznika pierwszej latarki. False, gdy nie ma latarki albo ręka jest zajęta.</summary>
        public bool Press()
        {
            if (weapon == null || rig == null || rig.LeftGrip == null || weapon.Lights.Count == 0) return false;
            if (_reload != null && _reload.IsReloading) return false;
            var light = weapon.Lights[0];
            if (!_timeline.Start(light.Switch)) return false;
            _pressing = light;
            _gripBase = rig.LeftGrip.localPosition;
            _gripTarget = light.Switch == SwitchKind.Pad
                ? Vector3.Lerp(_gripBase, light.SwitchPoint, PadReach)
                : light.SwitchPoint;
            return true;
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.lKey.wasPressedThisFrame) Press();

            if (_pressing != null)
            {
                if (_timeline.Advance(Time.deltaTime) && _pressing.State != null)
                {
                    _pressing.State.On = !_pressing.State.On;
                    if (_pressing.Light != null) _pressing.Light.enabled = _pressing.State.On;
                }
                if (rig != null && rig.LeftGrip != null) rig.LeftGrip.localPosition = Vector3.Lerp(_gripBase, _gripTarget, _timeline.Reach);
                if (!_timeline.Active) Restore();
            }
            WriteOverlay();
        }

        private void Restore()
        {
            if (_pressing != null && rig != null && rig.LeftGrip != null) rig.LeftGrip.localPosition = _gripBase;
            _pressing = null;
        }

        private void WriteOverlay()
        {
            if (weapon == null || weapon.Lights.Count == 0) return;
            var l = weapon.Lights[0];
            var timing = LightSwitchTimeline.For(l.Switch);
            string where = l.Switch == SwitchKind.Pad ? "pad żelowy" : "włącznik z tyłu";
            DebugOverlay.SetLine("Latarka (L)", $"{l.Name}: {(l.State != null && l.State.On ? "włączona" : "wyłączona")}, {where} ({timing.Total:0.00} s), "
                + (l.Mount != null ? FastenerSpec.For(l.Mount.Fastener).DisplayName : "na szynie"));
        }
    }
}
