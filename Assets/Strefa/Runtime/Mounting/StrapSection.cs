using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>
    /// Układ przekroju: płaszczyzna prostopadła do osi <see cref="Axis"/> przez <see cref="Origin"/>,
    /// osie 2D: x = <see cref="Right"/>, y = <see cref="Up"/>. Kąt wokół osi: 0° = góra, 90° = prawo, 180° = dół, 270° = lewo.
    /// </summary>
    public readonly struct SectionFrame
    {
        public readonly Vector3 Origin, Axis, Up, Right;

        public SectionFrame(Vector3 origin, Vector3 axis, Vector3 up)
        {
            Origin = origin;
            Axis = axis.sqrMagnitude > 1e-12f ? axis.normalized : Vector3.forward;
            Up = Vector3.ProjectOnPlane(up, Axis);
            if (Up.sqrMagnitude < 1e-10f) Up = Vector3.ProjectOnPlane(Vector3.up, Axis);
            if (Up.sqrMagnitude < 1e-10f) Up = Vector3.ProjectOnPlane(Vector3.right, Axis);
            Up = Up.normalized;
            Right = Vector3.Cross(Up, Axis);
        }

        public SectionFrame At(float along) => new SectionFrame(Origin + Axis * along, Axis, Up);
        public float Along(Vector3 p) => Vector3.Dot(p - Origin, Axis);
        public Vector2 To2D(Vector3 p) { var d = p - Origin; return new Vector2(Vector3.Dot(d, Right), Vector3.Dot(d, Up)); }
        public Vector3 To3D(Vector2 p, float along = 0f) => Origin + Right * p.x + Up * p.y + Axis * along;
        public Vector3 Direction3D(Vector2 d) => Right * d.x + Up * d.y;

        /// <summary>Kierunek w przekroju dla kąta wokół osi (0° = góra, 90° = prawo).</summary>
        public static Vector2 AngleDirection(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }
    }

    /// <summary>Przekrój w cienkim plasterku: punkty siatek blisko płaszczyzny → otoczka wypukła → obrys opaski.</summary>
    public static class StrapSection
    {
        /// <summary>Punkty z plasterka grubości 2 × <paramref name="halfThickness"/> rzutowane na płaszczyznę przekroju.</summary>
        public static List<Vector2> Slice(IReadOnlyList<Vector3> points, SectionFrame frame, float halfThickness)
        {
            var result = new List<Vector2>();
            foreach (var p in points)
                if (Mathf.Abs(frame.Along(p)) <= halfThickness) result.Add(frame.To2D(p));
            return result;
        }

        /// <summary>Otoczka wypukła przekroju (pusta, gdy w plasterku nic nie ma).</summary>
        public static List<Vector2> Hull(IReadOnlyList<Vector3> points, SectionFrame frame, float halfThickness) =>
            Hull2D.Compute(Slice(points, frame, halfThickness));

        /// <summary>Obrys opaski: otoczka przekroju powiększona o <paramref name="clearance"/> (null, gdy w plasterku nic nie ma).</summary>
        public static Loop2D Loop(IReadOnlyList<Vector3> points, SectionFrame frame, float halfThickness, float clearance)
        {
            var hull = Hull(points, frame, halfThickness);
            return hull.Count == 0 ? null : Hull2D.Inflate(hull, clearance);
        }
    }
}
