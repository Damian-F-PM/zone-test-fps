using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Tworzy (lub wczytuje istniejące) materiały greybox w Assets/Strefa/Generated/Materials.</summary>
    public static class MaterialLibrary
    {
        public const string Folder = "Assets/Strefa/Generated/Materials";

        public static Material GetOrCreate(string name, Color color)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Folder);
                material = new Material(FindShader());
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader == null || material.shader.name == "Hidden/InternalErrorShader")
            {
                material.shader = FindShader();
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>URP Lit, a gdy URP nie jest dostępny, shader zastępczy (żeby nic nie było różowe).</summary>
        private static Shader FindShader()
        {
            return Shader.Find("Universal Render Pipeline/Lit")
                   ?? Shader.Find("Standard")
                   ?? Shader.Find("Unlit/Color");
        }
    }
}
