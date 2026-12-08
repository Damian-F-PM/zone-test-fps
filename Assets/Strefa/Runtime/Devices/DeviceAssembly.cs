using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>Część w złożonym urządzeniu: gdzie siedzi w drzewie i gdzie leży w układzie urządzenia.</summary>
    public readonly struct PlacedPart
    {
        public readonly ItemInstance Item;
        public readonly PartDefinition Definition;
        public readonly ItemInstance Parent;
        public readonly string SlotId;
        /// <summary>Ścieżka slotów od korzenia, np. "handguard/foregrip"; korzeń = "".</summary>
        public readonly string Path;
        public readonly int Depth;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public PlacedPart(ItemInstance item, PartDefinition definition, ItemInstance parent, string slotId, string path, int depth,
            Vector3 position, Quaternion rotation)
        {
            Item = item; Definition = definition; Parent = parent; SlotId = slotId; Path = path; Depth = depth;
            Position = position; Rotation = rotation;
        }

        public Vector3 TransformPoint(Vector3 local) => Position + Rotation * local;
    }

    /// <summary>
    /// Urządzenie złożone z podzespołów w slotach: broń, detektor, cokolwiek o drzewie części.
    /// Samo drzewo żyje w egzemplarzach (<see cref="PartSlotsState"/>), ta klasa to tylko widok z operacjami:
    /// montaż z kontrolą złączy, demontaż z poddrzewem, suma parametrów, położenia części i punktów, brud i zużycie.
    /// </summary>
    public sealed class DeviceAssembly
    {
        public const char PathSeparator = '/';

        public ItemInstance Root { get; }

        public DeviceAssembly(ItemInstance root) { Root = root; }

        public static PartDefinition PartOf(ItemInstance item) => item != null ? item.Definition as PartDefinition : null;

        /// <summary>Część w danym slocie danej części (null = pusto).</summary>
        public static ItemInstance InSlot(ItemInstance parent, string slotId) =>
            parent != null ? parent.GetState<PartSlotsState>()?.InSlot(slotId) : null;

        // ---------- Drzewo ----------

        /// <summary>Wszystkie części w kolejności: rodzic przed dziećmi, dzieci w kolejności slotów rodzica.</summary>
        public List<PlacedPart> Layout()
        {
            var list = new List<PlacedPart>();
            if (PartOf(Root) != null) Collect(Root, null, null, "", 0, Vector3.zero, Quaternion.identity, list);
            return list;
        }

        private static void Collect(ItemInstance item, ItemInstance parent, string slotId, string path, int depth,
            Vector3 position, Quaternion rotation, List<PlacedPart> list)
        {
            var def = PartOf(item);
            list.Add(new PlacedPart(item, def, parent, slotId, path, depth, position, rotation));
            var slots = item.GetState<PartSlotsState>();
            if (slots == null) return;
            foreach (var spec in def.Slots)
            {
                var child = slots.InSlot(spec.Id);
                if (PartOf(child) == null) continue;
                string childPath = path.Length == 0 ? spec.Id : path + PathSeparator + spec.Id;
                // Na szynie część stoi na swoim ząbku (wzdłuż +Z slotu).
                Vector3 at = spec.Position + spec.Rotation * spec.NotchOffset(slots.NotchOf(spec.Id));
                Collect(child, item, spec.Id, childPath, depth + 1,
                    position + rotation * at, rotation * spec.Rotation, list);
            }
        }

        public bool Contains(ItemInstance item)
        {
            if (item == null) return false;
            foreach (var p in Layout())
                if (p.Item == item) return true;
            return false;
        }

        /// <summary>Część pod ścieżką slotów ("" = korzeń, "barrel/muzzle" = część w slocie muzzle lufy).</summary>
        public ItemInstance Find(string path)
        {
            if (string.IsNullOrEmpty(path)) return Root;
            var current = Root;
            foreach (var slotId in path.Split(PathSeparator))
            {
                current = InSlot(current, slotId);
                if (current == null) return null;
            }
            return current;
        }

        // ---------- Montaż ----------

        public bool CanInstall(ItemInstance parent, string slotId, ItemInstance part, out string reason)
        {
            var parentDef = PartOf(parent);
            var partDef = PartOf(part);
            if (parentDef == null || !Contains(parent)) { reason = "brak części docelowej w urządzeniu"; return false; }
            if (partDef == null) { reason = "to nie jest podzespół"; return false; }
            var slot = parentDef.FindSlot(slotId);
            if (slot == null) { reason = $"{parentDef.DisplayName} nie ma slotu {slotId}"; return false; }
            if (InSlot(parent, slotId) != null) { reason = $"slot {slot.DisplayName} jest zajęty"; return false; }
            if (Contains(part)) { reason = "ta część już jest w urządzeniu"; return false; }
            return slot.Fits(partDef, out reason);
        }

        public bool TryInstall(ItemInstance parent, string slotId, ItemInstance part, out string reason)
        {
            if (!CanInstall(parent, slotId, part, out reason)) return false;
            parent.GetState<PartSlotsState>().Set(slotId, part);
            return true;
        }

        /// <summary>Montaż pod ścieżką: "barrel/muzzle" = slot muzzle części siedzącej w slocie barrel korzenia.</summary>
        public bool TryInstallAt(string path, ItemInstance part, out string reason)
        {
            int cut = path.LastIndexOf(PathSeparator);
            var parent = cut < 0 ? Root : Find(path.Substring(0, cut));
            string slotId = cut < 0 ? path : path.Substring(cut + 1);
            if (parent == null) { reason = $"brak części pod {path.Substring(0, cut)}"; return false; }
            return TryInstall(parent, slotId, part, out reason);
        }

        /// <summary>Zdejmuje część ze slotu razem z jej poddrzewem. Zwraca zdjętą część (null = slot był pusty).</summary>
        public ItemInstance Remove(ItemInstance parent, string slotId)
        {
            var part = InSlot(parent, slotId);
            if (part != null) parent.GetState<PartSlotsState>().Set(slotId, null);
            return part;
        }

        // ---------- Szyny ----------

        /// <summary>Ostatni ząbek, na którym może stać część w slocie-szynie (0 = slot bez szyny albo pusty).</summary>
        public static int MaxNotch(ItemInstance parent, string slotId)
        {
            var slot = PartOf(parent)?.FindSlot(slotId);
            var part = PartOf(InSlot(parent, slotId));
            return slot == null || part == null ? 0 : slot.MaxNotch(part.RailFootprint);
        }

        public static int Notch(ItemInstance parent, string slotId) => parent?.GetState<PartSlotsState>()?.NotchOf(slotId) ?? 0;

        /// <summary>Przesuwa część po szynie na ząbek (przycięty do długości szyny). False: slot bez szyny albo pusty.</summary>
        public bool SetNotch(ItemInstance parent, string slotId, int notch)
        {
            var slot = PartOf(parent)?.FindSlot(slotId);
            if (slot == null || !slot.IsRail || InSlot(parent, slotId) == null) return false;
            return parent.GetState<PartSlotsState>().SetNotch(slotId, Mathf.Clamp(notch, 0, MaxNotch(parent, slotId)));
        }

        /// <summary>Wymagane sloty bez części, jako ścieżki (pusto = urządzenie kompletne).</summary>
        public List<string> MissingRequired()
        {
            var missing = new List<string>();
            foreach (var p in Layout())
                foreach (var slot in p.Definition.Slots)
                    if (slot.Required && InSlot(p.Item, slot.Id) == null)
                        missing.Add(p.Path.Length == 0 ? slot.Id : p.Path + PathSeparator + slot.Id);
            return missing;
        }

        public bool IsComplete => MissingRequired().Count == 0;

        // ---------- Parametry i punkty ----------

        /// <summary>Suma właściwości wszystkich części (masa: suma, odrzut: iloczyn mnożników... wg definicji właściwości).</summary>
        public PropertyTotals Stats()
        {
            var totals = new PropertyTotals();
            foreach (var p in Layout()) totals.Add(p.Definition.Properties);
            return totals;
        }

        /// <summary>
        /// Punkt o danej nazwie w układzie urządzenia. Gdy ma go kilka części, wygrywa najgłębsza w drzewie
        /// (tłumik nadpisuje wylot lufy, chwyt przedni nadpisuje chwyt na łożu), przy remisie ostatnia.
        /// </summary>
        public bool TryGetAnchor(string id, out Vector3 position, out Quaternion rotation)
        {
            return TryGetAnchor(Layout(), id, out position, out rotation);
        }

        public static bool TryGetAnchor(List<PlacedPart> layout, string id, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            int bestDepth = -1;
            foreach (var p in layout)
            {
                if (p.Depth < bestDepth || !p.Definition.TryGetAnchor(id, out var a)) continue;
                bestDepth = p.Depth;
                position = p.TransformPoint(a.Position);
                rotation = p.Rotation * a.Rotation;
            }
            return bestDepth >= 0;
        }

        // ---------- Stan ----------

        /// <summary>Jedno użycie urządzenia: każda część ze stanem brudzi się i zużywa.</summary>
        public void ApplyUse(float dirtScale = 1f)
        {
            foreach (var p in Layout())
            {
                var c = p.Definition.FindComponent<ConditionComponent>();
                var s = p.Item.GetState<PartConditionState>();
                if (c != null && s != null) s.ApplyUse(c, dirtScale);
            }
        }

        public void Clean()
        {
            foreach (var p in Layout()) p.Item.GetState<PartConditionState>()?.Clean();
        }
    }
}
