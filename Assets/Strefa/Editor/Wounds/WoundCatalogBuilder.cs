using System.Collections.Generic;
using System.IO;
using Strefa.Vitals;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Wounds
{
    /// <summary>
    /// Rodzaje ran do sceny testowej jako assety w <see cref="Folder"/> (istniejące są aktualizowane, GUID-y zostają).
    /// <see cref="Build"/> bez zapisu tworzy katalog w pamięci (testy).
    /// </summary>
    public static class WoundCatalogBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/Wounds";

        private static bool _save;

        [MenuItem("Strefa/Rany/Wygeneruj rodzaje ran", priority = 30)]
        public static void GenerateFromMenu() => Debug.Log($"[Strefa] Wygenerowano {Generate().Wounds.Count} rodzajów ran w {Folder}");

        public static WoundCatalog Generate()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            _save = true;
            try
            {
                var catalog = Build();
                EditorUtility.SetDirty(catalog);
                foreach (var w in catalog.Wounds) EditorUtility.SetDirty(w);
                AssetDatabase.SaveAssets();
                return catalog;
            }
            finally { _save = false; }
        }

        public static WoundCatalog Build()
        {
            var c = Make<WoundCatalog>("WoundCatalog");
            c.Wounds = new List<WoundDefinition>
            {
                Wound("scratch", "Draśnięcie", "Płytka rana, krwawi chwilę.", 0.01f, 60f, 0.15f, 0.05f, 30f, null),
                Wound("laceration", "Rana cięta", "Rozcięta skóra (szkło, drut). Krwawi kilka minut.", 0.025f, 240f, 0.4f, 0.3f, 60f, null,
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.85f), E(BodyRegion.Leg, WoundEffectKind.FootstepNoiseScale, 1.2f),
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.25f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 1.5f)),
                Wound("gunshot", "Rana postrzałowa", "Kula w ciele. Krwawi, dopóki ktoś jej nie opatrzy.", 0.04f, 0f, 0.7f, 0.5f, 90f, null,
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.5f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 2.5f), E(BodyRegion.Arm, WoundEffectKind.AdsSpeedScale, 0.7f),
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.6f), E(BodyRegion.Leg, WoundEffectKind.FootstepNoiseScale, 1.5f), E(BodyRegion.Leg, WoundEffectKind.KickPowerScale, 0.3f),
                    E(BodyRegion.Torso, WoundEffectKind.MoveSpeedScale, 0.85f), E(BodyRegion.Torso, WoundEffectKind.HeartRateOffset, 10f)),
                Wound("bruise", "Stłuczenie", "Siniak po upadku albo kuli zatrzymanej przez kamizelkę.", 0f, 0f, 0.4f, 0.2f, 120f, null,
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.9f), E(BodyRegion.Leg, WoundEffectKind.KickPowerScale, 0.7f),
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.1f)),
                Wound("sprain", "Skręcenie", "Skręcona kostka albo nadgarstek. Kulejesz albo ręka słabnie.", 0f, 0f, 0.6f, 0.5f, 120f, null,
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.65f), E(BodyRegion.Leg, WoundEffectKind.FootstepNoiseScale, 1.6f), E(BodyRegion.Leg, WoundEffectKind.KickPowerScale, 0.1f),
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.3f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 2f)),
                Wound("fracture", "Złamanie", "Złamana kość. Bez szyny ledwo się ruszasz.", 0f, 0f, 0.9f, 0.7f, 120f,
                    new List<BodyRegion> { BodyRegion.Arm, BodyRegion.Leg },
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.4f), E(BodyRegion.Leg, WoundEffectKind.FootstepNoiseScale, 2f), E(BodyRegion.Leg, WoundEffectKind.KickPowerScale, 0f),
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.8f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 4f), E(BodyRegion.Arm, WoundEffectKind.AdsSpeedScale, 0.5f)),
                Wound("burn_hands", "Oparzone dłonie", "Otarcia od liny. Pieką przy każdym chwycie.", 0f, 0f, 0.5f, 0.4f, 90f,
                    new List<BodyRegion> { BodyRegion.Arm },
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.15f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 1.5f)),
                Wound("artery", "Krwotok", "Przecięta duża tętnica. Bez opaski minuty życia.", 0.15f, 0f, 0.8f, 0.6f, 60f, null,
                    E(BodyRegion.Any, WoundEffectKind.HeartRateOffset, 15f)),
                // Nie rana, tylko założona opaska uciskowa (leczenie): zatrzymuje krwawienie kończyny, ale ją upośledza i boli.
                Wound("tourniquet", "Opaska uciskowa", "Ściśnięta kończyna: nie krwawi, ale drętwieje. Zdjęcie dopiero w obozie.", 0f, 0f, 0.35f, 1f, 60f,
                    new List<BodyRegion> { BodyRegion.Arm, BodyRegion.Leg },
                    E(BodyRegion.Leg, WoundEffectKind.MoveSpeedScale, 0.75f), E(BodyRegion.Leg, WoundEffectKind.FootstepNoiseScale, 1.3f), E(BodyRegion.Leg, WoundEffectKind.KickPowerScale, 0.4f),
                    E(BodyRegion.Arm, WoundEffectKind.Tremor, 0.6f), E(BodyRegion.Arm, WoundEffectKind.RopeGripDrainScale, 3f), E(BodyRegion.Arm, WoundEffectKind.AdsSpeedScale, 0.6f)),
            };
            foreach (var w in c.Wounds)
            {
                w.Splintable = w.Id == "fracture" || w.Id == "sprain";
                w.StopsBleedingOnPart = w.Id == "tourniquet";
                (w.HealHours, w.Severe) = HealingOf(w.Id);
                w.HealsOnlyDressed = w.Id == "laceration";
                w.Procedures = ProceduresOf(w.Id);
            }
            return c;
        }

        /// <summary>Zabiegi w obozie albo bazie, po kolei. Stłuczenie ich nie potrzebuje.</summary>
        private static List<ProcedureKind> ProceduresOf(string id) => id switch
        {
            "gunshot" => new List<ProcedureKind> { ProcedureKind.ExtractBullet, ProcedureKind.Disinfect, ProcedureKind.Stitch },
            "artery" or "laceration" => new List<ProcedureKind> { ProcedureKind.Disinfect, ProcedureKind.Stitch },
            "scratch" or "burn_hands" => new List<ProcedureKind> { ProcedureKind.Disinfect },
            "fracture" or "sprain" => new List<ProcedureKind> { ProcedureKind.SetBone },
            _ => new List<ProcedureKind>(),
        };

        /// <summary>Czas gojenia (godziny gry) i czy rana jest ciężka: lekkie goją się w drodze, ciężkie po leczeniu, w bazie.</summary>
        private static (float hours, bool severe) HealingOf(string id) => id switch
        {
            "scratch" => (4f, false),
            "bruise" => (10f, false),
            "burn_hands" => (12f, false),
            "laceration" => (16f, false),
            "sprain" => (48f, true),
            "gunshot" => (96f, true),
            "artery" => (96f, true),
            "fracture" => (168f, true),
            _ => (0f, false), // opaska: znika dopiero po zdjęciu
        };

        private static WoundEffect E(BodyRegion region, WoundEffectKind kind, float value) => new WoundEffect(region, kind, value);

        private static WoundDefinition Wound(string id, string name, string description, float bleedPerMinute, float clotSeconds,
            float pain, float painResidual, float painHalfLife, List<BodyRegion> allowed, params WoundEffect[] effects)
        {
            var w = Make<WoundDefinition>(id);
            w.Id = id;
            w.DisplayName = name;
            w.Description = description;
            w.BleedPerMinute = bleedPerMinute;
            w.ClotSeconds = clotSeconds;
            w.Pain = pain;
            w.PainResidual = painResidual;
            w.PainHalfLife = painHalfLife;
            w.AllowedRegions = allowed ?? new List<BodyRegion>();
            w.Effects = new List<WoundEffect>(effects);
            return w;
        }

        private static T Make<T>(string id) where T : ScriptableObject
        {
            if (!_save)
            {
                var mem = ScriptableObject.CreateInstance<T>();
                mem.name = id;
                return mem;
            }
            string path = $"{Folder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                asset.name = id;
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
