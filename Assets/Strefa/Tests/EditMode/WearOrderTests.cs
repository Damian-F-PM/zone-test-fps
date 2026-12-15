using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>
    /// Kolejność ubierania na zestawie (warstwy dynamiczne, Damian 15.12): koszula pod kurtką niezależnie od kolejności zakładania,
    /// plecak zawsze ostatni, oporządzenie można wsunąć pod kurtkę (wtedy liczy się kolejność przy zakrywaniu kieszeni).
    /// </summary>
    public class WearOrderTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a);
        }

        private ItemInstance New(string id) => _c.Get<ItemDefinition>(id).CreateItem();
        private static string[] Ids(WornSet w) => w.Layered.Select(i => i.Definition.Id).ToArray();

        [Test]
        public void Layered_FollowsRanks_NotWearingOrder_BackpackLast()
        {
            var w = new WornSet();
            foreach (var id in new[] { "backpack_small", "chest_rig", "jacket", "shirt" }) Assert.IsTrue(w.TryWear(New(id)), id);
            CollectionAssert.AreEqual(new[] { "shirt", "jacket", "chest_rig", "backpack_small" }, Ids(w));
            Assert.AreEqual(0, w.LayerIndexOf(w.Items.First(i => i.Definition.Id == "shirt")));
        }

        [Test]
        public void MoveLayer_VestUnderJacket_CoversPouches_BackpackStaysLast()
        {
            var w = new WornSet();
            var shirt = New("shirt"); var jacket = New("jacket"); var rig = New("chest_rig"); var pack = New("backpack_small");
            foreach (var i in new[] { shirt, jacket, rig, pack }) Assert.IsTrue(w.TryWear(i));
            Assert.IsFalse(w.IsCovered(rig, BodyZone.Chest), "chest rig na kurtce: ładownice pod ręką");
            Assert.IsTrue(w.IsCovered(shirt, BodyZone.Chest), "kieszeń koszuli pod kurtką");

            Assert.IsTrue(w.MoveLayer(rig, -1));
            CollectionAssert.AreEqual(new[] { "shirt", "chest_rig", "jacket", "backpack_small" }, Ids(w));
            Assert.IsTrue(w.IsCovered(rig, BodyZone.Chest), "pod zapiętą kurtką: zakryte");
            Assert.IsFalse(w.IsCovered(jacket, BodyZone.Chest), "kurtka na wierzchu");
            Assert.IsTrue(w.IsCovered(shirt, BodyZone.Chest), "koszula dalej pod spodem");

            Assert.IsFalse(w.MoveLayer(pack, -1), "plecak nie zmienia miejsca");
            Assert.IsFalse(w.MoveLayer(jacket, 1), "nic nie wchodzi za plecak");
            Assert.AreEqual("backpack_small", Ids(w).Last());
        }

        [Test]
        public void CycleInward_WrapsFromBottomToTop()
        {
            var w = new WornSet();
            var shirt = New("shirt"); var jacket = New("jacket"); var rig = New("chest_rig");
            foreach (var i in new[] { shirt, jacket, rig }) w.TryWear(i);
            Assert.IsTrue(w.CycleInward(shirt), "koszula ze spodu na wierzch");
            CollectionAssert.AreEqual(new[] { "jacket", "chest_rig", "shirt" }, Ids(w));
            Assert.IsTrue(w.CycleInward(shirt));
            CollectionAssert.AreEqual(new[] { "jacket", "shirt", "chest_rig" }, Ids(w));
        }

        [Test]
        public void OpenJacketOverVest_VeilsNotCovers_EvenAfterReorder()
        {
            var w = new WornSet();
            var rig = New("chest_rig"); var open = New("jacket_open");
            w.TryWear(New("shirt")); w.TryWear(rig); w.TryWear(open);
            CollectionAssert.AreEqual(new[] { "shirt", "chest_rig", "jacket_open" }, Ids(w), "okrycie wierzchnie domyślnie na oporządzeniu");
            Assert.IsTrue(w.MoveLayer(open, -1));
            Assert.IsTrue(w.MoveLayer(open, 1));
            Assert.IsFalse(w.IsCovered(rig, BodyZone.Chest), "rozpięta kurtka tylko zasłania");
        }

        [Test]
        public void TakeOff_ForgetsOrder_AndWearingAgainUsesRank()
        {
            var w = new WornSet();
            var shirt = New("shirt"); var jacket = New("jacket"); var rig = New("chest_rig");
            foreach (var i in new[] { shirt, jacket, rig }) w.TryWear(i);
            w.MoveLayer(rig, -1);
            Assert.IsTrue(w.Remove(rig));
            Assert.IsFalse(w.IsReordered(rig));
            w.TryWear(rig);
            CollectionAssert.AreEqual(new[] { "shirt", "jacket", "chest_rig" }, Ids(w));
        }

        [Test]
        public void GeneratorItems_HaveLayerData_AndOrderMenuAppearsWithTwoWorn()
        {
            foreach (var id in ItemCatalogBuilder.GeneratorLayerIds)
            {
                var d = _c.Get<ClothingDefinition>(id);
                Assert.IsNotNull(d, id);
                Assert.AreEqual(ItemCatalogBuilder.GeneratorCategory, d.Category, id);
                Assert.IsNotNull(d.LayerData.HeightMap, $"{id}: mapa wysokości z generatora");
                Assert.IsNotNull(d.LayerData.BodyMask, $"{id}: maska ciała z generatora");
                Assert.IsTrue(d.LayerData.HeightMap.isReadable, $"{id}: mapa czytelna (LayerMapImport)");
                Assert.AreEqual(2, d.LayerData.BodyUvChannel);
            }
            // Kurtka rozpięta ma wariant „rozwarcie”: mapy, kanał UV z opisu i klucz kształtu w prefabie (BodyMeshBinder go przenosi).
            var open = _c.Get<WearableDefinition>("gen_jacket_open");
            Assert.IsTrue(open.LayerData.Open.IsSet, "mapy .rozwarcie.*");
            Assert.AreNotSame(open.LayerData.HeightMap, open.LayerData.Open.HeightMap);
            Assert.AreEqual(3, open.LayerData.Open.BodyUvChannel);
            Assert.IsNotNull(open.Model, "prefab kurtki rozpiętej");
            var smrs = open.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(smrs.Any(r => r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("rozwarcie") >= 0), "klucz kształtu rozwarcie w prefabie");
            var uv3 = new System.Collections.Generic.List<Vector2>();
            var main = smrs.First(r => r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("rozwarcie") >= 0).sharedMesh;
            main.GetUVs(3, uv3);
            Assert.AreEqual(main.vertexCount, uv3.Count, "kanał UVCiala_rozwarcie");
            Assert.IsFalse(_c.Get<WearableDefinition>("gen_jacket").LayerData.Open.IsSet, "zapinana kurtka bez wariantu");
            // Szynel: klucze korekcyjne rąk z opisu (obie ręce, 5 punktów) i w prefabie.
            var coat = _c.Get<WearableDefinition>("gen_greatcoat");
            Assert.AreEqual(2, coat.Correctives.Count, "korekty: dwie ręce");
            Assert.AreEqual(5, coat.Correctives[0].Points.Count);
            Assert.AreEqual(HumanBodyBones.LeftUpperArm, coat.Correctives[0].Bone);
            Assert.IsTrue(coat.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Any(r => r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("korekta_reka_L_gora") >= 0), "klucz korekcyjny w prefabie");
            var w = new WornSet();
            var wardrobe = _c.Items.OfType<WearableDefinition>().ToList();
            Assert.IsFalse(WardrobeMenu.Categories(wardrobe, w.Layered).Contains(WardrobeMenu.OrderCategory));
            w.TryWear(New("gen_shirt")); w.TryWear(New("gen_lbv88")); w.TryWear(New("backpack_small"));
            Assert.IsTrue(WardrobeMenu.Categories(wardrobe, w.Layered).Contains(WardrobeMenu.OrderCategory));
            var entries = WardrobeMenu.OrderEntries(w.Layered);
            Assert.AreEqual(2, entries.Count, "plecak nie jest do przestawiania");
            StringAssert.Contains("na wierzch", entries[0].Label);
            StringAssert.Contains("→", WardrobeMenu.OrderText(w.Layered));
        }
    }
}
