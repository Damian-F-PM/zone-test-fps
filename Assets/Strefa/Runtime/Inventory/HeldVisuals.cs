using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wygląd przedmiotu w dłoni (greybox, placeholder do podmiany na modele): łom to pręt z hakiem, wytrych to etui z wytrychem,
    /// lina to zwój; reszta to klocek wielkości przedmiotu. Korzeń leży w dłoni, narzędzie wychodzi wzdłuż osi Z korzenia.
    /// </summary>
    public static class HeldVisuals
    {
        private static Material _steel, _rope, _pad, _bag, _wood, _bottle;

        public static GameObject Build(ItemInstance item, Material greybox)
        {
            var root = new GameObject($"Held_{item.Definition.Id}");
            // Model z Blendera (ItemModelComponent, np. łom): pivot = chwyt, narzędzie wzdłuż +Z. Bez modelu: greybox poniżej.
            var model = ItemModels.Create(item.Definition, root.transform, greybox);
            if (model != null) return root;
            var tags = item.Definition.Tags;
            if (tags.Has("Tool.Crowbar"))
            {
                var steel = Tinted(ref _steel, greybox, new Color(0.22f, 0.24f, 0.27f));
                // Chwyt w dłoni, pręt 45 cm do przodu, na końcu zagięty pazur; z tyłu płaski szpic.
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.17f), new Vector3(0.022f, 0.022f, 0.45f), Quaternion.identity, steel);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.025f, 0.41f), new Vector3(0.02f, 0.02f, 0.08f), Quaternion.Euler(-50f, 0f, 0f), steel);
                Part(root, PrimitiveType.Cube, new Vector3(0f, -0.006f, -0.07f), new Vector3(0.03f, 0.008f, 0.05f), Quaternion.Euler(12f, 0f, 0f), steel);
            }
            else if (tags.Has("Tool.Lockpick"))
            {
                var steel = Tinted(ref _steel, greybox, new Color(0.22f, 0.24f, 0.27f));
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0.012f, 0.08f), Quaternion.identity, greybox);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.08f), new Vector3(0.003f, 0.003f, 0.09f), Quaternion.identity, steel);
                Part(root, PrimitiveType.Cube, new Vector3(0.008f, 0f, 0.07f), new Vector3(0.003f, 0.003f, 0.07f), Quaternion.Euler(0f, 8f, 0f), steel);
            }
            else if (tags.Has("Gear.SleepingPad"))
            {
                // Karimata zwinięta w rulon (60 cm), w trokach leży w poprzek.
                var pad = Tinted(ref _pad, greybox, new Color(0.25f, 0.42f, 0.38f));
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.30f), new Vector3(0.13f, 0.30f, 0.13f), Quaternion.Euler(90f, 0f, 0f), pad);
            }
            else if (tags.Has("Gear.SleepingBag"))
            {
                // Śpiwór w worku kompresyjnym (40 cm, średnica 22 cm).
                var bag = Tinted(ref _bag, greybox, new Color(0.30f, 0.33f, 0.22f));
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.20f), new Vector3(0.22f, 0.20f, 0.22f), Quaternion.Euler(90f, 0f, 0f), bag);
            }
            else if (tags.Has("Tool.Hatchet"))
            {
                // Siekierka: trzonek 38 cm, na końcu głowica.
                var wood = Tinted(ref _wood, greybox, new Color(0.50f, 0.36f, 0.20f));
                var steel = Tinted(ref _steel, greybox, new Color(0.22f, 0.24f, 0.27f));
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.17f), new Vector3(0.028f, 0.03f, 0.38f), Quaternion.identity, wood);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.035f, 0.35f), new Vector3(0.012f, 0.11f, 0.05f), Quaternion.identity, steel);
            }
            else if (tags.Has("Container.Thermos") || tags.Has("Liquid.Water"))
            {
                // Termos (28 cm) albo butelka (22 cm): walec wzdłuż +Z.
                bool thermos = tags.Has("Container.Thermos");
                var mat = thermos ? Tinted(ref _steel, greybox, new Color(0.22f, 0.24f, 0.27f)) : Tinted(ref _bottle, greybox, new Color(0.35f, 0.55f, 0.70f));
                float len = thermos ? 0.28f : 0.22f;
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, len * 0.5f), new Vector3(0.075f, len * 0.5f, 0.075f), Quaternion.Euler(90f, 0f, 0f), mat);
            }
            else if (tags.Has("Container.Mug"))
            {
                // Kubek z uchem (zwisa z karabińczyka).
                var steel = Tinted(ref _steel, greybox, new Color(0.30f, 0.32f, 0.34f));
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.05f), new Vector3(0.08f, 0.045f, 0.08f), Quaternion.Euler(90f, 0f, 0f), steel);
                Part(root, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.05f), new Vector3(0.01f, 0.02f, 0.05f), Quaternion.identity, steel);
            }
            else if (tags.Has("Tool.Rope"))
            {
                var rope = Tinted(ref _rope, greybox, new Color(0.80f, 0.62f, 0.25f));
                Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.08f), new Vector3(0.22f, 0.03f, 0.22f), Quaternion.Euler(0f, 0f, 90f), rope);
            }
            else
            {
                var size = item.Size;
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.04f * size.y + 0.02f, 0.04f, 0.05f * size.x + 0.02f), Quaternion.identity, greybox);
            }
            return root;
        }

        private static void Part(GameObject root, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (material != null) renderer.sharedMaterial = material;
        }

        private static Material Tinted(ref Material cache, Material source, Color color)
        {
            if (cache != null) return cache;
            if (source == null) return null;
            cache = new Material(source) { name = $"{source.name}_held" };
            if (cache.HasProperty("_BaseColor")) cache.SetColor("_BaseColor", color);
            else cache.color = color;
            return cache;
        }
    }
}
