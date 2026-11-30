using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kopia modelu oporządzenia (<see cref="WearableDefinition.Model"/>) bez kolizji, w materiale greybox.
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
                int slots = r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null
                    ? Mathf.Max(1, mf.sharedMesh.subMeshCount) : Mathf.Max(1, r.sharedMaterials.Length);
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
