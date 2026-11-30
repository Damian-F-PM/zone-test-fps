using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Stan magazynka: naboje, rodzaj amunicji (tag) i stan techniczny (wejście do przyczyn zacięć).</summary>
    [Serializable]
    public sealed class MagazineState : ItemState
    {
        public int Rounds;
        public int Capacity;
        public string AmmoTag;
        [Range(0f, 1f)] public float Spring = 1f;
        [Range(0f, 1f)] public float FeedLips = 1f;
        [Range(0f, 1f)] public float Dirt;

        public bool IsEmpty => Rounds <= 0;
        public bool IsFull => Rounds >= Capacity;
        public override string Describe() => $"{Rounds}/{Capacity}";
        public override bool ShowOnIcon => true;
    }


    /// <summary>Magazynek: każdy egzemplarz pamięta swoje naboje i stan.</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Magazynek", fileName = "Magazine")]
    public sealed class MagazineDefinition : ItemDefinition
    {
        [Min(1)] public int Capacity = 30;
        [Tooltip("Tag amunicji ładowanej domyślnie, np. Ammo.556x45.FMJ.")]
        public string DefaultAmmo = "Ammo.556x45.FMJ";

        protected override void OnCreateInstance(ItemInstance item) =>
            item.AddState(new MagazineState { Capacity = Capacity, Rounds = Capacity, AmmoTag = DefaultAmmo });

        /// <summary>Nowy magazynek z podaną liczbą naboi.</summary>
        public ItemInstance CreateMagazine(int rounds)
        {
            var item = CreateItem();
            item.GetState<MagazineState>().Rounds = Mathf.Clamp(rounds, 0, Capacity);
            return item;
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            if (!string.IsNullOrEmpty(DefaultAmmo)) yield return DefaultAmmo;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            MaxStack = 1;
        }
    }
}
