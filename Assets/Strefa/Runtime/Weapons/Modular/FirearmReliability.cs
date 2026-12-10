using System;
using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Nazwy punktów na podzespołach broni (<see cref="PartAnchor.Id"/>), odpowiadające polom <see cref="WeaponRig"/>.</summary>
    public static class WeaponAnchors
    {
        /// <summary>Stopka kolby: broń jest przesuwana wzdłuż lufy tak, żeby ten punkt był w początku układu.</summary>
        public const string Butt = "Butt";
        public const string Muzzle = "Muzzle";
        public const string SightEye = "SightEye";
        public const string RightGrip = "RightGrip";
        public const string LeftGrip = "LeftGrip";
        /// <summary>Przód łoża: dokąd sięga wypoczęta lewa dłoń (knykieć wskazującego kilka cm za przednią krawędzią łoża).</summary>
        public const string LeftGripFront = "LeftGripFront";
        /// <summary>Broń bez kolby: punkt broni (wirtualny, za chwytem), który trafia w dołek strzelecki; broń jest wtedy w wyciągniętych rękach.</summary>
        public const string Shoulder = "Shoulder";
        public const string Magazine = "Magazine";
        public const string MagazineGrip = "MagazineGrip";
        public const string MagazineOut = "MagazineOut";
        public const string BoltCatch = "BoltCatch";
    }

    /// <summary>Id właściwości (<see cref="PropertyDefinition.Id"/>) czytanych przez broń. Masa jest wspólna z ekwipunkiem.</summary>
    public static class WeaponStatIds
    {
        public const string Mass = "prop_mass";
        /// <summary>Suma; ok. 50 = przeciętnie. Szybkość celowania.</summary>
        public const string Ergonomics = "weapon_ergonomics";
        /// <summary>Iloczyn mnożników odrzutu (0,85 = −15%).</summary>
        public const string Recoil = "weapon_recoil";
        /// <summary>Iloczyn; dzieli szansę zacięcia (1,25 = o 20% rzadziej).</summary>
        public const string Reliability = "weapon_reliability";
        /// <summary>Iloczyn mnożników brudzenia całej broni na strzał (tłumik ×2).</summary>
        public const string DirtRate = "weapon_dirt_rate";

        public static float Get(PropertyTotals totals, string id, float fallback)
        {
            foreach (var kv in totals.Values)
                if (kv.Key != null && kv.Key.Id == id) return kv.Value;
            return fallback;
        }
    }

    /// <summary>
    /// Jak stan podzespołu broni przekłada się na zacięcia: przy pełnym brudzie dokłada <see cref="DirtChance"/>
    /// szansy na strzał (typ <see cref="DirtMalfunction"/>), przy pełnym zużyciu <see cref="WearChance"/>.
    /// Poniżej progów stan nie przeszkadza; powyżej szansa rośnie z kwadratem.
    /// </summary>
    [Serializable]
    public sealed class FirearmPartComponent : ItemComponent
    {
        [Min(0f)] public float DirtChance = 0.01f;
        public MalfunctionType DirtMalfunction = MalfunctionType.FailureToExtract;
        [Min(0f)] public float WearChance = 0.01f;
        public MalfunctionType WearMalfunction = MalfunctionType.FailureToFire;
    }

    /// <summary>Szansa zacięcia na strzał z całej broni i losowanie typu. Czysta logika, bez Unity w środku.</summary>
    public sealed class FirearmReliability
    {
        /// <summary>Szansa awarii czystej, nowej broni (amunicja, przypadek): ok. 1 na 4000 strzałów.</summary>
        public const float BaseChance = 0.00025f;
        public const float DirtThreshold = 0.15f;
        public const float WearThreshold = 0.35f;
        public const float MaxChance = 0.5f;

        public readonly struct Contribution
        {
            public readonly string Part;
            public readonly MalfunctionType Type;
            public readonly MalfunctionCause Cause;
            public readonly float Chance;
            public Contribution(string part, MalfunctionType type, MalfunctionCause cause, float chance)
            {
                Part = part; Type = type; Cause = cause; Chance = chance;
            }
        }

        private readonly List<Contribution> _contributions = new List<Contribution>();

        public IReadOnlyList<Contribution> Contributions => _contributions;
        /// <summary>Szansa awarii na jeden strzał.</summary>
        public float ChancePerShot { get; private set; }

        public static float Curve(float value, float threshold) =>
            value <= threshold ? 0f : Mathf.Pow((value - threshold) / (1f - threshold), 2f);

        public void Evaluate(DeviceAssembly assembly)
        {
            _contributions.Clear();
            float reliability = 1f;
            if (assembly != null)
            {
                reliability = Mathf.Max(0.01f, WeaponStatIds.Get(assembly.Stats(), WeaponStatIds.Reliability, 1f));
                foreach (var p in assembly.Layout())
                {
                    var f = p.Definition.FindComponent<FirearmPartComponent>();
                    var s = p.Item.GetState<PartConditionState>();
                    if (f == null || s == null) continue;
                    Add(p.Definition.DisplayName, f.DirtMalfunction, MalfunctionCause.Dirt, f.DirtChance * Curve(s.Dirt, DirtThreshold));
                    Add(p.Definition.DisplayName, f.WearMalfunction, MalfunctionCause.Wear, f.WearChance * Curve(s.Wear, WearThreshold));
                }
            }
            Add("amunicja", MalfunctionType.FailureToFire, MalfunctionCause.Ammunition, BaseChance);

            float total = 0f;
            foreach (var c in _contributions) total += c.Chance;
            ChancePerShot = Mathf.Min(MaxChance, total / reliability);
        }

        private void Add(string part, MalfunctionType type, MalfunctionCause cause, float chance)
        {
            if (chance > 0f && type != MalfunctionType.None) _contributions.Add(new Contribution(part, type, cause, chance));
        }

        /// <summary>Wybór przyczyny proporcjonalnie do jej udziału; <paramref name="roll"/> z przedziału [0, 1).</summary>
        public Contribution Choose(float roll)
        {
            float total = 0f;
            foreach (var c in _contributions) total += c.Chance;
            float x = Mathf.Clamp01(roll) * total;
            foreach (var c in _contributions)
            {
                if (x < c.Chance) return c;
                x -= c.Chance;
            }
            return _contributions.Count > 0 ? _contributions[_contributions.Count - 1] : default;
        }

        /// <summary>Który strzał od teraz ma awarię (rozkład geometryczny); <paramref name="roll"/> z (0, 1].</summary>
        public static int RoundsUntilFailure(float chancePerShot, float roll)
        {
            if (chancePerShot <= 0f) return -1;
            if (chancePerShot >= 1f) return 1;
            roll = Mathf.Clamp(roll, 1e-6f, 1f);
            double n = Math.Ceiling(Math.Log(roll) / Math.Log(1.0 - chancePerShot));
            return (int)Math.Max(1.0, Math.Min(n, int.MaxValue / 2));
        }
    }
}
