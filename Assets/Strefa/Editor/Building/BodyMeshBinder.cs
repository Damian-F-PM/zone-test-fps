using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Przepina skórowany mesh z modelu (np. FBX z Blendera) na proceduralny szkielet manekina po nazwach kości
    /// (nazwy = HumanBodyBones). Wiązać w T-pozie, zaraz po <see cref="MannequinBuilder.Build"/>.
    /// Orientację modelu (osie z eksportu FBX, lustro) dobiera sam: wybiera tę, w której środki grup wag
    /// leżą najbliżej odpowiadających im kości. Gdy żadna nie pasuje, zgłasza błąd zamiast cicho psuć postać.
    /// </summary>
    public static class BodyMeshBinder
    {
        public const string BaseBodyPath = CharacterModelImport.Folder + "BaseBody/BaseBody.fbx";
        public const string GeneratedFolder = "Assets/Strefa/Generated/Characters";
        /// <summary>Sufiks obiektu z głową i szyją: ukrywany przed kamerą FPP (cień zostaje).</summary>
        public const string HeadSuffix = "_Head";
        /// <summary>Średni dopuszczalny rozjazd środków grup wag i kości (m).</summary>
        public const float MaxMeanError = 0.06f;

        public sealed class Result
        {
            public readonly List<SkinnedMeshRenderer> Renderers = new List<SkinnedMeshRenderer>();
            public readonly List<Transform> HiddenFromCamera = new List<Transform>();
            public float MeanError;
        }

        public static GameObject LoadBaseBody() => AssetDatabase.LoadAssetAtPath<GameObject>(BaseBodyPath);

        /// <param name="saveAssets">Zapisz meshe w <see cref="GeneratedFolder"/> (scena trzyma do nich referencję).</param>
        public static Result Attach(GameObject root, GameObject model, Material material, bool saveAssets)
        {
            var result = new Result();
            var errors = new List<float>();
            foreach (var source in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = Rebind(root, model.transform, source, out var bones, out float error);
                if (mesh == null) continue;
                errors.Add(error);
                if (saveAssets) mesh = SaveMesh(mesh);

                var go = new GameObject(source.name);
                go.transform.SetParent(root.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh;
                smr.bones = bones;
                smr.rootBone = MannequinBuilder.FindBone(root, HumanBodyBones.Hips);
                smr.sharedMaterial = material;
                // Postać jest blisko kamery i mocno się wygina: bez tego bryły obcinania potrafią zgubić ręce.
                smr.updateWhenOffscreen = true;
                result.Renderers.Add(smr);
                if (source.name.EndsWith(HeadSuffix)) result.HiddenFromCamera.Add(go.transform);
            }
            result.MeanError = errors.Count > 0 ? Average(errors) : float.PositiveInfinity;
            return result;
        }

        private static Mesh Rebind(GameObject root, Transform modelRoot, SkinnedMeshRenderer source, out Transform[] bones, out float meanError)
        {
            bones = null; meanError = float.PositiveInfinity;
            var src = source.sharedMesh;
            if (src == null) return null;
            if (!src.isReadable)
            {
                Debug.LogError($"[Strefa] Mesh {src.name} nie jest do odczytu (Read/Write w imporcie modelu).", src);
                return null;
            }

            // Kości po nazwach.
            var srcBones = source.bones;
            bones = new Transform[srcBones.Length];
            for (int i = 0; i < srcBones.Length; i++)
            {
                var name = srcBones[i] != null ? srcBones[i].name : "";
                bones[i] = MannequinBuilder.FindDeep(root.transform, name);
                if (bones[i] == null)
                {
                    Debug.LogWarning($"[Strefa] {source.name}: kości {name} nie ma w szkielecie manekina, wagi idą do Hips.");
                    bones[i] = MannequinBuilder.FindBone(root, HumanBodyBones.Hips);
                }
            }

            // Wierzchołki w układzie korzenia modelu, przez bindpose kości o największej wadze (niezależnie od tego,
            // jak eksport FBX ustawił transform obiektu meshu).
            var vertices = src.vertices;
            var normals = src.normals;
            var weights = src.boneWeights;
            var bindposes = src.bindposes;
            var toModel = new Matrix4x4[srcBones.Length];
            for (int i = 0; i < srcBones.Length; i++)
                toModel[i] = modelRoot.worldToLocalMatrix * (srcBones[i] != null ? srcBones[i].localToWorldMatrix : source.transform.localToWorldMatrix) * bindposes[i];
            var pos = new Vector3[vertices.Length];
            var nrm = new Vector3[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                var m = toModel[weights[v].boneIndex0];
                pos[v] = m.MultiplyPoint3x4(vertices[v]);
                nrm[v] = normals.Length == vertices.Length ? m.MultiplyVector(normals[v]).normalized : Vector3.up;
            }

            // Orientacja: która z typowych konwersji osi kładzie grupy wag na ich kościach.
            var targets = BoneMidpoints(root);
            Matrix4x4 best = Matrix4x4.identity;
            meanError = float.PositiveInfinity;
            foreach (var candidate in Orientations())
            {
                float e = FitError(candidate, pos, weights, bones, root.transform, targets);
                if (e < meanError) { meanError = e; best = candidate; }
            }
            if (meanError > MaxMeanError)
                Debug.LogError($"[Strefa] {source.name}: mesh nie pasuje do szkieletu manekina (średnio {meanError * 100f:0.0} cm od kości). " +
                               "Sprawdź eksport z Blendera (ArtSource/Tools/fit_basebody.py).");

            for (int v = 0; v < pos.Length; v++)
            {
                pos[v] = best.MultiplyPoint3x4(pos[v]);
                nrm[v] = best.MultiplyVector(nrm[v]).normalized;
            }

            var mesh = new Mesh { name = source.name + "_Bound" };
            mesh.indexFormat = src.indexFormat;
            mesh.vertices = pos;
            mesh.normals = nrm;
            var uv = new List<Vector2>();
            src.GetUVs(0, uv);
            if (uv.Count == pos.Length) mesh.SetUVs(0, uv);
            bool mirrored = best.determinant < 0f;
            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                if (mirrored)
                    for (int t = 0; t < tris.Length; t += 3) (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
                mesh.SetTriangles(tris, s);
            }
            mesh.boneWeights = weights;
            var newBindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) newBindposes[i] = bones[i].worldToLocalMatrix * root.transform.localToWorldMatrix;
            mesh.bindposes = newBindposes;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Środki odcinków kości manekina w układzie korzenia (T-poza).</summary>
        private static Dictionary<Transform, Vector3> BoneMidpoints(GameObject root)
        {
            var map = new Dictionary<Transform, Vector3>();
            foreach (var def in MannequinBuilder.Bones)
            {
                var bone = MannequinBuilder.FindBone(root, def.Bone);
                if (bone == null) continue;
                map[bone] = root.transform.InverseTransformPoint(bone.TransformPoint(def.Segment * 0.5f));
            }
            return map;
        }

        private static float FitError(Matrix4x4 m, Vector3[] pos, BoneWeight[] weights, Transform[] bones, Transform root,
            Dictionary<Transform, Vector3> targets)
        {
            var sums = new Dictionary<Transform, (Vector3 sum, int count)>();
            for (int v = 0; v < pos.Length; v++)
            {
                if (weights[v].weight0 < 0.5f) continue;
                var bone = bones[weights[v].boneIndex0];
                sums.TryGetValue(bone, out var acc);
                sums[bone] = (acc.sum + m.MultiplyPoint3x4(pos[v]), acc.count + 1);
            }
            float total = 0f; int n = 0;
            foreach (var kv in sums)
            {
                if (kv.Value.count < 3 || !targets.TryGetValue(kv.Key, out var target)) continue;
                total += Vector3.Distance(kv.Value.sum / kv.Value.count, target);
                n++;
            }
            return n > 0 ? total / n : float.PositiveInfinity;
        }

        private static IEnumerable<Matrix4x4> Orientations()
        {
            var ups = new[] { Quaternion.identity, Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f) };
            foreach (var up in ups)
                foreach (float yaw in new[] { 0f, 180f })
                    foreach (float mirror in new[] { 1f, -1f })
                        yield return Matrix4x4.Scale(new Vector3(mirror, 1f, 1f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f) * up);
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            Directory.CreateDirectory(GeneratedFolder);
            string path = $"{GeneratedFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static float Average(List<float> values)
        {
            float s = 0f;
            foreach (var v in values) s += v;
            return s / values.Count;
        }
    }
}
