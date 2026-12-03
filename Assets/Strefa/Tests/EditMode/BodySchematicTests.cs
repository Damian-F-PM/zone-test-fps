using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Schemat ciała pod H: punkty z położeń kieszeni, strony, rozsunięcie znaczników, kolumny opisów, krótka zawartość.</summary>
    public class BodySchematicTests
    {
        private static SchematicPocket P(int digit, int line, Vector3 local, params string[] contents) =>
            new SchematicPocket(digit, line, $"k{digit}", local, contents);

        [Test]
        public void Point_FromBodyPosition_LeftStaysLeft()
        {
            var left = BodySchematic.PointOf(new Vector3(-0.18f, 0.9f, 0.05f), 1.8f);
            Assert.AreEqual(-0.1f, left.x, 1e-4f, "widok od tyłu: lewa strona ciała po lewej");
            Assert.AreEqual(0.5f, left.y, 1e-4f);
            var clamped = BodySchematic.PointOf(new Vector3(3f, 5f, 0f), 1.8f);
            Assert.AreEqual(new Vector2(0.5f, 1f), clamped);
        }

        [Test]
        public void Layout_SidesAndBack()
        {
            var markers = BodySchematic.Layout(new[]
            {
                P(0, 1, new Vector3(-0.17f, 0.85f, 0.04f), "Wytrych"),       // lewe udo
                P(1, 1, new Vector3(0.17f, 0.85f, -0.10f), "Dokumenty"),     // prawa tylna kieszeń
                P(2, 2, new Vector3(0.05f, 1.30f, 0.20f), "STANAG", "STANAG"),
            }, 1.8f);
            Assert.AreEqual(-1, markers[0].Side);
            Assert.AreEqual(1, markers[1].Side);
            Assert.IsFalse(markers[0].Back);
            Assert.IsTrue(markers[1].Back, "kieszeń za osią ciała: znacznik pusty");
            Assert.AreEqual("V", markers[0].Key, "linia 1 bez numerów: cała pod V");
            Assert.AreEqual("3", markers[2].Key, "linia 2: sama cyfra, bez Alt");
            Assert.AreEqual("STANAG ×2", markers[2].Contents);
            foreach (var m in markers) Assert.Greater(Mathf.Abs(m.Label.x), 0.5f, "opis poza sylwetką");
        }

        [Test]
        public void Layout_OverlappingMarkersPushedApart()
        {
            var at = new Vector3(0.05f, 1.3f, 0.2f);
            var markers = BodySchematic.Layout(new[] { P(0, 2, at), P(1, 2, at), P(2, 2, at + new Vector3(0.01f, 0f, 0f)) }, 1.8f);
            for (int i = 0; i < markers.Count; i++)
                for (int j = i + 1; j < markers.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(markers[i].Point, markers[j].Point), BodySchematic.MinMarkerGap - 2e-3f);
        }

        [Test]
        public void Layout_LabelsInColumnDoNotOverlap_TopToBottom()
        {
            var list = new List<SchematicPocket>();
            for (int i = 0; i < 8; i++) list.Add(P(i, 1, new Vector3(0.15f, 1.0f + i * 0.01f, 0.1f), "x"));
            var markers = BodySchematic.Layout(list, 1.8f);
            var column = markers.Where(m => m.Side == 1).OrderByDescending(m => m.Label.y).ToList();
            Assert.AreEqual(8, column.Count);
            for (int i = 1; i < column.Count; i++)
                Assert.GreaterOrEqual(column[i - 1].Label.y - column[i].Label.y, BodySchematic.LabelGap - 1e-4f);
            // Kolejność opisów jak kolejność znaczników od góry (linie się nie krzyżują).
            var byPoint = markers.OrderByDescending(m => m.Point.y).Select(m => m.Pocket.Digit);
            CollectionAssert.AreEqual(byPoint, column.Select(m => m.Pocket.Digit));
            Assert.GreaterOrEqual(column.Last().Label.y, 0.03f - 1e-4f);
        }

        [Test]
        public void ContentsLine_GroupsAndLimits()
        {
            Assert.AreEqual("pusta", BodySchematic.ContentsLine(new string[0]));
            Assert.AreEqual("Woda ×2, Leki", BodySchematic.ContentsLine(new[] { "Woda", "Leki", "Woda" }));
            Assert.AreEqual("a, b, c, +3", BodySchematic.ContentsLine(new[] { "a", "b", "c", "d", "e", "e" }));
        }
    }
}
