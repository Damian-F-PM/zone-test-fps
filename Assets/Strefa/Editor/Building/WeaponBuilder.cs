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
            Part("Magazine", t, new Vector3(0f, -0.07f, 0.40f), new Vector3(0.025f, 0.14f, 0.07f), body);
            Part("Handguard", t, new Vector3(0f, 0.02f, 0.58f), new Vector3(0.05f, 0.05f, 0.22f), body);
            Part("Barrel", t, new Vector3(0f, 0.03f, 0.74f), new Vector3(0.015f, 0.015f, 0.22f), body);
            Part("RearSight", t, new Vector3(0f, 0.0625f, 0.30f), new Vector3(0.02f, 0.025f, 0.02f), sights);
            Part("FrontSight", t, new Vector3(0f, 0.06f, 0.66f), new Vector3(0.008f, 0.03f, 0.01f), sights);

            var rig = root.AddComponent<WeaponRig>();
            rig.Definition = definition;
            rig.RightGrip = Point("RightGrip", t, new Vector3(0.02f, -0.07f, 0.26f));
            rig.LeftGrip = Point("LeftGrip", t, new Vector3(-0.03f, -0.03f, 0.46f));
            rig.Muzzle = Point("Muzzle", t, new Vector3(0f, 0.03f, definition != null ? definition.Length : 0.85f));
            rig.SightEye = Point("SightEye", t, new Vector3(0f, 0.075f, 0.12f));
            return rig;
        }

        private static void Part(string name, Transform parent, Vector3 center, Vector3 size, Material material, Quaternion? rotation = null) =>
            GreyboxFactory.VisualBox(name, parent, center, size, rotation ?? Quaternion.identity, material);

        private static Transform Point(string name, Transform parent, Vector3 localPosition)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = localPosition;
            return p;
        }
    }
}
