using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Greyboxowy karabinek z podzespołów, z punktami chwytu, wylotu lufy i oka. Początek = stopka kolby, +Z = lufa.</summary>
    public static class WeaponBuilder
    {
        public const string MagazineModelPath = WeaponPartCatalogBuilder.ModelFolder + "Mag_STANAG30.fbx";

        public static WeaponDefinition CreateCarbineDefinition()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            def.name = "Carbine_Greybox";
            def.DisplayName = "Karabinek (greybox)";
            def.Length = 0.85f;
            return def;
        }

        /// <summary>
        /// Karabinek z podzespołów (<see cref="ModularWeapon"/>): klocki części, punkty i parametry liczone z drzewa slotów.
        /// Konfiguracje z <see cref="WeaponDefinition.Builds"/>; gdy pusto, testowe części w pamięci (testy EditMode).
        /// </summary>
        public static WeaponRig BuildCarbine(WeaponDefinition definition, Material body, Material sights)
        {
            var root = new GameObject("Carbine_Greybox");
            var t = root.transform;

            // Magazynek zostaje osobnym obiektem (przenosi go przeładowanie); położenie daje komora zamkowa.
            // Wygląd: model STANAG 30 z Blendera (pivot = środek „pudełka”), bez modelu klocek.
            var magazine = new GameObject("Magazine");
            magazine.transform.SetParent(t, false);
            magazine.transform.localPosition = new Vector3(0f, -0.07f, 0.40f);
            var magModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MagazineModelPath);
            if (magModel != null)
            {
                var m = (GameObject)Object.Instantiate(magModel, magazine.transform, false);
                m.name = "Mag_STANAG30";
                var block = new MaterialPropertyBlock();
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = body;
                    if (body != null) r.sharedMaterials = mats;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var color = i == 0 ? WeaponPartCatalogBuilder.Ar15.Metal : i == 1 ? WeaponPartCatalogBuilder.Ar15.Black : new Color(0.7f, 0.55f, 0.25f);
                        block.Clear();
                        block.SetColor("_BaseColor", color);
                        block.SetColor("_Color", color);
                        r.SetPropertyBlock(block, i);
                    }
                }
            }
            else Part("Box", magazine.transform, Vector3.zero, new Vector3(0.025f, 0.14f, 0.07f), body);

            var rig = root.AddComponent<WeaponRig>();
            rig.Definition = definition;
            // Punkty: początkowe położenia jak w dawnym greyboxie, ModularWeapon ustawia je z punktów części.
            // Cele nadgarstków z orientacją dłoni manekina (palce wzdłuż lokalnego ±X, wnętrze dłoni = -Y, kciuk = +Z).
            rig.RightGrip = Point("RightGrip", t, new Vector3(0.03f, -0.015f, 0.28f), Quaternion.Euler(0f, 0f, -90f));
            rig.LeftGrip = Point("LeftGrip", t, new Vector3(-0.05f, -0.035f, 0.46f), Quaternion.Euler(0f, 0f, 180f));
            rig.Muzzle = Point("Muzzle", t, new Vector3(0f, 0.03f, definition != null ? definition.Length : 0.85f));
            rig.SightEye = Point("SightEye", t, new Vector3(0f, 0.075f, 0.12f));
            rig.Magazine = magazine.transform;
            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
            rig.MagazineGrip = Point("MagazineGrip", t, new Vector3(-0.035f, -0.06f, 0.40f), palmRightFingersDown);
            rig.MagazineOut = Point("MagazineOut", t, new Vector3(-0.035f, -0.22f, 0.40f), palmRightFingersDown);
            rig.BoltCatch = Point("BoltCatch", t, new Vector3(-0.04f, 0.01f, 0.27f), Quaternion.LookRotation(Vector3.up, Vector3.left));

            var builds = definition != null && definition.Builds.Count > 0
                ? definition.Builds
                : WeaponPartCatalogBuilder.Build().Presets;
            var modular = root.AddComponent<ModularWeapon>();
            modular.Configure(rig, new List<DevicePreset>(builds), body, sights);
            modular.BuildPreset(0);
            return rig;
        }

        private static GameObject Part(string name, Transform parent, Vector3 center, Vector3 size, Material material, Quaternion? rotation = null) =>
            GreyboxFactory.VisualBox(name, parent, center, size, rotation ?? Quaternion.identity, material);

        private static Transform Point(string name, Transform parent, Vector3 localPosition, Quaternion? localRotation = null)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = localPosition;
            p.localRotation = localRotation ?? Quaternion.identity;
            return p;
        }
    }
}
