using Strefa.Body;
using Strefa.Devices;
using Strefa.Weapons;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.WeaponParts
{
    /// <summary>
    /// Kalibracja chwytów broni w trybie gry (menu Strefa → Narzędzia → Kalibracja chwytów broni). Gracz trzyma broń, a w widoku
    /// Scene są uchwyty do przesuwania i obracania walców chwytu prawej i lewej dłoni (i punktu barku broni bez kolby);
    /// dłonie idą za nimi od razu. „Zapisz” wpisuje poprawkę do <see cref="GripCalibration.DataPath"/> i do wygenerowanej części,
    /// więc zostaje po wyjściu z gry i po przebudowie sceny. Chwyty są liczone automatycznie z modeli; okno jest tylko do poprawek.
    /// </summary>
    public sealed class GripCalibrationWindow : EditorWindow
    {
        private bool _rotate;
        private bool _editRight = true, _editLeft = true;

        [MenuItem("Strefa/Narzędzia/Kalibracja chwytów broni")]
        public static void Open() => GetWindow<GripCalibrationWindow>("Kalibracja chwytów");

        private void OnEnable() => SceneView.duringSceneGui += OnScene;
        private void OnDisable() => SceneView.duringSceneGui -= OnScene;

        private static (WeaponHandler handler, ModularWeapon modular) Find()
        {
            if (!Application.isPlaying) return (null, null);
            var solver = FindAnyObjectByType<FirstPersonBodySolver>();
            var handler = solver != null ? solver.GetComponent<WeaponHandler>() : null;
            var modular = handler != null && handler.Weapon != null ? handler.Weapon.GetComponent<ModularWeapon>() : null;
            return (handler, modular);
        }

        private void OnInspectorUpdate() => Repaint();

        private void OnGUI()
        {
            var (handler, modular) = Find();
            if (modular == null)
            {
                EditorGUILayout.HelpBox("Wejdź w tryb gry (TestGym albo Strzelnica). Gracz musi trzymać broń z podzespołów.", MessageType.Info);
                return;
            }
            var rig = handler.Weapon;
            EditorGUILayout.LabelField("Broń", modular.PresetName, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("◀ Poprzednia")) modular.BuildPreset(modular.PresetIndex - 1);
                if (GUILayout.Button("Następna ▶")) modular.BuildPreset(modular.PresetIndex + 1);
            }
            handler.ForceAim = EditorGUILayout.Toggle("Celowanie (PPM)", handler.ForceAim);
            _rotate = EditorGUILayout.Toggle("Uchwyty obrotu (zamiast przesunięcia)", _rotate);
            _editRight = EditorGUILayout.Toggle("Prawa dłoń", _editRight);
            _editLeft = EditorGUILayout.Toggle("Lewa dłoń", _editLeft);
            rig.RightGripRadius = EditorGUILayout.Slider("Promień prawego chwytu (m)", rig.RightGripRadius, 0.008f, 0.035f);
            rig.LeftGripRadius = EditorGUILayout.Slider("Promień lewego chwytu (m)", rig.LeftGripRadius, 0.008f, 0.035f);
            if (rig.Stockless) rig.ShoulderPoint = EditorGUILayout.Vector3Field("Punkt barku (broń bez kolby)", rig.ShoulderPoint);

            EditorGUILayout.HelpBox("Walec chwytu: zielona oś = od palca wskazującego do małego, niebieska = od wnętrza dłoni do osi. " +
                                    "Kropka = knykieć wskazującego. Okręgi = promień, do którego zginają się palce.", MessageType.None);
            EditorGUILayout.Space();
            if (GUILayout.Button("Zapisz poprawki tej broni")) Save(modular, rig);
            if (GUILayout.Button("Usuń poprawki tej broni (wróć do automatycznych)")) ResetWeapon(modular);
        }

        private void OnScene(SceneView view)
        {
            var (handler, modular) = Find();
            if (modular == null) return;
            var rig = handler.Weapon;
            if (_editRight) Edit(rig.RightGrip, rig.RightGripRadius, new Color(1f, 0.3f, 0.3f));
            if (_editLeft) Edit(rig.LeftGrip, rig.LeftGripRadius, new Color(0.3f, 0.5f, 1f));
            if (rig.Stockless)
            {
                Vector3 p = rig.transform.TransformPoint(rig.ShoulderPoint);
                Handles.color = Color.yellow;
                Handles.SphereHandleCap(0, p, Quaternion.identity, 0.02f, EventType.Repaint);
                EditorGUI.BeginChangeCheck();
                p = Handles.PositionHandle(p, rig.transform.rotation);
                if (EditorGUI.EndChangeCheck()) rig.ShoulderPoint = rig.transform.InverseTransformPoint(p);
            }
        }

        private void Edit(Transform grip, float radius, Color color)
        {
            if (grip == null) return;
            Vector3 axis = grip.up;
            Handles.color = color;
            Handles.SphereHandleCap(0, grip.position, Quaternion.identity, 0.012f, EventType.Repaint);
            for (int i = 0; i <= 3; i++) Handles.DrawWireDisc(grip.position + axis * (0.025f * i), axis, radius);
            Handles.DrawLine(grip.position - axis * 0.02f, grip.position + axis * 0.09f);
            Handles.color = Color.cyan;
            Handles.DrawLine(grip.position + axis * 0.035f - grip.forward * (radius + 0.03f), grip.position + axis * 0.035f - grip.forward * radius);
            EditorGUI.BeginChangeCheck();
            if (_rotate)
            {
                var r = Handles.RotationHandle(grip.rotation, grip.position);
                if (EditorGUI.EndChangeCheck()) grip.rotation = r;
            }
            else
            {
                var p = Handles.PositionHandle(grip.position, grip.rotation);
                if (EditorGUI.EndChangeCheck()) grip.position = p;
            }
        }

        private static void Save(ModularWeapon modular, WeaponRig rig)
        {
            var layout = modular.Assembly.Layout();
            Vector3 offset = ModularWeapon.ButtOffset(layout);
            var data = GripCalibration.Load();
            int saved = 0;
            saved += SaveAnchor(data, layout, offset, rig.transform, WeaponAnchors.RightGrip, rig.RightGrip, rig.RightGripRadius);
            saved += SaveAnchor(data, layout, offset, rig.transform, WeaponAnchors.LeftGrip, rig.LeftGrip, rig.LeftGripRadius);
            if (rig.Stockless && DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Shoulder, null, out _, out _, out _, out var src))
            {
                var a = new PartAnchor(WeaponAnchors.Shoulder, Quaternion.Inverse(src.Rotation) * (rig.ShoulderPoint - offset - src.Position));
                Store(data, src.Definition, a);
                saved++;
            }
            GripCalibration.Save(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(GripCalibration.DataPath);
            Debug.Log($"[Strefa] Kalibracja chwytów: zapisano {saved} punkty ({modular.PresetName}) w {GripCalibration.DataPath}");
        }

        private static int SaveAnchor(GripCalibration.FileData data, System.Collections.Generic.List<PlacedPart> layout, Vector3 offset,
            Transform weapon, string id, Transform grip, float radius)
        {
            if (grip == null || !DeviceAssembly.TryGetAnchor(layout, id, null, out _, out _, out _, out var src)) return 0;
            Vector3 local = weapon.InverseTransformPoint(grip.position) - offset;
            Quaternion localRot = Quaternion.Inverse(weapon.rotation) * grip.rotation;
            var a = new PartAnchor(id, Quaternion.Inverse(src.Rotation) * (local - src.Position), (Quaternion.Inverse(src.Rotation) * localRot).eulerAngles)
            { Radius = radius };
            Store(data, src.Definition, a);
            return 1;
        }

        private static void Store(GripCalibration.FileData data, PartDefinition part, PartAnchor anchor)
        {
            GripCalibration.Set(data, part.Id, anchor);
            int i = part.Anchors.FindIndex(x => x.Id == anchor.Id);
            if (i >= 0) part.Anchors[i] = anchor; else part.Anchors.Add(anchor);
            EditorUtility.SetDirty(part);
        }

        private static void ResetWeapon(ModularWeapon modular)
        {
            var data = GripCalibration.Load();
            int before = data.entries.Count;
            foreach (var p in modular.Assembly.Layout()) data.entries.RemoveAll(e => e.part == p.Definition.Id);
            GripCalibration.Save(data);
            Debug.Log($"[Strefa] Kalibracja chwytów: usunięto {before - data.entries.Count} poprawek; automatyczne wrócą po przebudowie katalogu części (Strefa → Zbuduj scenę testową).");
        }
    }
}
