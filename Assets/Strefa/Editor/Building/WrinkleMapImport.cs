using UnityEditor;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Normal mapy ubrań z generatora (sekcja <c>normalne</c> opisu) obok FBX w Assets/Strefa/Art/Characters/Wearables:
    /// <c>&lt;nazwa&gt;_Normal.png</c> i <c>&lt;nazwa&gt;_Zmarszczki_&lt;id&gt;.png</c> to normal mapy (typ NormalMap, zielony +Y),
    /// <c>&lt;nazwa&gt;_Zmarszczki_maska.png</c> to dane (strefy w kanałach RGBA): liniowa, bez kompresji.
    /// Wzór tkaniny <c>&lt;nazwa&gt;_Fabric.png</c> zostaje zwykłą teksturą sRGB.
    /// </summary>
    public sealed class WrinkleMapImport : AssetPostprocessor
    {
        public const string Folder = CharacterModelImport.Folder + "Wearables/";
        public const string MaskSuffix = "_Zmarszczki_maska.png";

        public static bool IsWrinkleMask(string path) => path.StartsWith(Folder) && path.EndsWith(MaskSuffix);

        public static bool IsClothNormalMap(string path) =>
            path.StartsWith(Folder) && path.EndsWith(".png") && !path.EndsWith(MaskSuffix)
            && (path.EndsWith("_Normal.png") || path.Contains("_Zmarszczki_"));

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (IsClothNormalMap(assetPath))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.convertToNormalmap = false; // już normal mapa (MikkTSpace, zielony +Y jak w Unity)
                importer.mipmapEnabled = true;
                importer.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                importer.filterMode = UnityEngine.FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                return;
            }
            if (IsWrinkleMask(assetPath))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                importer.filterMode = UnityEngine.FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
            }
        }
    }
}
