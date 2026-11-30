using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Placeholder ubrań i oporządzenia z kształtu ciała: trójkąty skórowanego meshu postaci ze stref, które element zakrywa,
    /// odsunięte wzdłuż normalnej o grubość warstwy (bielizna kilka mm, kamizelka kilka cm). Ma te same kości i wagi co ciało,
    /// więc wygina się razem z nim, a proporcje zostają realistyczne (bez klocków wokół kończyn).
    /// </summary>
    public static class ClothingShell
    {
        /// <summary>Odsunięcie od skóry dla warstwy (m).</summary>
        public static float Offset(WearLayer layer) => layer switch
        {
            WearLayer.Underwear => 0.004f,
            WearLayer.Clothing => 0.008f,
            WearLayer.Outer => 0.016f,
            WearLayer.Armor => 0.028f,
            WearLayer.Gear => 0.036f,
            _ => 0.01f,
        };

        /// <summary>
        /// Strefa trójkąta ciała po kości o największym udziale i kierunku ściany (normalna w układzie postaci w T-pozie, przód = +Z).
        /// Barki należą do ramion, tułów dzieli się na przód (klatka, brzuch) i plecy.
        /// </summary>
        public static BodyZone? ZoneOf(HumanBodyBones bone, Vector3 normal)
        {
            bool front = normal.z >= 0f;
            switch (bone)
            {
                case HumanBodyBones.Hips: return BodyZone.Hips;
                case HumanBodyBones.Spine: return front ? BodyZone.Abdomen : BodyZone.Back;
                case HumanBodyBones.Chest:
                case HumanBodyBones.UpperChest: return front ? BodyZone.Chest : BodyZone.Back;
                case HumanBodyBones.Neck: return BodyZone.Neck;
                case HumanBodyBones.Head: return BodyZone.Head;
                case HumanBodyBones.LeftShoulder:
                case HumanBodyBones.LeftUpperArm:
                case HumanBodyBones.LeftLowerArm: return BodyZone.LeftArm;
                case HumanBodyBones.RightShoulder:
                case HumanBodyBones.RightUpperArm:
                case HumanBodyBones.RightLowerArm: return BodyZone.RightArm;
                case HumanBodyBones.LeftUpperLeg: return BodyZone.LeftThigh;
                case HumanBodyBones.RightUpperLeg: return BodyZone.RightThigh;
                case HumanBodyBones.LeftLowerLeg: return BodyZone.LeftShin;
                case HumanBodyBones.RightLowerLeg: return BodyZone.RightShin;
                case HumanBodyBones.LeftFoot:
                case HumanBodyBones.RightFoot:
                case HumanBodyBones.LeftToes:
                case HumanBodyBones.RightToes: return BodyZone.Feet;
            }
            if (bone >= HumanBodyBones.LeftHand && bone <= HumanBodyBones.RightHand) return BodyZone.Hands;
            if (bone >= HumanBodyBones.LeftThumbProximal && bone <= HumanBodyBones.RightLittleDistal) return BodyZone.Hands;
            return null;
        }

        /// <summary>
        /// Mesh warstwy: trójkąty ciała ze stref <paramref name="zones"/>, przesunięte o <paramref name="offset"/> wzdłuż wygładzonej normalnej.
        /// <paramref name="humanOf"/>: kość Humanoid dla każdej kości renderera (null = nieznana). Zwraca null, gdy nic nie pasuje.
        /// </summary>
        public static Mesh Build(Mesh body, IList<HumanBodyBones?> humanOf, ICollection<BodyZone> zones, float offset, string name)
        {
            if (body == null || !body.isReadable || zones.Count == 0) return null;
            var vertices = body.vertices;
            var weights = body.boneWeights;
            var triangles = body.triangles;
            var smooth = SmoothNormals(vertices, triangles);

            var map = new Dictionary<int, int>();
            var outVerts = new List<Vector3>();
            var outNormals = new List<Vector3>();
            var outWeights = new List<BoneWeight>();
            var outTris = new List<int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                var faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                // Trójkąt na granicy stref należy do warstwy, jeśli którykolwiek wierzchołek jest w zakrytej strefie:
                // bez tego brzegi ubrań są poszarpane, a na szwach (pachy, boki, kostki) prześwituje skóra.
                if (!Covered(weights[a].boneIndex0, faceNormal, humanOf, zones)
                    && !Covered(weights[b].boneIndex0, faceNormal, humanOf, zones)
                    && !Covered(weights[c].boneIndex0, faceNormal, humanOf, zones)) continue;
                foreach (int v in new[] { a, b, c })
                {
                    if (!map.TryGetValue(v, out int i))
                    {
                        i = outVerts.Count;
                        map[v] = i;
                        outVerts.Add(vertices[v] + smooth[v] * offset);
                        outNormals.Add(smooth[v]);
                        outWeights.Add(weights[v]);
                    }
                    outTris.Add(i);
                }
            }
            if (outTris.Count == 0) return null;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(outVerts);
            mesh.SetNormals(outNormals);
            mesh.boneWeights = outWeights.ToArray();
            mesh.bindposes = body.bindposes;
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static bool Covered(int bone, Vector3 normal, IList<HumanBodyBones?> humanOf, ICollection<BodyZone> zones)
        {
            var human = bone >= 0 && bone < humanOf.Count ? humanOf[bone] : null;
            var zone = human.HasValue ? ZoneOf(human.Value, normal) : null;
            return zone.HasValue && zones.Contains(zone.Value);
        }

        /// <summary>Normalne uśrednione po położeniu (eksport z płaskim cieniowaniem rozdziela wierzchołki na krawędziach).</summary>
        public static Vector3[] SmoothNormals(Vector3[] vertices, int[] triangles)
        {
            var sums = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 2000f), Mathf.RoundToInt(v.y * 2000f), Mathf.RoundToInt(v.z * 2000f));
            for (int t = 0; t < triangles.Length; t += 3)
            {
                var a = vertices[triangles[t]]; var b = vertices[triangles[t + 1]]; var c = vertices[triangles[t + 2]];
                var n = Vector3.Cross(b - a, c - a); // długość ~ pole: duże ściany ważą więcej
                for (int k = 0; k < 3; k++)
                {
                    var key = Key(vertices[triangles[t + k]]);
                    sums[key] = sums.TryGetValue(key, out var s) ? s + n : n;
                }
            }
            var result = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                result[i] = sums.TryGetValue(Key(vertices[i]), out var s) && s.sqrMagnitude > 1e-12f ? s.normalized : Vector3.up;
            return result;
        }

        /// <summary>
        /// Kieszeń przyklejona do powierzchni: punkt <paramref name="local"/> (układ kości) przesunięty promieniowo od osi kości
        /// tak, żeby tylna ściana kieszeni leżała na powierzchni <paramref name="surface"/> (wierzchołki w układzie kości).
        /// Bez punktów w pobliżu albo gdy punkt leży na osi: bez zmian.
        /// </summary>
        public static Vector3 SnapToSurface(Vector3 local, Vector3 boneAxis, IList<Vector3> surface, float depth, float band = 0.05f, float cone = 25f)
        {
            if (boneAxis.sqrMagnitude < 1e-8f || surface == null || surface.Count == 0) return local;
            var axis = boneAxis.normalized;
            float along = Vector3.Dot(local, axis);
            var radial = local - axis * along;
            if (radial.sqrMagnitude < 1e-6f) return local;
            var dir = radial.normalized;
            float r = -1f;
            foreach (var p in surface)
            {
                float pa = Vector3.Dot(p, axis);
                if (Mathf.Abs(pa - along) > band) continue;
                var pr = p - axis * pa;
                if (pr.sqrMagnitude < 1e-8f || Vector3.Angle(pr, dir) > cone) continue;
                r = Mathf.Max(r, Vector3.Dot(pr, dir));
            }
            return r > 0f ? axis * along + dir * (r + depth * 0.5f) : local;
        }
    }
}
