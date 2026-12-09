using System;
using System.Collections.Generic;
using System.IO;
using Strefa.Devices;
using UnityEngine;

namespace Strefa.Editor.WeaponParts
{
    /// <summary>
    /// Ręczne poprawki punktów chwytu (i innych punktów części) z okna kalibracji: plik
    /// <see cref="DataPath"/> (JSON, w Art, więc zmiana przebudowuje scenę testową). Generator katalogu części nakłada je
    /// na wygenerowane części na końcu, więc poprawka przeżywa przebudowę i zmianę danych z Kreatora.
    /// </summary>
    public static class GripCalibration
    {
        public const string DataPath = "Assets/Strefa/Art/Weapons/grip_calibration.json";

        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Id części (PartDefinition.Id), np. ak74_body = korzeń AK-74, ar_grip_a2.")]
            public string part;
            public string anchor;
            public Vector3 position;
            public Vector3 euler;
            public float radius;
        }

        [Serializable]
        public sealed class FileData
        {
            public List<Entry> entries = new List<Entry>();
        }

        public static FileData Load()
        {
            string full = Path.GetFullPath(DataPath);
            if (!File.Exists(full)) return new FileData();
            return JsonUtility.FromJson<FileData>(File.ReadAllText(full)) ?? new FileData();
        }

        public static void Save(FileData data)
        {
            data.entries.Sort((a, b) => string.CompareOrdinal(a.part + "/" + a.anchor, b.part + "/" + b.anchor));
            File.WriteAllText(Path.GetFullPath(DataPath), JsonUtility.ToJson(data, true) + "\n");
        }

        /// <summary>Zapisuje (albo zastępuje) poprawkę punktu części.</summary>
        public static void Set(FileData data, string part, PartAnchor anchor)
        {
            data.entries.RemoveAll(e => e.part == part && e.anchor == anchor.Id);
            data.entries.Add(new Entry { part = part, anchor = anchor.Id, position = anchor.Position, euler = anchor.Euler, radius = anchor.Radius });
        }

        /// <summary>Nakłada poprawki na części (po id); zwraca liczbę nałożonych.</summary>
        public static int ApplyTo(IEnumerable<PartDefinition> parts, FileData data = null)
        {
            data ??= Load();
            if (data.entries.Count == 0) return 0;
            int applied = 0;
            foreach (var p in parts)
            {
                if (p == null) continue;
                foreach (var e in data.entries)
                {
                    if (e.part != p.Id) continue;
                    int i = p.Anchors.FindIndex(a => a.Id == e.anchor);
                    var anchor = new PartAnchor(e.anchor, e.position, e.euler) { Radius = e.radius };
                    if (i >= 0) p.Anchors[i] = anchor; else p.Anchors.Add(anchor);
                    applied++;
                }
            }
            return applied;
        }
    }
}
