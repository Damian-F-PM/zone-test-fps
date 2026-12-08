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
            if (File.Exists(ScenePath) && File.Exists(FingerprintPath) && File.ReadAllText(FingerprintPath).Trim() == fingerprint)
            {
                Debug.Log("[Strefa] Scena testowa aktualna (kod i modele bez zmian), nic nie przebudowano. Wymuszenie: Strefa → Zbuduj scenę testową od nowa.");
                return Application.isBatchMode ? default : EditorSceneManager.OpenScene(ScenePath);
            }
            return BuildForced();
        }

        /// <summary>Buduje scenę od zera zawsze (nowe identyfikatory w scenie i zasobach).</summary>
        public static Scene BuildForced()
        {
            ProjectSetup.EnsureRenderPipeline();
            _wall = MaterialLibrary.GetOrCreate("Greybox_Wall", new Color(0.62f, 0.62f, 0.62f));
            _floor = MaterialLibrary.GetOrCreate("Greybox_Floor", new Color(0.38f, 0.38f, 0.40f));
            _accent = MaterialLibrary.GetOrCreate("Greybox_Accent", new Color(0.85f, 0.75f, 0.35f));
            _target = MaterialLibrary.GetOrCreate("Greybox_Target", new Color(0.80f, 0.22f, 0.18f));
            _mannequin = MaterialLibrary.GetOrCreate("Greybox_Mannequin", new Color(0.90f, 0.50f, 0.20f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            var level = new GameObject("Level").transform;
            GreyboxFactory.Box("Floor", level, new Vector3(0f, -0.1f, 30f), new Vector3(L.FloorSize, 0.2f, L.FloorSize), _floor);
            BuildRange(Group(level, "Range", Vector3.zero));
            BuildCorridors(Group(level, "Corridors", L.CorridorsOrigin));
            BuildDoors(Group(level, "Doors", L.DoorsOrigin));
            BuildWindows(Group(level, "Windows", L.WindowsOrigin));
            BuildCorners(Group(level, "Corners", L.CornersOrigin));
            BuildStairsAndRamps(Group(level, "StairsAndRamps", L.StairsOrigin));
            BuildTunnel(Group(level, "LowCeilingTunnel", L.TunnelOrigin));
            var doors = BuildDoorRoom(Group(level, "DoorRoom", L.DoorRoomOrigin));
            BuildRopeRoom(Group(level, "RopeRoom", L.RopeRoomOrigin));
            BuildWoundRoom(Group(level, "WoundRoom", L.WoundRoomOrigin));
            BuildObstacleCourse(Group(level, "ObstacleCourse", L.ObstacleCourseOrigin));
            foreach (var t in level.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            // Skrzydła drzwi się obracają, więc nie mogą być statyczne.
            foreach (var d in doors)
                foreach (var t in d.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            CreatePlayer();
            new GameObject("DebugOverlay").AddComponent<DebugOverlay>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            // Odcisk liczony po budowie: import modeli w trakcie mógł poprawić ich ustawienia.
            File.WriteAllText(FingerprintPath, BuildFingerprint.ComputeFromDisk("Assets/Strefa") + "\n");
            AssetDatabase.ImportAsset(FingerprintPath);
            Debug.Log($"[Strefa] Zbudowano scenę testową: {ScenePath}");
            return scene;
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static void CreateLighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.50f);
        }

        private static void BuildRange(Transform g)
        {
            float length = L.RangeTargetDistances.Max() + 5f;
            GreyboxFactory.Box("LaneWall_L", g, new Vector3(-L.RangeLaneHalfWidth, 0.5f, length / 2f), new Vector3(L.WallThickness, 1f, length), _wall);
            GreyboxFactory.Box("LaneWall_R", g, new Vector3(L.RangeLaneHalfWidth, 0.5f, length / 2f), new Vector3(L.WallThickness, 1f, length), _wall);
            GreyboxFactory.Box("Backstop", g, new Vector3(0f, 2f, length), new Vector3(L.RangeLaneHalfWidth * 2f, 4f, 0.5f), _wall);

            for (int i = 0; i < L.RangeTargetDistances.Length; i++)
            {
                float d = L.RangeTargetDistances[i];
                float x = -3f + i * 1.5f;
                var target = Group(g, $"Target_{d:0}m", new Vector3(x, 0f, d));
                GreyboxFactory.Box("Post", target, new Vector3(0f, 0.35f, 0f), new Vector3(0.05f, 0.7f, 0.05f), _wall);
                var plate = GreyboxFactory.Box("Plate", target, new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 1.0f, 0.05f), _target);
                // Punkt celowania 8 × 8 cm na przedniej ściance płyty.
                GreyboxFactory.VisualBox("AimPoint", target, new Vector3(0f, 1.2f, -0.0255f), new Vector3(0.08f, 0.08f, 0.001f), Quaternion.identity, _wall);
                var rangeTarget = target.gameObject.AddComponent<RangeTarget>();
                rangeTarget.Label = $"{d:0} m";
                rangeTarget.Plate = plate.GetComponent<Renderer>();
                CreateLabel(target, $"{d:0} m", new Vector3(0f, 2.0f, 0f));
            }
        }

        private static void CreateLabel(Transform parent, string text, Vector3 localPosition)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = 0.1f;
            mesh.fontSize = 48;
            mesh.color = Color.white;
        }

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

                // Oś na lewej krawędzi otworu, skrzydło otwiera się do środka (+Z).
                var pivot = new GameObject($"Door_{cells[i].Name}");
                pivot.transform.SetParent(cell, false);
                pivot.transform.localPosition = new Vector3(w / 2f - dw / 2f, 0f, 0f);
                var leaf = GreyboxFactory.Box("Leaf", pivot.transform, new Vector3(dw / 2f, (L.DoorHeight - 0.01f) / 2f, 0f),
                    new Vector3(dw - 0.02f, L.DoorHeight - 0.01f, 0.05f), cells[i].Spec.KickStrength > 10f ? steelMat : doorMat);
                GreyboxFactory.VisualBox("Handle", leaf.transform.parent, new Vector3(dw - 0.1f, 1.0f, -0.05f), new Vector3(0.12f, 0.03f, 0.03f), Quaternion.identity, _accent);
                var door = pivot.AddComponent<Strefa.World.Door>();
                door.Label = cells[i].Name;
                door.Spec = cells[i].Spec;
                door.OpenAngle = -95f;
                var lockPoint = new GameObject("LockPoint").transform;
                lockPoint.SetParent(pivot.transform, false);
                lockPoint.localPosition = new Vector3(dw - 0.03f, 1.0f, -0.04f); // szczelina przy klamce, od strony korytarza
                door.LockPoint = lockPoint;
                doors.Add(pivot);
            }
            return doors;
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

        /// <summary>
        /// Tor przeszkód z zadaniem: przejdź na koniec z plecakiem. Murek i barierka (przeskok), skrzynia i mur (wejście, podciągnięcie),
        /// płot 2 m (górą; duży plecak trzeba przerzucić, B przy płocie), ściana z przepustem 0,55 m i dziurą 0,8 m (tylko leżąc;
        /// zahaczanie sprzętem na razie wyłączone, <see cref="Strefa.Player.EnvelopeSettings.GearCatches"/>), na końcu uskoki 2 m i 3,2 m (twarde lądowanie).
        /// Decyzja gracza: jaką drogą i z czym przejść — zdjąć plecak, przerzucić, zostawić czy obejść.
        /// </summary>
        private static void BuildObstacleCourse(Transform g)
        {
            var concrete = MaterialLibrary.GetOrCreate("Greybox_Concrete", new Color(0.52f, 0.52f, 0.50f));
            var fence = MaterialLibrary.GetOrCreate("Greybox_Fence", new Color(0.45f, 0.48f, 0.42f));
            var crate = MaterialLibrary.GetOrCreate("Greybox_Crate", new Color(0.50f, 0.40f, 0.26f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_Pad", new Color(0.25f, 0.55f, 0.85f));
            CreateLabel(g, "ZADANIE: przejdź tor do końca razem z plecakiem (F9 zmienia plecak; ALICE i Bundeswehra to duże).\n" +
                "Spacja: skok / przeskok / wspięcie. C kucanie, Z leżenie. B przy płocie: przerzuć plecak. Leżąc B: plecak przed sobą, G: zostaw.",
                new Vector3(5f, 2.6f, -1.5f));

            // 1–2. Przeskoki: murek 0,6 m i barierka 1 m.
            GreyboxFactory.Box("LowWall_0.6m", g, new Vector3(5f, 0.3f, 3f), new Vector3(10f, 0.6f, 0.25f), concrete);
            CreateLabel(g, "Murek 0,6 m: spacja (przeskok)", new Vector3(5f, 1.3f, 2.6f));
            GreyboxFactory.Box("Rail_1.0m", g, new Vector3(5f, 0.5f, 7f), new Vector3(10f, 1.0f, 0.1f), fence);
            CreateLabel(g, "Barierka 1 m: przeskok z bronią w rękach", new Vector3(5f, 1.6f, 6.7f));

            // 3. Skrzynia 1 m (wejście) i mur 1,9 m (podciągnięcie, broń na pas).
            GreyboxFactory.Box("Crate_1.0m", g, new Vector3(2.5f, 0.5f, 11.75f), new Vector3(5f, 1.0f, 1.5f), crate);
            CreateLabel(g, "Skrzynia 1 m: wejście", new Vector3(2.5f, 1.6f, 10.9f));
            GreyboxFactory.Box("Wall_1.9m", g, new Vector3(7.5f, 0.95f, 12f), new Vector3(5f, 1.9f, 2f), concrete);
            CreateLabel(g, "Mur 1,9 m: podciągnięcie (nie z dużym plecakiem)", new Vector3(7.5f, 2.3f, 10.9f));

            // 4. Płot przez całą szerokość toru.
            GreyboxFactory.Box("Fence_2m", g, new Vector3(5f, L.FenceHeight / 2f, 17f), new Vector3(14f, L.FenceHeight, 0.08f), fence);
            CreateLabel(g, "Płot 2 m: spacja (przejście górą). B: przerzuć plecak (duży plecak albo za ciężko: trzeba)", new Vector3(5f, 2.4f, 16.8f));

            // 5. Ściana 2,4 m (za wysoka na wspinanie) z przepustem i dziurą.
            const float wallZ = 22f, wallH = 2.4f, wallT = 0.2f;
            float ch = L.CulvertHeight, hh = L.FenceHoleHeight;
            GreyboxFactory.Box("Wall_Left", g, new Vector3(-0.6f, wallH / 2f, wallZ), new Vector3(2.8f, wallH, wallT), concrete);
            GreyboxFactory.Box("Wall_Middle", g, new Vector3(4.35f, wallH / 2f, wallZ), new Vector3(4.3f, wallH, wallT), concrete);
            GreyboxFactory.Box("Wall_Right", g, new Vector3(9.7f, wallH / 2f, wallZ), new Vector3(4.6f, wallH, wallT), concrete);
            // Przepust: światło 1,0 × 0,55 m, 3 m długości.
            GreyboxFactory.Box("Culvert_Above", g, new Vector3(1.5f, (ch + 0.2f + wallH) / 2f, wallZ), new Vector3(1.4f, wallH - ch - 0.2f, wallT), concrete);
            GreyboxFactory.Box("Culvert_Roof", g, new Vector3(1.5f, ch + 0.1f, wallZ), new Vector3(1.4f, 0.2f, 3f), concrete);
            GreyboxFactory.Box("Culvert_SideL", g, new Vector3(0.9f, ch / 2f, wallZ), new Vector3(0.2f, ch, 3f), concrete);
            GreyboxFactory.Box("Culvert_SideR", g, new Vector3(2.1f, ch / 2f, wallZ), new Vector3(0.2f, ch, 3f), concrete);
            CreateLabel(g, "Przepust 0,55 m: tylko leżąc", new Vector3(1.5f, 1.5f, wallZ - 1.6f));
            // Dziura w ścianie: 0,9 × 0,8 m.
            GreyboxFactory.Box("Hole_Above", g, new Vector3(6.95f, (hh + wallH) / 2f, wallZ), new Vector3(0.9f, wallH - hh, wallT), concrete);
            CreateLabel(g, "Dziura 0,8 m: na leżąco", new Vector3(6.95f, 1.5f, wallZ - 0.2f));

            // 6. Uskoki: 2 m (podciągnięcie, zeskok) i 3,2 m (pole na górę, zeskok to twarde lądowanie).
            GreyboxFactory.Box("Ledge_2m", g, new Vector3(2.5f, 1.0f, 29f), new Vector3(5f, 2.0f, 3f), concrete);
            CreateLabel(g, "Uskok 2 m: wejdź i zeskocz (z obciążeniem boli)", new Vector3(2.5f, 2.5f, 27.4f));
            GreyboxFactory.Box("Ledge_3.2m", g, new Vector3(7.5f, L.DropHeight / 2f, 29f), new Vector3(5f, L.DropHeight, 3f), concrete);
            var top = new GameObject("DropTop").transform;
            top.SetParent(g, false);
            top.localPosition = new Vector3(7.5f, L.DropHeight + 0.05f, 29.5f);
            Pad(g, "Pad_DropTop", new Vector3(8.5f, 0.01f, 26.3f), top, padMat, $"na górę ({L.DropHeight:0.0} m), zeskok to rana nogi");

            // Dojście: pole przy starcie gracza i powrót z końca toru.
            var start = new GameObject("CourseStart").transform;
            start.SetParent(g, false);
            start.localPosition = new Vector3(5f, 0.05f, -3f);
            Pad(g, "Pad_FromSpawn", L.ObstacleCoursePad - L.ObstacleCourseOrigin + new Vector3(0f, 0.01f, 0f), start, padMat, "tor przeszkód (ruch)");
            var back = new GameObject("SpawnReturn").transform;
            back.SetParent(g, false);
            back.localPosition = new Vector3(-3f, 0.05f, -1f) - L.ObstacleCourseOrigin;
            Pad(g, "Pad_Return", new Vector3(5f, 0.01f, 35f), back, padMat, "powrót na start");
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

        private static void Pad(Transform st, string name, Vector3 center, Transform target, Material material, string label)
        {
            var pad = GreyboxFactory.VisualBox(name, st, center, new Vector3(1.0f, 0.02f, 1.0f), Quaternion.identity, material);
            var tp = pad.AddComponent<Strefa.Debugging.TestTeleportPad>();
            tp.Target = target;
            tp.Radius = 0.5f;
            CreateLabel(pad.transform.parent, label, center + new Vector3(0f, 0.6f, 0f));
        }

        private static void CreatePlayer()
        {
            var weaponMat = MaterialLibrary.GetOrCreate("Greybox_Weapon", new Color(0.18f, 0.18f, 0.20f));
            var sightsMat = MaterialLibrary.GetOrCreate("Greybox_Sights", new Color(0.95f, 0.85f, 0.20f));
            var gearMat = MaterialLibrary.GetOrCreate("Greybox_Gear", Color.white);
            var catalog = Strefa.Editor.Inventory.ItemCatalogBuilder.Generate();
            var player = PlayerBuilder.Build(_mannequin, GetOrCreateCarbineDefinition(), weaponMat, sightsMat, GetOrCreateAvatar(), catalog, gearMat,
                bodyModel: BodyMeshBinder.LoadBaseBody(), saveBodyMeshes: true,
                proportions: PlayerBuilder.GetOrCreateProportionsPreset());
            PlayerBuilder.AssignHandPosePresets(player);
            player.transform.position = Vector3.zero;
            player.GetComponent<Strefa.Vitals.PlayerWounds>().Catalog = Strefa.Editor.Wounds.WoundCatalogBuilder.Generate();
            BuildArmory(catalog);
            GunsmithBuilder.Build(Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Generate());
            BuildDarkRoom();
            BuildHealRoom(catalog);
            player.GetComponent<Strefa.World.CampInteraction>().Settings = Strefa.Editor.Camp.CampSettingsBuilder.Generate();
            BuildCamp();
        }

        /// <summary>
        /// Obóz testowy z zadaniem: przetrwaj noc. Pole „Ranny przybysz” zadaje ranę postrzałową z opaską na nodze, ranę ciętą
        /// i brud w broni, i ustawia 22:00; „Późne przybycie” to samo o 01:00. Do świtu (05:00) zdecyduj: opatrzyć rany, zdjąć
        /// opaskę, wyczyścić broń, a resztę przespać (6 h to pełny odpoczynek). Sen zapisuje grę, śmierć wraca do noclegu.
        /// </summary>
        private static void BuildCamp()
        {
            var root = new GameObject("Camp").transform;
            root.position = L.CampOrigin;
            var tentMat = MaterialLibrary.GetOrCreate("Greybox_Tent", new Color(0.30f, 0.36f, 0.24f));
            var fireMat = MaterialLibrary.GetOrCreate("Greybox_Fire", new Color(0.95f, 0.45f, 0.12f));
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var padMat = MaterialLibrary.GetOrCreate("Greybox_WoundPad", new Color(0.75f, 0.20f, 0.20f));
            var healMat = MaterialLibrary.GetOrCreate("Greybox_HealPad", new Color(0.25f, 0.70f, 0.35f));

            CreateLabel(root, "ZADANIE: przetrwaj noc (zmrok 22:00, świt 05:00). Wejdź na czerwone pole, potem przy ognisku i namiocie F:\n" +
                "opatrz rany, zdejmij opaskę, wyczyść broń, a resztę nocy prześpij (6 h = wypoczęty). Sen zapisuje grę, śmierć wraca do noclegu.",
                new Vector3(0f, 3.0f, -4.5f));

            // Ognisko na środku, namiot za nim, wejście (dwa paliki) od strony gracza.
            var fire = GreyboxFactory.Box("Fire", root, new Vector3(0f, 0.15f, 0f), new Vector3(0.8f, 0.3f, 0.8f), fireMat);
            Spot(fire, Strefa.World.CampSpotKind.Fire, "Ognisko");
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

        public static readonly Vector3 ArmoryOrigin = new Vector3(0f, 0f, -4f);

        /// <summary>
        /// Zbrojownia testowa za punktem startu (obróć się): szafa z ubraniami, stojak z bronią, skrzynia ze sprzętem
        /// (zestawy oporządzenia i plecaki) i skrzynka z narzędziami i przedmiotami. Spojrzenie na stanowisko + F: pierścień wyboru.
        /// </summary>
        private static void BuildArmory(Strefa.Editor.Inventory.ItemCatalog catalog)
        {
            var root = new GameObject("Armory").transform;
            root.position = ArmoryOrigin;
            root.rotation = Quaternion.Euler(0f, 180f, 0f); // front (−Z lokalnie) w stronę punktu startu
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            // Stanowiska na wysokości wzroku (skrzynie na stołach): patrzenie stromo w dół włącza tryb kieszeni.
            GreyboxFactory.Box("Armory_KitTable", root, new Vector3(1.5f, 0.25f, 0f), new Vector3(1.5f, 0.5f, 0.8f), wood);
            GreyboxFactory.Box("Armory_SupplyTable", root, new Vector3(4.5f, 0.35f, 0f), new Vector3(1.1f, 0.7f, 0.7f), wood);
            CreateLabel(root, "ZBROJOWNIA (test): spójrz na stanowisko, F – pierścień (E / Q obrót, F wybór, R wstecz)", new Vector3(0f, 2.7f, 0f));

            T Def<T>(string id) where T : ItemDefinition => catalog.Get<T>(id);
            // Zestaw z przedmiotami przypiętymi na zewnątrz: pary „id punktu”, „id przedmiotu”.
            ArmoryKit WithAttached(ArmoryKit kit, params string[] pointAndItem)
            {
                for (int i = 0; i + 1 < pointAndItem.Length; i += 2)
                    kit.Entry.Attached.Add(new LoadoutDefinition.Attach { PointId = pointAndItem[i], Item = Def<ItemDefinition>(pointAndItem[i + 1]) });
                return kit;
            }

            var wardrobe = Station(root, "Szafa", ArmoryStationKind.Wardrobe, new Vector3(-4.5f, 1.0f, 0f), new Vector3(1.2f, 2.0f, 0.6f), wood,
                "Szafa\nubrania (załóż / zdejmij), lustro");
            foreach (var item in catalog.Items)
                if (item is ClothingDefinition clothing) wardrobe.Clothing.Add(clothing);

            // Lustro obok szafy: F – widok w lustrze (przebieranie, opisy kieszeni). Tafla +Z do gracza (front zbrojowni = −Z lokalnie).
            var mirrorStation = Station(root, "Lustro", ArmoryStationKind.Mirror, new Vector3(-6.2f, 1.05f, 0f), new Vector3(0.8f, 1.8f, 0.06f), wood,
                "Lustro\nprzebierz się, zobacz kieszenie");
            var glassMat = MaterialLibrary.GetOrCreate("Greybox_MirrorGlass", new Color(0.62f, 0.70f, 0.74f));
            var glass = GreyboxFactory.Box("Armory_MirrorGlass", root, new Vector3(-6.2f, 1.05f, -0.035f), new Vector3(0.7f, 1.6f, 0.01f), glassMat);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            var surface = new GameObject("Armory_MirrorSurface").transform;
            surface.SetParent(root, false);
            surface.localPosition = new Vector3(-6.2f, 1.05f, -0.04f);
            surface.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var mirror = mirrorStation.gameObject.AddComponent<ArmoryMirror>();
            mirror.Surface = surface;
            mirror.Wardrobe = wardrobe;
            mirror.Tags = catalog.Tags;
            foreach (var item in catalog.Items)
                if (!(item is WearableDefinition) && !(item is PouchDefinition)) mirror.Catalog.Add(item);

            Station(root, "Broń", ArmoryStationKind.Weapons, new Vector3(-1.5f, 0.9f, 0f), new Vector3(1.4f, 1.8f, 0.3f), metal,
                "Stojak z bronią\nkonfiguracje (jak F4)");

            var kit = Station(root, "Skrzynia ze sprzętem", ArmoryStationKind.Kit, new Vector3(1.5f, 0.95f, 0f), new Vector3(1.4f, 0.9f, 0.7f), metal,
                "Skrzynia ze sprzętem\noporządzenie i plecaki");
            var mag = Def<ItemDefinition>("mag_stanag30");
            var loadoutCarrier = catalog.Loadout.Entries.Find(e => e.Wearable != null && e.Wearable.Id == "plate_carrier");
            if (loadoutCarrier != null) kit.Kits.Add(new ArmoryKit { Name = "Plate carrier: 3 ładownice M4, granat, bandaż", Entry = Copy(loadoutCarrier) });
            kit.Kits.Add(Kit("Chest rig: 3 magazynki", Def<WearableDefinition>("chest_rig"), mag, mag, mag));
            var loadoutPack = catalog.Loadout.Entries.Find(e => e.Wearable is BackpackDefinition);
            if (loadoutPack != null) kit.Kits.Add(new ArmoryKit { Name = $"{loadoutPack.Wearable.DisplayName}: zestaw startowy (ciężki)", Entry = Copy(loadoutPack) });
            kit.Kits.Add(WithAttached(Kit("Assault pack: woda, 2 magazynki; butelka, termos, kubek, karimata", Def<WearableDefinition>("backpack_assault"), Def<ItemDefinition>("water_bottle"), mag, mag),
                "bottle_left", "water_bottle", "bottle_right", "thermos", "carabiner", "mug", "strap", "sleeping_pad"));
            kit.Kits.Add(WithAttached(Kit("Zipperfox 40 l: konserwy, woda; biwak na zewnątrz", Def<WearableDefinition>("backpack_zipperfox40"), Def<ItemDefinition>("food_can"), Def<ItemDefinition>("food_can"), Def<ItemDefinition>("water_bottle")),
                "bottle_left", "thermos", "bottle_right", "water_bottle", "carabiner", "mug", "carabiner_right", "gloves_work", "strap", "sleeping_bag", "top_strap", "sleeping_pad"));
            kit.Kits.Add(WithAttached(Kit("Plecak Bundeswehry: lina 15 m, worek, pokrowiec; siekierka, karimata, śpiwór, kubek", Def<WearableDefinition>("backpack_bundeswehr"), Def<ItemDefinition>("rope_15"),
                Def<ItemDefinition>("organizer_clothes"), Def<ItemDefinition>("organizer_cover")),
                "tool_strap", "hatchet", "strap", "sleeping_pad", "lid_strap", "sleeping_bag", "carabiner", "mug"));
            kit.Kits.Add(WithAttached(Kit("ALICE: skrzynka amunicji, lina 30 m; karimata, śpiwór, kubek", Def<WearableDefinition>("backpack_alice_large"), Def<ItemDefinition>("ammo_can"), Def<ItemDefinition>("rope_30")),
                "strap", "sleeping_pad", "lid_strap", "sleeping_bag", "carabiner", "mug", "carabiner_right", "gloves_work"));

            var supplies = Station(root, "Skrzynka z narzędziami i przedmiotami", ArmoryStationKind.Supplies, new Vector3(4.5f, 1.0f, 0f), new Vector3(1.0f, 0.6f, 0.6f), wood,
                "Skrzynka\nnarzędzia, leki, dokumenty, przetrwanie");
            foreach (var id in new[] { "lockpick_set", "crowbar_short", "rope_15", "rope_30", "gloves_work",
                         "bandage", "gauze", "tourniquet", "painkillers", "antiseptic",
                         "documents", "passport", "map_local", "notes",
                         "lighter", "matches", "knife_folding", "water_bottle", "food_can",
                         "thermos", "mug", "hatchet", "sleeping_pad", "sleeping_bag",
                         "wrist_watch", "wrist_compass",
                         "mag_stanag30", "grenade_frag",
                         "organizer_pouch", "organizer_medkit", "organizer_clothes", "organizer_cover" })
            {
                var d = Def<ItemDefinition>(id);
                if (d != null) supplies.Items.Add(d);
            }
            // Magazynki do wszystkich broni ze stojaka (kaliber i pojemność jak w konfiguracji).
            foreach (var item in catalog.Items)
                if (item is MagazineDefinition && !supplies.Items.Contains(item)) supplies.Items.Add(item);

            // Stół MOLLE (obok skrzynki z przedmiotami): wybór kamizelki albo plecaka z MOLLE i układanie ładownic.
            var desk = GreyboxFactory.Box("Armory_MolleTable", root, new Vector3(7.5f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.9f), wood);
            var molle = Station(root, "Stół MOLLE", ArmoryStationKind.MolleTable, new Vector3(7.5f, 1.45f, 0.38f), new Vector3(1.3f, 1.0f, 0.08f), metal,
                "Stół MOLLE\nładownice, karabińczyki, troki");
            molle.Desk = desk.transform;
            foreach (var item in catalog.Items)
            {
                if (item is WearableDefinition w && ((w.MolleGrids != null && w.MolleGrids.Count > 0) || Attachments.HasPoints(w))) molle.Clothing.Add(w);
                if (item is PouchDefinition) molle.Items.Add(item);
            }
            // Przedmioty do przypięcia na karabińczyk albo troki (paleta pod ładownicami).
            foreach (var item in catalog.Items)
                if (!(item is PouchDefinition) && !(item is WearableDefinition) && (item.Tags.Has("Attach.Carabiner") || item.Tags.Has("Attach.Strap")))
                    molle.Items.Add(item);
        }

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
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));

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
            GreyboxFactory.Box("StrapBench_Table", root, new Vector3(-2.2f, 0.45f, -2.2f), new Vector3(1.4f, 0.9f, 0.7f), wood);
            var bench = GreyboxFactory.Box("Armory_StrapBench", root, new Vector3(-2.2f, 1.2f, -2.2f), new Vector3(1.0f, 0.6f, 0.5f), metal);
            var station = bench.AddComponent<ArmoryStation>();
            station.Label = "Stół z opaskami";
            station.Kind = ArmoryStationKind.StrapBench;
            var light = AssetDatabase.LoadAssetAtPath<Strefa.Devices.PartDefinition>($"{Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.Folder}/light_tac90.asset");
            if (light != null) station.Items.Add(light);
            else Debug.LogWarning("[Strefa] Brak latarki light_tac90 (wygeneruj części broni)");
            CreateLabel(root, "Stół z opaskami\nlatarka na łoże: trytytki, stalowe, ślimakowe, taśma", new Vector3(-2.2f, 1.9f, -2.5f));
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

        private static ArmoryStation Station(Transform root, string label, ArmoryStationKind kind, Vector3 center, Vector3 size, Material material, string sign)
        {
            var go = GreyboxFactory.Box($"Armory_{kind}", root, center, size, material);
            var station = go.AddComponent<ArmoryStation>();
            station.Label = label;
            station.Kind = kind;
            CreateLabel(root, sign, new Vector3(center.x, center.y + size.y * 0.5f + 0.35f, -size.z * 0.5f - 0.05f));
            return station;
        }

        private static ArmoryKit Kit(string name, WearableDefinition wearable, params ItemDefinition[] contents) =>
            new ArmoryKit { Name = name, Entry = new LoadoutDefinition.Entry { Wearable = wearable, Contents = new List<ItemDefinition>(contents) } };

        private static LoadoutDefinition.Entry Copy(LoadoutDefinition.Entry e) => new LoadoutDefinition.Entry
        {
            Wearable = e.Wearable,
            Mounts = e.Mounts.ConvertAll(m => new LoadoutDefinition.Mount { SlotId = m.SlotId, Pouch = m.Pouch }),
            Contents = new List<ItemDefinition>(e.Contents),
            Attached = e.Attached.ConvertAll(a => new LoadoutDefinition.Attach { PointId = a.PointId, Item = a.Item }),
        };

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

        private static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
