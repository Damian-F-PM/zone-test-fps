using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wygląd przedmiotu w dłoni (greybox, placeholder do podmiany na modele): łom to pręt z hakiem, wytrych to etui z wytrychem,
    /// lina to zwój; reszta to klocek wielkości przedmiotu. Korzeń leży w dłoni, narzędzie wychodzi wzdłuż osi Z korzenia.
    /// </summary>
    public static class HeldVisuals
    {
        private static Material _steel, _rope;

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
