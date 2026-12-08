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
        public const string ClampsName = "Fasteners";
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
        /// Mocowania części na odcinkach montażowych (szyny na łożu i lufie): obejmy śrubowe, trytytki, opaski albo taśma
        /// po przekroju siatek gospodarza i szyny (przecięcia trójkątów płaszczyzną, nie same wierzchołki), jedna przy
        /// krótkiej szynie, dwie (ćwierć od końców) przy dłuższej. Przykręcona szyna: łby śrub na wierzchu, bez opasek.
        /// </summary>
        private static void BuildClamps(Transform parts, List<PlacedPart> layout, Dictionary<string, GameObject> built, Material body)
        {
            var byKind = new Dictionary<FastenerKind, MeshData>();
            var hostSoups = new Dictionary<string, MeshSoup>();
            foreach (var p in layout)
            {
                if (p.Parent == null) continue;
                var parentPlaced = layout.Find(l => l.Item == p.Parent);
                var zone = DeviceAssembly.ZoneOf(p.Parent, p.SlotId);
                if (zone == null) continue;
                if (!built.TryGetValue(p.Path, out var self) || !built.TryGetValue(parentPlaced.Path, out var host)) continue;
                var placement = DeviceAssembly.Placement(p.Parent, p.SlotId);
                var spec = FastenerSpec.For(placement.Fastener);
                if (!byKind.TryGetValue(spec.Kind, out var data)) byKind[spec.Kind] = data = new MeshData();

                Vector3 axis = self.transform.localRotation * Vector3.forward;
                Vector3 up = self.transform.localRotation * Vector3.up;
                var frame = new SectionFrame(self.transform.localPosition, axis, up);
                float length = Mathf.Max(0.01f, p.Definition.RailFootprint);
                float[] at = length < 0.04f ? new[] { 0.5f } : new[] { 0.25f, 0.75f };

                if (spec.Kind == FastenerKind.Screws)
                {
                    // Łby śrub między poprzeczkami szyny, na jej szyjce (+Y szyny).
                    foreach (float u in at)
                    {
                        float z = Mathf.Round(length * u / 0.01f) * 0.01f;
                        ScrewHead(data, frame.To3D(new Vector2(0f, RailNeckTop), z), up, axis);
                    }
                    continue;
                }

                if (!hostSoups.TryGetValue(parentPlaced.Path, out var hostSoup))
                    hostSoups[parentPlaced.Path] = hostSoup = MeshSoup.From(parts, host.transform);
                var soup = hostSoup.Near(frame, -0.01f, length + 0.01f, 0.1f);
                soup.Add(MeshSoup.From(parts, self.transform));
                // Zamek / ucho z boku szyny (90° od kierunku, w którym szyna wystaje).
                var head = new Vector2(1f, 0f);
                for (int k = 0; k < at.Length; k++)
                {
                    var f = frame.At(length * at[k]);
                    var loop = soup.Loop(f, spec.Width * 0.5f + 0.002f, Clearance);
                    if (loop != null) data.Append(StrapMeshBuilder.Build(loop, f, spec, head, p.Path.GetHashCode() + k * 31));
                }
            }
            foreach (var kv in byKind)
            {
                if (kv.Value.Vertices.Count == 0) continue;
                var go = new GameObject($"{ClampsName}_{kv.Key}");
                go.transform.SetParent(parts, false);
                WeaponStrapMounts.AddRenderer(go, kv.Value.ToMesh(go.name), body, FastenerSpec.For(kv.Key).Color);
            }
        }

        /// <summary>Wierzch szyjki szyny Picatinny (placeholder), tam siedzą łby śrub.</summary>
        public const float RailNeckTop = 0.007f;

        /// <summary>Łeb śruby (walec z nacięciem) na powierzchni o normalnej <paramref name="normal"/>.</summary>
        public static void ScrewHead(MeshData data, Vector3 center, Vector3 normal, Vector3 along)
        {
            var head = StrapMeshBuilder.Lathe(new List<Vector2> { new Vector2(0f, 0.0034f), new Vector2(0.0012f, 0.0034f), new Vector2(0.0018f, 0.0022f) }, 10);
            var rot = Quaternion.LookRotation(normal, along);
            var moved = new MeshData();
            foreach (var v in head.Vertices) moved.Vertices.Add(center + rot * v);
            foreach (var n in head.Normals) moved.Normals.Add(rot * n);
            moved.Triangles.AddRange(head.Triangles);
            data.Append(moved);
            Vector3 side = Vector3.Cross(normal, along).normalized;
            data.Box(center + normal * 0.0019f, side * 0.0028f, normal * 0.0003f, along.normalized * 0.0004f);
        }

        private static void Kill(GameObject go)
        {
            go.transform.SetParent(null, false);
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }
    }
}
