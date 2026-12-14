using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = Strefa.Editor.Building.TestSceneKit;
using L = Strefa.Editor.Building.TestGymLayout;

namespace Strefa.Editor.Building
{
    /// <summary>Buduje od zera scenę testową (greybox) z manekinem gracza i nakładką debugową.</summary>
    public static class TestGymBuilder
    {
        public const string ScenePath = "Assets/Strefa/Scenes/TestGym.unity";

        private static Material _wall, _floor, _accent, _target, _mannequin;

        /// <summary>Odcisk wejść ostatniej przebudowy (zob. <see cref="BuildFingerprint"/>).</summary>
        public const string FingerprintPath = "Assets/Strefa/Generated/TestGym.fingerprint.txt";

        [MenuItem("Strefa/Zbuduj scenę testową", priority = 1)]
        public static void BuildFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Strefa/Zbuduj scenę testową od nowa (wymuś)", priority = 2)]
        public static void BuildForcedFromMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildForced();
        }

        /// <summary>
        /// Buduje scenę tylko wtedy, gdy zmienił się kod albo modele od ostatniej przebudowy (albo sceny brak).
        /// Inaczej otwiera istniejącą scenę i niczego nie zapisuje, więc repo zostaje czyste.
        /// </summary>
        public static Scene Build()
        {
            string fingerprint = BuildFingerprint.ComputeFromDisk("Assets/Strefa");
            if (AllScenePaths.All(File.Exists) && File.Exists(FingerprintPath) && File.ReadAllText(FingerprintPath).Trim() == fingerprint)
            {
                Debug.Log("[Strefa] Sceny testowe aktualne (kod i modele bez zmian), nic nie przebudowano. Wymuszenie: Strefa → Zbuduj scenę testową od nowa.");
                return Application.isBatchMode ? default : EditorSceneManager.OpenScene(ScenePath);
            }
            return BuildForced();
        }

        /// <summary>
        /// Buduje od zera zawsze wszystkie sceny testowe (nowe identyfikatory w scenach i zasobach): TestGym (wszystko naraz),
        /// Strzelnicę (<see cref="WeaponRangeBuilder"/>), Tor przeszkód (<see cref="ObstacleCourseSceneBuilder"/>) i Przeciwników (<see cref="EnemySceneBuilder"/>).
        /// Wszystkie składają się z tych samych klocków (<see cref="TestSceneKit"/>), więc budują się razem i nie rozjeżdżają.
        /// </summary>
        public static Scene BuildForced()
        {
            BuildGym();
            WeaponRangeBuilder.Build();
            ObstacleCourseSceneBuilder.Build();
            EnemySceneBuilder.Build();
            // Odcisk liczony po budowie: import modeli w trakcie mógł poprawić ich ustawienia.
            File.WriteAllText(FingerprintPath, BuildFingerprint.ComputeFromDisk("Assets/Strefa") + "\n");
            AssetDatabase.ImportAsset(FingerprintPath);
            return EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>Wszystkie sceny testowe na dysku (brak którejkolwiek wymusza przebudowę).</summary>
        public static readonly string[] AllScenePaths = { ScenePath, WeaponRangeBuilder.ScenePath, ObstacleCourseSceneBuilder.ScenePath, EnemySceneBuilder.ScenePath };

        /// <summary>Sama scena TestGym: wszystkie pokoje testowe, zbrojownia, rusznikarz, strzelnica z panelem strojenia (F1, schowany).</summary>
        private static Scene BuildGym()
        {
            var scene = K.NewScene();
            UseKitMaterials();

            var level = new GameObject("Level").transform;
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, 30f), new Vector3(L.FloorSize, 0.2f, L.FloorSize), _floor);
            // Tor strzelecki wychodzi poza podłogę (tarcze do 50 m, kulochwyt), dokładka do końca toru.
            float rangeEnd = L.RangeTargetDistances.Max() + 6.5f, floorEnd = 30f + L.FloorSize / 2f;
            if (rangeEnd > floorEnd)
                GreyboxFactory.Box("Floor_RangeExtension", level, new Vector3(0f, -0.1f, (floorEnd + rangeEnd) / 2f), new Vector3(10.4f, 0.2f, rangeEnd - floorEnd), _floor);
            var rangeGroup = K.BuildRangeLane(Group(level, "Range", Vector3.zero), L.RangeTargetDistances, L.RangeGroupDistance);
            BuildCorridors(Group(level, "Corridors", L.CorridorsOrigin));
            BuildDoors(Group(level, "Doors", L.DoorsOrigin));
            BuildWindows(Group(level, "Windows", L.WindowsOrigin));
            BuildCorners(Group(level, "Corners", L.CornersOrigin));
            BuildStairsAndRamps(Group(level, "StairsAndRamps", L.StairsOrigin));
            BuildTunnel(Group(level, "LowCeilingTunnel", L.TunnelOrigin));
            var doors = BuildDoorRoom(Group(level, "DoorRoom", L.DoorRoomOrigin));
            BuildRopeRoom(Group(level, "RopeRoom", L.RopeRoomOrigin));
            BuildWoundRoom(Group(level, "WoundRoom", L.WoundRoomOrigin));
            K.BuildObstacleCourse(Group(level, "ObstacleCourse", L.ObstacleCourseOrigin), L.ObstacleCoursePad, new Vector3(-3f, 0.05f, -1f));
            // Skrzydła drzwi się obracają, więc nie mogą być statyczne.
            K.MarkStatic(level, doors);

            var player = CreatePlayer();
            K.AddTuningPanel(player, rangeGroup, startOpen: false);

            K.SaveScene(scene, ScenePath, first: true);
            Debug.Log($"[Strefa] Zbudowano scenę testową: {ScenePath}");
            return scene;
        }

        /// <summary>Materiały greyboxu z <see cref="TestSceneKit.NewScene"/> dla pokoi tej klasy (też dla <see cref="EnemySceneBuilder"/>).</summary>
        internal static void UseKitMaterials()
        {
            _wall = K.Wall;
            _floor = K.Floor;
            _accent = K.Accent;
            _target = K.Target;
            _mannequin = K.Mannequin;
        }

        private static Transform Group(Transform parent, string name, Vector3 position) => K.Group(parent, name, position);

        private static void CreateLabel(Transform parent, string text, Vector3 localPosition) => K.Label(parent, text, localPosition);

        private static void BuildCorridors(Transform g)
        {
            float x = 0f;
            foreach (float w in L.CorridorWidths)
            {
                var c = Group(g, $"Corridor_{w:0.0}m", new Vector3(x, 0f, 0f));
                float h = L.WallHeight, t = L.WallThickness, len = L.CorridorLength;
                GreyboxFactory.Box("Wall_L", c, new Vector3(t / 2f, h / 2f, len / 2f), new Vector3(t, h, len), _wall);
                GreyboxFactory.Box("Wall_R", c, new Vector3(t * 1.5f + w, h / 2f, len / 2f), new Vector3(t, h, len), _wall);
                GreyboxFactory.Box("FloorMark", c, new Vector3(t + w / 2f, 0.005f, -0.3f), new Vector3(w, 0.01f, 0.2f), _accent);
                x += w + 2f * t + L.CorridorSpacing;
            }
        }

        private static void BuildDoors(Transform g)
        {
            const float margin = 1.5f;
            var openings = new List<Opening>();
            float cursor = margin;
            foreach (float w in L.DoorWidths)
            {
                openings.Add(new Opening(cursor + w / 2f, w, 0f, L.DoorHeight));
                cursor += w + margin;
            }
            WallBuilder.Build("DoorWall", g, cursor, L.WallHeight, L.WallThickness, _wall, openings);
        }

        private static void BuildWindows(Transform g)
        {
            const float margin = 1.5f;
            var openings = new List<Opening>();
            float cursor = margin;
            foreach (float sill in L.WindowSillHeights)
            {
                openings.Add(new Opening(cursor + L.WindowSize / 2f, L.WindowSize, sill, sill + L.WindowSize));
                cursor += L.WindowSize + margin;
            }
            WallBuilder.Build("WindowWall", g, cursor, L.WallHeight, L.WallThickness, _wall, openings);
        }

        private static void BuildCorners(Transform g)
        {
            for (int i = 0; i < L.CornerAngles.Length; i++)
            {
                float angle = L.CornerAngles[i];
                var corner = Group(g, $"Corner_{angle:0}deg", new Vector3(i * 8f, 0f, 0f));
                WallBuilder.Build("Wall_A", corner, L.CornerWallLength, L.WallHeight, L.WallThickness, _wall);
                var b = Group(corner, "Wall_B_Pivot", Vector3.zero);
                b.localRotation = Quaternion.Euler(0f, -angle, 0f);
                WallBuilder.Build("Wall_B", b, L.CornerWallLength, L.WallHeight, L.WallThickness, _wall);
            }
        }

        private static void BuildStairsAndRamps(Transform g)
        {
            var stairs = Group(g, "Stairs", Vector3.zero);
            for (int i = 0; i < L.StairSteps; i++)
            {
                float h = (i + 1) * L.StairRise;
                GreyboxFactory.Box($"Step_{i}", stairs, new Vector3(L.StairWidth / 2f, h / 2f, i * L.StairRun + L.StairRun / 2f),
                    new Vector3(L.StairWidth, h, L.StairRun), _wall);
            }
            float top = L.StairSteps * L.StairRise;
            GreyboxFactory.Box("Landing", stairs, new Vector3(L.StairWidth / 2f, top / 2f, L.StairSteps * L.StairRun + 1f),
                new Vector3(L.StairWidth, top, 2f), _wall);

            for (int i = 0; i < L.RampAngles.Length; i++)
            {
                float a = L.RampAngles[i];
                float rad = a * Mathf.Deg2Rad;
                var ramp = Group(g, $"Ramp_{a:0}deg", new Vector3(4f + i * 4f, 0f, 0f));
                GreyboxFactory.Box("Surface", ramp,
                    new Vector3(L.RampWidth / 2f, Mathf.Sin(rad) * L.RampLength / 2f - 0.1f, Mathf.Cos(rad) * L.RampLength / 2f),
                    new Vector3(L.RampWidth, 0.2f, L.RampLength), _wall, Quaternion.Euler(-a, 0f, 0f));
            }
        }

        private static void BuildTunnel(Transform g)
        {
            float t = L.WallThickness, w = L.TunnelWidth, len = L.TunnelSegmentLength;
            for (int i = 0; i < L.TunnelCeilingHeights.Length; i++)
            {
                float h = L.TunnelCeilingHeights[i];
                var seg = Group(g, $"Segment_{h:0.0}m", new Vector3(0f, 0f, i * len));
                GreyboxFactory.Box("Wall_L", seg, new Vector3(t / 2f, L.WallHeight / 2f, len / 2f), new Vector3(t, L.WallHeight, len), _wall);
                GreyboxFactory.Box("Wall_R", seg, new Vector3(t * 1.5f + w, L.WallHeight / 2f, len / 2f), new Vector3(t, L.WallHeight, len), _wall);
                GreyboxFactory.Box("Ceiling", seg, new Vector3(t + w / 2f, h + 0.1f, len / 2f), new Vector3(w, 0.2f, len), _accent);
            }
        }

        /// <summary>Jedna komórka pokoju testowego drzwi: nazwa, parametry drzwi i opis decyzji.</summary>
        private readonly struct DoorCell
        {
            public readonly string Name;
            public readonly string Hint;
            public readonly Strefa.World.DoorSpec Spec;
            public DoorCell(string name, string hint, Strefa.World.DoorSpec spec) { Name = name; Hint = hint; Spec = spec; }
        }

        private static DoorCell[] DoorCells() => new[]
        {
            new DoorCell("Pakamera", "niezamknięte (F)", new Strefa.World.DoorSpec { StartsLocked = false }),
            new DoorCell("Schowek", "słaby zamek, cienkie drzwi", new Strefa.World.DoorSpec { PickSeconds = 4f, PrySeconds = 2.5f, KickStrength = 0.6f }),
            new DoorCell("Biuro", "dobry zamek, solidne drzwi", new Strefa.World.DoorSpec { PickSeconds = 12f, PrySeconds = 5f, KickStrength = 1.6f }),
            new DoorCell("Magazyn", "stalowe: tylko wytrych", new Strefa.World.DoorSpec { PickSeconds = 20f, CanPry = false, KickStrength = 100f }),
        };

        /// <summary>
        /// Pokój testowy drzwi z zadaniem: dostań się do magazynu. Każda komórka ma inne drzwi, więc wybór
        /// między wytrychem (cicho, wolno), łomem (głośno, ślad) i kopniakiem (natychmiast, bardzo głośno) ma znaczenie.
        /// Zwraca osie drzwi (nie mogą być statyczne).
        /// </summary>
        private static List<GameObject> BuildDoorRoom(Transform g)
        {
            var doorMat = MaterialLibrary.GetOrCreate("Greybox_Door", new Color(0.45f, 0.32f, 0.22f));
            var steelMat = MaterialLibrary.GetOrCreate("Greybox_DoorSteel", new Color(0.30f, 0.33f, 0.36f));
            float h = L.WallHeight, t = L.WallThickness, w = L.DoorCellWidth, d = L.DoorCellDepth, dw = L.DoorRoomDoorWidth;
            var cells = DoorCells();
            var doors = new List<GameObject>();
            CreateLabel(g, "ZADANIE: dostań się do magazynu. Wytrych i łom masz w kieszeniach spodni (cargo). K: kopniak.",
                new Vector3(cells.Length * w / 2f, 2.6f, -1.2f));
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = Group(g, $"Cell_{cells[i].Name}", new Vector3(i * w, 0f, 0f));
                WallBuilder.Build("Front", cell, w, h, t, _wall, new[] { new Opening(w / 2f, dw, 0f, L.DoorHeight) });
                GreyboxFactory.Box("Back", cell, new Vector3(w / 2f, h / 2f, d), new Vector3(w, h, t), _wall);
                GreyboxFactory.Box("Side_L", cell, new Vector3(0f, h / 2f, d / 2f), new Vector3(t, h, d), _wall);
                if (i == cells.Length - 1)
                    GreyboxFactory.Box("Side_R", cell, new Vector3(w, h / 2f, d / 2f), new Vector3(t, h, d), _wall);
                GreyboxFactory.Box("Ceiling", cell, new Vector3(w / 2f, h + 0.1f, d / 2f), new Vector3(w, 0.2f, d), _wall);
                GreyboxFactory.Box("Goal", cell, new Vector3(w / 2f, 0.4f, d - 0.6f), new Vector3(0.6f, 0.8f, 0.6f), _accent);
                CreateLabel(cell, $"{cells[i].Name}\n{cells[i].Hint}", new Vector3(w / 2f, L.DoorHeight + 0.35f, -0.15f));

                doors.Add(CreateDoor(cell, cells[i].Name, cells[i].Spec, w / 2f, dw, cells[i].Spec.KickStrength > 10f ? steelMat : doorMat));
            }
            return doors;
        }

        /// <summary>Skrzydło drzwi w otworze ściany (środek otworu w x = <paramref name="centerX"/>): oś na lewej krawędzi, otwiera się do środka (+Z).</summary>
        private static GameObject CreateDoor(Transform parent, string label, Strefa.World.DoorSpec spec, float centerX, float dw, Material leafMaterial)
        {
            var pivot = new GameObject($"Door_{label}");
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(centerX - dw / 2f, 0f, 0f);
            var leaf = GreyboxFactory.Box("Leaf", pivot.transform, new Vector3(dw / 2f, (L.DoorHeight - 0.01f) / 2f, 0f),
                new Vector3(dw - 0.02f, L.DoorHeight - 0.01f, 0.05f), leafMaterial);
            GreyboxFactory.VisualBox("Handle", leaf.transform.parent, new Vector3(dw - 0.1f, 1.0f, -0.05f), new Vector3(0.12f, 0.03f, 0.03f), Quaternion.identity, _accent);
            var door = pivot.AddComponent<Strefa.World.Door>();
            door.Label = label;
            door.Spec = spec;
            door.OpenAngle = -95f;
            var lockPoint = new GameObject("LockPoint").transform;
            lockPoint.SetParent(pivot.transform, false);
            lockPoint.localPosition = new Vector3(dw - 0.03f, 1.0f, -0.04f); // szczelina przy klamce, od strony korytarza
            door.LockPoint = lockPoint;
            return pivot;
        }

        /// <summary>
        /// Pokój testowy liny z zadaniem: zjedź z każdej wysokości i wróć po linie. Stanowiska 4 m (pewny kaloryfer),
        /// 8 m (niepewna rura) i 15 m (spróchniała belka przy krawędzi albo pewny hak daleko od niej, z którego lina 15 m
        /// jest za krótka). Na górę prowadzi pole przeniesienia przed blokiem.
        /// </summary>
        private static void BuildRopeRoom(Transform g)
        {
            var concrete = MaterialLibrary.GetOrCreate("Greybox_Concrete", new Color(0.52f, 0.52f, 0.50f));
            var ropeMat = MaterialLibrary.GetOrCreate("Greybox_Rope", new Color(0.80f, 0.62f, 0.25f));
            var rotten = MaterialLibrary.GetOrCreate("Greybox_RottenWood", new Color(0.35f, 0.27f, 0.18f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_Pad", new Color(0.25f, 0.55f, 0.85f));
            float w = L.RopeStationWidth;
            CreateLabel(g, "ZADANIE: zjedź z każdej wysokości i wróć po linie (LPM/PPM na przemian).\nLiny 15 m i 30 m są w plecaku, rękawice w kieszeni spodni. Niebieskie pole: na górę.",
                new Vector3(L.RopeHeights.Length * L.RopeStationSpacing / 2f, 3.2f, -5f));
            for (int i = 0; i < L.RopeHeights.Length; i++)
            {
                float h = L.RopeHeights[i];
                bool far = i == L.RopeHeights.Length - 1;
                float depth = far ? 7f : 4f;
                var st = Group(g, $"Station_{h:0}m", new Vector3(i * L.RopeStationSpacing, 0f, 0f));
                GreyboxFactory.Box("Block", st, new Vector3(w / 2f, h / 2f, depth / 2f), new Vector3(w, h, depth), concrete);
                CreateLabel(st, $"{h:0} m", new Vector3(w / 2f, Mathf.Min(h - 0.4f, 2.4f), -0.12f));

                switch (i)
                {
                    case 0:
                        Anchor(st, "Kaloryfer", Strefa.World.AnchorGrade.Solid, new Vector3(w / 2f, h + 0.4f, 1.0f), new Vector3(1.2f, 0.6f, 0.15f), _accent, w / 2f, h, ropeMat);
                        break;
                    case 1:
                        Anchor(st, "Rura", Strefa.World.AnchorGrade.Uncertain, new Vector3(w / 2f, h + 0.6f, 0.9f), new Vector3(0.12f, 1.2f, 0.12f), _accent, w / 2f, h, ropeMat);
                        break;
                    default:
                        Anchor(st, "Spróchniała belka", Strefa.World.AnchorGrade.Weak, new Vector3(3.8f, h + 0.2f, 0.8f), new Vector3(1.6f, 0.25f, 0.25f), rotten, 3.8f, h, ropeMat);
                        Anchor(st, "Hak w murze", Strefa.World.AnchorGrade.Solid, new Vector3(1.2f, h + 0.15f, depth - 1.5f), new Vector3(0.2f, 0.3f, 0.2f), _accent, 1.2f, h, ropeMat);
                        break;
                }

                var top = new GameObject("TopArrival").transform;
                top.SetParent(st, false);
                top.localPosition = new Vector3(w / 2f, h + 0.05f, depth / 2f + 0.5f);
                var bottom = new GameObject("BottomArrival").transform;
                bottom.SetParent(st, false);
                bottom.localPosition = new Vector3(w / 2f, 0.05f, -5f);
                Pad(st, "Pad_Up", new Vector3(w / 2f, 0.01f, -2.5f), top, padMat, $"na górę ({h:0} m)");
                Pad(st, "Pad_Down", new Vector3(w - 0.7f, h + 0.01f, depth - 0.7f), bottom, padMat, "na dół");
            }
        }

        /// <summary>
        /// Pokój testowy ran z zadaniem: dojdź do skrzynki. Krótka droga prowadzi przez szkło (normalnym krokiem tnie stopy
        /// i chrzęści, w kucaniu powoli przejdziesz cicho), długa obchodzi je dookoła. Obok rząd pól, które zadają konkretne rany.
        /// </summary>
        private static void BuildWoundRoom(Transform g)
        {
            var glassMat = MaterialLibrary.GetOrCreate("Greybox_Glass", new Color(0.55f, 0.80f, 0.85f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            var healMat = MaterialLibrary.GetOrCreate("Greybox_HealPad", new Color(0.25f, 0.70f, 0.35f));
            float len = L.GlassLength, w = L.GlassWidth, h = 2.2f, t = L.WallThickness;

            CreateLabel(g, "ZADANIE: dojdź do skrzynki. Szkło tnie stopy przy normalnym kroku i chrzęści (C: kucnij i idź powoli) albo obejdź dookoła.\nStan ran: F3. Czerwone pola zadają rany, zielone leczy.",
                new Vector3(len / 2f, 2.8f, -1.5f));
            // Korytarz ze szkłem wzdłuż +X, wejście od x = 0, skrzynka za nim.
            GreyboxFactory.Box("Glass_Wall_N", g, new Vector3(len / 2f, h / 2f, w / 2f + t / 2f), new Vector3(len, h, t), _wall);
            GreyboxFactory.Box("Glass_Wall_S", g, new Vector3(len / 2f, h / 2f, -w / 2f - t / 2f), new Vector3(len, h, t), _wall);
            GreyboxFactory.VisualBox("GlassShards", g, new Vector3(len / 2f, 0.01f, 0f), new Vector3(len, 0.02f, w), Quaternion.identity, glassMat);
            var zone = new GameObject("GlassHazard");
            zone.transform.SetParent(g, false);
            zone.transform.localPosition = new Vector3(len / 2f, 0f, 0f);
            zone.AddComponent<Strefa.World.GlassHazard>().Size = new Vector3(len, 2f, w);
            // Pokoik ze skrzynką za szkłem: wejście z korytarza albo od tyłu (+X), dookoła z zewnątrz.
            float rw = 3f, rd = 3f;
            GreyboxFactory.Box("Room_N", g, new Vector3(len + rd / 2f, h / 2f, rw / 2f), new Vector3(rd, h, t), _wall);
            GreyboxFactory.Box("Room_S", g, new Vector3(len + rd / 2f, h / 2f, -rw / 2f), new Vector3(rd, h, t), _wall);
            GreyboxFactory.Box("Room_WN", g, new Vector3(len, h / 2f, (w / 2f + rw / 2f) / 2f), new Vector3(t, h, rw / 2f - w / 2f), _wall);
            GreyboxFactory.Box("Room_WS", g, new Vector3(len, h / 2f, -(w / 2f + rw / 2f) / 2f), new Vector3(t, h, rw / 2f - w / 2f), _wall);
            GreyboxFactory.Box("Goal", g, new Vector3(len + rd / 2f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.6f), _accent);

            var pads = new (string id, Strefa.Vitals.BodyPart part, string label)[]
            {
                ("scratch", Strefa.Vitals.BodyPart.LeftArm, "Draśnięcie\n(lewa ręka)"),
                ("gunshot", Strefa.Vitals.BodyPart.LeftArm, "Postrzał\n(lewa ręka)"),
                ("gunshot", Strefa.Vitals.BodyPart.RightLeg, "Postrzał\n(prawa noga)"),
                ("sprain", Strefa.Vitals.BodyPart.LeftLeg, "Skręcona kostka\n(lewa noga)"),
                ("fracture", Strefa.Vitals.BodyPart.RightArm, "Złamanie\n(prawa ręka)"),
                ("artery", Strefa.Vitals.BodyPart.LeftLeg, "Krwotok\n(lewa noga)"),
                (null, Strefa.Vitals.BodyPart.Torso, "Wylecz\nwszystko"),
            };
            for (int i = 0; i < pads.Length; i++)
            {
                var center = new Vector3(i * 1.8f, 0.01f, -w / 2f - 6f);
                bool heal = pads[i].id == null;
                var pad = GreyboxFactory.VisualBox($"WoundPad_{i}", g, center, new Vector3(1f, 0.02f, 1f), Quaternion.identity, heal ? healMat : padMat);
                var p = pad.AddComponent<Strefa.Debugging.WoundTestPad>();
                p.WoundId = pads[i].id;
                p.Part = pads[i].part;
                p.HealAll = heal;
                CreateLabel(g, pads[i].label, center + new Vector3(0f, 0.8f, 0f));
            }
        }

        private static void Anchor(Transform st, string label, Strefa.World.AnchorGrade grade, Vector3 center, Vector3 size, Material material,
            float edgeX, float edgeY, Material ropeMat)
        {
            var go = GreyboxFactory.Box($"Anchor_{label}", st, center, size, material);
            var edge = new GameObject($"Edge_{label}").transform;
            edge.SetParent(st, false);
            edge.localPosition = new Vector3(edgeX, edgeY, 0f);
            edge.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var anchor = go.AddComponent<Strefa.World.RopeAnchor>();
            anchor.Label = label;
            anchor.Spec = Strefa.World.AnchorSpec.Of(grade);
            anchor.Edge = edge;
            anchor.RopeMaterial = ropeMat;
        }

        private static void Pad(Transform st, string name, Vector3 center, Transform target, Material material, string label) =>
            K.Pad(st, name, center, target, material, label);

        private static GameObject CreatePlayer()
        {
            var catalog = Strefa.Editor.Inventory.ItemCatalogBuilder.Generate();
            var player = K.CreatePlayer(GetOrCreateCarbineDefinition(), catalog);
            K.BuildArmory(catalog, ArmoryOrigin, K.ArmoryParts.All);
            GunsmithBuilder.Build(Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Generate());
            BuildDarkRoom();
            BuildHealRoom(catalog);
            BuildHitRoom(catalog, L.HitRoomOrigin);
            BuildCamp();
            BuildYard(catalog, L.YardOrigin);
            BuildSquare(catalog, L.SquareOrigin);
            BuildSkirmish(catalog, L.SkirmishOrigin);
            BuildWasteland(catalog, L.WastelandOrigin);
            return player;
        }

        /// <summary>
        /// Podwórko (przeciwnicy, etap manekina) z zadaniem: wejdź do szopy. Drzwi stalowe na klucz (wytrych zajmie minutę,
        /// łom i kopniak nic nie dadzą). Klucz ma jeden z trzech: bandyta bez pancerza, żołnierz z płytą i hełmem (klucz w ładownicy
        /// na plecach, przy ciele na plecach szuka się w niej 3× wolniej), tragarz z dużym plecakiem (dużo rzeczy, długie szukanie).
        /// Decyzja: kogo i jak zastrzelić (płyta zatrzymuje kulę, trzeba w głowę albo nogi) i kogo przeszukać najpierw.
        /// </summary>
        /// <param name="origin">Wejście pokoju (świat).</param>
        internal static void BuildYard(Strefa.Editor.Inventory.ItemCatalog catalog, Vector3 origin)
        {
            var root = new GameObject("Yard").transform;
            root.position = origin;
            var steelMat = MaterialLibrary.GetOrCreate("Greybox_DoorSteel", new Color(0.30f, 0.33f, 0.36f));
            var plank = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            float h = 2.6f, t = L.WallThickness, w = 3f, d = 3f, dw = L.DoorRoomDoorWidth;

            CreateLabel(root, "PODWÓRKO. ZADANIE: wejdź do szopy (drzwi stalowe na klucz; wytrych: około minuty). Klucz ma jeden z trzech.\n" +
                "Płyta w kamizelce zatrzymuje kulę (stłuczenie): celuj w głowę albo nogi. Martwego przeszukasz w kucaniu (C) klawiszem F;\n" +
                "kieszenie pod ciałem (na plecach) przeszukuje się 3× wolniej, plecak ląduje obok.", new Vector3(0f, 3.2f, -3f));

            // Szopa za manekinami: ściana frontowa z drzwiami od strony gracza (-Z).
            var shed = Group(root, "Shed", new Vector3(-w / 2f, 0f, 4f));
            WallBuilder.Build("Front", shed, w, h, t, plank, new[] { new Opening(w / 2f, dw, 0f, L.DoorHeight) });
            GreyboxFactory.Box("Back", shed, new Vector3(w / 2f, h / 2f, d), new Vector3(w, h, t), plank);
            GreyboxFactory.Box("Side_L", shed, new Vector3(0f, h / 2f, d / 2f), new Vector3(t, h, d), plank);
            GreyboxFactory.Box("Side_R", shed, new Vector3(w, h / 2f, d / 2f), new Vector3(t, h, d), plank);
            GreyboxFactory.Box("Roof", shed, new Vector3(w / 2f, h + 0.1f, d / 2f), new Vector3(w + t, 0.2f, d + t), plank);
            GreyboxFactory.Box("Goal", shed, new Vector3(w / 2f, 0.4f, d - 0.6f), new Vector3(0.6f, 0.8f, 0.6f), _accent);
            CreateDoor(shed, "Szopa", new Strefa.World.DoorSpec
            {
                KeyId = Strefa.Editor.Inventory.ItemCatalogBuilder.ShedKeyId, PickSeconds = 60f, CanPry = false, KickStrength = 100f,
            }, w / 2f, dw, steelMat);
            CreateLabel(shed, "Szopa\nna klucz", new Vector3(w / 2f, L.DoorHeight + 0.35f, -0.15f));

            var wounds = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var gear = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var enemies = new (string id, string name, string loadout)[]
            {
                ("Bandit", "Bandyta", "loadout_enemy_bandit"),
                ("Soldier", "Żołnierz", "loadout_enemy_soldier"),
                ("Packer", "Tragarz", "loadout_enemy_packer"),
            };
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                var body = EnemyBuilder.Build($"Enemy_{e.id}", e.name, catalog.EnemyLoadout(e.loadout), catalog, wounds, _mannequin, gear, GetOrCreateAvatar());
                body.transform.SetParent(root, false);
                body.transform.localPosition = new Vector3((i - 1) * L.YardEnemySpacing, 0f, 0f);
                body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // frontem do gracza (-Z)
                CreateLabel(root, e.name, new Vector3((i - 1) * L.YardEnemySpacing, 2.3f, 0f));
            }
        }

        /// <summary>
        /// Plac (żołnierz i dyrektor walki, etap 2) z zadaniem: zabierz rzeczy ze skrzynki za wartownikiem. Ogrodzenie 2 m, brama
        /// od -Z na wprost wartownika, boczne przejście z lewej (-X) za rzędem skrzyń. Wartownik stoi przy skrzynce, rozgląda się,
        /// widzi w stożku przed sobą (kucającego z bliższej odległości), słyszy kroki i strzały. Decyzja: skradać się (kucnięcie,
        /// wolno, za skrzyniami) czy wejść głośno (żołnierz w płycie i hełmie, chowa się za skrzyniami, strzela seriami).
        /// NavMesh i osłony wypiekane w obszarze placu.
        /// </summary>
        /// <param name="origin">Wejście pokoju (świat).</param>
        /// <param name="navPrefix">Przedrostek assetu NavMesha (osobny dla każdej sceny).</param>
        internal static void BuildSquare(Strefa.Editor.Inventory.ItemCatalog catalog, Vector3 origin, string navPrefix = "")
        {
            var root = new GameObject("Square").transform;
            root.position = origin;
            var plank = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var crate = MaterialLibrary.GetOrCreate("Greybox_Crate", new Color(0.36f, 0.40f, 0.26f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            float w = L.SquareWidth, d = L.SquareDepth, h = L.SquareFenceHeight, t = L.WallThickness, hw = w / 2f;
            float gate = 2.4f, sideZ = 3.5f, side = 1.4f;

            CreateLabel(root, "PLAC. ZADANIE: zabierz rzeczy ze skrzynki za wartownikiem (F przy skrzynce).\n" +
                "Skradaj się: kucnięcie (C), powoli, za skrzyniami; boczne przejście z lewej. Albo wejdź głośno.\n" +
                "Wartownik trzyma broń nisko, gdy jest spokojny, wysoko, gdy coś zauważył, i przed sobą, gdy walczy.", new Vector3(0f, 3.0f, -2.5f));

            // Ogrodzenie: brama od -Z, przejście z boku od -X.
            float southSide = (w - gate) / 2f;
            GreyboxFactory.Box("Fence_S_L", root, new Vector3(-hw + southSide / 2f, h / 2f, 0f), new Vector3(southSide, h, t), plank);
            GreyboxFactory.Box("Fence_S_R", root, new Vector3(hw - southSide / 2f, h / 2f, 0f), new Vector3(southSide, h, t), plank);
            GreyboxFactory.Box("Fence_N", root, new Vector3(0f, h / 2f, d), new Vector3(w + t, h, t), plank);
            GreyboxFactory.Box("Fence_E", root, new Vector3(hw, h / 2f, d / 2f), new Vector3(t, h, d), plank);
            float wA = sideZ - side / 2f, wB = sideZ + side / 2f;
            GreyboxFactory.Box("Fence_W1", root, new Vector3(-hw, h / 2f, wA / 2f), new Vector3(t, h, wA), plank);
            GreyboxFactory.Box("Fence_W2", root, new Vector3(-hw, h / 2f, (wB + d) / 2f), new Vector3(t, h, d - wB), plank);
            CreateLabel(root, "Brama", new Vector3(0f, h + 0.4f, -0.2f));
            CreateLabel(root, "Przejście", new Vector3(-hw - 0.2f, h + 0.4f, sideZ));

            // Skrzynie: niskie (1,1 m, kucający schowany) i wysokie stosy (2 m). Rząd z lewej prowadzi od przejścia do celu.
            var crates = new (Vector3 at, Vector3 size)[]
            {
                (new Vector3(-6f, 0f, 6f), new Vector3(1.2f, 1.1f, 1.2f)),
                (new Vector3(-6.3f, 0f, 9.5f), new Vector3(1.2f, 2.0f, 1.2f)),
                (new Vector3(-4.8f, 0f, 12.5f), new Vector3(2.0f, 1.1f, 1.0f)),
                (new Vector3(-2.6f, 0f, 15.6f), new Vector3(1.2f, 1.1f, 1.2f)),
                (new Vector3(1f, 0f, 5.5f), new Vector3(1.5f, 2.0f, 1.5f)),
                (new Vector3(4.5f, 0f, 8.5f), new Vector3(2.0f, 1.1f, 1.0f)),
                (new Vector3(-1.5f, 0f, 10f), new Vector3(1.2f, 1.1f, 1.2f)),
                (new Vector3(5.5f, 0f, 13f), new Vector3(1.2f, 2.0f, 1.2f)),
            };
            for (int i = 0; i < crates.Length; i++)
            {
                var c = crates[i];
                GreyboxFactory.Box($"Crate_{i}", root, c.at + Vector3.up * c.size.y / 2f, c.size, crate);
            }

            // Cel: skrzynka z łupem przy ogrodzeniu za wartownikiem.
            var loot = Station(root, "Skrzynka z łupem", ArmoryStationKind.Supplies, new Vector3(1.5f, 0.4f, d - 0.8f), new Vector3(1.0f, 0.8f, 0.6f), metal,
                "Skrzynka\nz łupem");
            foreach (var id in new[] { "documents", "map_local" })
            {
                var item = catalog.Get<ItemDefinition>(id);
                if (item != null) loot.Items.Add(item);
            }

            // NavMesh i osłony w obszarze placu (przed żołnierzem; on sam nie jest przeszkodą).
            var volumeCenter = new Vector3(0f, 1.5f, d / 2f);
            var volumeSize = new Vector3(w + 4f, 4f, d + 4f);
            NavigationBaker.Bake(root, volumeCenter, volumeSize, navPrefix + "Square");
            var cover = root.gameObject.AddComponent<Strefa.Enemies.CoverSet>();
            cover.Points = NavigationBaker.BakeCover(root.TransformPoint(volumeCenter), new Vector3(w, 4f, d));

            // Wartownik: żołnierz z płytą i hełmem, G36 (magazynki STANAG z zestawu), frontem do bramy.
            var wounds = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var gear = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var body = EnemyBuilder.Build("Enemy_Sentry", "Wartownik", catalog.EnemyLoadout("loadout_enemy_soldier"), catalog, wounds, _mannequin, gear, GetOrCreateAvatar());
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(1.5f, 0f, d - 3f);
            body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            EnemyBuilder.AddSoldier(body, Strefa.Editor.Enemies.SoldierProfileBuilder.Generate(), cover, "g36", metal);
        }

        /// <summary>
        /// Pole starcia (oddziały, etap 4) z zadaniem: dwa oddziały, wojsko (4, dowódca, klin, G36) i bandyci (4, herszt, luźna
        /// gromada, AKM od biodra), patrolują i trafiają na siebie za murkiem w środku. Decyzja: przeczekać i dobić resztę
        /// zwycięzców (łup z obu), czy najpierw zdjąć dowódcę wojska (chaos, potem słabsza koordynacja następcy) i ryzykować,
        /// że oba oddziały wezmą na cel gracza. Etap 5 (morale): dwie szybkie straty łamią bandytów (ucieczka, poddanie), wojsko
        /// wycofuje się w porządku; decyzja: gonić, puścić czy wziąć jeńca. Układ wspólny z symulacją scenariuszy (<see cref="Strefa.Editor.Enemies.SkirmishLayout"/>).
        /// NavMesh i osłony wypiekane w obszarze pola.
        /// </summary>
        /// <param name="origin">Wejście pokoju (świat).</param>
        /// <param name="navPrefix">Przedrostek assetu NavMesha (osobny dla każdej sceny).</param>
        internal static void BuildSkirmish(Strefa.Editor.Inventory.ItemCatalog catalog, Vector3 origin, string navPrefix = "")
        {
            var root = new GameObject("Skirmish").transform;
            root.position = origin;
            var plank = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var crate = MaterialLibrary.GetOrCreate("Greybox_Crate", new Color(0.36f, 0.40f, 0.26f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            var fireMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            float w = Strefa.Editor.Enemies.SkirmishLayout.Width, d = Strefa.Editor.Enemies.SkirmishLayout.Depth;

            CreateLabel(root, "POLE STARCIA. ZADANIE: dwa oddziały (wojsko z dowódcą i bandyci) patrolują i zaraz na siebie wpadną.\n" +
                "Przeczekaj i dobij zwycięzców albo najpierw zdejmij dowódcę wojska (bez niego chaos, potem słabszy następca).\n" +
                "Zabij szybko dwóch bandytów: reszta ucieka albo się poddaje. Wojsko cofa się skokami i ciąga rannych.\n" +
                "Gonić, puścić czy wziąć jeńca (F przy poddanym)? Okrzyki nad głowami, F3: plan, role i morale.", new Vector3(0f, 3.4f, -2.5f));

            foreach (var b in Strefa.Editor.Enemies.SkirmishLayout.Fence()) GreyboxFactory.Box(b.Name, root, b.Center, b.Size, plank);
            foreach (var b in Strefa.Editor.Enemies.SkirmishLayout.Cover())
                GreyboxFactory.Box(b.Name, root, b.Center, b.Size, b.Name.StartsWith("Wall") ? _wall : crate);
            GreyboxFactory.VisualBox("Campfire", root, Strefa.Editor.Enemies.SkirmishLayout.Campfire + Vector3.up * 0.15f, new Vector3(0.8f, 0.3f, 0.8f),
                Quaternion.identity, fireMat);
            CreateLabel(root, "Brama", new Vector3(0f, Strefa.Editor.Enemies.SkirmishLayout.FenceHeight + 0.4f, -0.2f));

            // NavMesh i osłony w obszarze pola (przed żołnierzami; oni sami nie są przeszkodami).
            var volumeCenter = new Vector3(0f, 1.5f, d / 2f);
            NavigationBaker.Bake(root, volumeCenter, new Vector3(w + 2f, 4f, d + 2f), navPrefix + "Skirmish");
            var cover = root.gameObject.AddComponent<Strefa.Enemies.CoverSet>();
            cover.Points = NavigationBaker.BakeCover(root.TransformPoint(volumeCenter), new Vector3(w, 4f, d));

            var wounds = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var gear = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var army = Strefa.Editor.Enemies.SquadDoctrineBuilder.GenerateArmy();
            var bandits = Strefa.Editor.Enemies.SquadDoctrineBuilder.GenerateBandits();
            BuildSquad(root, "Army", "Dowódca", "Żołnierz", army, catalog.EnemyLoadout("loadout_enemy_soldier"), "g36",
                Strefa.Editor.Enemies.SkirmishLayout.ArmySpawn, Strefa.Editor.Enemies.SkirmishLayout.ArmyYaw, Strefa.Editor.Enemies.SkirmishLayout.ArmyLeader,
                Strefa.Editor.Enemies.SkirmishLayout.ArmyRoute, cover, catalog, wounds, gear, metal);
            BuildSquad(root, "Bandits", "Herszt", "Bandyta", bandits, catalog.EnemyLoadout("loadout_enemy_bandit_gunman"), "akm",
                Strefa.Editor.Enemies.SkirmishLayout.BanditSpawn, Strefa.Editor.Enemies.SkirmishLayout.BanditYaw, Strefa.Editor.Enemies.SkirmishLayout.BanditLeader,
                Strefa.Editor.Enemies.SkirmishLayout.BanditRoute, cover, catalog, wounds, gear, metal);
        }

        /// <summary>
        /// Pustkowie (etap 6, oddziały poza bańką) z zadaniem: za placem i polem starcia (+Z) duży teren z grafem punktów i ruinami.
        /// Trzy oddziały (patrol wojska, dwie bandy) zaczynają poza bańką (dalej niż 80 m od startu gracza), krążą po grafie jako
        /// żetony i ścierają się ze sobą z tabeli. Gracz idzie na północ: oddziały wchodzą w bańkę ze stanem po starciach (mniej ludzi,
        /// ranni, mniej amunicji), a w miejscach starć leżą ciała z ekwipunkiem. Decyzja: znaleźć pobojowisko i przeszukać ciała,
        /// zanim nadejdzie zwycięzca, czy ominąć patrol. Dyrektor (<see cref="Strefa.Enemies.SquadDirector"/>) z relacjami frakcji.
        /// Układ wspólny ze scenariuszem bez gracza (<see cref="Strefa.Editor.Enemies.WastelandLayout"/>).
        /// </summary>
        /// <param name="origin">Wejście pokoju (świat).</param>
        /// <param name="navPrefix">Przedrostek assetu NavMesha (osobny dla każdej sceny).</param>
        internal static void BuildWasteland(Strefa.Editor.Inventory.ItemCatalog catalog, Vector3 origin, string navPrefix = "")
        {
            var root = new GameObject("Wasteland").transform;
            root.position = origin;
            var crate = MaterialLibrary.GetOrCreate("Greybox_Crate", new Color(0.36f, 0.40f, 0.26f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            float w = Strefa.Editor.Enemies.WastelandLayout.Width, d = Strefa.Editor.Enemies.WastelandLayout.Depth;
            float start = Strefa.Editor.Enemies.WastelandLayout.FloorStart;

            GreyboxFactory.Box("Floor", root, new Vector3(0f, -0.1f, start + d / 2f), new Vector3(w, 0.2f, d), _floor);
            CreateLabel(root, "PUSTKOWIE. ZADANIE: trzy oddziały (patrol wojska i dwie bandy) krążą tu poza bańką i ścierają się ze sobą.\n" +
                "Podchodzą do ciebie ze stanem po starciach (mniej ludzi, ranni, mniej amunicji); w miejscach starć leżą ciała z ekwipunkiem.\n" +
                "Znajdź pobojowisko i przeszukaj ciała, zanim wróci zwycięzca, albo omiń patrol. F3: „Poza bańką” (ostatnie starcie).",
                new Vector3(0f, 3.4f, 2f));
            foreach (var b in Strefa.Editor.Enemies.WastelandLayout.Ruins())
                GreyboxFactory.Box(b.Name, root, b.Center, b.Size, b.Name.EndsWith("Wall") ? _wall : crate);
            foreach (var n in Strefa.Editor.Enemies.WastelandLayout.Nodes)
                CreateLabel(root, n.name, n.at + Vector3.up * 3f);

            var volumeCenter = new Vector3(0f, 1.5f, start + d / 2f);
            NavigationBaker.Bake(root, volumeCenter, new Vector3(w, 4f, d), navPrefix + "Wasteland");
            var cover = root.gameObject.AddComponent<Strefa.Enemies.CoverSet>();
            cover.Points = NavigationBaker.BakeCover(root.TransformPoint(volumeCenter), new Vector3(w - 2f, 4f, d - 2f), 1f, 1.5f);

            var wounds = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            var gear = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var army = Strefa.Editor.Enemies.SquadDoctrineBuilder.GenerateArmy();
            var bandits = Strefa.Editor.Enemies.SquadDoctrineBuilder.GenerateBandits();
            var graph = Strefa.Editor.Enemies.WastelandLayout.Graph(root.TransformPoint);
            var managed = new List<Strefa.Enemies.ManagedSquad>();
            foreach (var def in Strefa.Editor.Enemies.WastelandLayout.Squads)
            {
                // Żołnierze stoją (nieaktywni) w punkcie startu żetonu; dyrektor rozstawi ich przy wejściu w bańkę.
                var nodes = Strefa.Editor.Enemies.WastelandLayout.Nodes;
                Vector3 at = nodes[def.Route[def.Start]].at;
                Vector3 next = nodes[def.Route[(def.Start + 1) % def.Route.Length]].at;
                Vector3 forward = (next - at).normalized;
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                var spawn = new Vector3[def.Members];
                for (int i = 0; i < spawn.Length; i++) spawn[i] = at + Strefa.Enemies.SquadToken.SpawnOffset(i, forward, right, 2.5f);
                var route = new Vector3[def.Route.Length];
                for (int i = 0; i < route.Length; i++) route[i] = nodes[def.Route[i]].at;
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                var squad = def.Army
                    ? BuildSquad(root, def.Id, "Dowódca", "Żołnierz", army, catalog.EnemyLoadout("loadout_enemy_soldier"), "g36", spawn, yaw, def.Leader,
                        route, cover, catalog, wounds, gear, metal)
                    : BuildSquad(root, def.Id, "Herszt", "Bandyta", bandits, catalog.EnemyLoadout("loadout_enemy_bandit_gunman"), "akm", spawn, yaw, def.Leader,
                        route, cover, catalog, wounds, gear, metal);
                foreach (var soldier in squad.Members) soldier.gameObject.SetActive(false);
                squad.enabled = false;
                managed.Add(new Strefa.Enemies.ManagedSquad
                {
                    Name = def.Name, Squad = squad, Route = new List<int>(def.Route), StartIndex = def.Start, Armor = def.Armor,
                });
            }
            var director = new GameObject("SquadDirector").AddComponent<Strefa.Enemies.SquadDirector>();
            director.transform.SetParent(root, false);
            director.Configure(Strefa.Editor.Enemies.FactionRelationsBuilder.Generate(), graph, managed, 1);
        }

        /// <summary>Oddział: żołnierze z manekina (<see cref="EnemyBuilder.AddSoldier"/>) z profilem doktryny, <see cref="Strefa.Enemies.EnemySquad"/> z trasą.</summary>
        internal static Strefa.Enemies.EnemySquad BuildSquad(Transform root, string id, string leaderName, string memberName, Strefa.Enemies.SquadDoctrine doctrine,
            LoadoutDefinition loadout, string weapon, Vector3[] spawn, float yaw, int leader, Vector3[] route, Strefa.Enemies.CoverSet cover,
            Strefa.Editor.Inventory.ItemCatalog catalog, Strefa.Vitals.WoundCatalog wounds, Material gear, Material weaponMaterial)
        {
            var group = new GameObject($"Squad_{id}").transform;
            group.SetParent(root, false);
            var soldiers = new List<Strefa.Enemies.EnemySoldier>();
            for (int i = 0; i < spawn.Length; i++)
            {
                string display = i == leader ? leaderName : $"{memberName} {i}";
                var body = EnemyBuilder.Build($"Enemy_{id}_{i}", display, loadout, catalog, wounds, _mannequin, gear, GetOrCreateAvatar());
                body.transform.SetParent(group, false);
                body.transform.localPosition = spawn[i];
                body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                soldiers.Add(EnemyBuilder.AddSoldier(body, doctrine.Profile, cover, weapon, weaponMaterial));
            }
            var worldRoute = new List<Vector3>();
            foreach (var p in route) worldRoute.Add(root.TransformPoint(p));
            var squad = group.gameObject.AddComponent<Strefa.Enemies.EnemySquad>();
            squad.Configure(doctrine, soldiers, leader, worldRoute, cover);
            return squad;
        }

        /// <summary>
        /// Obóz testowy z zadaniem: przetrwaj noc. Pole „Ranny przybysz” zadaje ranę postrzałową z opaską na nodze, ranę ciętą
        /// i brud w broni, i ustawia 22:00; „Późne przybycie” to samo o 01:00. Do świtu (05:00) zdecyduj: opatrzyć rany, zdjąć
        /// opaskę, wyczyścić broń, a resztę przespać (6 h to pełny odpoczynek). Sen zapisuje grę, śmierć wraca do noclegu.
        /// </summary>
        private static void BuildCamp() => BuildCamp(L.CampOrigin, testRoom: true);

        /// <param name="origin">Środek ogniska (świat).</param>
        /// <param name="testRoom">Z napisem zadania i polami ran (pokój testowy); bez nich sam obóz (scena wyprawy).</param>
        internal static Transform BuildCamp(Vector3 origin, bool testRoom)
        {
            var root = new GameObject("Camp").transform;
            root.position = origin;
            var tentMat = MaterialLibrary.GetOrCreate("Greybox_Tent", new Color(0.30f, 0.36f, 0.24f));
            var fireMat = MaterialLibrary.GetOrCreate("Greybox_Fire", new Color(0.95f, 0.45f, 0.12f));
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            var healMat = MaterialLibrary.GetOrCreate("Greybox_HealPad", new Color(0.25f, 0.70f, 0.35f));

            if (testRoom)
                CreateLabel(root, "ZADANIE: przetrwaj noc (zmrok 22:00, świt 05:00). Wejdź na czerwone pole, potem przy ognisku i namiocie F:\n" +
                    "opatrz rany, zdejmij opaskę, wyczyść broń, a resztę nocy prześpij (6 h = wypoczęty). Sen zapisuje grę, śmierć wraca do noclegu.",
                    new Vector3(0f, 3.0f, -4.5f));

            // Ognisko na środku, namiot za nim, wejście (dwa paliki) od strony gracza.
            var fire = GreyboxFactory.Box("Fire", root, new Vector3(0f, 0.15f, 0f), new Vector3(0.8f, 0.3f, 0.8f), fireMat);
            Spot(fire, Strefa.World.CampSpotKind.Fire, "Ognisko");
            // Niewidoczny wyższy kolider (1 m): na niskie ognisko z bliska patrzy się ponad 45° w dół, a to włącza tryb kieszeni.
            var fireReach = new GameObject("FireReach");
            fireReach.transform.SetParent(fire.transform, false);
            var reach = fireReach.AddComponent<BoxCollider>();
            reach.center = new Vector3(0f, 0.35f / 0.3f, 0f);
            reach.size = new Vector3(1f, 1f / 0.3f, 1f);
            var light = new GameObject("FireLight").AddComponent<Light>();
            light.transform.SetParent(fire.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.3f);
            light.range = 8f;
            light.intensity = 3f;
            GreyboxFactory.Box("Log_W", root, new Vector3(-1.4f, 0.2f, 0f), new Vector3(0.3f, 0.4f, 1.4f), wood);
            GreyboxFactory.Box("Log_E", root, new Vector3(1.4f, 0.2f, 0f), new Vector3(0.3f, 0.4f, 1.4f), wood);

            var tent = GreyboxFactory.Box("Tent", root, new Vector3(0f, 0.6f, 3.2f), new Vector3(2.2f, 1.2f, 2.4f), tentMat);
            Spot(tent, Strefa.World.CampSpotKind.Tent, "Namiot");
            CreateLabel(root, "Namiot", new Vector3(0f, 1.6f, 1.9f));

            var entrance = GreyboxFactory.Box("Entrance_Post_W", root, new Vector3(-1f, 0.7f, -3f), new Vector3(0.15f, 1.4f, 0.15f), wood);
            Spot(entrance, Strefa.World.CampSpotKind.Entrance, "Wejście do obozu");
            var post = GreyboxFactory.Box("Entrance_Post_E", root, new Vector3(1f, 0.7f, -3f), new Vector3(0.15f, 1.4f, 0.15f), wood);
            Spot(post, Strefa.World.CampSpotKind.Entrance, "Wejście do obozu");
            CreateLabel(root, "Wejście", new Vector3(0f, 1.6f, -3f));

            if (!testRoom) return root;
            var pads = new (string label, float hour, bool heal, Vector3 at)[]
            {
                ("Ranny przybysz\n(22:00)", 22f, false, new Vector3(-3f, 0.01f, -5.5f)),
                ("Późne przybycie\n(01:00)", 1f, false, new Vector3(0f, 0.01f, -5.5f)),
                ("Wylecz\nwszystko", -1f, true, new Vector3(3f, 0.01f, -5.5f)),
            };
            foreach (var p in pads)
            {
                var go = GreyboxFactory.VisualBox("CampPad", root, p.at, new Vector3(1.2f, 0.02f, 1.2f), Quaternion.identity, p.heal ? healMat : padMat);
                var pad = go.AddComponent<WoundTestPad>();
                pad.HealAll = p.heal;
                if (!p.heal)
                {
                    pad.ClearFirst = true;
                    pad.WoundId = "gunshot";
                    pad.Part = Strefa.Vitals.BodyPart.LeftLeg;
                    pad.More.Add(new WoundTestPad.Hit("tourniquet", Strefa.Vitals.BodyPart.LeftLeg));
                    pad.More.Add(new WoundTestPad.Hit("laceration", Strefa.Vitals.BodyPart.RightArm));
                    pad.SetHour = p.hour;
                    pad.DirtyWeapon = true;
                }
                CreateLabel(root, p.label, p.at + new Vector3(0f, 0.8f, 0f));
            }
            return root;
        }

        private static void Spot(GameObject go, Strefa.World.CampSpotKind kind, string label)
        {
            var spot = go.AddComponent<Strefa.World.CampSpot>();
            spot.Kind = kind;
            spot.Label = label;
        }

        /// <summary>
        /// Pokój testowy leczenia z zadaniem: zasadzka zadaje krwotok w lewej nodze, złamanie prawej i ranę ciętą ręki.
        /// Opatrz się materiałami z szafki i dojdź korytarzem do wyjścia. Opaska szybka, ale noga drętwieje; gaza wolna,
        /// ale noga zostaje sprawna; bandaż na krwotok przesiąka; szyna przyspiesza marsz; leki zagłuszają ból i oględziny.
        /// </summary>
        private static void BuildHealRoom(Strefa.Editor.Inventory.ItemCatalog catalog)
        {
            var root = new GameObject("HealRoom").transform;
            root.position = L.HealRoomOrigin;
            var padMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            var healMat = MaterialLibrary.GetOrCreate("Greybox_HealPad", new Color(0.25f, 0.70f, 0.35f));
            var white = MaterialLibrary.GetOrCreate("Greybox_MedCabinet", new Color(0.85f, 0.85f, 0.82f));
            float len = L.HealCorridorLength, w = 2f, h = 2.4f, t = L.WallThickness;

            CreateLabel(root, "ZADANIE: wejdź na czerwone pole (zasadzka: krwotok, złamanie, rana cięta), opatrz się i dojdź do wyjścia.\n" +
                "Szafka: bandaż, gaza, opaska, szyna, leki (F). Użycie: cyfrą z kieszeni. I (przytrzymaj): oględziny. Zielone pole leczy.",
                new Vector3(0f, 2.8f, -1.5f));
            var ambush = GreyboxFactory.VisualBox("AmbushPad", root, new Vector3(-2f, 0.01f, 0f), new Vector3(1.2f, 0.02f, 1.2f), Quaternion.identity, padMat);
            var pad = ambush.AddComponent<WoundTestPad>();
            pad.ClearFirst = true;
            pad.WoundId = "artery";
            pad.Part = Strefa.Vitals.BodyPart.LeftLeg;
            pad.More.Add(new WoundTestPad.Hit("fracture", Strefa.Vitals.BodyPart.RightLeg));
            pad.More.Add(new WoundTestPad.Hit("laceration", Strefa.Vitals.BodyPart.LeftArm));
            CreateLabel(root, "Zasadzka", new Vector3(-2f, 0.8f, 0f));
            var heal = GreyboxFactory.VisualBox("HealPad", root, new Vector3(-4f, 0.01f, 0f), new Vector3(1f, 0.02f, 1f), Quaternion.identity, healMat);
            var hp = heal.AddComponent<WoundTestPad>();
            hp.HealAll = true;
            CreateLabel(root, "Wylecz\nwszystko", new Vector3(-4f, 0.8f, 0f));

            var cabinet = Station(root, "Szafka medyczna", ArmoryStationKind.Supplies, new Vector3(1.5f, 1.0f, 0.5f), new Vector3(1.0f, 1.2f, 0.4f), white,
                "Szafka medyczna\nbandaż, gaza, opaska, szyna, leki");
            foreach (var id in new[] { "bandage", "gauze", "tourniquet", "splint", "painkillers" })
            {
                var d = catalog.Get<ItemDefinition>(id);
                if (d != null) cabinet.Items.Add(d);
            }

            // Korytarz do wyjścia wzdłuż +Z (marsz z raną nogi trwa).
            float z0 = 2f;
            GreyboxFactory.Box("Corridor_W", root, new Vector3(-w / 2f - t / 2f, h / 2f, z0 + len / 2f), new Vector3(t, h, len), _wall);
            GreyboxFactory.Box("Corridor_E", root, new Vector3(w / 2f + t / 2f, h / 2f, z0 + len / 2f), new Vector3(t, h, len), _wall);
            GreyboxFactory.Box("Exit", root, new Vector3(0f, 1.0f, z0 + len + 0.3f), new Vector3(w, 2.0f, 0.3f), _accent);
            CreateLabel(root, "WYJŚCIE", new Vector3(0f, 2.3f, z0 + len));
        }

        /// <summary>
        /// Pokój testowy trafień z zadaniem: przejdź korytarzem pod ostrzałem do wyjścia z boku przy końcu. Strzelec na końcu
        /// strzela, gdy cię widzi (pierwszy strzał pudłuje). Przy wejściu stojak: plate carrier (kule częściej w płytę, stłuczenie)
        /// albo chest rig bez płyty (lżej, kule częściej w kończyny). Po trafieniu wiesz tylko, że coś trafiło: za niską osłoną
        /// kucnij i obejrzyj się (I), czy to draśnięcie, czy krwawiący postrzał. Szafka z opatrunkami i zielone pole przy wejściu.
        /// </summary>
        /// <param name="origin">Wejście pokoju (świat).</param>
        internal static void BuildHitRoom(Strefa.Editor.Inventory.ItemCatalog catalog, Vector3 origin)
        {
            var root = new GameObject("HitRoom").transform;
            root.position = origin;
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            var white = MaterialLibrary.GetOrCreate("Greybox_MedCabinet", new Color(0.85f, 0.85f, 0.82f));
            var healMat = MaterialLibrary.GetOrCreate("Greybox_HealPad", new Color(0.25f, 0.70f, 0.35f));
            var shooterMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            float len = L.HitCorridorLength, hw = L.HitCorridorWidth / 2f, h = 2.6f, t = L.WallThickness, low = L.HitLowCoverHeight;
            float exitZ = len - 3f, exitW = 1.4f;

            CreateLabel(root, "ZADANIE: przejdź korytarzem pod ostrzałem do wyjścia z prawej przy końcu. Strzelec strzela, gdy cię widzi.\n" +
                "Stojak: płyta (kule idą w płytę) albo lżej bez płyty. Trafiony? Za osłoną kucnij (C) i obejrzyj się (I): draśnięcie czy postrzał?",
                new Vector3(0f, 3.0f, -2.5f));

            // Korytarz wzdłuż +Z: ściana lewa cała, prawa z wyjściem przy końcu, ściana za strzelcem.
            GreyboxFactory.Box("Hit_Wall_W", root, new Vector3(-hw - t / 2f, h / 2f, len / 2f), new Vector3(t, h, len), _wall);
            float eastA = exitZ - exitW / 2f, eastB = exitZ + exitW / 2f;
            GreyboxFactory.Box("Hit_Wall_E1", root, new Vector3(hw + t / 2f, h / 2f, eastA / 2f), new Vector3(t, h, eastA), _wall);
            GreyboxFactory.Box("Hit_Wall_E2", root, new Vector3(hw + t / 2f, h / 2f, (eastB + len) / 2f), new Vector3(t, h, len - eastB), _wall);
            GreyboxFactory.Box("Hit_Wall_N", root, new Vector3(0f, h / 2f, len + t / 2f), new Vector3(2f * hw + 2f * t, h, t), _wall);
            // Ściany wejścia: stojak i szafka poza linią strzału.
            GreyboxFactory.Box("Hit_Entry_W", root, new Vector3(-hw - 1.5f, h / 2f, 0f), new Vector3(3f, h, t), _wall);
            // Wyjście: wnęka z prawej, poza zasięgiem wzroku strzelca.
            GreyboxFactory.Box("Hit_Exit_N", root, new Vector3(hw + 1.2f, h / 2f, eastB + t / 2f), new Vector3(2.4f, h, t), _wall);
            GreyboxFactory.Box("Hit_Exit_S", root, new Vector3(hw + 1.2f, h / 2f, eastA - t / 2f), new Vector3(2.4f, h, t), _wall);
            GreyboxFactory.Box("Hit_Exit", root, new Vector3(hw + 2.4f, 1.0f, exitZ), new Vector3(0.3f, 2.0f, exitW), _accent);
            CreateLabel(root, "WYJŚCIE", new Vector3(hw + 2.2f, 2.3f, exitZ));

            // Osłony na zmianę: niskie (kucnięcie) i słup (na stojąco).
            GreyboxFactory.Box("Hit_Cover_Low1", root, new Vector3(-hw + 0.6f, low / 2f, 4f), new Vector3(1.2f, low, 0.5f), _accent);
            GreyboxFactory.Box("Hit_Cover_Pillar", root, new Vector3(hw - 0.5f, h / 2f, 8f), new Vector3(1.0f, h, 0.6f), _wall);
            GreyboxFactory.Box("Hit_Cover_Low2", root, new Vector3(-hw + 0.6f, low / 2f, 11.5f), new Vector3(1.2f, low, 0.5f), _accent);
            GreyboxFactory.Box("Hit_Cover_Low3", root, new Vector3(hw - 0.6f, low / 2f, exitZ - 1.6f), new Vector3(1.2f, low, 0.5f), _accent);

            // Strzelec: słupek z lufą na końcu korytarza, patrzy w stronę wejścia.
            var post = GreyboxFactory.Box("Hit_ShooterPost", root, new Vector3(0f, 0.7f, len - 0.6f), new Vector3(0.5f, 1.4f, 0.5f), shooterMat);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 1.45f, len - 1.0f);
            muzzle.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var shooter = post.AddComponent<Strefa.Debugging.TestShooterPost>();
            shooter.Muzzle = muzzle;
            CreateLabel(root, "Strzelec", new Vector3(0f, 2.0f, len - 0.6f));

            // Przy wejściu (poza linią strzału): stojak z oporządzeniem, szafka z opatrunkami, pole leczące.
            var mag = catalog.Get<ItemDefinition>("mag_stanag30");
            var rack = Station(root, "Stojak z oporządzeniem", ArmoryStationKind.Kit, new Vector3(-hw - 2.2f, 0.9f, -1.2f), new Vector3(1.2f, 1.8f, 0.4f), metal,
                "Stojak\npłyta albo bez płyty");
            var carrier = catalog.Get<WearableDefinition>("plate_carrier");
            var rig = catalog.Get<WearableDefinition>("chest_rig");
            // Plate carrier jak w zestawie startowym (ładownice z magazynkami).
            var loadoutCarrier = catalog.Loadout != null ? catalog.Loadout.Entries.Find(e => e.Wearable != null && e.Wearable == carrier) : null;
            if (loadoutCarrier != null)
                rack.Kits.Add(new ArmoryKit { Name = "Plate carrier z płytą: ładownice z magazynkami", Entry = new LoadoutDefinition.Entry
                {
                    Wearable = carrier,
                    Mounts = loadoutCarrier.Mounts.ConvertAll(m => new LoadoutDefinition.Mount { SlotId = m.SlotId, Pouch = m.Pouch }),
                    Contents = new List<ItemDefinition>(loadoutCarrier.Contents),
                } });
            if (rig != null) rack.Kits.Add(new ArmoryKit { Name = "Chest rig bez płyty: 3 magazynki", Entry = new LoadoutDefinition.Entry { Wearable = rig, Contents = new List<ItemDefinition> { mag, mag, mag } } });

            var cabinet = Station(root, "Szafka medyczna", ArmoryStationKind.Supplies, new Vector3(-hw - 0.8f, 1.0f, -1.2f), new Vector3(0.8f, 1.2f, 0.4f), white,
                "Szafka\nopatrunki");
            foreach (var id in new[] { "bandage", "gauze", "tourniquet", "painkillers" })
            {
                var d = catalog.Get<ItemDefinition>(id);
                if (d != null) cabinet.Items.Add(d);
            }
            var heal = GreyboxFactory.VisualBox("HitHealPad", root, new Vector3(-hw - 1.5f, 0.01f, -3f), new Vector3(1f, 0.02f, 1f), Quaternion.identity, healMat);
            heal.AddComponent<WoundTestPad>().HealAll = true;
            CreateLabel(root, "Wylecz\nwszystko", new Vector3(-hw - 1.5f, 0.8f, -3f));
        }

        public static readonly Vector3 ArmoryOrigin = K.ArmoryOrigin;

        /// <summary>
        /// Ciemna piwnica z zadaniem: trafić trzy tarcze w ciemności. Przed wejściem stół z opaskami: latarka na łożu na trytytki,
        /// stalowe trytytki, opaski ślimakowe albo taśmę (różnica tylko w wyglądzie), strona i miejsce na łożu, włącznik z tyłu
        /// latarki (ręka puszcza łoże, wolniej) albo pad żelowy przy dłoni (szybko). Decyzja: gdzie włącznik, skoro w środku
        /// tarcze wyskakują zza ścianek i światło trzeba włączać i gasić.
        /// </summary>
        private static void BuildDarkRoom()
        {
            var root = new GameObject("DarkRoom").transform;
            root.position = L.DarkRoomOrigin;
            float w = L.DarkRoomWidth, d = L.DarkRoomDepth, h = L.WallHeight, t = L.WallThickness, door = L.DarkRoomDoorWidth;
            var concrete = MaterialLibrary.GetOrCreate("Greybox_Concrete", new Color(0.52f, 0.52f, 0.50f));

            // Ściany, strop i ścianka z wejściem (od -Z, środek x = 0).
            GreyboxFactory.Box("Wall_W", root, new Vector3(-w / 2f, h / 2f, d / 2f), new Vector3(t, h, d), concrete);
            GreyboxFactory.Box("Wall_E", root, new Vector3(w / 2f, h / 2f, d / 2f), new Vector3(t, h, d), concrete);
            GreyboxFactory.Box("Wall_N", root, new Vector3(0f, h / 2f, d), new Vector3(w + t, h, t), concrete);
            float side = (w - door) / 2f;
            GreyboxFactory.Box("Wall_S_L", root, new Vector3(-w / 2f + side / 2f, h / 2f, 0f), new Vector3(side, h, t), concrete);
            GreyboxFactory.Box("Wall_S_R", root, new Vector3(w / 2f - side / 2f, h / 2f, 0f), new Vector3(side, h, t), concrete);
            GreyboxFactory.Box("Wall_S_Top", root, new Vector3(0f, (h + L.DoorHeight) / 2f, 0f), new Vector3(door, h - L.DoorHeight, t), concrete);
            GreyboxFactory.Box("Ceiling", root, new Vector3(0f, h + t / 2f, d / 2f), new Vector3(w + t, t, d + t), concrete);
            // Ścianki w środku: zakręt w prawo, potem w lewo.
            GreyboxFactory.Box("Partition_1", root, new Vector3(-1f, h / 2f, 4f), new Vector3(w - 2f, h, t), concrete);
            GreyboxFactory.Box("Partition_2", root, new Vector3(1f, h / 2f, 8f), new Vector3(w - 2f, h, t), concrete);

            var dark = new GameObject("DarkZone");
            dark.transform.SetParent(root, false);
            dark.transform.localPosition = new Vector3(0f, h / 2f, d / 2f + 0.2f);
            dark.AddComponent<Strefa.World.DarkZone>().Size = new Vector3(w, h + 0.5f, d - 0.2f);

            // Tarcze w ciemności: za każdym zakrętem i na końcu.
            // Przejście za pierwszą ścianką jest po prawej (x > 2), za drugą po lewej (x < -2); płyty frontem do nadchodzącego.
            DarkTarget(root, "Tarcza 1", new Vector3(-3.4f, 0f, 6.2f), -90f);
            DarkTarget(root, "Tarcza 2", new Vector3(3.4f, 0f, 10.2f), 90f);
            DarkTarget(root, "Tarcza 3", new Vector3(0.5f, 0f, 11.7f), 0f);

            // Stół z opaskami przed wejściem.
            K.BuildStrapBench(root, new Vector3(-2.2f, 0f, -2.2f));
            CreateLabel(root, "CIEMNA PIWNICA. ZADANIE: trafić 3 tarcze w ciemności.\n" +
                "Przy stole (F) przypnij latarkę do łoża i wybierz włącznik: z tyłu latarki (ręka puszcza łoże, wolniej) albo pad żelowy przy dłoni (szybko).\n" +
                "L włącza i gasi latarkę. Światło widać z daleka, więc gaś je między tarczami.", new Vector3(0f, 3.4f, -0.3f));
        }

        private static void DarkTarget(Transform root, string label, Vector3 at, float yaw)
        {
            var target = new GameObject($"Target_{label}").transform;
            target.SetParent(root, false);
            target.localPosition = at;
            target.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GreyboxFactory.Box("Post", target, new Vector3(0f, 0.35f, 0f), new Vector3(0.05f, 0.7f, 0.05f), _wall);
            var plate = GreyboxFactory.Box("Plate", target, new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 1.0f, 0.05f), _target);
            var rangeTarget = target.gameObject.AddComponent<RangeTarget>();
            rangeTarget.Label = label;
            rangeTarget.Plate = plate.GetComponent<Renderer>();
        }

        private static ArmoryStation Station(Transform root, string label, ArmoryStationKind kind, Vector3 center, Vector3 size, Material material, string sign) =>
            K.Station(root, label, kind, center, size, material, sign);

        public const string CarbineDefinitionPath = "Assets/Strefa/Generated/Weapons/Rifle_AR15.asset";
        private const string OldCarbineDefinitionPath = "Assets/Strefa/Generated/Weapons/Carbine_Greybox.asset";

        /// <summary>Asset z danymi karabinu. Istniejący zostaje (żeby nie tracić strojenia z Inspectora), konfiguracje części,
        /// nazwa i długość są odświeżane. Dawny asset karabinka z klocków jest przenoszony pod nową nazwę.</summary>
        internal static WeaponDefinition GetOrCreateCarbineDefinition()
        {
            if (AssetDatabase.LoadAssetAtPath<WeaponDefinition>(OldCarbineDefinitionPath) != null
                && AssetDatabase.LoadAssetAtPath<WeaponDefinition>(CarbineDefinitionPath) == null)
                AssetDatabase.MoveAsset(OldCarbineDefinitionPath, CarbineDefinitionPath);
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(CarbineDefinitionPath);
            if (def == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CarbineDefinitionPath));
                def = WeaponBuilder.CreateCarbineDefinition();
                AssetDatabase.CreateAsset(def, CarbineDefinitionPath);
            }
            // Konfiguracje z podzespołów zawsze świeże (generowane); reszta strojenia z Inspectora zostaje.
            WeaponBuilder.Describe(def);
            def.Builds = new List<Strefa.Devices.DevicePreset>(Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Generate().Presets);
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
            return def;
        }

        public const string AvatarPath = "Assets/Strefa/Generated/Avatars/Mannequin_Avatar.asset";

        /// <summary>Avatar Humanoid manekina zapisany jako asset (żeby scena trzymała referencję).</summary>
        internal static Avatar GetOrCreateAvatar()
        {
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
            if (avatar != null) return avatar;
            Directory.CreateDirectory(Path.GetDirectoryName(AvatarPath));
            var temp = MannequinBuilder.Build("Player", null);
            avatar = MannequinBuilder.BuildAvatar(temp);
            Object.DestroyImmediate(temp);
            AssetDatabase.CreateAsset(avatar, AvatarPath);
            return avatar;
        }

    }
}
