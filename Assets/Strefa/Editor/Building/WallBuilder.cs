using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>Otwór w ścianie (drzwi, okno) w lokalnych współrzędnych ściany: X wzdłuż, Y w górę.</summary>
    public readonly struct Opening
    {
        public readonly float CenterX;
        public readonly float Width;
        public readonly float Bottom;
        public readonly float Top;

        public Opening(float centerX, float width, float bottom, float top)
        {
            CenterX = centerX; Width = width; Bottom = bottom; Top = top;
        }
    }

    /// <summary>Dzieli ścianę z otworami na prostokątne bloki i buduje je jako sześciany z kolizją.</summary>
    public static class WallBuilder
    {
        private const float Epsilon = 0.001f;

        public static List<Rect> Pieces(float length, float height, IReadOnlyList<Opening> openings)
        {
            var pieces = new List<Rect>();
            float cursor = 0f;
            foreach (var o in (openings ?? new Opening[0]).OrderBy(o => o.CenterX))
            {
                float x0 = Mathf.Clamp(o.CenterX - o.Width * 0.5f, 0f, length);
                float x1 = Mathf.Clamp(o.CenterX + o.Width * 0.5f, 0f, length);
                if (x1 - x0 < Epsilon) continue;

                if (x0 - cursor > Epsilon) pieces.Add(new Rect(cursor, 0f, x0 - cursor, height));
                float start = Mathf.Max(x0, cursor);
                if (x1 - start > Epsilon)
                {
                    float bottom = Mathf.Clamp(o.Bottom, 0f, height);
                    float top = Mathf.Clamp(o.Top, bottom, height);
                    if (bottom > Epsilon) pieces.Add(new Rect(start, 0f, x1 - start, bottom));
                    if (height - top > Epsilon) pieces.Add(new Rect(start, top, x1 - start, height - top));
                }
                cursor = Mathf.Max(cursor, x1);
            }
            if (length - cursor > Epsilon) pieces.Add(new Rect(cursor, 0f, length - cursor, height));
            return pieces;
        }

        /// <summary>Buduje ścianę jako dziecko <paramref name="parent"/>, biegnącą wzdłuż lokalnej osi X od punktu 0.</summary>
        public static GameObject Build(string name, Transform parent, float length, float height, float thickness,
            Material material, IReadOnlyList<Opening> openings = null)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            int i = 0;
            foreach (var r in Pieces(length, height, openings))
            {
                GreyboxFactory.Box($"{name}_{i++}", wall.transform,
                    new Vector3(r.x + r.width * 0.5f, r.y + r.height * 0.5f, 0f),
                    new Vector3(r.width, r.height, thickness), material);
            }
            return wall;
        }
    }
}
