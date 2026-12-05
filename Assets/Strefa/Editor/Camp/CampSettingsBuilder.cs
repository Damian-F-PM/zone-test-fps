using System.Collections.Generic;
using System.IO;
using Strefa.World;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Camp
{
    /// <summary>
    /// Ustawienia obozu (noc, sen, czynności) jako asset w <see cref="Folder"/> (istniejący jest aktualizowany, GUID zostaje).
    /// <see cref="Build"/> bez zapisu tworzy ustawienia w pamięci (testy).
    /// </summary>
    public static class CampSettingsBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/Camp";

        public static CampSettings Generate()
        {
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/CampSettings.asset";
            var asset = AssetDatabase.LoadAssetAtPath<CampSettings>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CampSettings>();
                AssetDatabase.CreateAsset(asset, path);
            }
            Fill(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        public static CampSettings Build()
        {
            var s = ScriptableObject.CreateInstance<CampSettings>();
            Fill(s);
            return s;
        }

        private static void Fill(CampSettings s)
        {
            s.DuskHour = 22f;
            s.DawnHour = 5f;
            s.FullSleepHours = 6f;
            s.TreatedPainScale = 0.7f;
            s.Activities = new List<CampActivity>
            {
                new CampActivity("treat", "Oczyść i opatrz rany", CampSpotKind.Fire, CampActivityKind.TreatWounds, 1.5f),
                new CampActivity("tourniquet_off", "Zdejmij opaskę, opatrz ranę", CampSpotKind.Fire, CampActivityKind.RemoveTourniquet, 0.5f),
                new CampActivity("weapon", "Wyczyść broń", CampSpotKind.Fire, CampActivityKind.ServiceWeapon, 1.5f),
                new CampActivity("sleep", "Śpij do świtu", CampSpotKind.Tent, CampActivityKind.Sleep, 0f),
                new CampActivity("load", "Wczytaj ostatni nocleg (test)", CampSpotKind.Entrance, CampActivityKind.LoadSave, 0f),
            };
        }
    }
}
