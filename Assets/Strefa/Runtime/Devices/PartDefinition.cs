using System;
using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>
    /// Slot na podzespół w innym podzespole (np. lufa w komorze zamkowej, chwyt na szynie łoża).
    /// Pasuje część, której złącze leży pod <see cref="Connector"/> (twarda kompatybilność),
    /// i której tagi przechodzą przez <see cref="Accepts"/> (rodzaj części, np. tylko chwyty przednie).
    /// </summary>
    [Serializable]
    public sealed class PartSlotSpec
    {
        public string Id = "slot";
        public string DisplayName = "Slot";
        [Tooltip("Typ złącza slotu, np. Connector.Rail.Picatinny. Część musi mieć to złącze albo złącze pod nim.")]
        public string Connector = "";
        [Tooltip("Dodatkowy filtr rodzaju części (po jej tagach). Pusto = każda część z pasującym złączem.")]
        public TagFilter Accepts = new TagFilter();
        [Tooltip("Bez części w tym slocie urządzenie nie działa (np. lufa, zamek).")]
        public bool Required;
        [Tooltip("Mechanizm wewnętrzny (zamek, iglica, sprężyna): bez punktu montażu u rusznikarza.")]
        public bool Internal;
        [Tooltip("Szyna (interfejs montażowy): długość w metrach wzdłuż +Z slotu; 0 = stałe miejsce. Część przesuwa się po ząbkach.")]
        public float RailLength;
        [Tooltip("Odstęp ząbków szyny (Picatinny: 10 mm).")]
        public float RailPitch = 0.01f;
        [Tooltip("Miejsce na odcinku montażowym (RailZone o tym id): część ustawia się płynnie wzdłuż i co 30° wokół osi, z wybranym mocowaniem.")]
        public string Zone = "";
        [Tooltip("Położenie początku zamontowanej części względem początku tej części.")]
        public Vector3 Position;
        public Vector3 Euler;

        public PartSlotSpec() { }

        public PartSlotSpec(string id, string displayName, string connector, bool required = false)
        {
            Id = id; DisplayName = displayName; Connector = connector; Required = required;
        }

        public PartSlotSpec At(float x, float y, float z) { Position = new Vector3(x, y, z); return this; }
        public PartSlotSpec Only(params string[] tags) { Accepts = TagFilter.Of(tags); return this; }
        public PartSlotSpec Inside() { Internal = true; return this; }
        public PartSlotSpec Turned(float x, float y, float z) { Euler = new Vector3(x, y, z); return this; }
        public PartSlotSpec Rail(float length, float pitch = 0.01f) { RailLength = length; RailPitch = pitch; return this; }
        public PartSlotSpec InZone(string zoneId) { Zone = zoneId; return this; }

        public bool IsRail => RailLength > 0f && RailPitch > 0f;
        /// <summary>Miejsce ustawiane dowolnie na odcinku (<see cref="RailZone"/>), a nie stały punkt.</summary>
        public bool IsZone => !string.IsNullOrEmpty(Zone);

        /// <summary>Ile ząbków można przesunąć część o długości <paramref name="footprint"/> (0 = jedno miejsce).</summary>
        public int MaxNotch(float footprint) =>
            IsRail ? Mathf.Max(0, Mathf.FloorToInt((RailLength - Mathf.Max(0f, footprint)) / RailPitch + 0.001f)) : 0;

        /// <summary>Przesunięcie części na ząbku <paramref name="notch"/> w układzie slotu.</summary>
        public Vector3 NotchOffset(int notch) => IsRail ? Vector3.forward * (notch * RailPitch) : Vector3.zero;

        public Quaternion Rotation => Quaternion.Euler(Euler);

        /// <summary>Czy część pasuje do slotu (złącze i rodzaj). Powód odmowy po polsku.</summary>
        public bool Fits(PartDefinition part, out string reason)
        {
            reason = null;
            if (part == null) { reason = "brak części"; return false; }
            if (!TagPath.IsUnder(part.Connector, Connector))
            {
                reason = $"złącze {part.Connector} nie pasuje do {Connector}";
                return false;
            }
            if (!Accepts.Matches(part.Tags))
            {
                reason = $"{part.DisplayName} to nie {Accepts}";
                return false;
            }
            return true;
        }
    }

    /// <summary>Nazwany punkt na części (wylot lufy, oko za celownikiem, chwyt dłoni...). Położenie względem części.</summary>
    [Serializable]
    public struct PartAnchor
    {
        public string Id;
        public Vector3 Position;
        public Vector3 Euler;
        [Tooltip("Chwyt dłoni: promień walca chwytu (m), do którego zginają się palce; 0 = punkt bez walca.")]
        public float Radius;

        public PartAnchor(string id, Vector3 position, Vector3 euler = default) { Id = id; Position = position; Euler = euler; Radius = 0f; }
        public Quaternion Rotation => Quaternion.Euler(Euler);

        /// <summary>
        /// Chwyt dłoni jako walec: <paramref name="position"/> = punkt na osi na wysokości knykcia palca wskazującego,
        /// <paramref name="axis"/> = oś od wskazującego do małego (lokalne +Y punktu), <paramref name="palm"/> = od wnętrza dłoni
        /// do osi (lokalne +Z, prostopadle do osi). Dłoń dobiera nadgarstek sama (<c>HandGripMath</c>).
        /// </summary>
        public static PartAnchor Grip(string id, Vector3 position, Vector3 axis, Vector3 palm, float radius) =>
            new PartAnchor(id, position, Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, axis), axis).eulerAngles) { Radius = radius };
    }

    /// <summary>Model części (siatka) i jego położenie względem początku części. Część może mieć kilka (np. dwie połówki łoża).</summary>
    [Serializable]
    public struct PartModel
    {
        public Mesh Mesh;
        public Vector3 Position;
        public Vector3 Euler;
        [Tooltip("Rysowany kolorem przyrządów celowniczych (żółty w greyboxie).")]
        public bool Accent;

        public PartModel(Mesh mesh, Vector3 position = default, Vector3 euler = default, bool accent = false)
        {
            Mesh = mesh; Position = position; Euler = euler; Accent = accent;
        }

        public Quaternion Rotation => Quaternion.Euler(Euler);
    }

    /// <summary>
    /// Podzespół urządzenia (broni, detektora...). Jest zwykłym przedmiotem (masa, rozmiar, tagi, komponenty),
    /// a dodatkowo ma złącze, którym wchodzi w slot, własne sloty na kolejne części, punkty i modele.
    /// Parametry (ergonomia, odrzut, niezawodność...) to <see cref="ItemDefinition.Properties"/>, łączone wg
    /// <see cref="PropertyAggregation"/> po całym drzewie; mechaniki (brud i zużycie, wpływ na zacięcia) to komponenty.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Urządzenia/Podzespół", fileName = "Part")]
    public sealed class PartDefinition : ItemDefinition
    {
        [Tooltip("Złącze, którym część wchodzi w slot, np. Connector.Barrel.Carbine. Pusto = tylko jako korzeń urządzenia.")]
        public string Connector = "";
        [Tooltip("Krótki opis u rusznikarza: co zmienia ta część, słowami.")]
        [TextArea] public string Description = "";
        [Tooltip("Długość zajmowana na szynie (m), dla części na szynie Picatinny.")]
        public float RailFootprint;
        [Tooltip("Rodzaj, którego w urządzeniu może być tylko jedna część (np. chwyt przedni). Pusto = bez ograniczeń.")]
        public string UniqueKind = "";
        public List<PartSlotSpec> Slots = new List<PartSlotSpec>();
        public List<PartAnchor> Anchors = new List<PartAnchor>();
        [Tooltip("Modele części (bez modelu część nie jest widoczna, np. zamek, sprężyna).")]
        public List<PartModel> Models = new List<PartModel>();
        [Tooltip("Odcinki, do których można przypiąć rzeczy opaskami (trytytki, taśma, opaska ślimakowa), np. latarkę na łożu.")]
        public List<StrapZone> StrapZones = new List<StrapZone>();
        [Tooltip("Odcinki na szyny ustawiane wzdłuż i wokół osi (sloty z Zone = id odcinka).")]
        public List<RailZone> RailZones = new List<RailZone>();

        public RailZone FindRailZone(string id)
        {
            if (RailZones == null || string.IsNullOrEmpty(id)) return null;
            foreach (var z in RailZones)
                if (z != null && z.Id == id) return z;
            return null;
        }

        public PartSlotSpec FindSlot(string slotId)
        {
            foreach (var s in Slots)
                if (s != null && s.Id == slotId) return s;
            return null;
        }

        public bool TryGetAnchor(string id, out PartAnchor anchor)
        {
            foreach (var a in Anchors)
                if (a.Id == id) { anchor = a; return true; }
            anchor = default;
            return false;
        }

        protected override void OnCreateInstance(ItemInstance item)
        {
            if (Slots.Count > 0) item.AddState(new PartSlotsState());
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            if (!string.IsNullOrEmpty(Connector)) yield return Connector;
            foreach (var s in Slots)
            {
                if (s == null) continue;
                if (!string.IsNullOrEmpty(s.Connector)) yield return s.Connector;
                foreach (var t in s.Accepts.AllTags()) yield return t;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            MaxStack = 1;
        }
    }
}
