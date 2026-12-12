using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Stosunek dwóch frakcji.</summary>
    public enum FactionStance
    {
        /// <summary>Strzelają do siebie.</summary>
        Hostile = 0,
        /// <summary>Mijają się bez walki.</summary>
        Neutral = 1,
        /// <summary>Sojusznicy (ta sama frakcja zawsze).</summary>
        Allied = 2,
    }

    /// <summary>Jeden wpis macierzy relacji (symetryczny).</summary>
    [Serializable]
    public sealed class FactionRelation
    {
        public FactionId A;
        public FactionId B;
        public FactionStance Stance;

        public FactionRelation() { }
        public FactionRelation(FactionId a, FactionId b, FactionStance stance) { A = a; B = b; Stance = stance; }
    }

    /// <summary>
    /// Macierz relacji frakcji (czysty C#): symetryczna, ta sama frakcja to sojusznik, brak wpisu: wartość domyślna.
    /// Źródłem jest asset <see cref="FactionRelations"/>; walka (cel żołnierza, słuch, morale, starcia poza bańką) pyta tylko o nią.
    /// </summary>
    public sealed class FactionRelationTable
    {
        private readonly FactionStance[,] _stance;
        private readonly int _count;

        public FactionRelationTable(FactionStance otherwise = FactionStance.Hostile)
        {
            int max = 0;
            foreach (FactionId f in Enum.GetValues(typeof(FactionId))) max = Mathf.Max(max, (int)f);
            _count = max + 1;
            _stance = new FactionStance[_count, _count];
            for (int a = 0; a < _count; a++)
            for (int b = 0; b < _count; b++)
                _stance[a, b] = a == b ? FactionStance.Allied : otherwise;
        }

        /// <summary>Dotychczasowe zachowanie: każda inna frakcja wroga.</summary>
        public static FactionRelationTable AllHostile() => new FactionRelationTable(FactionStance.Hostile);

        public void Set(FactionId a, FactionId b, FactionStance stance)
        {
            if (!Valid(a) || !Valid(b) || a == b) return;
            _stance[(int)a, (int)b] = stance;
            _stance[(int)b, (int)a] = stance;
        }

        public FactionStance Get(FactionId a, FactionId b) =>
            Valid(a) && Valid(b) ? _stance[(int)a, (int)b] : (a == b ? FactionStance.Allied : FactionStance.Hostile);

        public bool Hostile(FactionId a, FactionId b) => Get(a, b) == FactionStance.Hostile;

        private bool Valid(FactionId f) => (int)f >= 0 && (int)f < _count;

        public static string DisplayName(FactionStance stance) => stance switch
        {
            FactionStance.Neutral => "neutralni",
            FactionStance.Allied => "sojusznicy",
            _ => "wrogowie",
        };
    }

    /// <summary>
    /// Relacje frakcji jako asset (generator: <c>FactionRelationsBuilder</c>): wpisy par i wartość domyślna dla par bez wpisu.
    /// Nowa frakcja = nowa wartość <see cref="FactionId"/> i wpisy tutaj.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Przeciwnicy/Relacje frakcji", fileName = "FactionRelations")]
    public sealed class FactionRelations : ScriptableObject
    {
        [Tooltip("Para bez wpisu (różne frakcje).")]
        public FactionStance Default = FactionStance.Hostile;
        public List<FactionRelation> Relations = new List<FactionRelation>();

        public FactionRelationTable ToTable()
        {
            var table = new FactionRelationTable(Default);
            foreach (var r in Relations)
                if (r != null) table.Set(r.A, r.B, r.Stance);
            return table;
        }
    }
}
