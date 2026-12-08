using System;
using System.Collections.Generic;
using System.IO;
using Strefa.Devices;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.WeaponParts
{
    /// <summary>Dane arsenału z <c>ArtSource/Tools/arsenal_parts.py</c> (<see cref="WeaponArsenalCatalog.DataPath"/>).</summary>
    [Serializable]
    public sealed class ArsenalFile
    {
        public List<ArsenalWeapon> weapons = new List<ArsenalWeapon>();
    }

    [Serializable]
    public sealed class ArsenalWeapon
    {
        public string key, name, folder, kind;
        public float mass, length;
        public string caliber, caliberName;
        public int capacity;
        public List<ArsenalPart> parts = new List<ArsenalPart>();
        public ArsenalMagazine magazine;
        public ArsenalAnchors anchors;

        public bool HasMagazine => magazine != null && !string.IsNullOrEmpty(magazine.mesh);
    }

    [Serializable]
    public sealed class ArsenalPart
    {
        public string id, slot, kind, label;
        public float mass;
        public float[] min, max;
    }

    [Serializable]
    public sealed class ArsenalMagazine
    {
        public string mesh;
        public float[] anchor, min, max;
    }

    [Serializable]
    public sealed class ArsenalAnchors
    {
        public float[] butt, muzzle, eye, rightGrip, leftGrip, magazineGrip, magazineOut, boltCatch;
    }

    /// <summary>
    /// Bronie arsenału (rzuty z <c>C:\claude\rzuty\arsenal</c>, modele z Kreatora assetów FreeCAD): każda broń to szkielet
    /// (korzeń, z punktami: kolba, wylot, oko, chwyty, magazynek) i jego części, wszystkie w jednym układzie broni (bez przesunięć),
    /// każda w swoim slocie ze złączem tej broni (części nie przechodzą między broniami). Konfiguracja broni niesie kaliber,
    /// pojemność i siatkę magazynka. Pozostałe statystyki (ergonomia, odrzut, zacięcia) jeszcze nie są różnicowane.
    /// </summary>
    public static class WeaponArsenalCatalog
    {
        public const string ArtFolder = "Assets/Strefa/Art/Weapons/Arsenal";
        public const string DataPath = ArtFolder + "/arsenal.json";

        private static readonly Dictionary<string, string> KindTags = new Dictionary<string, string>
        {
            { "body", "WeaponPart.Frame" }, { "receiver", "WeaponPart.Upper" }, { "barrel", "WeaponPart.Barrel" },
            { "muzzle", "WeaponPart.Muzzle" }, { "silencer", "WeaponPart.Muzzle" }, { "handguard", "WeaponPart.Handguard" },
            { "stock", "WeaponPart.Stock" }, { "grip", "WeaponPart.Grip" }, { "foregrip", "WeaponPart.Foregrip" },
            { "rear_sight", "WeaponPart.Sight" }, { "front_sight", "WeaponPart.Sight" }, { "scope", "WeaponPart.Sight" },
            { "sight_mount", "WeaponPart.Mount" }, { "mount", "WeaponPart.Mount" }, { "gas_block", "WeaponPart.GasBlock" },
            { "charge", "WeaponPart.ChargingHandle" }, { "trigger", "WeaponPart.Trigger" }, { "hammer", "WeaponPart.Trigger" },
            { "catch", "WeaponPart.Trigger" }, { "bipod", "WeaponPart.Bipod" }, { "tactical", "WeaponPart.Mount" },
        };

        /// <summary>Tagi rodzajów części arsenału (do rejestru tagów).</summary>
        public static IEnumerable<string> PartTags()
        {
            var seen = new HashSet<string>();
            foreach (var t in KindTags.Values)
                if (seen.Add(t)) yield return t;
            yield return "WeaponPart.Other";
        }

        public static string Connector(string key, string slot) => $"Connector.{key}.{slot}";

        private static ArsenalFile _cached;
        private static DateTime _cachedTime;

        /// <summary>Dane arsenału (pusto, gdy brak pliku).</summary>
        public static ArsenalFile Load()
        {
            string full = Path.GetFullPath(DataPath);
            if (!File.Exists(full)) return new ArsenalFile();
            var time = File.GetLastWriteTimeUtc(full);
            if (_cached == null || time != _cachedTime)
            {
                _cached = JsonUtility.FromJson<ArsenalFile>(File.ReadAllText(full)) ?? new ArsenalFile();
                _cachedTime = time;
            }
            return _cached;
        }

        public static Mesh LoadMesh(string key, string id)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{ArtFolder}/{key}/{id}.obj"))
                if (o is Mesh m) return m;
            Debug.LogWarning($"[Strefa] Brak modelu {ArtFolder}/{key}/{id}.obj");
            return null;
        }

        private static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        private static bool Has(float[] a) => a != null && a.Length >= 3;

        /// <summary>
        /// Dokłada części i konfiguracje arsenału do katalogu. <paramref name="part"/> tworzy definicję części
        /// (id, nazwa, krótka nazwa, złącze, szerokość, wysokość, masa, tagi), <paramref name="preset"/> konfigurację.
        /// </summary>
        public static void AddTo(WeaponPartCatalog c,
            Func<string, string, string, string, int, int, float, string[], PartDefinition> part,
            Func<string, string, PartDefinition, DevicePreset> preset)
        {
            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
            foreach (var w in Load().weapons)
            {
                ArsenalPart bodyData = w.parts.Find(p => p.kind == "body");
                if (bodyData == null) { Debug.LogWarning($"[Strefa] Arsenał: {w.key} bez szkieletu"); continue; }
                foreach (var p in w.parts) c.Tags.Tags.Add(Connector(w.key, p.slot));

                var root = Make(c, w, bodyData, "", part);
                var a = w.anchors;
                root.Anchors.Add(new PartAnchor(WeaponAnchors.Butt, V(a.butt)));
                root.Anchors.Add(new PartAnchor(WeaponAnchors.Muzzle, V(a.muzzle)));
                root.Anchors.Add(new PartAnchor(WeaponAnchors.SightEye, V(a.eye)));
                root.Anchors.Add(new PartAnchor(WeaponAnchors.RightGrip, V(a.rightGrip), new Vector3(0f, 0f, -90f)));
                root.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGrip, V(a.leftGrip), new Vector3(0f, 0f, 180f)));
                if (w.HasMagazine)
                {
                    root.Anchors.Add(new PartAnchor(WeaponAnchors.Magazine, V(w.magazine.anchor)));
                    if (Has(a.magazineGrip)) root.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineGrip, V(a.magazineGrip), palmRightFingersDown.eulerAngles));
                    if (Has(a.magazineOut)) root.Anchors.Add(new PartAnchor(WeaponAnchors.MagazineOut, V(a.magazineOut), palmRightFingersDown.eulerAngles));
                }
                if (Has(a.boltCatch))
                    root.Anchors.Add(new PartAnchor(WeaponAnchors.BoltCatch, V(a.boltCatch), Quaternion.LookRotation(Vector3.up, Vector3.left).eulerAngles));

                var set = preset($"preset_{w.key}", w.name, root);
                foreach (var p in w.parts)
                {
                    if (p == bodyData) continue;
                    string connector = Connector(w.key, p.slot);
                    var d = Make(c, w, p, connector, part);
                    root.Slots.Add(new PartSlotSpec(p.slot, p.label, connector));
                    set.Add(p.slot, d);
                }
                set.Ammo(w.caliber, w.caliberName, w.capacity, w.HasMagazine ? LoadMesh(w.key, w.magazine.mesh) : null);
                c.Presets.Add(set);
            }
        }

        private static PartDefinition Make(WeaponPartCatalog c, ArsenalWeapon w, ArsenalPart p, string connector,
            Func<string, string, string, string, int, int, float, string[], PartDefinition> part)
        {
            float length = Has(p.min) && Has(p.max) ? p.max[2] - p.min[2] : 0.1f;
            float height = Has(p.min) && Has(p.max) ? p.max[1] - p.min[1] : 0.05f;
            string tag = KindTags.TryGetValue(p.kind, out var t) ? t : "WeaponPart.Other";
            var d = part(p.id, $"{p.label} ({w.name})", p.label, connector,
                Mathf.Clamp(Mathf.CeilToInt(length / 0.1f), 1, 10), Mathf.Clamp(Mathf.CeilToInt(height / 0.1f), 1, 3), Mathf.Max(0.01f, p.mass), new[] { tag });
            d.Description = $"{w.name}, kaliber {w.caliberName}. Pasuje tylko do tej broni.";
            var mesh = LoadMesh(w.key, p.id);
            if (mesh != null) d.Models.Add(new PartModel(mesh));
            return d;
        }
    }
}
