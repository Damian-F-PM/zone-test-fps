using NUnit.Framework;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    public class BackpackModelTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();
        [TearDown] public void TearDown() { foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a); }

        private static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(renderers, go.name + ": brak rendererów");
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        [Test]
        public void AllModelBackpacks_HaveModels()
        {
            foreach (var id in ItemCatalogBuilder.ModelBackpackIds)
            {
                var def = _c.Get<BackpackDefinition>(id);
                Assert.IsNotNull(def, id);
                Assert.IsNotNull(def.Model, id + ": brak modelu");
                Assert.IsNotEmpty(def.Compartments, id);
            }
        }

        [Test]
        public void LargeBackpacks_GoToGround_EvenEmpty()
        {
            foreach (var id in ItemCatalogBuilder.LargeBackpackIds)
            {
                var item = _c.Get<BackpackDefinition>(id).CreateItem();
                Assert.IsTrue(BackpackHandling.GoesToGround(item, 2f, 8f), id + ": duży plecak ma iść na ziemię");
            }
            var small = _c.Get<BackpackDefinition>("backpack_assault").CreateItem();
            Assert.IsFalse(BackpackHandling.GoesToGround(small, 2f, 8f), "Mały plecak zostaje w ręce");
            Assert.IsTrue(BackpackHandling.GoesToGround(small, 9f, 8f), "Przeładowany mały plecak też na ziemię");
        }

        [Test]
        public void Models_SitBehindChest_UpRight()
        {
            // Konwencja: pivot = kość Chest, worek za plecami (−Z), szelki sięgają przed klatkę (+Z), góra nad barkami.
            foreach (var id in ItemCatalogBuilder.ModelBackpackIds)
            {
                var go = GearModel.Create(_c.Get<BackpackDefinition>(id), null, null);
                try
                {
                    var b = Bounds(go);
                    Assert.Less(b.center.z, -0.05f, id + ": worek nie jest za plecami (zła oś przód–tył po imporcie?)");
                    Assert.Greater(b.max.z, 0.12f, id + ": szelki nie sięgają przed klatkę");
                    Assert.Greater(b.max.y, 0.25f, id + ": góra plecaka za nisko (zła oś pionowa po imporcie?)");
                    Assert.Less(b.min.y, -0.1f, id);
                    Assert.Less(Mathf.Abs(b.center.x), 0.02f, id + ": plecak nie jest symetryczny");
                    Assert.IsEmpty(go.GetComponentsInChildren<Collider>(), id + ": model nie powinien mieć kolizji");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void WornBackpack_UsesModelOnChest()
        {
            var root = Strefa.Editor.Building.MannequinBuilder.Build("Wearer", null);
            try
            {
                var animator = root.AddComponent<Animator>();
                var equipment = root.AddComponent<Equipment>();
                equipment.Configure(animator, null, null, _c.Mass);
                var pack = _c.Get<BackpackDefinition>("backpack_assault").CreateItem();
                Assert.IsTrue(equipment.TryWear(pack));
                var chest = Strefa.Editor.Building.MannequinBuilder.FindBone(root, HumanBodyBones.Chest);
                Assert.IsNotNull(Strefa.Editor.Building.MannequinBuilder.FindDeep(chest, "backpack_assault_Model"));
                Assert.IsNull(Strefa.Editor.Building.MannequinBuilder.FindDeep(chest, "backpack_assault_Back"), "Klocek zamiast modelu");
                foreach (var p in pack.GetState<ContainerState>().Pockets)
                    Assert.IsNotNull(equipment.AnchorOf(p), "Komora bez punktu kieszeni");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void BackpackOnGround_StandsOnFloor_FrontFacesPlusZ()
        {
            var item = _c.Get<BackpackDefinition>("backpack_zipperfox40").CreateItem();
            var world = WorldItem.Spawn(item, Vector3.zero, Quaternion.identity, null);
            try
            {
                var b = Bounds(world.transform.Find("Visual").gameObject);
                Assert.AreEqual(0f, b.min.y, 0.01f, "Spód plecaka na ziemi");
                Assert.AreEqual(0f, b.center.x, 0.01f);
                foreach (var r in world.GetComponentsInChildren<Renderer>())
                    Assert.IsFalse(r.name.EndsWith("_Harness"), "Szelki widoczne poza plecami");
            }
            finally { world.Release(); }
        }
    }
}
