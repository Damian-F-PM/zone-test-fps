#if UNITY_EDITOR
using System.IO;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>Zapis osobnego strojenia broni jako kopii definicji (tylko w edytorze).</summary>
    public static class WeaponTuningStore
    {
        public const string Folder = "Assets/Strefa/Tuning/Weapons";

        public static WeaponDefinition CreateOverride(WeaponDefinition baseDef, string build)
        {
            if (baseDef == null || string.IsNullOrEmpty(build)) return null;
            var copy = Object.Instantiate(baseDef);
            copy.Builds.Clear();
            copy.HandlingOverrides.Clear();
            copy.name = $"Handling_{Safe(build)}";
            Directory.CreateDirectory(Folder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{copy.name}.asset");
            AssetDatabase.CreateAsset(copy, path);
            baseDef.HandlingOverrides.RemoveAll(o => o == null || o.Build == build);
            baseDef.HandlingOverrides.Add(new WeaponDefinition.HandlingOverride { Build = build, Handling = copy });
            EditorUtility.SetDirty(baseDef);
            AssetDatabase.SaveAssets();
            return copy;
        }

        public static void RemoveOverride(WeaponDefinition baseDef, string build)
        {
            if (baseDef == null) return;
            baseDef.HandlingOverrides.RemoveAll(o => o == null || o.Build == build);
            EditorUtility.SetDirty(baseDef);
            AssetDatabase.SaveAssets();
        }

        private static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }
    }
}
#endif
