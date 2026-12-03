using Strefa.Debugging;
using Strefa.Editor.WeaponParts;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Warsztat broni w scenie testowej (obok zbrojowni, przed korytarzami): stół do broni ze stołkiem i skrzynią części AR-15.
    /// Zadanie: złóż broń do ciasnych korytarzy obok (0,8–3 m: długa broń zahacza o ściany) i drugą na strzelnicę.
    /// </summary>
    public static class WeaponBenchBuilder
    {
        public static readonly Vector3 Origin = new Vector3(9.5f, 0f, -4.5f);

        public static WeaponBenchStation Build(WeaponPartCatalog parts)
        {
            var root = new GameObject("WeaponBench").transform;
            root.position = Origin;
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));

            // Blat 1,6 × 0,7 m na wysokości 0,9 m; gracz siada od strony −Z i patrzy w +Z.
            var desk = GreyboxFactory.Box("WeaponBench_Desk", root, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.7f), wood);
            var station = desk.AddComponent<WeaponBenchStation>();
            station.Label = "Stół do broni";
            var top = new GameObject("Top").transform;
            top.SetParent(root, false);
            top.localPosition = new Vector3(-0.1f, 0.9f, 0.05f);
            station.Top = top;
            var seat = new GameObject("Seat").transform;
            seat.SetParent(root, false);
            seat.localPosition = new Vector3(0.1f, 0f, -0.75f);
            seat.localRotation = Quaternion.identity;
            station.Seat = seat;
            GreyboxFactory.VisualBox("WeaponBench_Stool", root, new Vector3(0.1f, 0.22f, -0.72f), new Vector3(0.4f, 0.44f, 0.4f), Quaternion.identity, wood);
            // Skrzynia z częściami przy prawym końcu blatu, tablica narzędziowa z tyłu.
            GreyboxFactory.Box("WeaponBench_PartsCrate", root, new Vector3(1.15f, 0.3f, 0.05f), new Vector3(0.55f, 0.6f, 0.5f), metal);
            GreyboxFactory.VisualBox("WeaponBench_Pegboard", root, new Vector3(0f, 1.55f, 0.37f), new Vector3(1.6f, 1.1f, 0.04f), Quaternion.identity, metal);

            foreach (var p in WeaponPartCatalogBuilder.Ar15Parts(parts))
                if (p.Id != "ar15_lower") station.Spares.Add(p);
            foreach (var id in new[] { "muzzle_brake", "suppressor_556", "muzzle_brake_762", "foregrip_vertical" })
            {
                var p = parts.Get(id);
                if (p != null) station.Spares.Add(p);
            }

            Label(root, "STÓŁ DO BRONI: spójrz na stół, F – usiądź", new Vector3(0f, 2.55f, 0.3f), 0.05f);
            Label(root, "Kółka na broni = punkty montażu. LPM: wybierz, potem część ze skrzyni po prawej.\n" +
                        "A / D albo PPM: obróć broń. Esc / F: wstań (broń wraca do rąk).\n" +
                        "ZADANIE: złóż krótką broń do korytarzy obok (długa lufa i kolba zahaczają o ściany),\n" +
                        "a potem długą na strzelnicę (spokojniej trzyma się celu). Bez lufy albo chwytu broń nie strzeli.",
                new Vector3(0f, 2.22f, 0.3f), 0.02f);
            return station;
        }

        private static void Label(Transform parent, string text, Vector3 localPosition, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            // Napis czytany od strony gracza (gracz patrzy w +Z).
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.color = Color.white;
        }
    }
}
