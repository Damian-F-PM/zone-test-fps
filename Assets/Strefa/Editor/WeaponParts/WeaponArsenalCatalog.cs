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
        public ArsenalGrips grips;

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

    /// <summary>Walce chwytów z <c>ArtSource/Tools/arsenal_grips.py</c> (opis pól tam).</summary>
    [Serializable]
    public sealed class ArsenalGrip
    {
        public float[] pos, axis, palm;
        /// <summary>Przód łoża (lewa dłoń, <see cref="WeaponAnchors.LeftGripFront"/>); brak = dłoń nie wysuwa się dalej po łożu.</summary>
        public float[] front;
        public float radius;
        public string kind;

        public bool Valid => pos != null && pos.Length >= 3 && axis != null && axis.Length >= 3 && palm != null && palm.Length >= 3 && radius > 0f;
    }

    [Serializable]
    public sealed class ArsenalGrips
    {
        public ArsenalGrip right, left;
        public float[] shoulder;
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

        /// <summary>Tryby ognia (kolejność przełącznika) i szybkostrzelność broni arsenału.</summary>
        public readonly struct FireSpec
        {
            public readonly float Rate;
            public readonly FireMode[] Modes;
            public FireSpec(float rate, params FireMode[] modes) { Rate = rate; Modes = modes; }
        }

        private const FireMode S = FireMode.Semi, A = FireMode.Auto;

        /// <summary>
        /// Szybkostrzelność (strz./min) i tryby. Broń powtarzalna, pompka, dźwignia: tempo przeładowania zamiast szybkostrzelności
        /// (na razie bez animacji przeładowania), dubeltówka: odstęp między lufami. Cywilne Saiga i Vepr tylko pojedynczy.
        /// </summary>
        public static readonly Dictionary<string, FireSpec> Fire = new Dictionary<string, FireSpec>
        {
            { "mts255", new FireSpec(150f, S) }, { "mp43", new FireSpec(300f, S) }, { "mp43_sawn", new FireSpec(300f, S) },
            { "mosin", new FireSpec(40f, S) }, { "marlin", new FireSpec(55f, S) },
            { "r870", new FireSpec(70f, S) }, { "m590", new FireSpec(70f, S) }, { "ks23", new FireSpec(50f, S) },
            { "m3", new FireSpec(300f, S) }, { "saiga12", new FireSpec(300f, S) }, { "vepr", new FireSpec(300f, S) },
            { "svds", new FireSpec(250f, S) },
            { "m1911", new FireSpec(450f, S) }, { "glock17", new FireSpec(450f, S) }, { "usp45", new FireSpec(450f, S) },
            { "tt33", new FireSpec(450f, S) }, { "pm", new FireSpec(450f, S) }, { "fiveseven", new FireSpec(450f, S) },
            { "ak74", new FireSpec(650f, S, A) }, { "aks74u", new FireSpec(700f, S, A) }, { "akm", new FireSpec(600f, S, A) },
            { "m14", new FireSpec(725f, S, A) }, { "aug", new FireSpec(680f, S, A) }, { "g36", new FireSpec(750f, S, A) },
            { "vss", new FireSpec(800f, S, A) }, { "asval", new FireSpec(900f, S, A) },
            { "p90", new FireSpec(900f, S, A) }, { "mp7", new FireSpec(950f, S, A) }, { "mp5", new FireSpec(800f, S, A) },
            { "mp5k", new FireSpec(900f, S, A) }, { "ppsh", new FireSpec(1000f, S, A) },
            { "rpd", new FireSpec(700f, A) }, { "m60", new FireSpec(600f, A) }, { "pkm", new FireSpec(650f, A) },
        };

        /// <summary>Tryby i szybkostrzelność broni; broni spoza tabeli: tylko pojedynczy, odstęp z definicji.</summary>
        public static FireSpec FireFor(string key) => key != null && Fire.TryGetValue(key, out var f) ? f : new FireSpec(0f, S);

        public static Mesh LoadMesh(string key, string id)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{ArtFolder}/{key}/{id}.obj"))
                if (o is Mesh m) return m;
            Debug.LogWarning($"[Strefa] Brak modelu {ArtFolder}/{key}/{id}.obj");
            return null;
        }

        /// <summary>Chwyt z danych (walec), a bez nich punkt z arsenal_parts.py z domyślną osią.</summary>
        private static PartAnchor GripAnchor(string id, ArsenalGrip g, Vector3 fallback, Vector3 axis, Vector3 palm, float radius) =>
            g != null && g.Valid ? PartAnchor.Grip(id, V(g.pos), V(g.axis), V(g.palm), g.radius) : PartAnchor.Grip(id, fallback, axis, palm, radius);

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
                root.Anchors.Add(GripAnchor(WeaponAnchors.RightGrip, w.grips?.right, V(a.rightGrip), new Vector3(0f, -1f, -0.3f), new Vector3(-1f, 0f, 0.35f), 0.016f));
                root.Anchors.Add(GripAnchor(WeaponAnchors.LeftGrip, w.grips?.left, V(a.leftGrip), Vector3.back, WeaponPartCatalogBuilder.HandguardPalm, 0.021f));
                if (w.grips?.left != null && Has(w.grips.left.front)) root.Anchors.Add(new PartAnchor(WeaponAnchors.LeftGripFront, V(w.grips.left.front)));
                if (w.grips != null && Has(w.grips.shoulder)) root.Anchors.Add(new PartAnchor(WeaponAnchors.Shoulder, V(w.grips.shoulder)));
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
                    if (p.kind == "handguard") HandguardRails(d, p);
                    root.Slots.Add(new PartSlotSpec(p.slot, p.label, connector));
                    set.Add(p.slot, d);
                }
                set.Ammo(w.caliber, w.caliberName, w.capacity, w.HasMagazine ? LoadMesh(w.key, w.magazine.mesh) : null);
                var fire = FireFor(w.key);
                set.Fire(fire.Rate, fire.Modes);
                c.Presets.Add(set);
            }
        }

        /// <summary>
        /// Szyny na łożu broni arsenału: odcinek na całej długości łoża (bez 5 mm na krańcach, najmniej 3 cm),
        /// powierzchnia z przekroju modelu łoża, jak w AR-15.
        /// </summary>
        private static void HandguardRails(PartDefinition handguard, ArsenalPart p)
        {
            if (!Has(p.min) || !Has(p.max)) return;
            float z0 = p.min[2], z1 = p.max[2];
            const float inset = 0.005f, minLength = 0.03f;
            if (z1 - z0 - 2f * inset >= minLength) { z0 += inset; z1 -= inset; }
            else if (z1 - z0 < minLength) { float mid = (z0 + z1) * 0.5f; z0 = mid - minLength * 0.5f; z1 = mid + minLength * 0.5f; }
            WeaponPartCatalogBuilder.HandguardRails(handguard, z0, z1);
            handguard.Description += " Na łożu można zamocować szyny (do trzech).";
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
