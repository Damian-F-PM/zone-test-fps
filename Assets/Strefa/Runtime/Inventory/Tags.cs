using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Tagi hierarchiczne zapisane kropkami, np. "Magazine.Rifle.STANAG".
    /// Tag jest „pod” rodzicem, gdy jest mu równy albo zaczyna się od rodzica i kropki.
    /// </summary>
    public static class TagPath
    {
        public static bool IsUnder(string tag, string parent)
        {
            if (string.IsNullOrEmpty(tag) || string.IsNullOrEmpty(parent)) return false;
            if (tag.Length == parent.Length) return string.Equals(tag, parent, StringComparison.Ordinal);
            return tag.Length > parent.Length
                && tag[parent.Length] == '.'
                && tag.StartsWith(parent, StringComparison.Ordinal);
        }

        /// <summary>Niepusty, bez spacji, bez pustych członów ("A..B", ".A", "A.").</summary>
        public static bool IsValid(string tag)
        {
            if (string.IsNullOrEmpty(tag) || tag[0] == '.' || tag[tag.Length - 1] == '.') return false;
            for (int i = 0; i < tag.Length; i++)
            {
                char c = tag[i];
                if (char.IsWhiteSpace(c)) return false;
                if (c == '.' && tag[i - 1] == '.') return false;
            }
            return true;
        }
    }

    /// <summary>Zbiór tagów przedmiotu.</summary>
    [Serializable]
    public sealed class TagSet : IEnumerable<string>
    {
        [SerializeField] private List<string> tags = new List<string>();

        public TagSet() { }
        public TagSet(params string[] values) { foreach (var v in values) Add(v); }

        public int Count => tags.Count;

        public void Add(string tag)
        {
            if (string.IsNullOrEmpty(tag) || tags.Contains(tag)) return;
            tags.Add(tag);
        }

        /// <summary>True, gdy któryś tag jest równy zapytaniu albo leży pod nim (zapytanie "Magazine" pasuje do "Magazine.Rifle.STANAG").</summary>
        public bool Has(string query)
        {
            for (int i = 0; i < tags.Count; i++)
                if (TagPath.IsUnder(tags[i], query)) return true;
            return false;
        }

        public IEnumerator<string> GetEnumerator() => tags.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => string.Join(", ", tags);
    }

    /// <summary>
    /// Filtr tagów: przedmiot pasuje, gdy ma któryś z tagów <see cref="Any"/> (pusta lista = każdy)
    /// i nie ma żadnego z <see cref="None"/>.
    /// </summary>
    [Serializable]
    public sealed class TagFilter
    {
        [Tooltip("Przedmiot musi mieć któryś z tych tagów (lub tag pod nim). Pusto = każdy przedmiot.")]
        public List<string> Any = new List<string>();
        [Tooltip("Przedmiot nie może mieć żadnego z tych tagów.")]
        public List<string> None = new List<string>();

        public TagFilter() { }
        public static TagFilter Of(params string[] any) => new TagFilter { Any = new List<string>(any) };
        public TagFilter Except(params string[] none) { None.AddRange(none); return this; }

        public bool IsEmpty => Any.Count == 0 && None.Count == 0;

        public bool Matches(TagSet set)
        {
            if (set == null) return Any.Count == 0;
            for (int i = 0; i < None.Count; i++)
                if (set.Has(None[i])) return false;
            if (Any.Count == 0) return true;
            for (int i = 0; i < Any.Count; i++)
                if (set.Has(Any[i])) return true;
            return false;
        }

        public IEnumerable<string> AllTags()
        {
            foreach (var t in Any) yield return t;
            foreach (var t in None) yield return t;
        }

        public override string ToString()
        {
            string any = Any.Count == 0 ? "wszystko" : string.Join(" | ", Any);
            return None.Count == 0 ? any : $"{any} bez {string.Join(", ", None)}";
        }
    }
}
