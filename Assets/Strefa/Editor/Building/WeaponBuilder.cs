using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Editor.WeaponParts;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Karabin AR-15 (M16A2 / M4A1 / M16A1) z podzespołów, z punktami chwytu, wylotu lufy i oka. Początek = stopka kolby, +Z = lufa.</summary>
    public static class WeaponBuilder
    {
        public static WeaponDefinition CreateCarbineDefinition()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            def.name = "Rifle_AR15";
            Describe(def);
            return def;
        }

        /// <summary>Nazwa i długość jak w pierwszej konfiguracji (M16A2: stopka kolby → wylot tłumika płomienia).</summary>
        public static void Describe(WeaponDefinition def)
        {
            def.DisplayName = "Broń z części (AR-15 i arsenał, F4 przełącza)";
            def.Length = 1.007f;
        }

        /// <summary>
        /// Karabin z podzespołów (<see cref="ModularWeapon"/>): modele części, punkty i parametry liczone z drzewa slotów.
        /// Konfiguracje z <see cref="WeaponDefinition.Builds"/>; gdy pusto, testowe części w pamięci (testy EditMode).
        /// </summary>
        public static WeaponRig BuildCarbine(WeaponDefinition definition, Material body, Material sights)
        {
            var root = new GameObject("Rifle_AR15");
            var t = root.transform;

            // Magazynek zostaje osobnym obiektem (przenosi go przeładowanie); położenie (środek górnej ściany) daje komora spustowa.
            var magazine = new GameObject("Magazine");
            magazine.transform.SetParent(t, false);
            magazine.transform.localPosition = new Vector3(0f, 0.025f, 0.43f);
            var magMesh = WeaponPartCatalogBuilder.LoadMesh("ar_mag_30");
            if (magMesh != null)
            {
                magazine.AddComponent<MeshFilter>().sharedMesh = magMesh;
                var r = magazine.AddComponent<MeshRenderer>();
                if (body != null) r.sharedMaterial = body;
            }

            var rig = root.AddComponent<WeaponRig>();
            rig.Definition = definition;
            // Punkty: początkowe położenia jak w dawnym greyboxie, ModularWeapon ustawia je z punktów części.
            // Chwyty jako walce (+Y = oś od wskazującego do małego, +Z = od wnętrza dłoni do osi); nadgarstek dobiera HandGripMath.
            rig.RightGrip = Point("RightGrip", t, new Vector3(0f, -0.0211f, 0.3089f), Quaternion.LookRotation(new Vector3(-1f, 0f, 0.35f), new Vector3(0f, -0.84f, -0.54f)));
            rig.LeftGrip = Point("LeftGrip", t, new Vector3(0f, 0.029f, 0.52f), Quaternion.LookRotation(Strefa.Editor.WeaponParts.WeaponPartCatalogBuilder.HandguardPalm, Vector3.back));
            rig.Muzzle = Point("Muzzle", t, new Vector3(0f, 0.03f, definition != null ? definition.Length : 1.007f));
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
            root.AddComponent<WeaponLight>().Configure(modular, rig);
            root.AddComponent<WeaponOptics>().Configure(modular);
            return rig;
        }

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
