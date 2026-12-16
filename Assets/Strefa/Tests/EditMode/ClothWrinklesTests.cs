using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Fałdy ubrań w ruchu (generator: sekcja normalne): kąty stawów, wagi smoothstep i wagi slotów shadera.</summary>
    public class ClothWrinklesTests
    {
        private static void Near(Vector4 expected, Vector4 actual, string message = null)
        {
            for (int i = 0; i < 4; i++) Assert.AreEqual(expected[i], actual[i], 1e-5f, $"{message} [{i}] {actual}");
        }

        private static WrinkleEntry Elbow() => new WrinkleEntry
        {
            Id = "lokiec", Kind = WrinkleKind.Bend, ChannelLeft = 0, ChannelRight = 1, Angle0 = 0f, Angle1 = 90f,
            BonesLeft = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand },
            BonesRight = new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand },
        };

        private static WrinkleEntry Knee() => new WrinkleEntry
        {
            Id = "kolano", Kind = WrinkleKind.Bend, ChannelLeft = 2, ChannelRight = 3, Angle0 = 0f, Angle1 = 90f,
        };

        private static WrinkleEntry ArmUp() => new WrinkleEntry
        {
            Id = "reka_w_gore", Kind = WrinkleKind.Raise, ChannelLeft = 0, ChannelRight = 1, Angle0 = 40f, Angle1 = 150f,
        };

        [Test]
        public void Bend_StraightLimbIsZero_RightAngleIsNinety()
        {
            Assert.AreEqual(0f, ClothWrinkles.BendAngle(Vector3.zero, Vector3.down * 0.3f, Vector3.down * 0.55f), 1e-3f);
            Assert.AreEqual(90f, ClothWrinkles.BendAngle(Vector3.zero, Vector3.down * 0.3f, new Vector3(0f, -0.3f, 0.25f)), 1e-3f);
            // Zgięcie łokcia o 45° (przedramię w górę i do przodu).
            Assert.AreEqual(45f, ClothWrinkles.BendAngle(Vector3.zero, Vector3.down, Vector3.down + new Vector3(0f, -1f, 1f)), 1e-3f);
            // Zerowy odcinek (kości w jednym punkcie): 0, bez NaN.
            Assert.AreEqual(0f, ClothWrinkles.BendAngle(Vector3.one, Vector3.one, Vector3.zero), 1e-3f);
        }

        [Test]
        public void Raise_PoseAIsForty_ArmUpIsOneEighty()
        {
            var up = Vector3.up;
            // Poza A: ramię 40° od pionu w dół.
            float a = 40f * Mathf.Deg2Rad;
            var shoulder = new Vector3(-0.2f, 1.4f, 0f);
            var elbow = shoulder + new Vector3(-Mathf.Sin(a), -Mathf.Cos(a), 0f) * 0.3f;
            Assert.AreEqual(40f, ClothWrinkles.RaiseAngle(shoulder, elbow, up), 1e-3f);
            Assert.AreEqual(0f, ClothWrinkles.RaiseAngle(shoulder, shoulder + Vector3.down * 0.3f, up), 1e-3f, "ręka wzdłuż ciała");
            Assert.AreEqual(90f, ClothWrinkles.RaiseAngle(shoulder, shoulder + Vector3.left * 0.3f, up), 1e-3f, "T-poza");
            Assert.AreEqual(180f, ClothWrinkles.RaiseAngle(shoulder, shoulder + Vector3.up * 0.3f, up), 1e-3f, "ręka w górę");
            // Postać pochylona (up = +Z): „w dół postaci” to −Z, nie −Y świata.
            Assert.AreEqual(0f, ClothWrinkles.RaiseAngle(Vector3.zero, Vector3.back, Vector3.forward), 1e-3f);
        }

        [Test]
        public void Angle_ByKind_AndTooFewPositionsIsZero()
        {
            var bent = new List<Vector3> { Vector3.zero, Vector3.down, Vector3.down + Vector3.forward };
            Assert.AreEqual(90f, ClothWrinkles.Angle(WrinkleKind.Bend, bent, Vector3.up), 1e-3f);
            Assert.AreEqual(0f, ClothWrinkles.Angle(WrinkleKind.Raise, bent, Vector3.up), 1e-3f, "uniesienie: tylko dwie pierwsze kości");
            Assert.AreEqual(0f, ClothWrinkles.Angle(WrinkleKind.Bend, new List<Vector3> { Vector3.zero, Vector3.up }, Vector3.up));
            Assert.AreEqual(0f, ClothWrinkles.Angle(WrinkleKind.Raise, null, Vector3.up));
            Assert.AreEqual(3, Elbow().RequiredBones);
            Assert.AreEqual(2, ArmUp().RequiredBones);
        }

        [Test]
        public void Smoothstep_EndsMiddleAndClamp()
        {
            Assert.AreEqual(0f, ClothWrinkles.Smoothstep01(0f), 1e-6f);
            Assert.AreEqual(0.5f, ClothWrinkles.Smoothstep01(0.5f), 1e-6f);
            Assert.AreEqual(1f, ClothWrinkles.Smoothstep01(1f), 1e-6f);
            Assert.AreEqual(0.15625f, ClothWrinkles.Smoothstep01(0.25f), 1e-6f); // 3·0,0625 − 2·0,015625
            Assert.AreEqual(0f, ClothWrinkles.Smoothstep01(-2f), 1e-6f);
            Assert.AreEqual(1f, ClothWrinkles.Smoothstep01(3f), 1e-6f);
        }

        [Test]
        public void Weight_FromAngleRange()
        {
            var elbow = Elbow();
            Assert.AreEqual(0f, ClothWrinkles.Weight(elbow, 0f), 1e-6f, "prosta ręka");
            Assert.AreEqual(0.5f, ClothWrinkles.Weight(elbow, 45f), 1e-6f);
            Assert.AreEqual(1f, ClothWrinkles.Weight(elbow, 90f), 1e-6f);
            Assert.AreEqual(1f, ClothWrinkles.Weight(elbow, 130f), 1e-6f, "powyżej kat_1: pełne");
            var up = ArmUp();
            Assert.AreEqual(0f, ClothWrinkles.Weight(up, 40f), 1e-6f, "poza A: bez zmarszczek uniesienia");
            Assert.AreEqual(0.5f, ClothWrinkles.Weight(up, 95f), 1e-6f);
            Assert.AreEqual(1f, ClothWrinkles.Weight(up, 180f), 1e-6f, "ręka w górę");
            // Zakres zdegenerowany: próg.
            Assert.AreEqual(0f, ClothWrinkles.Weight(10f, 20f, 20f));
            Assert.AreEqual(1f, ClothWrinkles.Weight(20f, 20f, 20f));
            Assert.AreEqual(0f, ClothWrinkles.Weight(null, 90f));
        }

        [Test]
        public void ChannelIndex_FromGeneratorLetters()
        {
            Assert.AreEqual(0, ClothWrinkles.ChannelIndex("R"));
            Assert.AreEqual(1, ClothWrinkles.ChannelIndex("G"));
            Assert.AreEqual(2, ClothWrinkles.ChannelIndex("b"));
            Assert.AreEqual(3, ClothWrinkles.ChannelIndex("A"));
            Assert.AreEqual(-1, ClothWrinkles.ChannelIndex("X"));
            Assert.AreEqual(-1, ClothWrinkles.ChannelIndex(""));
            Assert.AreEqual(-1, ClothWrinkles.ChannelIndex(null));
            Assert.AreEqual(-1, ClothWrinkles.ChannelIndex("  "));
            Assert.AreEqual(-1, ClothWrinkles.ChannelIndex("RG"));
            Assert.AreEqual(0, ClothWrinkles.ChannelIndex(" R "));
        }

        [Test]
        public void SlotWeight_SidesGoToTheirChannels()
        {
            Near(new Vector4(0.25f, 0.75f, 0f, 0f), ClothWrinkles.SlotWeight(0, 0.25f, 1, 0.75f));
            Near(new Vector4(0f, 0f, 1f, 0.5f), ClothWrinkles.SlotWeight(2, 1f, 3, 0.5f), "kolano: B lewa, A prawa");
            Near(new Vector4(0f, 0f, 0f, 0.5f), ClothWrinkles.SlotWeight(-1, 1f, 3, 0.5f), "strona bez kanału pominięta");
            Near(new Vector4(0.7f, 0f, 0f, 0f), ClothWrinkles.SlotWeight(0, 0.3f, 0, 0.4f), "ten sam kanał: suma");
            Near(Vector4.zero, ClothWrinkles.SlotWeight(5, 1f, -2, 1f));
        }

        [Test]
        public void SlotWeights_EntriesInOrder_RestZero()
        {
            var slots = new Vector4[ClothWrinkles.Slots];
            // Kurtka: łokieć + ręka w górę (oba w kanałach R/G), trzeci slot pusty.
            var entries = new List<WrinkleEntry> { Elbow(), ArmUp() };
            ClothWrinkles.SlotWeights(entries, new[] { 1f, 0.2f }, new[] { 0.5f, 0f }, slots);
            Near(new Vector4(1f, 0.5f, 0f, 0f), slots[0]);
            Near(new Vector4(0.2f, 0f, 0f, 0f), slots[1]);
            Near(Vector4.zero, slots[2]);

            // Spodnie: tylko kolano.
            ClothWrinkles.SlotWeights(new List<WrinkleEntry> { Knee() }, new[] { 0.3f }, new[] { 0.9f }, slots);
            Near(new Vector4(0f, 0f, 0.3f, 0.9f), slots[0]);
            Near(Vector4.zero, slots[1], "poprzednie wagi wyzerowane");
        }

        [Test]
        public void SlotWeights_NoEntriesOrTooManyOrMissingWeights()
        {
            var slots = new[] { Vector4.one, Vector4.one, Vector4.one };
            ClothWrinkles.SlotWeights(new List<WrinkleEntry>(), new float[0], new float[0], slots);
            foreach (var s in slots) Near(Vector4.zero, s, "brak wpisów: zero");
            ClothWrinkles.SlotWeights(null, null, null, slots);
            foreach (var s in slots) Near(Vector4.zero, s);

            // Czwarty wpis nie ma slotu w shaderze; brakująca waga strony = 0.
            var four = new List<WrinkleEntry> { Elbow(), Knee(), ArmUp(), Elbow() };
            var big = new Vector4[4];
            ClothWrinkles.SlotWeights(four, new[] { 1f, 1f, 1f, 1f }, new[] { 1f }, big);
            Near(new Vector4(1f, 1f, 0f, 0f), big[0]);
            Near(new Vector4(0f, 0f, 1f, 0f), big[1]);
            Near(new Vector4(1f, 0f, 0f, 0f), big[2]);
            Near(Vector4.zero, big[3]);
        }

        [Test]
        public void EndToEnd_BentLeftElbowRaisesLeftZoneOnly()
        {
            var e = Elbow();
            var left = new List<Vector3> { new Vector3(-0.2f, 1.4f, 0f), new Vector3(-0.2f, 1.1f, 0f), new Vector3(-0.2f, 1.1f, 0.25f) };
            var right = new List<Vector3> { new Vector3(0.2f, 1.4f, 0f), new Vector3(0.2f, 1.1f, 0f), new Vector3(0.2f, 0.85f, 0f) };
            float wl = ClothWrinkles.Weight(e, ClothWrinkles.Angle(e.Kind, left, Vector3.up));
            float wr = ClothWrinkles.Weight(e, ClothWrinkles.Angle(e.Kind, right, Vector3.up));
            var slots = new Vector4[ClothWrinkles.Slots];
            ClothWrinkles.SlotWeights(new List<WrinkleEntry> { e }, new[] { wl }, new[] { wr }, slots);
            Assert.AreEqual(1f, slots[0].x, 1e-4f, "lewy łokieć zgięty 90°: pełne zmarszczki w R");
            Assert.AreEqual(0f, slots[0].y, 1e-4f, "prawa ręka prosta");
        }

        [Test]
        public void WrinkleMaps_IsSetNeedsMaterialAndNormalMap()
        {
            var maps = new WrinkleMaps();
            Assert.IsFalse(maps.IsSet);
            Assert.IsFalse(maps.HasEntries);
        }
    }
}
