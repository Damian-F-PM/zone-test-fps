using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>Ochrona balistyczna na strefach ciała (J): ile energii kuli zatrzymuje strefa.</summary>
    public interface IArmorQuery
    {
        float Protection(BodyZone zone);
    }

    /// <summary>
    /// Ochrona z założonego sprzętu (<see cref="WornSet.ZoneTotals"/>): wartość właściwości ochrony balistycznej
    /// (<c>prop_ballistic</c>, J, max) w strefie. Bez sprzętu albo bez właściwości: 0. Wspólne dla gracza i przeciwników.
    /// </summary>
    public sealed class WornArmorQuery : IArmorQuery
    {
        private readonly WornSet _worn;
        private readonly PropertyDefinition _ballistic;

        public WornArmorQuery(WornSet worn, PropertyDefinition ballistic)
        {
            _worn = worn; _ballistic = ballistic;
        }

        public float Protection(BodyZone zone)
        {
            if (_worn == null || _ballistic == null) return 0f;
            return Mathf.Max(0f, _worn.ZoneTotals(zone).Get(_ballistic, 0f));
        }
    }

    /// <summary>
    /// Wspólne zasady balistyki dla trafień gracza (<see cref="PlayerHitModel"/>) i przeciwników (<c>HitResolver</c>):
    /// energia kuli z kalibru, kiedy pancerz ją zatrzymuje, strefa pancerza (od tyłu klatka i brzuch to plecy) i id ran.
    /// </summary>
    public static class Ballistics
    {
        /// <summary>Id ran z katalogu: postrzał, stłuczenie (kula zatrzymana na pancerzu), krwotok, draśnięcie.</summary>
        public const string Gunshot = "gunshot", Bruise = "bruise", Artery = "artery", Scratch = "scratch";

        /// <summary>Energia, gdy kaliber jest nieznany (J): jak lekki karabin.</summary>
        public const float DefaultEnergy = 1500f;

        /// <summary>Energia kuli u wylotu (J) z tagu kalibru; <see cref="DefaultEnergy"/>, gdy kaliber nieznany.</summary>
        public static float MuzzleEnergy(string caliber) =>
            AmmoRecoilTable.TryMuzzleEnergy(caliber, out float joules) ? joules : DefaultEnergy;

        /// <summary>Kula o energii nie większej niż ochrona strefy zatrzymuje się na pancerzu (stłuczenie).</summary>
        public static bool Stops(float energy, float protection) => protection > 0f && energy <= protection;

        /// <summary>Kula leci w tym samym kierunku, w który patrzy przód ciała: trafienie od tyłu.</summary>
        public static bool FromBehind(Vector3 shotDirection, Vector3 bodyForward) => Vector3.Dot(shotDirection, bodyForward) > 0f;

        /// <summary>Strefa pancerza dla trafienia: klatka i brzuch od tyłu to plecy (tylna płyta).</summary>
        public static BodyZone ArmorZone(BodyZone zone, bool fromBehind) =>
            fromBehind && (zone == BodyZone.Chest || zone == BodyZone.Abdomen) ? BodyZone.Back : zone;
    }
}
