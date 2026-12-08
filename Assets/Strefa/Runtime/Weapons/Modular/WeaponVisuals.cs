using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Wygląd broni z podzespołów: siatki części (<see cref="PartDefinition.Models"/>) pod obiektem „Parts” i zaciski
    /// śrubowe części na zaciskach (szyna na łożu, na lufie) po otoczce przekroju (ta sama technika co opaski).
    /// Wspólne dla broni w rękach i broni na stole rusznikarza. Bez koliderów.
    /// </summary>
    public static class WeaponVisuals
    {
        public const string PartsRootName = "Parts";
        public const string ClampsName = "Clamps";
        private const float Clearance = 0.0003f;

        /// <summary>Buduje części od nowa (stare usuwa). Zwraca obiekt każdej widocznej części (klucz: ścieżka, "" = korzeń).</summary>
        public static Dictionary<string, GameObject> Build(Transform weapon, List<PlacedPart> layout, Vector3 offset, Material body, Material accent)
        {
            var parts = weapon.Find(PartsRootName);
            if (parts == null)
            {
                parts = new GameObject(PartsRootName).transform;
                parts.SetParent(weapon, false);
            }
            for (int i = parts.childCount - 1; i >= 0; i--) Kill(parts.GetChild(i).gameObject);

            var built = new Dictionary<string, GameObject>();
            foreach (var p in layout)
            {
                if (p.Definition.Models.Count == 0) continue;
                var go = new GameObject(string.IsNullOrEmpty(p.Path) ? p.Definition.Id : p.Path.Replace('/', '.'));
                go.transform.SetParent(parts, false);
                go.transform.localPosition = p.Position + offset;
                go.transform.localRotation = p.Rotation;
                foreach (var m in p.Definition.Models) Model(go.transform, m, body, accent);
                built[p.Path] = go;
            }
            BuildClamps(parts, layout, built, body);
            return built;
        }

        private static void Model(Transform parent, PartModel m, Material body, Material accent)
        {
            if (m.Mesh == null) return;
            var go = new GameObject(m.Mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = m.Position;
            go.transform.localRotation = m.Rotation;
            go.AddComponent<MeshFilter>().sharedMesh = m.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mat = m.Accent && accent != null ? accent : body;
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>
        /// Zaciski części w slotach <see cref="PartSlotSpec.Clamped"/>: dwie obejmy (ćwierć od końców części) wokół otoczki
        /// przekroju części-gospodarza i zaciśniętej części, ucha ze śrubą z boku.
        /// </summary>
        private static void BuildClamps(Transform parts, List<PlacedPart> layout, Dictionary<string, GameObject> built, Material body)
        {
            MeshData data = null;
            foreach (var p in layout)
            {
                if (p.Parent == null) continue;
                var parentPlaced = layout.Find(l => l.Item == p.Parent);
                var slot = parentPlaced.Definition?.FindSlot(p.SlotId);
                if (slot == null || !slot.Clamped) continue;
                if (!built.TryGetValue(p.Path, out var self) || !built.TryGetValue(parentPlaced.Path, out var host)) continue;

                var hostPts = Points(parts, host.transform);
                var selfPts = Points(parts, self.transform);
                if (hostPts.Count == 0 || selfPts.Count == 0) continue;
                var all = new List<Vector3>(hostPts);
                all.AddRange(selfPts);

                Vector3 axis = self.transform.localRotation * Vector3.forward;
                Vector3 up = self.transform.localRotation * Vector3.up;
                var frame = new SectionFrame(self.transform.localPosition, axis, up);
                float min = float.MaxValue, max = float.MinValue;
                foreach (var v in selfPts) { float a = frame.Along(v); min = Mathf.Min(min, a); max = Mathf.Max(max, a); }
                float length = max - min;
                var spec = FastenerSpec.For(FastenerKind.ScrewClamp);
                // Ucha śruby z boku szyny (90° od kierunku, w którym szyna wystaje).
                var head = new Vector2(1f, 0f);
                data ??= new MeshData();
                foreach (float u in length < 0.04f ? new[] { 0.5f } : new[] { 0.25f, 0.75f })
                {
                    var f = frame.At(min + length * u);
                    var loop = StrapSection.Loop(all, f, spec.Width * 0.5f + 0.002f, Clearance);
                    if (loop != null) data.Append(StrapMeshBuilder.Build(loop, f, spec, head, p.Path.GetHashCode()));
                }
            }
            if (data == null || data.Vertices.Count == 0) return;
            var go = new GameObject(ClampsName);
            go.transform.SetParent(parts, false);
            WeaponStrapMounts.AddRenderer(go, data.ToMesh(ClampsName), body, FastenerSpec.For(FastenerKind.ScrewClamp).Color);
        }

        /// <summary>Wierzchołki siatek obiektu we współrzędnych <paramref name="space"/>.</summary>
        private static List<Vector3> Points(Transform space, Transform part)
        {
            var list = new List<Vector3>();
            var toSpace = space.worldToLocalMatrix;
            foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = toSpace * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) list.Add(m.MultiplyPoint3x4(v));
            }
            return list;
        }

        private static void Kill(GameObject go)
        {
            go.transform.SetParent(null, false);
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }
    }
}
