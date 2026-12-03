using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Devices
{
    /// <summary>
    /// Wygląd złożonego urządzenia: każda część jako osobny obiekt (nazwa = ścieżka slotów) z modelem
    /// (<see cref="ItemModelComponent"/>, np. moduł AR-15 z Blendera) albo, bez modelu, z klocków <see cref="PartDefinition.Visuals"/>.
    /// Wspólne dla broni w rękach (<c>ModularWeapon</c>) i stołu broni (ta sama broń na blacie).
    /// </summary>
    public static class DeviceVisuals
    {
        /// <summary>Obiekt części: dziecko <paramref name="parent"/>, położenie z drzewa + <paramref name="offset"/>. Bez kolizji.</summary>
        public static List<(PlacedPart part, GameObject go)> Build(List<PlacedPart> layout, Transform parent, Vector3 offset,
            Material body, Material accent)
        {
            var list = new List<(PlacedPart, GameObject)>();
            foreach (var p in layout)
            {
                bool model = HasModel(p.Definition);
                if (!model && p.Definition.Visuals.Count == 0) continue;
                var go = new GameObject(NameOf(p));
                go.transform.SetParent(parent, false);
                go.transform.localPosition = p.Position + offset;
                go.transform.localRotation = p.Rotation;
                if (model) ItemModels.Create(p.Definition, go.transform, body);
                else foreach (var v in p.Definition.Visuals) Box(go.transform, v, body, accent);
                list.Add((p, go));
            }
            return list;
        }

        public static string NameOf(PlacedPart p) => string.IsNullOrEmpty(p.Path) ? p.Definition.Id : p.Path.Replace('/', '.');

        public static bool HasModel(ItemDefinition definition)
        {
            var m = definition != null ? definition.FindComponent<ItemModelComponent>() : null;
            return m != null && m.Model != null;
        }

        private static void Box(Transform parent, PartVisualBox v, Material body, Material accent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Box";
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = v.Center;
            go.transform.localRotation = Quaternion.Euler(v.Euler);
            go.transform.localScale = v.Size;
            var r = go.GetComponent<Renderer>();
            var mat = v.Accent && accent != null ? accent : body;
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
}
