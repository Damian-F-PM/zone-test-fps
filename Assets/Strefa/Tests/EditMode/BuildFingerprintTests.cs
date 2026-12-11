using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Strefa.Editor.Building;

namespace Strefa.Tests
{
    public class BuildFingerprintTests
    {
        private static KeyValuePair<string, byte[]> F(string path, string text) =>
            new KeyValuePair<string, byte[]>(path, Encoding.UTF8.GetBytes(text));

        [Test]
        public void SameInput_SameFingerprint_OrderIrrelevant()
        {
            var a = BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "class A {}"), F("Editor/B.cs", "class B {}") });
            var b = BuildFingerprint.Compute(new[] { F("Editor/B.cs", "class B {}"), F("Runtime/A.cs", "class A {}") });
            Assert.AreEqual(a, b);
        }

        [Test]
        public void WindowsLineEndingsAndSeparators_DoNotChangeFingerprint()
        {
            var unix = BuildFingerprint.Compute(new[] { F("Runtime/Doors/A.cs", "a\nb\n"), F("Runtime/Doors/A.cs.meta", "guid: 1\n") });
            var windows = BuildFingerprint.Compute(new[] { F("Runtime\\Doors\\A.cs", "a\r\nb\r\n"), F("Runtime\\Doors\\A.cs.meta", "guid: 1\r\n") });
            Assert.AreEqual(unix, windows);
        }

        [Test]
        public void BinaryFiles_KeepCarriageReturns()
        {
            var a = BuildFingerprint.Compute(new[] { F("Art/m.fbx", "x\r\ny") });
            var b = BuildFingerprint.Compute(new[] { F("Art/m.fbx", "x\ny") });
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void ChangedContentOrNewFile_ChangesFingerprint()
        {
            var baseline = BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "class A {}") });
            Assert.AreNotEqual(baseline, BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "class A { int x; }") }));
            Assert.AreNotEqual(baseline, BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "class A {}"), F("Runtime/B.cs", "") }));
            Assert.AreNotEqual(baseline, BuildFingerprint.Compute(new[] { F("Runtime/A2.cs", "class A {}") }), "Zmiana nazwy pliku");
        }

        [Test]
        public void ContentCannotShiftAcrossFileBoundary()
        {
            var a = BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "ab"), F("Runtime/B.cs", "c") });
            var b = BuildFingerprint.Compute(new[] { F("Runtime/A.cs", "a"), F("Runtime/B.cs", "bc") });
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void MapsAreNotSceneInputs()
        {
            Assert.IsTrue(BuildFingerprint.IsExcluded("Art/Maps/Przyklad/drogi.geojson"));
            Assert.IsTrue(BuildFingerprint.IsExcluded("Art\\Maps.meta"));
            Assert.IsFalse(BuildFingerprint.IsExcluded("Art/Characters/BaseBody/BaseBody.fbx"));
        }
    }
}
