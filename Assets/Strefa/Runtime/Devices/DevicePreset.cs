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

        [Header("Amunicja (broń)")]
        [Tooltip("Tag kalibru, np. Ammo.545x39: pasują magazynki z amunicją pod tym tagiem. Pusty = dowolny.")]
        public string Caliber = "";
        [Tooltip("Kaliber do wyświetlenia, np. 5,45×39.")]
        public string CaliberName = "";
        [Tooltip("Pojemność magazynka; 0 = z definicji broni.")]
        public int MagazineCapacity;
        [Tooltip("Siatka magazynka w broni (początek = środek górnej ściany); null = bez widocznego magazynka.")]
        public Mesh MagazineMesh;

        [Header("Ogień (broń)")]
        [Tooltip("Tryby ognia w kolejności przełącznika (X); puste = tylko pojedynczy.")]
        public List<Strefa.Weapons.FireMode> FireModes = new List<Strefa.Weapons.FireMode>();
        [Tooltip("Szybkostrzelność (strz./min); broń powtarzalna i pompka: tempo przeładowania. 0 = z definicji broni.")]
        public float CyclicRate;
        [Tooltip("Strzały w serii (tryb seria).")]
        public int BurstLength = 3;

        public DevicePreset Fire(float cyclicRate, params Strefa.Weapons.FireMode[] modes)
        {
            CyclicRate = cyclicRate;
            FireModes = new List<Strefa.Weapons.FireMode>(modes ?? new Strefa.Weapons.FireMode[0]);
            return this;
        }

        public DevicePreset Ammo(string caliber, string caliberName, int capacity, Mesh magazine)
        {
            Caliber = caliber; CaliberName = caliberName; MagazineCapacity = capacity; MagazineMesh = magazine;
            return this;
        }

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
