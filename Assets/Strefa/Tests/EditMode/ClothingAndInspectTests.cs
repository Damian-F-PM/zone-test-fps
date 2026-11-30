using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.Editor.Building;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Player;
using UnityEngine;

namespace Strefa.Tests
{
    public class ClothingAndInspectTests
    {
        // --- Oglądanie plecaka w ręce ---

        [Test]
        public void Inspect_MovesWithinRange_ThenStepsOnPush()
        {
            var s = new InspectState();
            var range = new Vector2(14f, 16f);
            Assert.AreEqual(0, InspectSolver.Step(ref s, new Vector2(10f, 5f), range, 6f));
            Assert.AreEqual(10f, s.Offset.x, 1e-4f);
            Assert.AreEqual(0, InspectSolver.Step(ref s, new Vector2(8f, 0f), range, 6f), "4° pchnięcia to za mało");
            Assert.AreEqual(14f, s.Offset.x, 1e-4f);
            Assert.AreEqual(1, InspectSolver.Step(ref s, new Vector2(3f, 0f), range, 6f), "7° pchnięcia w prawo: krok");
            Assert.AreEqual(Vector2.zero, s.Offset, "Po kroku wzrok na środku");
            Assert.AreEqual(0, InspectSolver.Step(ref s, new Vector2(-19f, 0f), range, 6f));
            Assert.AreEqual(-1, InspectSolver.Step(ref s, new Vector2(-1f, 0f), range, 6f), "W lewo: krok -1");
        }

        [Test]
        public void Inspect_MovingBack_CancelsPush()
        {
            var s = new InspectState();
            var range = new Vector2(14f, 16f);
            InspectSolver.Step(ref s, new Vector2(18f, 0f), range, 6f); // pchnięcie 4°
            InspectSolver.Step(ref s, new Vector2(-2f, 0f), range, 6f); // wraca
            Assert.AreEqual(0, InspectSolver.Step(ref s, new Vector2(5f, 0f), range, 6f), "Pchnięcie zaczyna się od nowa");
        }

        [Test]
        public void PickPocket_OnlyFacesTowardEye()
        {
            var front = new GameObject("front").transform; front.position = new Vector3(0f, 1f, 0.5f); front.forward = Vector3.back;
            var side = new GameObject("side").transform; side.position = new Vector3(0.02f, 1f, 0.6f); side.forward = Vector3.forward;
            try
            {
                var eye = new Vector3(0f, 1.6f, 0f);
                var anchors = new List<Transform> { side, front };
                var look = (front.position - eye).normalized;
                Assert.AreEqual(1, WorldItem.PickPocket(eye, look, anchors, 9f), "Ściana tyłem do oka się nie liczy");
                Assert.AreEqual(-1, WorldItem.PickPocket(eye, Vector3.up, anchors, 9f));
            }
            finally { Object.DestroyImmediate(front.gameObject); Object.DestroyImmediate(side.gameObject); }
        }

        [Test]
        public void FaceNormal_PicksNearestFace()
        {
            var b = new Bounds(new Vector3(0f, 0.25f, 0f), new Vector3(0.3f, 0.5f, 0.2f));
            Assert.AreEqual(Vector3.forward, WorldItem.FaceNormal(b, new Vector3(0f, 0.2f, 0.1f)));
            Assert.AreEqual(Vector3.left, WorldItem.FaceNormal(b, new Vector3(-0.15f, 0.2f, 0f)));
            Assert.AreEqual(Vector3.up, WorldItem.FaceNormal(b, new Vector3(0f, 0.5f, 0.02f)));
        }

        // --- Warstwy ubrań z meshu ciała ---

        [Test]
        public void SnapToSurface_PutsPocketOnSurface()
        {
            // Walec o promieniu 0.1 wokół osi Y; kieszeń z przodu na wysokości 0.2.
            var surface = new List<Vector3>();
            for (int i = 0; i < 36; i++)
                for (int k = 0; k < 5; k++)
                {
                    float a = i * 10f * Mathf.Deg2Rad;
                    surface.Add(new Vector3(Mathf.Sin(a) * 0.1f, k * 0.1f, Mathf.Cos(a) * 0.1f));
                }
            var p = ClothingShell.SnapToSurface(new Vector3(0f, 0.2f, 0.3f), Vector3.up, surface, 0.04f);
            Assert.AreEqual(0.12f, p.z, 0.002f, "Środek kieszeni = powierzchnia + pół grubości");
            Assert.AreEqual(0.2f, p.y, 1e-4f);
        }

        [Test]
        public void ZoneOf_TorsoSplitsFrontAndBack_ShouldersAreArms()
        {
            Assert.AreEqual(BodyZone.Chest, ClothingShell.ZoneOf(HumanBodyBones.UpperChest, Vector3.forward));
            Assert.AreEqual(BodyZone.Back, ClothingShell.ZoneOf(HumanBodyBones.Chest, Vector3.back));
            Assert.AreEqual(BodyZone.Abdomen, ClothingShell.ZoneOf(HumanBodyBones.Spine, Vector3.forward));
            Assert.AreEqual(BodyZone.LeftArm, ClothingShell.ZoneOf(HumanBodyBones.LeftShoulder, Vector3.up));
            Assert.AreEqual(BodyZone.Hands, ClothingShell.ZoneOf(HumanBodyBones.RightIndexDistal, Vector3.up));
        }

        [Test]
        public void WornClothes_AreThinShellsOverBody()
        {
            var model = BodyMeshBinder.LoadBaseBody();
            if (model == null) Assert.Ignore("Brak modelu ciała");
            var catalog = ItemCatalogBuilder.Build();
            var player = PlayerBuilder.Build(null, catalog: catalog, bodyModel: model);
            try
            {
                var equipment = player.GetComponent<Equipment>();
                var shirt = catalog.Get<WearableDefinition>("shirt").CreateItem();
                Assert.IsTrue(equipment.TryWear(shirt));
                var shells = player.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.StartsWith("shirt_")).ToList();
                Assert.IsNotEmpty(shells, "Koszula bez warstwy z meshu ciała");
                Assert.IsNull(MannequinBuilder.FindDeep(player.transform, "shirt_Chest_Chest"), "Klocek zamiast warstwy");

                // Warstwa leży tuż nad skórą: bryła niewiele większa niż ciała w tych samych strefach.
                var body = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "BaseBody");
                var shellBounds = shells[0].sharedMesh.bounds;
                Assert.Less(shellBounds.size.z, body.sharedMesh.bounds.size.z + 0.05f, "Koszula zbyt gruba (bulky)");

                var carrier = catalog.Get<WearableDefinition>("plate_carrier").CreateItem();
                Assert.IsTrue(equipment.TryWear(carrier));
                var plate = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.StartsWith("plate_carrier_"));
                Assert.Less(plate.sharedMesh.bounds.max.z, 0.22f, "Kamizelka wystaje za daleko przed klatkę");
            }
            finally
            {
                foreach (var r in player.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(r.sharedMesh);
                Object.DestroyImmediate(player);
                foreach (var a in catalog.AllAssets()) Object.DestroyImmediate(a);
            }
        }
    }
}
