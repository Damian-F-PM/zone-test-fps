using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// PLACEHOLDER (etap 6): podpina się pod eventy strzału, ale niczego nie blokuje.
    /// Docelowo: Reroll() losuje, przy którym strzale wypadnie awaria (z przyczyn: brud, magazynek, amunicja, zużycie...),
    /// a przy tym strzale ChooseMalfunction() wybiera typ i blokuje odpowiedni etap. Zob. docs/design/zaciecia-i-magazynki.md.
    /// </summary>
    public sealed class MalfunctionSystem : MonoBehaviour
    {
        [SerializeField] private WeaponShooter shooter;

        private readonly MalfunctionSchedule _schedule = new MalfunctionSchedule();

        public MalfunctionSchedule Schedule => _schedule;

        public void Configure(WeaponShooter weaponShooter) => shooter = weaponShooter;

        private void OnEnable()
        {
            if (shooter == null) return;
            shooter.BeforeFire += OnBeforeFire;
            shooter.Fired += OnFired;
            Reroll();
        }

        private void OnDisable()
        {
            if (shooter == null) return;
            shooter.BeforeFire -= OnBeforeFire;
            shooter.Fired -= OnFired;
        }

        /// <summary>Losowanie strzału z następną awarią. Placeholder: nigdy.</summary>
        public void Reroll()
        {
            _schedule.Set(-1);
            DebugOverlay.SetLine("Zacięcia", "wyłączone (placeholder)");
        }

        private void OnBeforeFire(ShotEvent shot)
        {
            // Placeholder: tu przy wylosowanym strzale: shot.Block(MalfunctionType.FailureToFire, przyczyna).
        }

        private void OnFired(ShotEvent shot)
        {
            // Placeholder: tu przy wylosowanym strzale: shot.Block(MalfunctionType.FailureToEject, przyczyna) itd.
        }
    }
}
