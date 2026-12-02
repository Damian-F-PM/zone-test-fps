using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Zapisany układ ładownic na MOLLE jednego elementu (kamizelki, plecaka): nazwa, id elementu i lista (adres, id ładownicy).
    /// Zastosowanie do egzemplarza zdejmuje jego ładownice z MOLLE i montuje te z presetu; pasujące egzemplarze
    /// (ta sama definicja) zostają użyte ponownie, więc nie tracą zawartości. Nowe ładownice są puste.
    /// </summary>
    [Serializable]
    public sealed class MollePreset
    {
        [Serializable]
        public sealed class Placement
        {
            public string Address;
            public string PouchId;
        }

        public string Name = "Układ";
        public string WearableId;
        public List<Placement> Placements = new List<Placement>();

        public int Count => Placements.Count;

        /// <summary>Układ ładownic na MOLLE egzemplarza (dawne sloty dyskretne pomijane).</summary>
        public static MollePreset Capture(string name, ItemInstance gear)
        {
            var preset = new MollePreset { Name = name, WearableId = gear?.Definition?.Id };
            foreach (var (pouch, a) in Molle.Placed(gear))
                preset.Placements.Add(new Placement { Address = a.ToString(), PouchId = pouch.Definition.Id });
            return preset;
        }

        /// <summary>
        /// Montuje ładownice z presetu na egzemplarzu (po zdjęciu obecnych z MOLLE). <paramref name="resolve"/>: definicja ładownicy po id.
        /// Ładownice zdjęte i niewykorzystane trafiają do <paramref name="leftover"/>. Zwraca liczbę zamontowanych.
        /// </summary>
        public int ApplyTo(ItemInstance gear, Func<string, PouchDefinition> resolve, List<ItemInstance> leftover = null)
        {
            if (gear == null || resolve == null) return 0;
            var old = new List<ItemInstance>();
            foreach (var (pouch, _) in new List<(ItemInstance, MountAddress)>(Molle.Placed(gear))) { Molle.Remove(gear, pouch); old.Add(pouch); }

            int placed = 0;
            foreach (var p in Placements)
            {
                var def = resolve(p.PouchId);
                var a = MountAddress.Parse(p.Address);
                if (def == null || a.Kind != MountKind.Molle) continue;
                var instance = old.Find(o => o.Definition == def);
                if (instance != null) old.Remove(instance); else instance = def.CreateItem();
                if (Molle.TryPlace(gear, instance, a.Point, a.Cell)) placed++;
                else old.Add(instance);
            }
            leftover?.AddRange(old);
            return placed;
        }

        /// <summary>Nowy egzemplarz elementu z ładownicami z presetu (puste).</summary>
        public ItemInstance Create(WearableDefinition wearable, Func<string, PouchDefinition> resolve)
        {
            if (wearable == null) return null;
            var item = wearable.CreateItem();
            ApplyTo(item, resolve);
            return item;
        }

        public override string ToString() => $"{Name} ({Placements.Count} ładownic)";
    }

    /// <summary>
    /// Presety MOLLE z bieżącej sesji (<see cref="Session"/>), opcjonalnie zapisywane jako JSON (np. w Application.persistentDataPath).
    /// Preset o tej samej nazwie i elemencie zastępuje poprzedni.
    /// </summary>
    [Serializable]
    public sealed class MollePresetLibrary
    {
        public List<MollePreset> Presets = new List<MollePreset>();

        /// <summary>Biblioteka gry (stół MOLLE i skrzynia ze sprzętem korzystają z tej samej).</summary>
        public static MollePresetLibrary Session { get; set; } = new MollePresetLibrary();

        public void Add(MollePreset preset)
        {
            if (preset == null) return;
            Presets.RemoveAll(p => p.Name == preset.Name && p.WearableId == preset.WearableId);
            Presets.Add(preset);
        }

        public bool Remove(MollePreset preset) => Presets.Remove(preset);

        public List<MollePreset> For(string wearableId) => Presets.FindAll(p => p.WearableId == wearableId);

        /// <summary>Kolejna wolna nazwa: „<paramref name="prefix"/> 1”, „… 2” itd.</summary>
        public string NextName(string wearableId, string prefix)
        {
            for (int i = 1; ; i++)
            {
                string name = $"{prefix} {i}";
                if (!Presets.Exists(p => p.WearableId == wearableId && p.Name == name)) return name;
            }
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static MollePresetLibrary FromJson(string json)
        {
            var lib = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<MollePresetLibrary>(json);
            return lib ?? new MollePresetLibrary();
        }

        /// <summary>Zapis do pliku; false przy błędzie (np. brak dostępu), bez wyjątku.</summary>
        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, ToJson());
                return true;
            }
            catch (Exception e) { Debug.LogWarning($"[Strefa] Nie zapisano presetów MOLLE ({path}): {e.Message}"); return false; }
        }

        /// <summary>Odczyt z pliku; pusta biblioteka, gdy pliku nie ma albo jest uszkodzony.</summary>
        public static MollePresetLibrary Load(string path)
        {
            try { return File.Exists(path) ? FromJson(File.ReadAllText(path)) : new MollePresetLibrary(); }
            catch (Exception e) { Debug.LogWarning($"[Strefa] Nie wczytano presetów MOLLE ({path}): {e.Message}"); return new MollePresetLibrary(); }
        }
    }
}
