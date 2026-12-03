using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Panel MOLLE na modelu 3D: specyfikacja i macierz kości strefy (lokalne → świat) w tej klatce.</summary>
    public readonly struct MollePanelPose
    {
        public readonly MolleGridSpec Spec;
        public readonly Matrix4x4 BoneToWorld;
        public MollePanelPose(MolleGridSpec spec, Matrix4x4 boneToWorld) { Spec = spec; BoneToWorld = boneToWorld; }
    }

    /// <summary>Trafienie promienia w siatkę panelu.</summary>
    public readonly struct MolleSurfaceHit
    {
        public readonly string Panel;
        public readonly Vector2Int Cell;
        public readonly float Distance;
        public readonly Vector3 Point;
        public MolleSurfaceHit(string panel, Vector2Int cell, float distance, Vector3 point) { Panel = panel; Cell = cell; Distance = distance; Point = point; }
        public bool Valid => Panel != null;
        public override string ToString() => Valid ? $"{Panel}@{Cell.x},{Cell.y}" : "-";
    }

    /// <summary>
    /// Siatka MOLLE na modelu 3D (czysty C#): położenie komórek w świecie, widoczność panelu z danej strony
    /// (normalna na zewnątrz zwrócona do oka) i trafienie promienia kursora w komórkę. Panel trafia się tylko od frontu;
    /// z kilku paneli wygrywa najbliższy.
    /// </summary>
    public static class MolleSurface
    {
        /// <summary>Wektor jednej kolumny (w prawo, długość = rozstaw) w świecie.</summary>
        public static Vector3 ColumnStep(MolleGridSpec spec, Matrix4x4 m) => m.MultiplyVector(spec.Right.normalized * spec.Pitch.x);
        /// <summary>Wektor jednego rzędu w górę (długość = rozstaw) w świecie; rzędy rosną w dół.</summary>
        public static Vector3 RowStep(MolleGridSpec spec, Matrix4x4 m) => m.MultiplyVector(spec.Up.normalized * spec.Pitch.y);
        public static Vector3 Normal(MolleGridSpec spec, Matrix4x4 m) => m.MultiplyVector(spec.Normal).normalized;
        public static Vector3 Center(MolleGridSpec spec, Matrix4x4 m) => m.MultiplyPoint3x4(spec.LocalCenter);

        /// <summary>Środek prostokąta komórek (lewy górny róg + rozmiar) w świecie.</summary>
        public static Vector3 AreaCenter(MolleGridSpec spec, Matrix4x4 m, Vector2Int cell, Vector2Int size) =>
            m.MultiplyPoint3x4(spec.AreaCenter(cell, size));

        /// <summary>Czy panel widać z punktu <paramref name="eye"/> (oko przed panelem, nie za nim).</summary>
        public static bool Facing(MolleGridSpec spec, Matrix4x4 m, Vector3 eye) =>
            Vector3.Dot(Normal(spec, m), eye - Center(spec, m)) > 1e-4f;

        /// <summary>Promień w płaszczyznę panelu (od frontu): komórka pod punktem trafienia, jeśli w granicach panelu.</summary>
        public static bool Raycast(Ray ray, MolleGridSpec spec, Matrix4x4 m, out MolleSurfaceHit hit)
        {
            hit = default;
            if (spec == null) return false;
            Vector3 n = Normal(spec, m);
            float denom = Vector3.Dot(ray.direction, n);
            if (denom > -1e-5f) return false; // od tyłu albo równolegle
            Vector3 c = Center(spec, m);
            float t = Vector3.Dot(c - ray.origin, n) / denom;
            if (t < 0f) return false;
            Vector3 p = ray.origin + ray.direction * t;
            Vector3 col = ColumnStep(spec, m), row = RowStep(spec, m);
            if (col.sqrMagnitude < 1e-12f || row.sqrMagnitude < 1e-12f) return false;
            float u = Vector3.Dot(p - c, col) / col.sqrMagnitude + spec.Columns * 0.5f;
            float v = spec.Rows * 0.5f - Vector3.Dot(p - c, row) / row.sqrMagnitude;
            if (u < 0f || v < 0f || u >= spec.Columns || v >= spec.Rows) return false;
            hit = new MolleSurfaceHit(spec.Id, new Vector2Int(Mathf.FloorToInt(u), Mathf.FloorToInt(v)), t, p);
            return true;
        }

        /// <summary>Najbliższa komórka trafiona promieniem spośród paneli (tylko od frontu).</summary>
        public static bool Pick(Ray ray, IEnumerable<MollePanelPose> panels, out MolleSurfaceHit hit)
        {
            hit = default;
            bool found = false;
            foreach (var p in panels)
            {
                if (!Raycast(ray, p.Spec, p.BoneToWorld, out var h)) continue;
                if (!found || h.Distance < hit.Distance) { hit = h; found = true; }
            }
            return found;
        }

        /// <summary>Czy któryś panel elementu przyjmuje tę ładownicę (tagi); bez paneli: nie.</summary>
        public static bool Fits(WearableDefinition def, PouchDefinition pouch)
        {
            if (def?.MolleGrids == null || pouch == null) return false;
            foreach (var g in def.MolleGrids)
                if (g != null && (g.Accepts == null || g.Accepts.Matches(pouch.Tags))) return true;
            return false;
        }
    }
}
