using System.Collections;
using System.Linq;
using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Strefa.Tests
{
    /// <summary>Scena Ubrania: trzy ubrane sylwetki, a klucze kolan włączają się w przysiadzie.</summary>
    public class ClothingSceneTests
    {
        [UnityTest]
        public IEnumerator Figures_AreDressed_AndKneeShapesFollowSquat()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Strefa/Scenes/Ubrania.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var figures = Object.FindObjectsByType<OutfitPoses>(FindObjectsInactive.Exclude);
            Assert.AreEqual(3, figures.Length);
            foreach (var f in figures) f.Freeze(0);
            yield return null; yield return null;
            foreach (var f in figures) Assert.Less(Knee(f), 5f, f.name + " stoi");
            int squat = System.Array.FindIndex(OutfitPoses.All, p => p.Name == "przysiad");
            foreach (var f in figures) f.Freeze(squat);
            yield return null; yield return null;
            foreach (var f in figures) Assert.Greater(Knee(f), 20f, f.name + " w przysiadzie");
        }

        /// <summary>Największa waga klucza kolana na ubraniach postaci (0..100).</summary>
        private static float Knee(OutfitPoses figure)
        {
            var weights = (from smr in figure.GetComponentsInChildren<SkinnedMeshRenderer>()
                where smr.sharedMesh != null
                from i in Enumerable.Range(0, smr.sharedMesh.blendShapeCount)
                where GarmentCorrectives.TryParse(smr.sharedMesh.GetBlendShapeName(i), out var s) && s.Kind == GarmentShapeKind.Knee
                select smr.GetBlendShapeWeight(i)).ToList();
            Assert.IsNotEmpty(weights, figure.name + ": brak kluczy kolan");
            return weights.Max();
        }
    }
}
