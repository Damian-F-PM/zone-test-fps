using System.Collections.Generic;
using Strefa.Devices;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Gdzie lewa dłoń trzyma broń. Chwyt przedni (punkt <see cref="WeaponAnchors.LeftGrip"/> części na szynie) wygrywa
    /// z łożem tylko w rozsądnym miejscu: szyna pod spodem albo z lewej (godziny 6–9 na zegarze, widok od kolby)
    /// i w zasięgu ręki od miejsca dłoni na łożu. W dziwnym miejscu postać go ignoruje i trzyma łoże.
    /// </summary>
    public static class WeaponGrips
    {
        public const int MinClock = 6, MaxClock = 9;
        /// <summary>O ile dalej do przodu / do tyłu niż na łożu może sięgnąć dłoń (m).</summary>
        public const float ReachForward = 0.12f, ReachBack = 0.10f;

        public static bool TryGetLeftGrip(List<PlacedPart> layout, out Vector3 position, out Quaternion rotation) =>
            TryGetLeftGrip(layout, out position, out rotation, out _);

        /// <summary>Jak wyżej, z promieniem walca chwytu (0 = część bez promienia).</summary>
        public static bool TryGetLeftGrip(List<PlacedPart> layout, out Vector3 position, out Quaternion rotation, out float radius)
        {
            // Miejsce dłoni bez części na odcinkach (łoże).
            bool hasBase = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGrip, p => !OnZone(layout, p, out _), out var basePos, out _);
            return DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGrip, p => Holdable(layout, p, hasBase, basePos),
                out position, out rotation, out radius, out _);
        }

        /// <summary>Czy lewa dłoń trzyma tę część (chwyt przedni w dobrym miejscu); części poza odcinkami zawsze tak.</summary>
        public static bool Holdable(List<PlacedPart> layout, PlacedPart part, bool hasBase, Vector3 basePos)
        {
            if (!OnZone(layout, part, out int clock)) return true;
            if (clock < MinClock || clock > MaxClock) return false;
            if (!hasBase || !part.Definition.TryGetAnchor(WeaponAnchors.LeftGrip, out var a)) return true;
            float dz = part.TransformPoint(a.Position).z - basePos.z;
            return dz <= ReachForward && dz >= -ReachBack;
        }

        /// <summary>Czy dłoń jest na chwycie przednim (a nie na łożu).</summary>
        public static bool HoldsForegrip(List<PlacedPart> layout)
        {
            bool hasBase = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGrip, p => !OnZone(layout, p, out _), out var basePos, out _);
            int bestDepth = -1;
            bool onZone = false;
            foreach (var p in layout)
            {
                if (p.Depth < bestDepth || !p.Definition.TryGetAnchor(WeaponAnchors.LeftGrip, out _)) continue;
                if (!Holdable(layout, p, hasBase, basePos)) continue;
                bestDepth = p.Depth;
                onZone = OnZone(layout, p, out _);
            }
            return onZone;
        }

        /// <summary>Czy część siedzi (sama albo przez szynę) w slocie odcinka; godzina tego odcinka.</summary>
        public static bool OnZone(List<PlacedPart> layout, PlacedPart part, out int clock)
        {
            clock = 0;
            var p = part;
            for (int guard = 0; guard < 32 && p.Parent != null; guard++)
            {
                if (DeviceAssembly.ZoneOf(p.Parent, p.SlotId) != null)
                {
                    clock = RailZone.Wrap(DeviceAssembly.Placement(p.Parent, p.SlotId).Clock);
                    return true;
                }
                var parent = p.Parent;
                p = layout.Find(l => l.Item == parent);
                if (p.Item == null) break;
            }
            return false;
        }
    }
}
