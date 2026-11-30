using System;
using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>
    /// Gotowa konfiguracja urządzenia: korzeń i lista części pod ścieżkami slotów, montowane po kolei
    /// (rodzic przed dzieckiem). Służy do zestawów startowych, łupu i testów.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Urządzenia/Konfiguracja", fileName = "Preset")]
    public sealed class DevicePreset : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Ścieżka slotów od korzenia, np. handguard/foregrip.")]
            public string Path;
            public PartDefinition Part;

            public Entry() { }
            public Entry(string path, PartDefinition part) { Path = path; Part = part; }
        }

        public string DisplayName = "Konfiguracja";
        public PartDefinition Root;
        public List<Entry> Parts = new List<Entry>();

        public DevicePreset Add(string path, PartDefinition part)
        {
            Parts.Add(new Entry(path, part));
            return this;
        }

        /// <summary>Nowe egzemplarze wszystkich części, złożone. Błędy montażu trafiają do <paramref name="errors"/>.</summary>
        public DeviceAssembly Build(List<string> errors = null)
        {
            if (Root == null) { errors?.Add($"{name}: brak korzenia"); return null; }
            var assembly = new DeviceAssembly(Root.CreateItem());
            foreach (var e in Parts)
            {
                if (e?.Part == null) continue;
                if (!assembly.TryInstallAt(e.Path, e.Part.CreateItem(), out string reason))
                    errors?.Add($"{DisplayName}: {e.Path} ← {e.Part.DisplayName}: {reason}");
            }
            return assembly;
        }

        public IEnumerable<ItemDefinition> AllParts()
        {
            if (Root != null) yield return Root;
            foreach (var e in Parts)
                if (e?.Part != null) yield return e.Part;
        }
    }
}
