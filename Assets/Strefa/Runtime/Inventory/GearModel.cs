using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kopia modelu oporządzenia (<see cref="WearableDefinition.Model"/>) bez kolizji, w materiale greybox (model sztywny, np. plecak;
    /// skórowane ubrania i kamizelki podpina Equipment pod kości postaci).
    /// Kolory po slotach materiałów: 0 tkanina (kolor z definicji), 1 taśmy i szelki (ciemniej), 2 okucia (prawie czarne).
    /// </summary>
    public static class GearModel
    {
        public static GameObject Create(WearableDefinition def, Transform parent, Material material)
        {
            var go = Object.Instantiate(def.Model, parent, false);
            go.name = def.Id + "_Model";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>())
                if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);

            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                int slots = SlotCount(r);
                if (material != null)
                {
                    var mats = new Material[slots];
                    for (int i = 0; i < slots; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                }
                for (int i = 0; i < slots; i++)
                {
                    Color color = SlotColor(def.GreyboxColor, i);
                    block.Clear();
                    block.SetColor("_BaseColor", color);
                    block.SetColor("_Color", color);
                    r.SetPropertyBlock(block, i);
                }
            }
            return go;
        }

        /// <summary>Liczba slotów materiałów renderera: podsiatki meshu (MeshRenderer albo SkinnedMeshRenderer), inaczej materiały.</summary>
        public static int SlotCount(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) return Mathf.Max(1, smr.sharedMesh.subMeshCount);
            if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) return Mathf.Max(1, mf.sharedMesh.subMeshCount);
            return Mathf.Max(1, r.sharedMaterials.Length);
        }

        /// <summary>
        /// Model skórowany (ubranie, kamizelka z WearableModelBinder): na postaci podpinany pod kości gracza, nie na kość Chest;
        /// na ziemi zostaje klocek (model w T-pozie nie leży).
        /// </summary>
        public static bool IsSkinned(WearableDefinition def) =>
            def != null && def.Model != null && def.Model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        /// <summary>Szelki modelu (obiekty z sufiksem _Harness): widoczne tylko na plecach, nie na ziemi i w rękach.</summary>
        public static void ShowHarness(GameObject model, bool show)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t != model.transform && t.name.EndsWith("_Harness")) t.gameObject.SetActive(show);
        }

        public static Color SlotColor(Color fabric, int slot) => slot switch
        {
            0 => fabric,
            1 => Color.Lerp(fabric, Color.black, 0.45f),
            _ => new Color(0.06f, 0.06f, 0.06f),
        };
    }
}
