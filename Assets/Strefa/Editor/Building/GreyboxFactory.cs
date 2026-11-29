using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Wspólne narzędzia do budowania geometrii greybox.</summary>
    public static class GreyboxFactory
    {
        /// <summary>Sześcian z BoxColliderem, pozycja i rotacja lokalne względem rodzica.</summary>
        public static GameObject Box(string name, Transform parent, Vector3 localCenter, Vector3 size, Material material,
            Quaternion? localRotation = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = localRotation ?? Quaternion.identity;
            go.transform.localScale = size;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Sześcian bez kolizji (np. wizualizacja kości manekina).</summary>
        public static GameObject VisualBox(string name, Transform parent, Vector3 localCenter, Vector3 size,
            Quaternion localRotation, Material material)
        {
            var go = Box(name, parent, localCenter, size, material, localRotation);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
