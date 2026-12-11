using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Odcisk wejść generatora sceny testowej: kod (Runtime, Editor) i modele (Art). Jeśli się nie zmienił
    /// od ostatniej przebudowy, scena i wygenerowane zasoby zostają jak są. Unity przy każdym zapisie nowej
    /// sceny losuje identyfikatory obiektów, więc bez tego każda przebudowa zmieniała tysiące linii w repo.
    /// </summary>
    public static class BuildFingerprint
    {
        /// <summary>Foldery pod Assets/Strefa, które są wejściem generatora.</summary>
        public static readonly string[] InputFolders = { "Runtime", "Editor", "Art" };

        private static readonly HashSet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".meta", ".asmdef", ".asset", ".mat", ".json", ".geojson", ".txt", ".md", ".shader", ".hlsl", ".uss", ".uxml", ".obj",
        };

        /// <summary>
        /// Odcisk z par (ścieżka względna, zawartość). Kolejność nie ma znaczenia, separatory ścieżek
        /// i końce linii w plikach tekstowych są ujednolicone (Windows i inne systemy dają ten sam wynik).
        /// </summary>
        public static string Compute(IEnumerable<KeyValuePair<string, byte[]>> files)
        {
            using var sha = SHA256.Create();
            var ordered = files
                .Select(f => new KeyValuePair<string, byte[]>(f.Key.Replace('\\', '/'), f.Value))
                .OrderBy(f => f.Key, StringComparer.Ordinal);
            foreach (var f in ordered)
            {
                byte[] name = Encoding.UTF8.GetBytes(f.Key + "\n");
                sha.TransformBlock(name, 0, name.Length, null, 0);
                byte[] data = TextExtensions.Contains(Path.GetExtension(f.Key)) ? StripCarriageReturns(f.Value) : f.Value;
                sha.TransformBlock(data, 0, data.Length, null, 0);
                byte[] sep = { 0 };
                sha.TransformBlock(sep, 0, 1, null, 0);
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Odcisk z dysku: pliki z <see cref="InputFolders"/> pod <paramref name="strefaRoot"/>.</summary>
        public static string ComputeFromDisk(string strefaRoot)
        {
            var files = new List<KeyValuePair<string, byte[]>>();
            foreach (var folder in InputFolders)
            {
                string dir = Path.Combine(strefaRoot, folder);
                if (!Directory.Exists(dir)) continue;
                foreach (var path in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string rel = folder + "/" + path.Substring(dir.Length).TrimStart('\\', '/');
                    if (IsExcluded(rel)) continue;
                    files.Add(new KeyValuePair<string, byte[]>(rel, File.ReadAllBytes(path)));
                }
            }
            return Compute(files);
        }

        /// <summary>Mapy terenu (Art/Maps) budują osobną scenę „Teren” z menu, nie sceny testowe.</summary>
        public static bool IsExcluded(string relativePath) =>
            relativePath.Replace('\\', '/').StartsWith("Art/Maps", StringComparison.OrdinalIgnoreCase);

        private static byte[] StripCarriageReturns(byte[] data)
        {
            if (Array.IndexOf(data, (byte)'\r') < 0) return data;
            var result = new List<byte>(data.Length);
            foreach (byte b in data) if (b != (byte)'\r') result.Add(b);
            return result.ToArray();
        }
    }
}
