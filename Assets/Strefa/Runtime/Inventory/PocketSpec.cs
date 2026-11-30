using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Kiedy można sięgnąć do kieszeni.</summary>
    public enum PocketAccess
    {
        /// <summary>Zawsze, gdy element jest założony.</summary>
        Always,
        /// <summary>Dopiero po zdjęciu elementu (plecak).</summary>
        RequiresRemoval,
    }

    /// <summary>
    /// Reguła upakowania: przedmioty pasujące do filtra mogą leżeć po <see cref="Depth"/> w jednym miejscu siatki
    /// (każdy jako osobny egzemplarz). Np. podwójna ładownica 2x1: STANAG × 2.
    /// </summary>
    [Serializable]
    public sealed class PackingRule
    {
        public TagFilter Filter = new TagFilter();
        [Min(1)] public int Depth = 2;

        public PackingRule() { }
        public PackingRule(TagFilter filter, int depth) { Filter = filter; Depth = Mathf.Max(1, depth); }
        public override string ToString() => $"{Filter} × {Depth}";
    }

    /// <summary>Opis kieszeni w definicji (ubranie, oporządzenie, ładownica, komora plecaka).</summary>
    [Serializable]
    public sealed class PocketSpec
    {
        [Tooltip("Identyfikator unikalny w obrębie elementu (np. \"chest_left\").")]
        public string Id = "pocket";
        public string DisplayName = "Kieszeń";
        [Tooltip("Siatka w kratkach: 1x1 mała, 2x1 średnia, 4x4 cargo.")]
        public Vector2Int Grid = new Vector2Int(2, 1);
        [Tooltip("Co wolno włożyć. Pusto = wszystko, co się zmieści.")]
        public TagFilter Accepts = new TagFilter();
        [Tooltip("Czy przedmiot można obrócić o 90° (2x1 → 1x2).")]
        public bool AllowRotation = true;
        [Tooltip("Reguły upakowania zależne od kieszeni (pierwsza pasująca wygrywa).")]
        public List<PackingRule> Packing = new List<PackingRule>();
        public PocketAccess Access = PocketAccess.Always;
        [Tooltip("Strefa ciała, przy której wisi kieszeń (miejsce ikony i cel dłoni w kolejnych etapach).")]
        public BodyZone Zone = BodyZone.Chest;
        [Tooltip("Położenie kieszeni względem głównej kości strefy (BodyZoneMap.PrimaryBone): miejsce ikony i cel dłoni.")]
        public Vector3 LocalOffset;

        public PocketSpec() { }
        public PocketSpec(string id, string displayName, int width, int height)
        {
            Id = id; DisplayName = displayName; Grid = new Vector2Int(width, height);
        }

        public PocketSpec WithPacking(TagFilter filter, int depth) { Packing.Add(new PackingRule(filter, depth)); return this; }
        public PocketSpec WithAccepts(TagFilter filter) { Accepts = filter; return this; }
        public PocketSpec WithAccess(PocketAccess access) { Access = access; return this; }
        public PocketSpec WithZone(BodyZone zone) { Zone = zone; return this; }
        public PocketSpec At(BodyZone zone, float x, float y, float z) { Zone = zone; LocalOffset = new Vector3(x, y, z); return this; }

        /// <summary>Pierwsza reguła upakowania pasująca do tagów; null = jeden przedmiot na miejsce.</summary>
        public PackingRule RuleFor(TagSet tags)
        {
            for (int i = 0; i < Packing.Count; i++)
                if (Packing[i] != null && Packing[i].Filter.Matches(tags)) return Packing[i];
            return null;
        }

        public IEnumerable<string> ReferencedTags()
        {
            foreach (var t in Accepts.AllTags()) yield return t;
            foreach (var r in Packing)
                if (r != null) foreach (var t in r.Filter.AllTags()) yield return t;
        }
    }
}
