using NUnit.Framework;
using Strefa.Debugging;

namespace Strefa.Tests
{
    public class DebugLineStoreTests
    {
        [Test]
        public void Set_NewKey_AppendsInOrder()
        {
            var store = new DebugLineStore();
            store.Set("a", "1");
            store.Set("b", "2");
            Assert.AreEqual(2, store.Lines.Count);
            Assert.AreEqual("a", store.Lines[0].Key);
            Assert.AreEqual("b", store.Lines[1].Key);
        }

        [Test]
        public void Set_ExistingKey_UpdatesInPlace()
        {
            var store = new DebugLineStore();
            store.Set("a", "1");
            store.Set("b", "2");
            store.Set("a", "3");
            Assert.AreEqual(2, store.Lines.Count);
            Assert.AreEqual("a", store.Lines[0].Key);
            Assert.AreEqual("3", store.Lines[0].Value);
        }

        [Test]
        public void Remove_MissingKey_DoesNotThrow()
        {
            var store = new DebugLineStore();
            Assert.DoesNotThrow(() => store.Remove("missing"));
            store.Set("a", "1");
            store.Remove("a");
            Assert.AreEqual(0, store.Lines.Count);
        }
    }
}
