using UnityEditor;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Mapy warstw z generatora ubrań obok FBX w Assets/Strefa/Art/Characters: <c>&lt;nazwa&gt;.wysokosc.png</c> (R/G = mm, A = gdzie
    /// leży rzecz) i <c>&lt;nazwa&gt;.maska.png</c> (maska ciała). To dane, nie obraz: Read/Write (gra czyta piksele przy przebraniu),
    /// liniowe (bez sRGB, poziom 1 = 1 mm), bez kompresji, mipmap i skalowania do potęgi dwójki, próbkowanie punktowe.
    /// </summary>
    public sealed class LayerMapImport : AssetPostprocessor
    {
        public static bool IsLayerMap(string path) =>
            path.StartsWith(CharacterModelImport.Folder) && (path.EndsWith(".wysokosc.png") || path.EndsWith(".maska.png"));

        private void OnPreprocessTexture()
        {
            if (!IsLayerMap(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = UnityEngine.FilterMode.Point;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.maxTextureSize = 2048;
        }
    }
}
