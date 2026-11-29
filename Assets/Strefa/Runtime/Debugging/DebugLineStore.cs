using System.Collections.Generic;

namespace Strefa.Debugging
{
    /// <summary>Uporządkowany zbiór linii nakładki debugowej (klucz → wartość, kolejność wstawiania).</summary>
    public sealed class DebugLineStore
    {
        public readonly struct Line
        {
            public readonly string Key;
            public readonly string Value;
            public Line(string key, string value) { Key = key; Value = value; }
        }

        private readonly List<Line> _lines = new List<Line>();

        public IReadOnlyList<Line> Lines => _lines;

        public void Set(string key, string value)
        {
            int index = IndexOf(key);
            if (index >= 0) _lines[index] = new Line(key, value);
            else _lines.Add(new Line(key, value));
        }

        public void Remove(string key)
        {
            int index = IndexOf(key);
            if (index >= 0) _lines.RemoveAt(index);
        }

        public void Clear() => _lines.Clear();

        private int IndexOf(string key)
        {
            for (int i = 0; i < _lines.Count; i++)
                if (_lines[i].Key == key) return i;
            return -1;
        }
    }
}
