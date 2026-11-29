using System.Collections.Generic;
using NUnit.Framework;
using Strefa.Editor.Building;
using UnityEngine;

namespace Strefa.Tests
{
    public class WallBuilderTests
    {
        [Test]
        public void NoOpenings_SinglePiece()
        {
            var pieces = WallBuilder.Pieces(4f, 3f, null);
            Assert.AreEqual(1, pieces.Count);
            Assert.AreEqual(new Rect(0, 0, 4, 3), pieces[0]);
        }

        [Test]
        public void Door_ProducesLeftRightAndLintel()
        {
            var pieces = WallBuilder.Pieces(4f, 3f, new[] { new Opening(2f, 1f, 0f, 2f) });
            Assert.AreEqual(3, pieces.Count);
            Assert.Contains(new Rect(0f, 0f, 1.5f, 3f), pieces);
            Assert.Contains(new Rect(1.5f, 2f, 1f, 1f), pieces);
            Assert.Contains(new Rect(2.5f, 0f, 1.5f, 3f), pieces);
        }

        [Test]
        public void Window_ProducesSillPiece()
        {
            var pieces = WallBuilder.Pieces(4f, 3f, new[] { new Opening(2f, 1f, 1f, 2f) });
            Assert.AreEqual(4, pieces.Count);
            Assert.Contains(new Rect(1.5f, 0f, 1f, 1f), pieces);
        }

        [Test]
        public void OpeningAtEdge_NoZeroWidthPieces()
        {
            var pieces = WallBuilder.Pieces(4f, 3f, new[] { new Opening(0f, 1f, 0f, 2f), new Opening(4f, 1f, 0f, 2f) });
            foreach (var p in pieces)
            {
                Assert.Greater(p.width, 0.0005f);
                Assert.Greater(p.height, 0.0005f);
            }
        }

        [Test]
        public void PiecesNeverOverlapOpenings()
        {
            var openings = new List<Opening> { new Opening(1f, 0.8f, 0f, 2f), new Opening(3f, 1f, 0.5f, 1.5f), new Opening(5f, 1f, 1.5f, 2.5f) };
            var pieces = WallBuilder.Pieces(6f, 3f, openings);
            foreach (var o in openings)
            {
                var hole = new Rect(o.CenterX - o.Width / 2f + 0.001f, o.Bottom + 0.001f, o.Width - 0.002f, o.Top - o.Bottom - 0.002f);
                foreach (var p in pieces) Assert.IsFalse(p.Overlaps(hole), $"Kawałek {p} nachodzi na otwór {hole}");
            }
        }
    }
}
