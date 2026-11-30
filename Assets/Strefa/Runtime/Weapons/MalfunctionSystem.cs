using Strefa.Debugging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Weapons
{
    /// <summary>
    /// Zacięcia z brudu i zużycia podzespołów broni modułowej (<see cref="ModularWeapon"/>, <see cref="FirearmReliability"/>).
    /// Losuje z góry, przy którym strzale wypadnie awaria (ponownie, gdy zmieni się szansa: brud, części, czyszczenie),
    /// przy tym strzale wybiera przyczynę i typ proporcjonalnie do udziału części i blokuje odpowiedni etap strzału.
    /// Usuwanie (placeholder do czasu sekwencji jak w docs/design/zaciecia-i-magazynki.md): T przeładowuje zamek,
    /// pełne przeładowanie (R) też usuwa zacięcie.
    /// </summary>
    public sealed class MalfunctionSystem : MonoBehaviour
    {
        [SerializeField] private WeaponShooter shooter;
        [Tooltip("Czas przeładowania zamka przy usuwaniu zacięcia (s).")]
        [SerializeField] private float clearTime = 1.2f;
        [Tooltip("Ponowne losowanie, gdy szansa na strzał zmieni się o tyle (względnie).")]
        [SerializeField] private float rerollOnChange = 0.15f;

        private readonly MalfunctionSchedule _schedule = new MalfunctionSchedule();
        private readonly FirearmReliability _reliability = new FirearmReliability();
        private WeaponRig _rig;
        private ModularWeapon _weapon;
        private ReloadController _reload;
        private bool _wasReloading;
        private float _rolledChance;
        private bool _pendingAfterFire;
        private FirearmReliability.Contribution _pending;
        private float _clearAt = -1f;

        public MalfunctionSchedule Schedule => _schedule;
        public FirearmReliability Reliability => _reliability;

        public void Configure(WeaponShooter weaponShooter) => shooter = weaponShooter;

        private void OnEnable()
        {
            if (shooter == null) return;
            shooter.BeforeFire += OnBeforeFire;
            shooter.Fired += OnFired;
            _reload = GetComponent<ReloadController>();
            Bind();
            Reroll();
        }

        private void OnDisable()
        {
            if (shooter == null) return;
            shooter.BeforeFire -= OnBeforeFire;
            shooter.Fired -= OnFired;
            if (_weapon != null) _weapon.Changed -= Reroll;
        }

        /// <summary>Podpina się pod broń w rękach (zmienia się przy wymianie broni).</summary>
        private void Bind()
        {
            var rig = shooter != null && shooter.Handler != null ? shooter.Handler.Weapon : null;
            if (rig == _rig) return;
            _rig = rig;
            if (_weapon != null) _weapon.Changed -= Reroll;
            _weapon = rig != null ? rig.GetComponent<ModularWeapon>() : null;
            if (_weapon != null) _weapon.Changed += Reroll;
            Reroll();
        }

        /// <summary>Nowe losowanie strzału z następną awarią, z bieżącego stanu broni.</summary>
        public void Reroll()
        {
            _pendingAfterFire = false;
            if (_weapon == null || _weapon.Assembly == null) { _schedule.Set(-1); _rolledChance = 0f; return; }
            _reliability.Evaluate(_weapon.Assembly);
            _rolledChance = _reliability.ChancePerShot;
            _schedule.Set(FirearmReliability.RoundsUntilFailure(_rolledChance, 1f - Random.value));
        }

        private void Update()
        {
            Bind();
            if (shooter == null) return;
            var ammo = shooter.Handler != null ? shooter.Handler.Ammo : null;

            // Usuwanie zacięcia: T = przeładowanie zamka (nabój z komory wylatuje, wchodzi następny).
            var k = Keyboard.current;
            if (shooter.ActiveMalfunction != MalfunctionType.None && _clearAt < 0f && k != null && k.tKey.wasPressedThisFrame)
                _clearAt = Time.time + clearTime;
            if (_clearAt >= 0f && Time.time >= _clearAt)
            {
                _clearAt = -1f;
                ammo?.RackBolt();
                shooter.ClearMalfunction();
            }

            // Pełne przeładowanie też kończy się przeładowaniem zamka.
            bool reloading = _reload != null && _reload.IsReloading;
            if (_wasReloading && !reloading && shooter.ActiveMalfunction != MalfunctionType.None) shooter.ClearMalfunction();
            _wasReloading = reloading;

            WriteOverlay();
        }

        private void OnBeforeFire(ShotEvent shot)
        {
            if (_weapon == null || !_schedule.Tick()) return;
            _pending = _reliability.Choose(Random.value);
            if (MalfunctionCatalog.StageOf(_pending.Type) == MalfunctionStage.BeforeFire)
            {
                shot.Block(_pending.Type, _pending.Cause);
                Reroll();
            }
            else _pendingAfterFire = true;
        }

        private void OnFired(ShotEvent shot)
        {
            if (_weapon == null) return;
            _weapon.RegisterShot();
            if (_pendingAfterFire)
            {
                shot.Block(_pending.Type, _pending.Cause);
                Reroll();
                return;
            }
            // Brud rośnie z każdym strzałem: przy wyraźnej zmianie szansy losujemy od nowa.
            _reliability.Evaluate(_weapon.Assembly);
            float now = _reliability.ChancePerShot;
            if (Mathf.Abs(now - _rolledChance) > rerollOnChange * Mathf.Max(_rolledChance, 1e-6f)) Reroll();
        }

        private void WriteOverlay()
        {
            if (_weapon == null) { DebugOverlay.SetLine("Zacięcia", "broń bez podzespołów: wyłączone"); return; }
            float p = _reliability.ChancePerShot;
            string odds = p > 0f ? $"1 na ~{1f / p:0} strzałów" : "nigdy";
            string next = _schedule.RoundsUntilNext > 0 ? $", następne za {_schedule.RoundsUntilNext}" : "";
            string active = shooter.ActiveMalfunction == MalfunctionType.None ? ""
                : _clearAt >= 0f ? ", usuwanie..."
                : $", ZACIĘCIE: {MalfunctionCatalog.DisplayName(shooter.ActiveMalfunction)} ({MalfunctionCatalog.DisplayName(shooter.ActiveMalfunctionCause)}), T usuń";
            DebugOverlay.SetLine("Zacięcia", odds + next + active);
        }
    }
}
