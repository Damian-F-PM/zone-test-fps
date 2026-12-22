using Strefa.Editor.Building;
using Strefa.World;
using UnityEngine;

namespace Strefa.Editor.Hideout
{
    /// <summary>
    /// Pokój testowy hideoutu: stół obok rusznikarza, F otwiera ekran stacji. Zadanie: dwie minuty przed wyjściem i brudna broń;
    /// gracz decyduje, które części rozebrać i wyczyścić, a które zostawić.
    /// </summary>
    public static class HideoutBuilder
    {
        /// <summary>Na prawo od stołu rusznikarza (x 9,5), przed korytarzami.</summary>
        public static readonly Vector3 Origin = new Vector3(14f, 0f, -4.5f);

        public static HideoutSpot Build()
        {
            var root = new GameObject("Hideout").transform;
            root.position = Origin;
            var wood = MaterialLibrary.GetOrCreate("Greybox_ArmoryWood", new Color(0.42f, 0.30f, 0.20f));
            var mat = MaterialLibrary.GetOrCreate("Greybox_ArmoryMetal", new Color(0.30f, 0.34f, 0.30f));
            var desk = GreyboxFactory.Box("Hideout_Table", root, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.7f), wood);
            GreyboxFactory.VisualBox("Hideout_Mat", root, new Vector3(0f, 0.905f, 0f), new Vector3(1.2f, 0.01f, 0.5f), Quaternion.identity, mat);
            var spot = desk.AddComponent<HideoutSpot>();
            spot.Label = "Hideout";
            spot.Procedures = FieldStripCatalogBuilder.Generate();

            Label(root, "HIDEOUT: spójrz na stół, F – wejdź", new Vector3(0f, 2.55f, 0.3f), 0.05f);
            Label(root, "Stacja: czyszczenie broni (M4A1, M16). Rozbierz, wyszoruj odsłonięte części, złóż.\n" +
                        "ZADANIE: ubrudź broń (przycisk na ekranie) i daj sobie dwie minuty.\n" +
                        "Które części wyczyścić najpierw, a które mogą poczekać?",
                new Vector3(0f, 2.22f, 0.3f), 0.02f);
            return spot;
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
