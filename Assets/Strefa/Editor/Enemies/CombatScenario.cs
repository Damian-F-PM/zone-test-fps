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
    /// (<see cref="CombatSimulation"/>), kilka przebiegów z różnymi ziarnami. Wynik w <c>Logs/Scenariusze/</c> w katalogu projektu (nie w <c>Temp</c>, który Unity kasuje po wyjściu z trybu batch; <c>Logs/</c> jest w .gitignore):
    /// <c>starcie_&lt;czas&gt;.json</c> (podsumowanie przebiegów), <c>..._przebieg.csv</c> (oś czasu pierwszego przebiegu co 1 s)
    /// i <c>..._okrzyki.csv</c>. Etap 5: do tego zasadzka (<see cref="CombatSimulation.Ambush"/>: bandyci i wojsko na tej samej trasie,
    /// „gracz” zabija dwóch szybko) w <c>zasadzka_&lt;czas&gt;.json</c>; w logu odwroty, ucieczki, poddania, ratunki i czas złamania. Tryb batch:
    /// <c>Unity.exe -batchmode -quit -projectPath C:\claude\test_fps -executeMethod Strefa.Editor.Enemies.CombatScenario.Run -czas 180 -przebiegi 5 -logFile log.txt</c>.
    /// </summary>
    public static class CombatScenario
    {
        public const string Folder = "Logs/Scenariusze";

        /// <summary>Pełna ścieżka folderu wyników: względem katalogu projektu (rodzic <c>Assets</c>), nie bieżącego katalogu procesu.</summary>
        public static string FolderPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));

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

            string folder = FolderPath;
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

            var ambush = new List<CombatMetrics>();
            for (int r = 0; r < runs; r++)
            {
                ambush.Add(CombatSimulation.Ambush(firstSeed + r, SquadDoctrineBuilder.BuildBandits()).Run(Mathf.Min(seconds, 120f)));
                ambush.Add(CombatSimulation.Ambush(firstSeed + r, SquadDoctrineBuilder.BuildArmy()).Run(Mathf.Min(seconds, 120f)));
            }
            File.WriteAllText(Path.Combine(folder, $"zasadzka_{stamp}.json"), CombatSimulation.ToJson(ambush), Encoding.UTF8);

            foreach (var m in ambush)
            {
                var s = m.Sides[0];
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[Zasadzka] ziarno {0}, {1}: straty {2}/{3}, odwrót {4} (od {5:0.0} s), ucieczki {6}, poddania {7}, złamanie {8:0.0} s, ratunki {9}/{10}",
                    m.Seed, s.Name, s.Losses, s.Start, s.Retreats, s.FirstRetreatTime, s.Flights, s.Surrenders, s.FirstBreakTime, s.Rescues, s.RescuesStarted));
            }

            foreach (var m in results)
            {
                var sb = new StringBuilder();
                sb.Append(string.Format(CultureInfo.InvariantCulture, "[Scenariusz] ziarno {0}: {1:0.0} s, pierwszy kontakt {2:0.0} s, wygrywa: {3}", m.Seed, m.Duration, m.FirstContact, m.Winner));
                foreach (var s in m.Sides)
                    sb.Append(string.Format(CultureInfo.InvariantCulture, " | {0}: straty {1}/{2} (ranni {3}), strzelających max {4} (śr. {5:0.0}), oskrzydlenia {6}, dowódca padł {7:0.0} s, odwrót {8}, ucieczki {9}, poddania {10}, złamanie {11:0.0} s, ratunki {12}/{13}",
                        s.Name, s.Losses, s.Start, s.Downed, s.MaxShooters, s.MeanShooters, s.Flanks, s.CommanderDeathTime, s.Retreats, s.Flights, s.Surrenders, s.FirstBreakTime, s.Rescues, s.RescuesStarted));
                Debug.Log(sb.ToString());
            }
            Debug.Log($"[Scenariusz] Zapisano wyniki w folderze: {folder} (podsumowanie: {json})");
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
