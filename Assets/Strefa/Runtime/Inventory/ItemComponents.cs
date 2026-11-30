using System;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Mechanika doklejana do definicji przedmiotu (w inspektorze: lista Components, wybór typu z menu).
    /// Definicja trzyma parametry wspólne dla wszystkich egzemplarzy; jeśli mechanika potrzebuje stanu egzemplarza,
    /// komponent tworzy go w <see cref="CreateState"/>.
    /// </summary>
    [Serializable]
    public abstract class ItemComponent
    {
        /// <summary>Stan tworzony dla każdego nowego egzemplarza; null = mechanika bez stanu.</summary>
        public virtual ItemState CreateState() => null;
    }

    /// <summary>Stan jednego egzemplarza (naboje w magazynku, zużycie, zawartość kieszeni...).</summary>
    [Serializable]
    public abstract class ItemState
    {
        /// <summary>Krótki opis do nakładki debugowej i UI; pusty = nic do pokazania.</summary>
        public virtual string Describe() => string.Empty;
        /// <summary>Czy opis trafia na ikonę kieszeni (np. naboje w magazynku tak, stan techniczny nie).</summary>
        public virtual bool ShowOnIcon => false;
    }

    /// <summary>Stan techniczny 0..1 (1 = nowy). Przykład mechaniki, którą dokleja się do dowolnego przedmiotu.</summary>
    [Serializable]
    public sealed class DurabilityComponent : ItemComponent
    {
        [Range(0f, 1f)] public float Initial = 1f;
        public override ItemState CreateState() => new DurabilityState { Value = Initial };
    }

    [Serializable]
    public sealed class DurabilityState : ItemState
    {
        [Range(0f, 1f)] public float Value = 1f;
        public override string Describe() => $"stan {Value:P0}";
    }
}
