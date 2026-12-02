using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Modele placeholderów z Blendera (ArtSource/Tools): łom, ubrania i kamizelki skórowane.</summary>
    public class PlaceholderModelTests
    {
        private ItemCatalog _c;

        [SetUp] public void SetUp() => _c = ItemCatalogBuilder.Build();
        [TearDown] public void TearDown() { foreach (var a in _c.AllAssets()) Object.DestroyImmediate(a); }

        private static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(renderers, go.name + ": brak rendererów");
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        [Test]
        public void Crowbar_ModelGripAtPivot_AlongZ()
        {
            var def = _c.Get<ItemDefinition>("crowbar_short");
            var component = def.FindComponent<ItemModelComponent>();
            if (component == null) Assert.Ignore("Brak Tool_Crowbar.fbx");
            var go = ItemModels.Create(def, null, null);
            try
            {
                var b = RendererBounds(go);
                Assert.Greater(b.size.z, 0.35f, "Łom wzdłuż +Z (ok. 42 cm po osi)");
                Assert.Less(b.size.x, 0.05f, "Pręt, nie klocek");
                Assert.Greater(b.max.z, 0.2f, "Pazur z przodu dłoni (+Z)");
                Assert.Less(b.min.z, -0.05f, "Dłuto za dłonią");
                Assert.Greater(b.max.y, 0.05f, "Gęsia szyjka zagięta do góry (+Y)");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Crowbar_OnGround_UsesModel()
        {
            var def = _c.Get<ItemDefinition>("crowbar_short");
            if (def.FindComponent<ItemModelComponent>() == null) Assert.Ignore("Brak Tool_Crowbar.fbx");
            var world = WorldItem.Spawn(def.CreateItem(), Vector3.zero, Quaternion.identity, null);
            try
            {
                Assert.IsFalse(world.IsContainer);
                Assert.Greater(world.LocalBounds.size.z, 0.35f, "Na ziemi model łomu, nie klocek 2×1");
                Assert.AreEqual(0f, world.LocalBounds.min.y, 0.001f, "Leży na ziemi");
            }
            finally { Object.DestroyImmediate(world.gameObject); }
        }

        [Test]
        public void SkinnedWearables_FollowPlayerBones_FrontStaysFront()
        {
            var model = BodyMeshBinder.LoadBaseBody();
            if (model == null) Assert.Ignore("Brak modelu ciała");
            var rigDef = _c.Get<WearableDefinition>("chest_rig");
            var shirtDef = _c.Get<WearableDefinition>("shirt");
            if (rigDef.Model == null || shirtDef.Model == null) Assert.Ignore("Prefaby ubrań jeszcze niewygenerowane (Strefa → Zbuduj scenę testową)");
            Assert.IsTrue(GearModel.IsSkinned(rigDef));
            var player = PlayerBuilder.Build(null, catalog: _c, bodyModel: model);
            try
            {
                var equipment = player.GetComponent<Equipment>();
                Assert.IsTrue(equipment.TryWear(shirtDef.CreateItem()));
                Assert.IsTrue(equipment.TryWear(rigDef.CreateItem()));
                var rig = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.StartsWith("chest_rig_"));
                foreach (var bone in rig.bones)
                    Assert.IsTrue(bone.IsChildOf(player.transform), $"{rig.name}: kość {bone.name} spoza gracza");
                // Chest rig ma ładownice tylko z przodu: po przepięciu środek siatki przed osią tułowia (+Z), nie za plecami.
                Assert.Greater(rig.sharedMesh.bounds.center.z, 0.05f, "Chest rig obrócony tyłem (zła konwersja osi)");
                Assert.IsNull(MannequinBuilder.FindDeep(player.transform, "chest_rig_Gear_Shell"), "Powłoka z kodu zamiast modelu");
                var shirt = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.StartsWith("shirt_"));
                Assert.AreEqual(shirtDef.Model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.vertexCount, shirt.sharedMesh.vertexCount);
            }
            finally
            {
                foreach (var r in player.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(r.sharedMesh);
                Object.DestroyImmediate(player);
            }
        }
    }
}
