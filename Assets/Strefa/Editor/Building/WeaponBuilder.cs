using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Greyboxowy karabinek z klocków z punktami chwytu, wylotu lufy i oka. Początek = stopka kolby, +Z = lufa.</summary>
    public static class WeaponBuilder
    {
        public static WeaponDefinition CreateCarbineDefinition()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            def.name = "Carbine_Greybox";
            def.DisplayName = "Karabinek (greybox)";
            def.Length = 0.85f;
            return def;
        }

        public static WeaponRig BuildCarbine(WeaponDefinition definition, Material body, Material sights)
        {
            var root = new GameObject("Carbine_Greybox");
            var t = root.transform;

            Part("Stock", t, new Vector3(0f, -0.01f, 0.12f), new Vector3(0.04f, 0.09f, 0.24f), body);
            Part("Receiver", t, new Vector3(0f, 0.02f, 0.36f), new Vector3(0.05f, 0.07f, 0.24f), body);
            Part("PistolGrip", t, new Vector3(0f, -0.06f, 0.30f), new Vector3(0.03f, 0.10f, 0.04f), body, Quaternion.Euler(15f, 0f, 0f));
            var magazine = Part("Magazine", t, new Vector3(0f, -0.07f, 0.40f), new Vector3(0.025f, 0.14f, 0.07f), body);
            Part("Handguard", t, new Vector3(0f, 0.02f, 0.58f), new Vector3(0.05f, 0.05f, 0.22f), body);
            Part("Barrel", t, new Vector3(0f, 0.03f, 0.74f), new Vector3(0.015f, 0.015f, 0.22f), body);
            Part("RearSight", t, new Vector3(0f, 0.0625f, 0.30f), new Vector3(0.02f, 0.025f, 0.02f), sights);
            Part("FrontSight", t, new Vector3(0f, 0.06f, 0.66f), new Vector3(0.008f, 0.03f, 0.01f), sights);

            var rig = root.AddComponent<WeaponRig>();
            rig.Definition = definition;
            // Cele nadgarstków z orientacją dłoni manekina (palce wzdłuż lokalnego ±X, wnętrze dłoni = -Y, kciuk = +Z).
            // Prawa: palce w dół wzdłuż chwytu, wnętrze dłoni do chwytu z prawej, kciuk do przodu.
            rig.RightGrip = Point("RightGrip", t, new Vector3(0.03f, -0.015f, 0.28f), Quaternion.Euler(0f, 0f, -90f));
            // Lewa: łoże od spodu, wnętrze dłoni do góry, palce obejmują łoże z prawej strony.
            rig.LeftGrip = Point("LeftGrip", t, new Vector3(-0.05f, -0.035f, 0.46f), Quaternion.Euler(0f, 0f, 180f));
            rig.Muzzle = Point("Muzzle", t, new Vector3(0f, 0.03f, definition != null ? definition.Length : 0.85f));
            rig.SightEye = Point("SightEye", t, new Vector3(0f, 0.075f, 0.12f));

            // Przeładowanie: lewa dłoń z lewej strony magazynka, wnętrze dłoni do magazynka, palce w dół, kciuk do przodu.
            rig.Magazine = magazine.transform;
            Quaternion palmRightFingersDown = Quaternion.LookRotation(Vector3.forward, Vector3.left);
            rig.MagazineGrip = Point("MagazineGrip", t, new Vector3(-0.035f, -0.06f, 0.40f), palmRightFingersDown);
            rig.MagazineOut = Point("MagazineOut", t, new Vector3(-0.035f, -0.22f, 0.40f), palmRightFingersDown);
            // Zaczep zamka z lewej strony komory zamkowej: wnętrze dłoni do broni, palce do przodu.
            rig.BoltCatch = Point("BoltCatch", t, new Vector3(-0.04f, 0.01f, 0.27f), Quaternion.LookRotation(Vector3.up, Vector3.left));

            // Tłumik greybox: domyślnie zdjęty, przełącznik w Inspectorze (WeaponRig.SuppressorAttached).
            float muzzleZ = definition != null ? definition.Length : 0.85f;
            rig.SuppressorLength = 0.15f;
            var suppressor = GreyboxFactory.VisualBox("Suppressor", t, new Vector3(0f, 0.03f, muzzleZ + rig.SuppressorLength * 0.5f),
                new Vector3(0.035f, 0.035f, rig.SuppressorLength), Quaternion.identity, body);
            suppressor.SetActive(false);
            rig.Suppressor = suppressor;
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
