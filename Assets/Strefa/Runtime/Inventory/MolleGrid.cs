using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Rodzaj punktu mocowania ładownicy. <see cref="Slot"/>: dyskretny slot (<see cref="MountSlotSpec"/>),
    /// <see cref="Molle"/>: komórka siatki taśm MOLLE. Karabińczyk i trok to kolejne rodzaje (osobny etap): własna lista punktów
    /// w definicji i własny zapis adresu, ta sama <see cref="MountState"/>.
    /// </summary>
    public enum MountKind { Slot, Molle, Carabiner, Strap }

    /// <summary>
    /// Adres mocowania zapisywany w <see cref="MountState.Mounted.SlotId"/> i w zestawach (<see cref="LoadoutDefinition.Mount"/>):
    /// slot dyskretny to jego id (np. „front_1”), MOLLE to „panel@kolumna,rząd” lewego górnego rogu ładownicy (np. „front@2,0”).
    /// </summary>
    public readonly struct MountAddress : IEquatable<MountAddress>
    {
        public readonly MountKind Kind;
        /// <summary>Id slotu albo panelu MOLLE.</summary>
        public readonly string Point;
        public readonly int Column, Row;

        private MountAddress(MountKind kind, string point, int column, int row) { Kind = kind; Point = point; Column = column; Row = row; }

        public static MountAddress Slot(string id) => new MountAddress(MountKind.Slot, id, 0, 0);
        public static MountAddress Molle(string panel, int column, int row) => new MountAddress(MountKind.Molle, panel, column, row);
        public Vector2Int Cell => new Vector2Int(Column, Row);

        public override string ToString() => Kind == MountKind.Molle ? $"{Point}@{Column},{Row}" : Point;

        public static MountAddress Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return Slot(text);
            int at = text.LastIndexOf('@');
            if (at > 0)
            {
                var parts = text.Substring(at + 1).Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], out int c) && int.TryParse(parts[1], out int r))
                    return Molle(text.Substring(0, at), c, r);
            }
            return Slot(text);
        }

        public bool Equals(MountAddress o) => Kind == o.Kind && Point == o.Point && Column == o.Column && Row == o.Row;
        public override bool Equals(object obj) => obj is MountAddress o && Equals(o);
        public override int GetHashCode() => (Kind, Point, Column, Row).GetHashCode();
    }

    /// <summary>
    /// Panel MOLLE (np. przód kamizelki, bok, przód plecaka): siatka kolumn × rzędów taśm. Ładownica zajmuje prostokąt
    /// <see cref="PouchDefinition.MountWidth"/> × <see cref="PouchDefinition.MountHeight"/> komórek. Kolumny rosną w prawo,
    /// patrząc na panel z zewnątrz (<see cref="Right"/>), rzędy w dół od góry panelu.
    /// </summary>
    [Serializable]
    public sealed class MolleGridSpec
    {
        public string Id = "front";
        public string DisplayName = "Przód";
        [Min(1)] public int Columns = 6;
        [Min(1)] public int Rows = 3;
        [Tooltip("Strefa, do której głównej kości (BodyZoneMap.PrimaryBone) odnosi się położenie panelu.")]
        public BodyZone Zone = BodyZone.Chest;
        [Tooltip("Środek panelu w układzie kości strefy.")]
        public Vector3 LocalCenter;
        [Tooltip("Kierunek rosnących kolumn (w prawo, patrząc na panel z zewnątrz), w układzie kości.")]
        public Vector3 Right = Vector3.right;
        public Vector3 Up = Vector3.up;
        [Tooltip("Rozstaw komórek (m): kolumna × rząd.")]
        public Vector2 Pitch = new Vector2(0.04f, 0.05f);
        [Tooltip("Jakie ładownice pasują (po tagach). Pusto = każda.")]
        public TagFilter Accepts = new TagFilter();

        public MolleGridSpec() { }
        public MolleGridSpec(string id, string displayName, int columns, int rows, BodyZone zone)
        {
            Id = id; DisplayName = displayName; Columns = Mathf.Max(1, columns); Rows = Mathf.Max(1, rows); Zone = zone;
        }

        public MolleGridSpec At(float x, float y, float z) { LocalCenter = new Vector3(x, y, z); return this; }
        /// <summary>Kierunek kolumn (patrząc z zewnątrz); góra panelu zostaje w górę.</summary>
        public MolleGridSpec Facing(Vector3 right) { Right = right; return this; }
        public MolleGridSpec Spaced(float column, float row) { Pitch = new Vector2(column, row); return this; }

        /// <summary>Normalna panelu na zewnątrz (od ciała / od plecaka).</summary>
        public Vector3 Normal => Vector3.Cross(Up, Right).normalized;

        public bool Contains(Vector2Int cell, Vector2Int size) =>
            cell.x >= 0 && cell.y >= 0 && cell.x + size.x <= Columns && cell.y + size.y <= Rows;

        /// <summary>Środek prostokąta komórek (lewy górny róg + rozmiar) w układzie kości strefy.</summary>
        public Vector3 AreaCenter(Vector2Int cell, Vector2Int size) =>
            LocalCenter
            + Right.normalized * ((cell.x + size.x * 0.5f - Columns * 0.5f) * Pitch.x)
            + Up.normalized * ((Rows * 0.5f - cell.y - size.y * 0.5f) * Pitch.y);
    }

    /// <summary>Ładownica na swoim miejscu: egzemplarz, adres, położenie na postaci (do klocków i punktów kieszeni).</summary>
    public readonly struct MountPlacement
    {
        public readonly ItemInstance Pouch;
        public readonly MountAddress Address;
        public readonly BodyZone Zone;
        /// <summary>Środek ładownicy w układzie głównej kości strefy.</summary>
        public readonly Vector3 Center;
        /// <summary>Normalna na zewnątrz (zero: nieznana, np. dawny slot – kierunek z powierzchni ciała).</summary>
        public readonly Vector3 Normal;
        /// <summary>Rozmiar czoła ładownicy (m); zero: rozmiar z siatki kieszeni (dawny slot).</summary>
        public readonly Vector2 Face;

        public MountPlacement(ItemInstance pouch, MountAddress address, BodyZone zone, Vector3 center, Vector3 normal, Vector2 face)
        {
            Pouch = pouch; Address = address; Zone = zone; Center = center; Normal = normal; Face = face;
        }
    }

    /// <summary>
    /// Reguły siatki MOLLE (bez MonoBehaviour): mieszczenie się w panelu, kolizje z innymi ładownicami, montaż, przesuwanie,
    /// zdejmowanie i położenie ładownic na postaci. Stan to <see cref="MountState"/> egzemplarza (kamizelki, plecaka).
    /// </summary>
    public static class Molle
    {
        public static IReadOnlyList<MolleGridSpec> GridsOf(ItemInstance gear) =>
            (gear?.Definition as WearableDefinition)?.MolleGrids ?? (IReadOnlyList<MolleGridSpec>)Array.Empty<MolleGridSpec>();

        public static bool HasMolle(WearableDefinition def) => def != null && def.MolleGrids != null && def.MolleGrids.Count > 0;

        public static MolleGridSpec Grid(WearableDefinition def, string panel)
        {
            if (def?.MolleGrids == null) return null;
            foreach (var g in def.MolleGrids)
                if (g != null && g.Id == panel) return g;
            return null;
        }

        public static Vector2Int Footprint(PouchDefinition pouch) =>
            pouch == null ? Vector2Int.one : new Vector2Int(Mathf.Max(1, pouch.MountWidth), Mathf.Max(1, pouch.MountHeight));

        /// <summary>Ładownice zamontowane na MOLLE danego panelu (albo wszystkich, gdy <paramref name="panel"/> = null).</summary>
        public static IEnumerable<(ItemInstance pouch, MountAddress address)> Placed(ItemInstance gear, string panel = null)
        {
            var mounts = gear?.GetState<MountState>();
            if (mounts == null) yield break;
            foreach (var m in mounts.All)
            {
                var a = MountAddress.Parse(m.SlotId);
                if (a.Kind == MountKind.Molle && (panel == null || a.Point == panel)) yield return (m.Pouch, a);
            }
        }

        /// <summary>Ładownica, która zakrywa komórkę panelu (null = wolna).</summary>
        public static ItemInstance At(ItemInstance gear, string panel, Vector2Int cell)
        {
            foreach (var (pouch, a) in Placed(gear, panel))
            {
                var size = Footprint(pouch.Definition as PouchDefinition);
                if (cell.x >= a.Column && cell.y >= a.Row && cell.x < a.Column + size.x && cell.y < a.Row + size.y) return pouch;
            }
            return null;
        }

        /// <summary>Adres zamontowanej ładownicy; false, gdy nie wisi na tym egzemplarzu.</summary>
        public static bool TryFind(ItemInstance gear, ItemInstance pouch, out MountAddress address)
        {
            var mounts = gear?.GetState<MountState>();
            if (mounts != null && pouch != null)
                foreach (var m in mounts.All)
                    if (m.Pouch == pouch) { address = MountAddress.Parse(m.SlotId); return true; }
            address = default;
            return false;
        }

        /// <summary>
        /// Czy ładownica zmieści się na panelu z lewym górnym rogiem w <paramref name="cell"/>: panel istnieje i ją przyjmuje,
        /// prostokąt w granicach, bez kolizji z innymi ładownicami (poza <paramref name="ignore"/>, np. przesuwaną).
        /// </summary>
        public static bool CanPlace(ItemInstance gear, PouchDefinition pouch, string panel, Vector2Int cell, out string reason, ItemInstance ignore = null)
        {
            reason = null;
            var def = gear?.Definition as WearableDefinition;
            var grid = Grid(def, panel);
            if (grid == null) { reason = $"brak panelu MOLLE {panel}"; return false; }
            if (pouch == null) { reason = "to nie ładownica"; return false; }
            if (gear.GetState<MountState>() == null) { reason = "brak stanu mocowań"; return false; }
            if (grid.Accepts != null && !grid.Accepts.Matches(pouch.Tags)) { reason = "panel nie przyjmuje tej ładownicy"; return false; }
            var size = Footprint(pouch);
            if (!grid.Contains(cell, size)) { reason = $"poza panelem ({size.x}×{size.y} od {cell.x},{cell.y}, panel {grid.Columns}×{grid.Rows})"; return false; }
            foreach (var (other, a) in Placed(gear, panel))
            {
                if (other == ignore) continue;
                var os = Footprint(other.Definition as PouchDefinition);
                bool overlap = cell.x < a.Column + os.x && a.Column < cell.x + size.x && cell.y < a.Row + os.y && a.Row < cell.y + size.y;
                if (overlap) { reason = $"koliduje z: {other.Definition.DisplayName}"; return false; }
            }
            return true;
        }

        public static bool TryPlace(ItemInstance gear, ItemInstance pouch, string panel, Vector2Int cell)
        {
            if (pouch == null || TryFind(gear, pouch, out _)) return false;
            if (!CanPlace(gear, pouch.Definition as PouchDefinition, panel, cell, out _)) return false;
            gear.GetState<MountState>().Set(MountAddress.Molle(panel, cell.x, cell.y).ToString(), pouch);
            return true;
        }

        /// <summary>Przesuwa zamontowaną ładownicę (razem z zawartością) w nowe miejsce, także na inny panel.</summary>
        public static bool TryMove(ItemInstance gear, ItemInstance pouch, string panel, Vector2Int cell)
        {
            if (!TryFind(gear, pouch, out var from) || from.Kind != MountKind.Molle) return false;
            if (!CanPlace(gear, pouch.Definition as PouchDefinition, panel, cell, out _, pouch)) return false;
            var mounts = gear.GetState<MountState>();
            mounts.Set(from.ToString(), null);
            mounts.Set(MountAddress.Molle(panel, cell.x, cell.y).ToString(), pouch);
            return true;
        }

        /// <summary>Zdejmuje ładownicę (z zawartością); false, gdy nie wisiała.</summary>
        public static bool Remove(ItemInstance gear, ItemInstance pouch)
        {
            if (!TryFind(gear, pouch, out var a)) return false;
            gear.GetState<MountState>().Set(a.ToString(), null);
            return true;
        }

        /// <summary>
        /// Wszystkie zamontowane ładownice z położeniem na postaci (układ głównej kości strefy): MOLLE z siatki panelu,
        /// dawne sloty z <see cref="MountSlotSpec.LocalOffset"/>. Ładownice bez znanego miejsca są pomijane.
        /// </summary>
        public static IEnumerable<MountPlacement> Placements(ItemInstance owner)
        {
            var def = owner?.Definition as WearableDefinition;
            var mounts = owner?.GetState<MountState>();
            if (def == null || mounts == null) yield break;
            foreach (var m in mounts.All)
            {
                if (m.Pouch == null) continue;
                var a = MountAddress.Parse(m.SlotId);
                if (a.Kind == MountKind.Molle)
                {
                    var grid = Grid(def, a.Point);
                    if (grid == null) continue;
                    var size = Footprint(m.Pouch.Definition as PouchDefinition);
                    yield return new MountPlacement(m.Pouch, a, grid.Zone, grid.AreaCenter(a.Cell, size), grid.Normal,
                        new Vector2(size.x * grid.Pitch.x - 0.006f, size.y * grid.Pitch.y - 0.006f));
                }
                else if (def is GearDefinition gear)
                {
                    var slot = gear.FindSlot(a.Point);
                    if (slot != null) yield return new MountPlacement(m.Pouch, a, slot.Zone, slot.LocalOffset, Vector3.zero, Vector2.zero);
                }
            }
        }
    }
}
