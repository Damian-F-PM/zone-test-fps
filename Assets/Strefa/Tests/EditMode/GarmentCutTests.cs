using System.Linq;
using NUnit.Framework;
using Strefa.Body;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Inventory.Layers;
using UnityEditor;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Ubrania z wtyczki kroju: klucze korekcyjne, maska G, katalog kompletów, sylwetki sceny Ubrania i podmiana siatki.</summary>
    public class GarmentCutTests
    {
        private static float W(string name, GarmentBend left, GarmentBend right = default)
        {
            Assert.IsTrue(GarmentCorrectives.TryParse(name, out var shape), name);
            return GarmentCorrectives.Weight(shape, left, right);
        }

        [TestCase("Knee_Left_060", GarmentShapeKind.Knee, true, 60)]
        [TestCase("Elbow_Right_090", GarmentShapeKind.Elbow, false, 90)]
        [TestCase("Hip_Both_085", GarmentShapeKind.HipBoth, false, 85)]
        [TestCase("Key.Arm_Right_Down", GarmentShapeKind.ArmDown, false, 0)]
        public void Shape_ParsedFromName(string name, GarmentShapeKind kind, bool left, int angle)
        {
            Assert.IsTrue(GarmentCorrectives.TryParse(name, out var s));
            Assert.AreEqual((kind, left, angle), (s.Kind, s.Left, s.Angle));
            Assert.IsTrue(ArmCorrectives.IsCorrective(name), "klucz korekcyjny to nie wariant warstwy");
        }

        [TestCase(null)] [TestCase("")] [TestCase("Basis")] [TestCase("wariant_otwarta")] [TestCase("Knee_Both_060")]
        [TestCase("Knee_Left_x")] [TestCase("Arm_Left_Up")] [TestCase("Knee_Left_060_a")]
        public void Shape_OtherNamesIgnored(string name) => Assert.IsFalse(GarmentCorrectives.TryParse(name, out _));

        [Test]
        public void Weights_PeakAtTheirAngle_AndUseTheirSide()
        {
            var bent = new GarmentBend { Knee = 60f, Hip = 85f, Elbow = 90f };
            Assert.AreEqual(1f, W("Knee_Left_060", bent), 1e-4f);
            Assert.AreEqual(0f, W("Knee_Right_060", bent), 1e-4f, "druga noga prosta");
            Assert.AreEqual(0f, W("Knee_Left_090", bent), 1e-4f, "sąsiedni klucz dopiero dochodzi");
            Assert.AreEqual(1f, W("Hip_Left_085", bent), 1e-4f);
            Assert.AreEqual(0f, W("Hip_Both_085", bent), 1e-4f, "oba biodra naraz: liczy się mniej zgięte");
            Assert.AreEqual(1f, W("Hip_Both_085", bent, bent), 1e-4f);
            Assert.AreEqual(0.5f, W("Knee_Left_060", new GarmentBend { Knee = 75f }), 1e-4f);
        }

        [Test]
        public void Measure_TPoseIsZero_LoweredArmAndSquatAreNot()
        {
            var rest = GarmentCorrectives.Measure(Vector3.right, Vector3.right, Vector3.right, Vector3.down, Vector3.down, Vector3.down);
            Assert.AreEqual(0f, rest.ArmDown + rest.ArmForward + rest.Elbow + rest.Knee + rest.Hip, 1e-3f);
            var bent = GarmentCorrectives.Measure(Vector3.down, Vector3.down, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.down);
            Assert.AreEqual(1f, bent.ArmDown, 1e-3f);
            Assert.AreEqual(90f, bent.Elbow, 0.1f);
            Assert.AreEqual(90f, bent.Knee, 0.1f);
            Assert.AreEqual(90f, bent.Hip, 0.1f);
        }

        [Test]
        public void Mask_GreenHidesClothes_RedHidesSkin()
        {
            // Lewy teksel: tylko skóra (R); prawy: skóra i ubrania (R, G).
            var jacket = LayerField.FromPixels(0, 0, null, 2, 1, new byte[] { 255, 0, 0, 255, 255, 255, 0, 255 });
            var stack = new LayerStack(new[] { null, jacket });
            var edge = new Vector2(0.25f, 0.5f);
            var middle = new Vector2(0.75f, 0.5f);
            Assert.IsTrue(stack.HiddenAt(-1, edge), "skóra przy brzegu schowana");
            Assert.IsFalse(stack.HiddenAt(0, edge), "sweter przy brzegu widać");
            Assert.IsTrue(stack.HiddenAt(0, middle));
        }

        [Test]
        public void Catalog_CutPiecesHaveMaskShapesAndColours()
        {
            var catalog = ItemCatalogBuilder.Build();
            Assert.AreEqual(ItemCatalogBuilder.Outfits.Length, catalog.OutfitLoadouts.Count);
            for (int i = 0; i < catalog.OutfitLoadouts.Count; i++)
            {
                var worn = catalog.OutfitLoadouts[i].Entries.Select(e => (ClothingDefinition)e.Wearable).ToList();
                Assert.AreEqual(ItemCatalogBuilder.Outfits[i].WearsJacket ? 5 : 4, worn.Count);
                foreach (var d in worn)
                {
                    Assert.IsNotNull(d.LayerData?.BodyMask, d.Id + ": maska");
                    Assert.IsTrue(d.LayerData.Cloth, d.Id);
                    var meshes = d.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMesh).ToList();
                    if (d.Id == "kroj_buty" || d.Id == "kroj_rekawiczki")
                        Assert.IsTrue(meshes.Any(m => m.boneWeights.Length == m.vertexCount && m.vertexCount > 0), d.Id);
                    else Assert.IsTrue(meshes.Any(m => Enumerable.Range(0, m.blendShapeCount)
                        .Any(s => GarmentCorrectives.TryParse(m.GetBlendShapeName(s), out _))), d.Id + ": klucze korekcyjne");
                    foreach (var r in d.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var piece = d.PieceColors.Find(p => p.Mesh == r.name);
                        Assert.IsNotNull(piece, $"{d.Id}: brak kolorów siatki {r.name}");
                        Assert.GreaterOrEqual(piece.Slots.Count, r.sharedMesh.subMeshCount, r.name);
                    }
                    Assert.IsFalse(d.LayerData.IsDetail(meshes.OrderByDescending(m => m.bounds.size.magnitude).First()), d.Id + ": główna siatka to tkanina");
                }
            }
        }

        [Test]
        public void Trousers_GoUnderSweater_EvenWhenPutOnLater()
        {
            foreach (var set in ItemCatalogBuilder.Build().OutfitLoadouts)
            {
                WearableDefinition trousers = set.Entries[0].Wearable, sweater = set.Entries[1].Wearable;
                float sweaterRank = WornSet.RankOf(sweater);
                Assert.Less(LayerOrder.KeyForNew(new[] { (1f, sweaterRank, false) }, WornSet.RankOf(trousers)), 1f, set.name);
            }
        }

        [Test]
        public void Figures_ThreeDifferentBodies_OnePerOutfit()
        {
            var figures = ClothingSceneBuilder.Figures;
            Assert.AreEqual(3, figures.Length);
            Assert.AreEqual(ItemCatalogBuilder.Outfits.Length, figures.Length);
            float Leg(BodyProportions p) => p.ThighLength + p.ShinLength;
            Assert.Greater(Leg(figures[0].Start), Leg(figures[1].Start));
            Assert.Greater(Leg(figures[1].Start), Leg(figures[2].Start));
            Assert.Less(figures[0].Start.ChestWidth, figures[1].Start.ChestWidth);
            Assert.Less(figures[1].Start.ChestWidth, figures[2].Start.ChestWidth);
            CollectionAssert.Contains(TestGymBuilder.AllScenePaths, ClothingSceneBuilder.ScenePath);
        }

        [Test]
        public void Poses_CycleVisitsAll_AndWraps()
        {
            for (int i = 0; i < OutfitPoses.All.Length; i++)
                Assert.AreEqual(OutfitPoses.All[i].Name, OutfitPoses.At(i * 3f + 0.1f, 2f, 1f).Name);
            Assert.AreEqual(OutfitPoses.All[0].Name, OutfitPoses.At(OutfitPoses.All.Length * 3f + 0.1f, 2f, 1f).Name);
        }

        [Test]
        public void SaveMesh_OverExisting_KeepsNewVerticesOnDisk()
        {
            // Siatka z wagami kości: podmiana FBX przy tej samej liczbie wierzchołków zostawiała w pliku stare wierzchołki pod nowymi trójkątami.
            const string name = "Test_PodmianaSiatki";
            string path = null;
            Mesh Make(float z) => new Mesh
            {
                name = name, vertices = new[] { new Vector3(0, 0, z), new Vector3(1, 0, z), new Vector3(0, 1, z) }, triangles = new[] { 0, 1, 2 },
                boneWeights = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, 3).ToArray(), bindposes = new[] { Matrix4x4.identity },
            };
            try
            {
                path = AssetDatabase.GetAssetPath(BodyMeshBinder.SaveMesh(Make(0f)));
                AssetDatabase.SaveAssets();
                Resources.UnloadAsset(AssetDatabase.LoadAssetAtPath<Mesh>(path));
                string guid = AssetDatabase.AssetPathToGUID(path);
                BodyMeshBinder.SaveMesh(Make(5f));
                AssetDatabase.SaveAssets();
                Resources.UnloadAsset(AssetDatabase.LoadAssetAtPath<Mesh>(path));
                Assert.AreEqual(5f, AssetDatabase.LoadAssetAtPath<Mesh>(path).vertices[0].z, 1e-5f);
                Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));
            }
            finally { if (path != null) AssetDatabase.DeleteAsset(path); }
        }
    }
}
