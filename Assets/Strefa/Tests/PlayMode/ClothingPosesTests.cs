#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Strefa.Tests
{
    /// <summary>
    /// Automatyczna przymiarka: scena Ubrania, trzy sylwetki w siedmiu pozach. Na siatkach po skórowaniu, kluczach i maskach liczy to,
    /// co inaczej trzeba wypatrzyć na zrzutach: skórę nad tkaniną, spodnie i sweter nad kurtką oraz rozciągnięte (podarte) krawędzie.
    /// Wyniki wszystkich póz: Logs/przymiarka.csv.
    /// </summary>
    public sealed class ClothingPosesTests
    {
        private const string ScenePath = "Assets/Strefa/Scenes/Ubrania.unity";
        // Powyżej 10 mm promień może trafić np. w sąsiedni rękaw. Raportuj te trafienia oddzielnie.
        private const float Near = 0.01f, Reach = 0.03f;
        /// <summary>Płytsze wystawanie jest niewidoczne z odległości rozmowy.</summary>
        private const float Visible = 0.0015f;

        /// <summary>
        /// Ile punktów niższej warstwy może wystawać [niższa, wyższa]: tuż nad stanem z 24.12.2026, żeby pogorszenie zatrzymało test.
        /// Poprawa kroju = obniż próg. 0 skóra, 1 spodnie, 2 sweter, 3 kurtka.
        /// </summary>
        private static readonly int[,] MaxPoking = { { 0, 14, 2, 2 }, { 0, 0, 2, 10 }, { 0, 0, 0, 36 } };
        /// <summary>Największe wydłużenie krawędzi na warstwę.</summary>
        private static readonly float[] MaxStretch = { 0f, 2.9f, 2.3f, 3f };

        private sealed class Piece
        {
            public string Name;
            public int Layer; // 0 skóra, 1 spodnie, 2 sweter, 3 kurtka
            public bool Main;
            public SkinnedMeshRenderer Renderer;
            public Mesh Baked;
            public MeshCollider Collider;
            /// <summary>Punkty dłoni: ręka dotykająca ubrania to poza, nie wada kroju.</summary>
            public bool[] Hand;
        }

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
        }

        [UnityTest]
        public IEnumerator Clothes_CoverBodyAndLowerLayers_InEveryPose()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var figures = Object.FindObjectsByType<OutfitPoses>(FindObjectsInactive.Exclude).OrderBy(f => f.name).ToArray();
            Assert.AreEqual(3, figures.Length);
            CollectionAssert.AreEquivalent(new[] { "Sylwetka_Szczupla", "Sylwetka_Przecietna", "Sylwetka_Krepa" }, figures.Select(f => f.name));
            Assert.GreaterOrEqual(OutfitPoses.All.Length, 7);
            CollectionAssert.AllItemsAreUnique(OutfitPoses.All.Select(p => p.Name));
            var pieces = figures.Select(Pieces).ToArray();
            var csv = new StringBuilder("sylwetka;poza;para;punkty;przebite;najglebiej_mm;trafienia_10_30_mm;max_10_30_mm;rozciag_promile;max_rozciag\n");
            var errors = new List<string>();
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                for (int p = 0; p < OutfitPoses.All.Length; p++)
                {
                    foreach (var f in figures) f.Freeze(p);
                    yield return null; yield return null;
                    for (int i = 0; i < figures.Length; i++)
                    {
                        string where = $"{figures[i].name};{OutfitPoses.All[p].Name}";
                        foreach (var piece in pieces[i]) Bake(piece);
                        Physics.SyncTransforms();
                        foreach (var outer in pieces[i].Where(x => x.Main))
                        {
                            var totals = new int[outer.Layer];
                            foreach (var inner in pieces[i].Where(x => x.Layer < outer.Layer))
                            {
                                var (points, poked, deepest, far, farthest) = Poking(inner, outer);
                                totals[inner.Layer] += poked;
                                csv.AppendLine($"{where};{inner.Name}>{outer.Name};{points};{poked};{deepest * 1000f:0.0};{far};{farthest * 1000f:0.0};;");
                            }
                            for (int layer = 0; layer < totals.Length; layer++)
                                if (totals[layer] > MaxPoking[layer, outer.Layer])
                                    errors.Add($"{where}: warstwa {layer} wystaje przez {outer.Name} w {totals[layer]} punktach");
                        }
                        foreach (var cloth in pieces[i].Where(x => x.Layer > 0))
                        {
                            var (share, max) = Stretch(cloth);
                            if (max > MaxStretch[cloth.Layer]) errors.Add($"{where}: {cloth.Name} rozciągnięte {max:0.0} raza");
                            csv.AppendLine($"{where};rozciag {cloth.Name};{cloth.Baked.vertexCount};;;;;{share * 1000f:0};{max:0.00}");
                        }
                    }
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/przymiarka.csv", csv.ToString());
            }
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        private List<Piece> Pieces(OutfitPoses figure)
        {
            var list = new List<Piece>();
            foreach (var smr in figure.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                if (smr.name.StartsWith("kroj_buty_") || smr.name.StartsWith("kroj_rekawiczki_"))
                    continue; // Hands and feet are separate zones, not bare skin.
                int layer = smr.name.Contains("_spodnie_") ? 1 : smr.name.Contains("_sweter_") ? 2 : smr.name.Contains("_kurtka_") ? 3 : 0;
                bool main = layer > 0 && (smr.name.EndsWith("_BDU_Shell") || smr.name.EndsWith("_Sweter_Shell") || smr.name.EndsWith("_Kurtka_Shell"));
                var go = new GameObject("Przymiarka_" + smr.name);
                var piece = new Piece { Name = smr.name.Replace("_Shell", ""), Layer = layer, Main = main, Renderer = smr, Baked = new Mesh(), Collider = go.AddComponent<MeshCollider>() };
                var hands = smr.bones.Select(b => b != null && (b.name.Contains("Hand") || (b.parent != null && b.parent.name.Contains("Hand")) || Finger(b.name))).ToArray();
                piece.Hand = smr.sharedMesh.boneWeights.Select(w => layer == 0 && w.boneIndex0 < hands.Length && hands[w.boneIndex0]).ToArray();
                _made.Add(go); _made.Add(piece.Baked);
                list.Add(piece);
            }
            foreach (string prefix in new[] { "kroj_buty_", "kroj_rekawiczki_" })
                Assert.IsTrue(figure.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r =>
                    r.enabled && r.name.StartsWith(prefix) && r.sharedMesh != null && r.sharedMesh.vertexCount > 0), figure.name + prefix);
            Assert.AreEqual(1, list.Count(p => p.Name == "BaseBody"), $"{figure.name}: brak ciała");
            for (int layer = 1; layer <= 3; layer++)
            {
                int expected = layer == 3 && figure.name == "Sylwetka_Szczupla" ? 0 : 1;
                Assert.AreEqual(expected, list.Count(p => p.Layer == layer && p.Main), $"{figure.name}: główna siatka warstwy {layer}");
            }
            return list;
        }

        private static bool Finger(string bone) => new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.Any(bone.Contains);

        /// <summary>Siatka tak, jak ją widać w tej klatce, w układzie świata.</summary>
        private static void Bake(Piece piece)
        {
            piece.Renderer.BakeMesh(piece.Baked, true);
            if (piece.Main || piece.Name == "BaseBody")
            {
                Assert.IsTrue(piece.Renderer.enabled && piece.Renderer.gameObject.activeInHierarchy, piece.Name);
                Assert.IsNotEmpty(piece.Baked.triangles, piece.Name);
                Assert.AreEqual(piece.Baked.vertexCount, piece.Baked.normals.Length, piece.Name);
            }
            var m = piece.Renderer.transform.localToWorldMatrix;
            piece.Baked.vertices = piece.Baked.vertices.Select(m.MultiplyPoint3x4).ToArray();
            piece.Baked.normals = piece.Baked.normals.Select(n => m.MultiplyVector(n).normalized).ToArray();
            piece.Baked.RecalculateBounds();
            if (!piece.Main) return;
            piece.Collider.sharedMesh = null;
            piece.Collider.sharedMesh = piece.Baked;
        }

        /// <summary>Widoczne punkty niższej warstwy leżące nad wyższą: promień w głąb od punktu trafia w tkaninę, która miała być na wierzchu.</summary>
        private static (int points, int poked, float deepest, int far, float farthest) Poking(Piece inner, Piece outer)
        {
            var v = inner.Baked.vertices; var n = inner.Baked.normals;
            var seen = new HashSet<Vector3>();
            int points = 0, poked = 0, far = 0;
            float deepest = 0f, farthest = 0f;
            foreach (int i in inner.Baked.triangles)
            {
                if ((i < inner.Hand.Length && inner.Hand[i]) || !seen.Add(v[i])) continue;
                points++;
                if (!outer.Collider.Raycast(new Ray(v[i], -n[i]), out var hit, Reach) || hit.distance < Visible) continue;
                if (hit.distance > Near)
                {
                    if (Vector3.Dot(hit.normal, n[i]) > 0.5f)
                    {
                        far++;
                        farthest = Mathf.Max(farthest, hit.distance);
                    }
                    continue;
                }
                poked++;
                deepest = Mathf.Max(deepest, hit.distance);
            }
            return (points, poked, deepest, far, farthest);
        }

        [Test]
        public void Poking_SeparatesDeepHitsFromSurfaceContact()
        {
            var go = new GameObject("Przymiarka_test");
            var outside = new Mesh();
            var inside = new Mesh();
            _made.Add(go); _made.Add(outside); _made.Add(inside);
            outside.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            outside.triangles = new[] { 0, 1, 2 };
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = outside;
            inside.vertices = new[] { new Vector3(.1f, .1f, .001f), new Vector3(.4f, .1f, .009f), new Vector3(.1f, .4f, .011f) };
            inside.triangles = new[] { 0, 1, 2 };
            inside.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            var result = Poking(new Piece { Baked = inside, Hand = System.Array.Empty<bool>() }, new Piece { Collider = collider });
            Assert.AreEqual(3, result.points);
            Assert.AreEqual(1, result.poked);
            Assert.AreEqual(1, result.far);
            Assert.AreEqual(.011f, result.farthest, 1e-5f);
        }

        /// <summary>Krawędzie wydłużone ponad dwa razy względem kroju (i o ponad 1 cm): udział i największe wydłużenie.</summary>
        private static (float share, float max) Stretch(Piece cloth)
        {
            var rest = cloth.Renderer.sharedMesh.vertices; var now = cloth.Baked.vertices; var t = cloth.Baked.triangles;
            int bad = 0; float max = 1f;
            for (int k = 0; k < t.Length; k++)
            {
                int a = t[k], b = t[k % 3 == 2 ? k - 2 : k + 1];
                float from = Vector3.Distance(rest[a], rest[b]), to = Vector3.Distance(now[a], now[b]);
                if (to - from < 0.01f) continue;
                float ratio = to / Mathf.Max(from, 1e-4f);
                max = Mathf.Max(max, ratio);
                if (ratio > 2f) bad++;
            }
            return (t.Length > 0 ? (float)bad / t.Length : 0f, max);
        }
    }
}
#endif
