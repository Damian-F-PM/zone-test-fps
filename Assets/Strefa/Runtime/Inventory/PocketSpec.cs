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

        [Header("Punkt zewnętrzny (karabińczyk, troki)")]
        [Tooltip("Slot = zwykła kieszeń. Carabiner / Strap = punkt na zewnątrz: jeden przedmiot wisi widocznie, hałasuje i może odpaść.")]
        public MountKind Mount = MountKind.Slot;
        [Tooltip("Najwięcej zajętych miejsc w siatce (0 = bez limitu). Punkt zewnętrzny: 1 przedmiot.")]
        [Min(0)] public int MaxSlots;
        [Tooltip("Kierunek na zewnątrz od punktu (w układzie kości strefy): przedmiot wisi przed tą powierzchnią.")]
        public Vector3 Outward = Vector3.forward;
        [Tooltip("Przedmiot stoi pionowo (kieszeń boczna na butelkę), zamiast wisieć albo leżeć w poprzek.")]
        public bool AttachUpright;
        [Tooltip("Przyrost mnożnika hałasu kroków, gdy coś tu wisi (0,1 = +10%).")]
        public float AttachNoise;
        [Tooltip("Szansa odpadnięcia przy upadku (pełna siła zdarzenia, 0–1); słabsze zdarzenia mnożą ją przez swoją siłę.")]
        [Range(0f, 1f)] public float AttachDropChance;

        [Tooltip("Wejścia do komory (plecak): góra/klapa, dolny i boczny zamek, panel przedni. Puste = jedno wejście z góry.")]
        public List<PocketEntry> Entries = new List<PocketEntry>();

        public PocketSpec() { }
        public PocketSpec(string id, string displayName, int width, int height)
        {
            Id = id; DisplayName = displayName; Grid = new Vector2Int(width, height);
        }

        public PocketSpec WithPacking(TagFilter filter, int depth) { Packing.Add(new PackingRule(filter, depth)); return this; }
        public PocketSpec WithAccepts(TagFilter filter) { Accepts = filter; return this; }
        public PocketSpec WithEntry(string id, string name, EntrySide side, int sign = 1) { Entries.Add(new PocketEntry(id, name, side, sign)); return this; }
        public PocketSpec WithAccess(PocketAccess access) { Access = access; return this; }
        public PocketSpec WithZone(BodyZone zone) { Zone = zone; return this; }
        public PocketSpec At(BodyZone zone, float x, float y, float z) { Zone = zone; LocalOffset = new Vector3(x, y, z); return this; }

        /// <summary>Punkt zewnętrzny (karabińczyk albo troki), nie zwykła kieszeń.</summary>
        public bool IsAttachPoint => Mount == MountKind.Carabiner || Mount == MountKind.Strap;

        /// <summary>
        /// Karabińczyk: małe rzeczy (tag „Attach.Carabiner”, do 2×2), głośny i łatwo odpada.
        /// </summary>
        public static PocketSpec Carabiner(string id, string name, BodyZone zone, Vector3 offset, Vector3 outward) =>
            AttachPoint(id, name, MountKind.Carabiner, 2, 2, "Attach.Carabiner", zone, offset, outward, Attachments.CarabinerNoise, Attachments.CarabinerDropChance);

        /// <summary>Troki: długie i duże rzeczy (tag „Attach.Strap”, do 2×3), ciche i pewne.</summary>
        public static PocketSpec Strap(string id, string name, BodyZone zone, Vector3 offset, Vector3 outward) =>
            AttachPoint(id, name, MountKind.Strap, 2, 3, "Attach.Strap", zone, offset, outward, Attachments.StrapNoise, Attachments.StrapDropChance);

        /// <summary>Boczna kieszeń z gumą na butelkę albo termos (tag „Attach.Bottle”, 1×2): przedmiot stoi pionowo, cicha i pewna jak troki.</summary>
        public static PocketSpec BottleHolder(string id, string name, BodyZone zone, Vector3 offset, Vector3 outward)
        {
            var spec = AttachPoint(id, name, MountKind.Strap, 1, 2, "Attach.Bottle", zone, offset, outward, Attachments.StrapNoise, Attachments.StrapDropChance);
            spec.AttachUpright = true;
            return spec;
        }

        public static PocketSpec AttachPoint(string id, string name, MountKind kind, int width, int height, string tag,
            BodyZone zone, Vector3 offset, Vector3 outward, float noise, float dropChance) =>
            new PocketSpec(id, name, width, height)
            {
                Accepts = TagFilter.Of(tag), Mount = kind, MaxSlots = 1, Zone = zone, LocalOffset = offset,
                Outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.forward,
                AttachNoise = noise, AttachDropChance = dropChance,
            };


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
