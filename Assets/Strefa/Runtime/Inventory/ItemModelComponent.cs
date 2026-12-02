using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Model przedmiotu luźnego (narzędzie, np. łom) zamiast klocka greybox: na ziemi (<see cref="WorldItem"/>)
    /// i w dłoni (<see cref="ItemModels.Create"/>). Konwencja modelu: pivot = punkt chwytu w dłoni, narzędzie wychodzi
    /// wzdłuż +Z, góra +Y (ArtSource/Tools/make_tools.py). Sloty materiałów barwione <see cref="SlotColors"/>.
    /// </summary>
    [Serializable]
    public sealed class ItemModelComponent : ItemComponent
    {
        public GameObject Model;
        [Tooltip("Kolory slotów materiałów modelu (0 farba, 1 druga barwa, 2 goła stal); brak = szary.")]
        public List<Color> SlotColors = new List<Color>();
        [Tooltip("Obrót modelu leżącego na ziemi (°), np. łom na boku zamiast pazurem do góry.")]
        public Vector3 GroundEuler = new Vector3(0f, 0f, 90f);

        public Color SlotColor(int slot) =>
            SlotColors != null && SlotColors.Count > 0 ? SlotColors[Mathf.Clamp(slot, 0, SlotColors.Count - 1)] : new Color(0.45f, 0.45f, 0.42f);
    }

    /// <summary>Kopie modeli przedmiotów luźnych (bez kolizji, w materiale greybox z kolorami slotów).</summary>
    public static class ItemModels
    {
        /// <summary>Model przedmiotu z <see cref="ItemModelComponent"/> jako dziecko <paramref name="parent"/> (pivot w zerze); null bez modelu.</summary>
        public static GameObject Create(ItemDefinition definition, Transform parent, Material material)
        {
            var component = definition != null ? definition.FindComponent<ItemModelComponent>() : null;
            if (component == null || component.Model == null) return null;
            var go = UnityEngine.Object.Instantiate(component.Model, parent, false);
            go.name = definition.Id + "_Model";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>())
                if (Application.isPlaying) UnityEngine.Object.Destroy(c); else UnityEngine.Object.DestroyImmediate(c);
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                int slots = GearModel.SlotCount(r);
                if (material != null)
                {
                    var mats = new Material[slots];
                    for (int i = 0; i < slots; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                }
                for (int i = 0; i < slots; i++)
                {
                    var color = component.SlotColor(i);
                    block.Clear();
                    block.SetColor("_BaseColor", color);
                    block.SetColor("_Color", color);
                    r.SetPropertyBlock(block, i);
                }
            }
            return go;
        }
    }
}
