using System.Collections.Generic;
using System.IO;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Hideout
{
    /// <summary>
    /// Instrukcje rozbierania i czyszczenia jako assety w <see cref="Folder"/> (istniejące są aktualizowane, GUID zostaje).
    /// <see cref="Build"/> tworzy je tylko w pamięci (testy).
    /// </summary>
    public static class FieldStripCatalogBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/FieldStrip";

        public static List<FieldStripProcedure> Generate()
        {
            Directory.CreateDirectory(Folder);
            var result = new List<FieldStripProcedure>();
            foreach (var built in Build())
            {
                string path = $"{Folder}/{built.Id}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<FieldStripProcedure>(path);
                if (asset == null)
                {
                    AssetDatabase.CreateAsset(built, path);
                    asset = built;
                }
                else
                {
                    EditorUtility.CopySerialized(built, asset);
                    Object.DestroyImmediate(built);
                }
                EditorUtility.SetDirty(asset);
                result.Add(asset);
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        public static List<FieldStripProcedure> Build() => new List<FieldStripProcedure> { Ar15() };

        /// <summary>
        /// Rodzina AR-15 wg TM 9-1005-319-10 (M16A2 / M4A1): łoże, rozdzielenie komór, suwadło i rączka, iglica, kołek sterujący,
        /// zamek, wyciąg, bufor ze sprężyną. Łoże i rurka gazowa nie blokują reszty.
        /// </summary>
        private static FieldStripProcedure Ar15()
        {
            var p = ScriptableObject.CreateInstance<FieldStripProcedure>();
            p.Id = "strip_ar15";
            p.name = p.Id;
            p.DisplayName = "Rodzina AR-15 (M4A1, M16)";
            p.RootParts = new List<string> { "ar_lower" };

            Part(p, "lower", "Komora spustowa", 0.40f, 0.44f, 0.40f, 0.12f, "", 1);
            Part(p, "stock", "Kolba", 0.10f, 0.36f, 0.30f, 0.14f, "lower", 1);
            Part(p, "grip", "Chwyt", 0.44f, 0.56f, 0.09f, 0.18f, "lower", 1);
            Part(p, "mag", "Magazynek", 0.66f, 0.56f, 0.11f, 0.24f, "lower", 2);
            Part(p, "pin_rear", "Tylny kołek", 0.47f, 0.445f, 0.035f, 0.035f, "lower", 5);
            Part(p, "pin_front", "Przedni kołek", 0.75f, 0.445f, 0.035f, 0.035f, "lower", 5);
            Part(p, "upper", "Komora zamkowa", 0.40f, 0.32f, 0.40f, 0.12f, "", 2);
            Part(p, "barrel", "Lufa", 0.80f, 0.37f, 0.70f, 0.04f, "upper", 2);
            Part(p, "gas_tube", "Rurka gazowa", 0.80f, 0.335f, 0.35f, 0.025f, "upper", 2, "handguard");
            Part(p, "handguard", "Łoże", 0.80f, 0.33f, 0.40f, 0.12f, "upper", 4);
            Part(p, "charge", "Rączka przeładowania", 0.36f, 0.312f, 0.16f, 0.03f, "upper", 5);
            Part(p, "carrier", "Suwadło", 0.45f, 0.345f, 0.30f, 0.07f, "upper", 3, "split");
            Part(p, "cotter", "Zawleczka iglicy", 0.55f, 0.36f, 0.035f, 0.035f, "carrier", 6, "carrier");
            Part(p, "firing_pin", "Iglica", 0.46f, 0.367f, 0.14f, 0.022f, "carrier", 4, "carrier");
            Part(p, "cam", "Kołek sterujący", 0.64f, 0.36f, 0.04f, 0.04f, "carrier", 6, "carrier");
            Part(p, "bolt", "Zamek", 0.71f, 0.36f, 0.11f, 0.045f, "carrier", 4, "carrier");
            Part(p, "extractor", "Wyciąg", 0.76f, 0.37f, 0.045f, 0.025f, "bolt", 7, "bolt");
            Part(p, "spring", "Bufor ze sprężyną", 0.14f, 0.40f, 0.25f, 0.045f, "stock", 3, "split");

            var left = Vector2.left; var right = Vector2.right; var up = Vector2.down; var down = Vector2.up; // y maty rośnie w dół
            Step(p, "mag", "Wyjmij magazynek", "mag", StripMotion.Slide, down, 0.18f).Put(0.85f, 0.56f);
            Step(p, "check", "Odciągnij rączkę i sprawdź komorę nabojową", "charge", StripMotion.Slide, left, 0.12f, "mag").CheckOnly = true;
            Step(p, "handguard", "Zdejmij łoże", "handguard", StripMotion.Slide, up, 0.12f, "check").Put(1.55f, 0.08f);
            Step(p, "pin_rear", "Wypchnij tylny kołek", "pin_rear", StripMotion.Push, right, 0.45f, "check");
            Step(p, "pin_front", "Wypchnij przedni kołek", "pin_front", StripMotion.Push, right, 0.45f, "pin_rear");
            Step(p, "split", "Rozdziel komory", "upper", StripMotion.Slide, up, 0.14f, "pin_front").Put(0.40f, 0.10f);
            Step(p, "carrier", "Wysuń suwadło z zamkiem", "carrier", StripMotion.Slide, left, 0.25f, "split").Put(1.00f, 0.40f);
            Step(p, "charge", "Wyjmij rączkę przeładowania", "charge", StripMotion.Slide, left, 0.12f, "carrier").Put(1.55f, 0.27f);
            Step(p, "cotter", "Wyciągnij zawleczkę iglicy", "cotter", StripMotion.Slide, down, 0.08f, "carrier").Put(1.00f, 0.58f);
            Step(p, "firing_pin", "Wysuń iglicę", "firing_pin", StripMotion.Slide, left, 0.14f, "cotter").Put(1.10f, 0.58f);
            Step(p, "cam", "Obróć kołek sterujący i wyjmij go", "cam", StripMotion.Turn, right, 90f, "firing_pin").Put(1.32f, 0.575f);
            Step(p, "bolt", "Wyjmij zamek z suwadła", "bolt", StripMotion.Slide, right, 0.10f, "cam").Put(1.44f, 0.41f);
            Step(p, "extractor", "Wypchnij kołek wyciągu i zdejmij wyciąg", "extractor", StripMotion.Push, right, 0.6f, "bolt").Put(1.66f, 0.42f);
            Step(p, "spring", "Wciśnij zapadkę i wypuść powoli bufor ze sprężyną", "spring", StripMotion.Spring, right, 0.28f, "split").Put(0.10f, 0.86f);

            const string barrel = "upper/barrel", bolt = "upper/bolt", upper = "upper";
            Job(p, "bore_brush", "Przewód lufy szczotką", "barrel", CleanTool.BoreBrush, 4, barrel, "carrier");
            Job(p, "chamber", "Komora nabojowa szczotką", "barrel", CleanTool.ChamberBrush, 3, barrel, "carrier");
            Job(p, "bore_patch", "Przewód lufy przecierakiem", "barrel", CleanTool.Patch, 3, barrel, "carrier", "bore_brush", "chamber");
            Job(p, "bore_oil", "Lufa i komora nabojowa: cienko olejem", "barrel", CleanTool.Oil, 1, barrel, "carrier", "bore_patch");
            Job(p, "gas_tube", "Rurka gazowa z wierzchu", "gas_tube", CleanTool.Rag, 2, upper, "handguard");
            Job(p, "upper", "Wnętrze komory zamkowej", "upper", CleanTool.Brush, 4, upper, "carrier");
            Job(p, "upper_oil", "Komora zamkowa: cienko olejem", "upper", CleanTool.Oil, 1, upper, "carrier", "upper");
            Job(p, "carrier", "Suwadło z nagaru", "carrier", CleanTool.Brush, 4, bolt, "carrier");
            Job(p, "bolt", "Czoło i rygle zamka", "bolt", CleanTool.Brush, 4, bolt, "bolt");
            Job(p, "extractor", "Pazur wyciągu", "extractor", CleanTool.Brush, 2, bolt, "extractor");
            Job(p, "carrier_oil", "Suwadło: olej", "carrier", CleanTool.Oil, 2, bolt, "carrier", "carrier");
            Job(p, "pin", "Iglica szmatką", "firing_pin", CleanTool.Rag, 3, "upper/bolt/firing_pin", "firing_pin");
            Job(p, "spring", "Sprężyna i bufor szmatką", "spring", CleanTool.Rag, 3, "buffer/spring", "spring");
            return p;
        }

        // ---------- Zapis danych ----------

        private static void Part(FieldStripProcedure p, string id, string name, float x, float y, float w, float h, string parent, int layer, string shownAfter = "") =>
            p.Parts.Add(new StripPart { Id = id, Name = name, Home = new Rect(x, y, w, h), Parent = parent, Layer = layer, ShownAfter = shownAfter });

        private static StripStep Step(FieldStripProcedure p, string id, string label, string part, StripMotion motion, Vector2 direction, float amount, params string[] after)
        {
            var s = new StripStep { Id = id, Label = label, PartId = part, Motion = motion, Direction = direction, Amount = amount, After = new List<string>(after) };
            p.Steps.Add(s);
            return s;
        }

        private static void Put(this StripStep step, float x, float y)
        {
            step.Moves = true;
            step.To = new Vector2(x, y);
        }

        private static void Job(FieldStripProcedure p, string id, string label, string part, CleanTool tool, int strokes, string path, string exposedBy, params string[] after) =>
            p.Jobs.Add(new CleanJob { Id = id, Label = label, PartId = part, Tool = tool, Strokes = strokes, Path = path, ExposedBy = exposedBy, After = new List<string>(after) });
    }
}
