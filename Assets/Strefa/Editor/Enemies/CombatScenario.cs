using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Scenariusz walki bez gracza: wojsko przeciw bandytom na polu starcia (<see cref="SkirmishLayout"/>), symulowane bez Play Mode
    /// (<see cref="CombatSimulation"/>), kilka przebiegów z różnymi ziarnami. Wynik w <c>Temp/Scenariusze/</c> (względem projektu):
    /// <c>starcie_&lt;czas&gt;.json</c> (podsumowanie przebiegów), <c>..._przebieg.csv</c> (oś czasu pierwszego przebiegu co 1 s)
    /// i <c>..._okrzyki.csv</c>. Tryb batch:
    /// <c>Unity.exe -batchmode -quit -projectPath C:\claude\test_fps -executeMethod Strefa.Editor.Enemies.CombatScenario.Run -czas 180 -przebiegi 5 -logFile log.txt</c>.
    /// </summary>
    public static class CombatScenario
    {
        public const string Folder = "Temp/Scenariusze";

        [MenuItem("Strefa/Scenariusz walki", priority = 30)]
        public static void RunFromMenu()
        {
            string path = RunAndWrite(180f, 5, 1);
            EditorUtility.RevealInFinder(path);
        }

        /// <summary>Wejście z linii poleceń (-executeMethod): -czas (s), -przebiegi, -ziarno.</summary>
        public static void Run()
        {
            float seconds = ArgFloat("-czas", 180f);
            int runs = Mathf.Max(1, (int)ArgFloat("-przebiegi", 5f));
            int seed = (int)ArgFloat("-ziarno", 1f);
            RunAndWrite(seconds, runs, seed);
        }

        /// <summary>Przebiegi i zapis; zwraca ścieżkę pliku JSON.</summary>
        public static string RunAndWrite(float seconds, int runs, int firstSeed)
        {
            var results = new List<CombatMetrics>();
            for (int r = 0; r < runs; r++) results.Add(CombatSimulation.Skirmish(firstSeed + r).Run(seconds));

            string folder = Path.GetFullPath(Folder);
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string json = Path.Combine(folder, $"starcie_{stamp}.json");
            File.WriteAllText(json, CombatSimulation.ToJson(results), Encoding.UTF8);

            var timeline = new StringBuilder();
            timeline.AppendLine(CombatSimulation.TimelineHeader);
            foreach (var line in results[0].Timeline) timeline.AppendLine(line);
            File.WriteAllText(Path.Combine(folder, $"starcie_{stamp}_przebieg.csv"), timeline.ToString(), Encoding.UTF8);

            var barks = new StringBuilder();
            barks.AppendLine("czas;oddzial;czlonek;tekst");
            foreach (var line in results[0].BarkLog) barks.AppendLine(line);
            File.WriteAllText(Path.Combine(folder, $"starcie_{stamp}_okrzyki.csv"), barks.ToString(), Encoding.UTF8);

            foreach (var m in results)
            {
                var sb = new StringBuilder();
                sb.Append(string.Format(CultureInfo.InvariantCulture, "[Scenariusz] ziarno {0}: {1:0.0} s, pierwszy kontakt {2:0.0} s, wygrywa: {3}", m.Seed, m.Duration, m.FirstContact, m.Winner));
                foreach (var s in m.Sides)
                    sb.Append(string.Format(CultureInfo.InvariantCulture, " | {0}: straty {1}/{2}, strzelających max {3} (śr. {4:0.0}), oskrzydlenia {5}, dowódca padł {6:0.0} s",
                        s.Name, s.Losses, s.Start, s.MaxShooters, s.MeanShooters, s.Flanks, s.CommanderDeathTime));
                Debug.Log(sb.ToString());
            }
            Debug.Log($"[Scenariusz] Zapisano: {json}");
            return json;
        }

        private static float ArgFloat(string name, float fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return v;
            return fallback;
        }
    }
}
