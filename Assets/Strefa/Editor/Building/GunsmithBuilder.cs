using Strefa.Debugging;
using Strefa.Editor.WeaponParts;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Warsztat rusznikarza w scenie testowej (obok zbrojowni, przed korytarzami): stół ze stołkiem i skrzynią części AR-15,
    /// szyn na zaciskach i dodatków na szynę. Zadanie: złóż krótką broń do ciasnych korytarzy obok (długa lufa i kolba
    /// zahaczają o ściany) z latarką na szynie i chwytem przednim, a potem długą na strzelnicę.
    /// </summary>
    public static class GunsmithBuilder
    {
        public static readonly Vector3 Origin = TestGymLayout.GunsmithOrigin;

        /// <summary>Zawartość skrzyni: wszystko poza komorą spustową (korzeń broni), szyny po kilka sztuk.</summary>
        public static readonly string[] Spares =
        {
            "ar_upper_m16a2", "ar_upper_m16a1", "ar_upper_m4a1", "ar_carry_handle", "ar_charge_early", "ar_charge_m4",
            "ar_grip_a2", "ar_grip_a1", "ar_tube_rifle", "ar_tube_carbine", "ar_stock_a2", "ar_stock_a1", "ar_stock_m4",
            "ar_barrel_508", "ar_barrel_370", "ar_front_sight", "ar_hg_a2", "ar_hg_a1", "ar_hg_m4",
            "ar_muzzle_a2", "ar_muzzle_a1", "ak74_muzzle",
            "rail_clamp_50", "rail_clamp_50", "rail_clamp_50", "rail_clamp_100", "rail_clamp_100", "foregrip_vertical", "foregrip_vertical", "light_rail",
            "laser_visible", "laser_ir", "sight_reddot", "sight_scope_4x",
        };

        public static GunsmithStation Build(WeaponPartCatalog parts)
        {
            var root = new GameObject("Gunsmith").transform;
            root.position = Origin;
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var metal = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));

            // Blat 1,6 × 0,7 m na wysokości 0,9 m; gracz siada od strony −Z i patrzy w +Z.
            var desk = GreyboxFactory.Box("Gunsmith_Desk", root, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.7f), wood);
            var station = desk.AddComponent<GunsmithStation>();
            station.Label = "Stół rusznikarza";
            var top = new GameObject("Top").transform;
            top.SetParent(root, false);
            top.localPosition = new Vector3(0f, 0.9f, 0.05f);
            station.Top = top;
            var seat = new GameObject("Seat").transform;
            seat.SetParent(root, false);
            seat.localPosition = new Vector3(0f, 0f, -0.75f);
            seat.localRotation = Quaternion.identity;
            station.Seat = seat;
            GreyboxFactory.VisualBox("Gunsmith_Stool", root, new Vector3(0f, 0.22f, -0.72f), new Vector3(0.4f, 0.44f, 0.4f), Quaternion.identity, wood);
            GreyboxFactory.Box("Gunsmith_PartsCrate", root, new Vector3(1.15f, 0.3f, 0.05f), new Vector3(0.55f, 0.6f, 0.5f), metal);
            GreyboxFactory.VisualBox("Gunsmith_Pegboard", root, new Vector3(0f, 1.55f, 0.37f), new Vector3(1.6f, 1.1f, 0.04f), Quaternion.identity, metal);

            foreach (var id in Spares)
            {
                var p = parts.Get(id);
                if (p != null) station.Spares.Add(p);
                else Debug.LogWarning($"[Strefa] Rusznikarz: brak części {id}");
            }

            Label(root, "RUSZNIKARZ: spójrz na stół, F – usiądź", new Vector3(0f, 2.55f, 0.3f), 0.05f);
            Label(root, "Punkt montażu (LPM albo W / S + F), potem A / D albo kółko: warianty od razu na broni.\n" +
                        "F zostawia, Esc wraca. Szyny na zaciskach: pod łożem, z boków, pod lufą; W / S przesuwa po szynie.\n" +
                        "ZADANIE: krótka broń z latarką na szynie do korytarzy obok (długa zahacza o ściany),\n" +
                        "potem długa na strzelnicę. Bez lufy, muszki albo chwytu broń nie strzeli.",
                new Vector3(0f, 2.22f, 0.3f), 0.02f);
            return station;
        }

        private static void Label(Transform parent, string text, Vector3 localPosition, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.color = Color.white;
        }
    }
}
