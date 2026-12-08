using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Latarka przypięta do broni: wiązka, włącznik i miejsce, do którego sięga lewa ręka (we współrzędnych broni).</summary>
    public sealed class MountedLight
    {
        public StrapMount Mount;
        public ItemInstance Host;
        public FlashlightComponent Flashlight;
        public FlashlightState State;
        public Light Light;
        public SwitchKind Switch;
        /// <summary>Punkt włącznika (zatyczka albo pad) we współrzędnych broni.</summary>
        public Vector3 SwitchPoint;
        public string Name;
    }

    /// <summary>
    /// Buduje wygląd rzeczy przypiętych opaskami do broni: bryłę przedmiotu dosuniętą do otoczki łoża, opaski po otoczce
    /// przekroju (broń + przedmiot), a przy padzie żelowym pad na taśmie i kabel przypięty trytytką. Siatki liczone raz, przy przebudowie.
    /// </summary>
    public static class WeaponStrapMounts
    {
        public const string RootName = "StrapMounts";
        private const float Clearance = 0.0004f;
        private static readonly Dictionary<(Material, Color), Material> Materials = new Dictionary<(Material, Color), Material>();

        /// <summary>Pierwsza część broni z odcinkami na opaski (np. łoże).</summary>
        public static bool TryGetHost(List<PlacedPart> layout, out PlacedPart host)
        {
            foreach (var p in layout)
                if (p.Definition.StrapZones != null && p.Definition.StrapZones.Count > 0) { host = p; return true; }
            host = default;
            return false;
        }

        /// <summary>Wierzchołki modeli części (pod <paramref name="partsRoot"/>) we współrzędnych <paramref name="weapon"/>.</summary>
        public static List<Vector3> HostPoints(Transform weapon, Transform partsRoot)
        {
            var points = new List<Vector3>();
            if (partsRoot == null) return points;
            var toWeapon = weapon.worldToLocalMatrix;
            foreach (var mf in partsRoot.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = toWeapon * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(m.MultiplyPoint3x4(v));
            }
            return points;
        }

        /// <summary>Usuwa stary wygląd i buduje nowy. Zwraca latarki (do włączania).</summary>
        public static List<MountedLight> Build(Transform weapon, Transform partsRoot, List<PlacedPart> layout, Vector3 offset, Material body)
        {
            var lights = new List<MountedLight>();
            var old = weapon.Find(RootName);
            if (old != null)
            {
                old.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(old.gameObject); else Object.DestroyImmediate(old.gameObject);
            }

            bool any = false;
            foreach (var p in layout) if (StrapMounts.On(p.Item).Count > 0) { any = true; break; }
            if (!any) return lights;

            var root = new GameObject(RootName).transform;
            root.SetParent(weapon, false);
            var allHost = HostPoints(weapon, partsRoot);
            Vector3? leftGrip = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGrip, out var lg, out _) ? lg + offset : (Vector3?)null;

            foreach (var p in layout)
                foreach (var m in StrapMounts.On(p.Item))
                {
                    if (m.Item == null || !StrapMounts.TryFindZone(p.Definition.StrapZones, m.ZoneId, out var zone)) continue;
                    var mountable = StrapMountable.Of(m.Item.Definition);
                    if (mountable == null || mountable.Profile.Count < 2) continue;
                    var light = BuildOne(root, p, m, zone, mountable, allHost, offset, leftGrip, body);
                    if (light != null) lights.Add(light);
                }
            return lights;
        }

        private static MountedLight BuildOne(Transform root, PlacedPart host, StrapMount m, StrapZone zone, StrapMountable item,
            List<Vector3> allHost, Vector3 offset, Vector3? leftGrip, Material body)
        {
            Vector3 start = host.TransformPoint(zone.Start) + offset, end = host.TransformPoint(zone.End) + offset;
            var frame = new SectionFrame(start, end - start, host.Rotation * zone.Up);
            float zoneLength = Vector3.Distance(start, end);
            var hostPts = NearZone(allHost, frame, zoneLength);

            float length = item.Length;
            float center = StrapMounts.CenterOnZone(m.Along, length, zoneLength);
            float tail = center - length * 0.5f;
            var profile = Relative(item.Profile);
            float dist = StrapMounts.RestDistance(hostPts, frame, tail, profile, m.Angle);
            var dir2 = SectionFrame.AngleDirection(m.Angle);
            Vector3 outward = frame.Direction3D(dir2);
            Vector3 itemOrigin = frame.To3D(dir2 * dist, tail);
            var itemRot = Quaternion.LookRotation(frame.Axis, outward);

            // Bryła przedmiotu.
            var spec = FastenerSpec.For(m.Fastener);
            var go = new GameObject(m.Item.Definition.Id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = itemOrigin;
            go.transform.localRotation = itemRot;
            var lathe = StrapMeshBuilder.Lathe(profile);
            AddRenderer(go, lathe.ToMesh(m.Item.Definition.Id), body, new Color(0.10f, 0.10f, 0.11f));

            var itemPts = new List<Vector3>();
            foreach (var v in lathe.Vertices) itemPts.Add(itemOrigin + itemRot * v);

            // Opaski po otoczce: broń + przedmiot.
            var straps = new MeshData();
            var all = new List<Vector3>(hostPts);
            all.AddRange(itemPts);
            var head = SectionFrame.AngleDirection(m.Angle + 90f);
            var positions = StrapMounts.StrapPositions(center, length, zoneLength);
            for (int k = 0; k < positions.Count; k++)
            {
                var f = frame.At(positions[k]);
                var loop = StrapSection.Loop(all, f, spec.Width * 0.5f + 0.002f, Clearance);
                straps.Append(StrapMeshBuilder.Build(loop, f, spec, head, m.Seed + k * 31));
            }
            var strapGo = new GameObject($"Straps_{spec.DisplayName}");
            strapGo.transform.SetParent(root, false);
            AddRenderer(strapGo, straps.ToMesh("Straps"), body, spec.Color);

            var result = new MountedLight
            {
                Mount = m, Host = host.Item, Switch = m.Switch, Name = m.Item.Definition.DisplayName,
                Flashlight = item as FlashlightComponent, State = m.Item.GetState<FlashlightState>(),
                SwitchPoint = itemOrigin - frame.Axis * 0.01f + outward * 0.01f,
            };

            if (result.Flashlight != null)
            {
                var emitter = new GameObject("Emitter").transform;
                emitter.SetParent(go.transform, false);
                emitter.localPosition = new Vector3(0f, 0f, length + 0.002f);
                var light = emitter.gameObject.AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = result.Flashlight.Range;
                light.spotAngle = result.Flashlight.SpotAngle;
                light.innerSpotAngle = result.Flashlight.SpotAngle * 0.45f;
                light.intensity = result.Flashlight.Intensity;
                light.color = result.Flashlight.Color;
                light.shadows = LightShadows.None;
                light.enabled = result.State != null && result.State.On;
                result.Light = light;
            }

            if (m.Switch == SwitchKind.Pad)
                result.SwitchPoint = BuildPad(root, frame, zone, zoneLength, hostPts, itemOrigin, tail, leftGrip, m.Seed, body);
            return result;
        }

        /// <summary>Pad żelowy na taśmie pod kciukiem lewej dłoni i kabel do tyłu latarki, przypięty trytytką. Zwraca punkt nacisku.</summary>
        private static Vector3 BuildPad(Transform root, SectionFrame frame, StrapZone zone, float zoneLength, List<Vector3> hostPts,
            Vector3 lightTail, float tailAlong, Vector3? leftGrip, int seed, Material body)
        {
            float along = leftGrip.HasValue ? frame.Along(leftGrip.Value) + 0.035f : zoneLength * 0.4f;
            along = Mathf.Clamp(along, 0.02f, zoneLength - 0.02f);
            float angle = zone.AllowsAngle(290f) ? 290f : zone.MaxAngle;
            var dir2 = SectionFrame.AngleDirection(angle);
            var f = frame.At(along);
            var hull = StrapSection.Hull(hostPts, f, 0.006f);
            float support = hull.Count > 0 ? Hull2D.Support(hull, dir2) : 0.02f;
            Vector3 n = frame.Direction3D(dir2);
            Vector3 t = Vector3.Cross(frame.Axis, n).normalized;
            Vector3 padCenter = f.To3D(dir2 * (support + 0.003f));

            var data = new MeshData();
            data.Box(padCenter, n * 0.003f, t * 0.009f, frame.Axis * 0.0175f);
            var padPts = new List<Vector3>();
            foreach (var v in data.Vertices) padPts.Add(v);
            var all = new List<Vector3>(hostPts);
            all.AddRange(padPts);
            var tape = FastenerSpec.For(FastenerKind.Tape);
            var loop = StrapSection.Loop(all, f, 0.0125f + 0.002f, Clearance);
            var tapeData = StrapMeshBuilder.Build(loop, f, tape, SectionFrame.AngleDirection(angle + 90f), seed + 101);
            var padGo = new GameObject("Pad");
            padGo.transform.SetParent(root, false);
            AddRenderer(padGo, data.ToMesh("Pad"), body, new Color(0.12f, 0.12f, 0.12f));
            var tapeGo = new GameObject("PadTape");
            tapeGo.transform.SetParent(root, false);
            AddRenderer(tapeGo, tapeData.ToMesh("PadTape"), body, tape.Color);

            // Kabel: od tyłu padu po powierzchni łoża do zatyczki latarki.
            Vector3 from = padCenter - frame.Axis * 0.0175f;
            Vector3 to = lightTail - frame.Axis * 0.006f;
            var path = new List<Vector3> { from };
            float a0 = frame.Along(from), a1 = frame.Along(to);
            Vector2 p0 = frame.To2D(from), p1 = frame.To2D(to);
            const int steps = 8;
            for (int i = 1; i < steps; i++)
            {
                float u = (float)i / steps;
                Vector2 dir = Vector2.Lerp(p0.normalized, p1.normalized, u).normalized;
                var fi = frame.At(Mathf.Lerp(a0, a1, u));
                var hi = StrapSection.Hull(hostPts, fi, 0.004f);
                float r = (hi.Count > 0 ? Hull2D.Support(hi, dir) : Mathf.Lerp(p0.magnitude, p1.magnitude, u)) + 0.003f;
                path.Add(fi.To3D(dir * r));
            }
            path.Add(to);
            var cable = StrapMeshBuilder.Tube(path, 0.0022f);
            // Trytytka na kablu w połowie drogi, gdy kabel jest długi.
            if (Mathf.Abs(a1 - a0) > 0.06f)
            {
                var mid = frame.At((a0 + a1) * 0.5f);
                var cablePts = new List<Vector3>(hostPts);
                cablePts.AddRange(cable.Vertices);
                var tieLoop = StrapSection.Loop(cablePts, mid, 0.004f, Clearance);
                cable.Append(StrapMeshBuilder.Build(tieLoop, mid, FastenerSpec.For(FastenerKind.ZipTie), dir2, seed + 211));
            }
            var cableGo = new GameObject("Cable");
            cableGo.transform.SetParent(root, false);
            AddRenderer(cableGo, cable.ToMesh("Cable"), body, new Color(0.06f, 0.06f, 0.06f));
            return padCenter + n * 0.006f;
        }

        /// <summary>Punkty broni w pobliżu odcinka (wzdłuż ±5 cm poza końcami, do 12 cm od osi).</summary>
        public static List<Vector3> NearZone(List<Vector3> points, SectionFrame frame, float zoneLength)
        {
            var list = new List<Vector3>();
            foreach (var p in points)
            {
                float a = frame.Along(p);
                if (a < -0.05f || a > zoneLength + 0.05f) continue;
                if (frame.To2D(p).sqrMagnitude > 0.12f * 0.12f) continue;
                list.Add(p);
            }
            return list;
        }

        private static List<Vector2> Relative(List<Vector2> profile)
        {
            float z0 = profile[0].x;
            var list = new List<Vector2>(profile.Count);
            foreach (var p in profile) list.Add(new Vector2(p.x - z0, p.y));
            return list;
        }

        /// <summary>Renderer siatki opaski / bryły w kolorze (materiał z obu stron, wspólny dla koloru).</summary>
        public static void AddRenderer(GameObject go, Mesh mesh, Material body, Color color)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (body == null) return;
            if (!Materials.TryGetValue((body, color), out var mat) || mat == null)
            {
                mat = new Material(body) { name = $"{body.name}_strap", color = color };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                // Opaski i kabel są cienkie: rysowane z obu stron, żeby żadna ścianka nie znikała.
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                Materials[(body, color)] = mat;
            }
            r.sharedMaterial = mat;
        }
    }
}
