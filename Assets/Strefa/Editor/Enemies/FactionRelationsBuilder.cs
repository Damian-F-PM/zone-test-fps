using System.IO;
using Strefa.Enemies;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Relacje frakcji jako asset <see cref="Path"/>: wojsko i bandyci wrogo, gracz wrogiem obu, para bez wpisu wroga.
    /// Istniejący jest nadpisywany (GUID zostaje). <see cref="Build"/> bez zapisu (testy, symulacja).
    /// </summary>
    public static class FactionRelationsBuilder
    {
        public const string Path = SoldierProfileBuilder.Folder + "/FactionRelations.asset";

        public static FactionRelations Generate()
        {
            Directory.CreateDirectory(SoldierProfileBuilder.Folder);
            var asset = AssetDatabase.LoadAssetAtPath<FactionRelations>(Path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<FactionRelations>();
                AssetDatabase.CreateAsset(asset, Path);
            }
            Fill(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        public static FactionRelations Build()
        {
            var r = ScriptableObject.CreateInstance<FactionRelations>();
            Fill(r);
            return r;
        }

        private static void Fill(FactionRelations r)
        {
            r.Default = FactionStance.Hostile;
            r.Relations.Clear();
            r.Relations.Add(new FactionRelation(FactionId.Army, FactionId.Bandits, FactionStance.Hostile));
            r.Relations.Add(new FactionRelation(FactionId.Player, FactionId.Army, FactionStance.Hostile));
            r.Relations.Add(new FactionRelation(FactionId.Player, FactionId.Bandits, FactionStance.Hostile));
        }
    }
}
