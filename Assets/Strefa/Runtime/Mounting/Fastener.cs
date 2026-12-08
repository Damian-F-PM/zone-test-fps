using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>Czym coś jest przypięte. Różnica na razie czysto wizualna (ustalenie z 2026-12-08): nic nie puszcza.</summary>
    public enum FastenerKind { ZipTie, SteelZipTie, HoseClamp, Tape, ScrewClamp, Screws }

    /// <summary>Wymiary i wygląd opaski (metry).</summary>
    public readonly struct FastenerSpec
    {
        public readonly FastenerKind Kind;
        public readonly string DisplayName;
        public readonly float Width, Thickness;
        /// <summary>Liczba zwojów (taśma); opaski zamknięte = 1.</summary>
        public readonly float Turns;
        public readonly Color Color;

        public FastenerSpec(FastenerKind kind, string name, float width, float thickness, float turns, Color color)
        {
            Kind = kind; DisplayName = name; Width = width; Thickness = thickness; Turns = turns; Color = color;
        }

        public static FastenerSpec For(FastenerKind kind)
        {
            switch (kind)
            {
                case FastenerKind.SteelZipTie: return new FastenerSpec(kind, "stalowe trytytki", 0.0046f, 0.0005f, 1f, new Color(0.62f, 0.63f, 0.64f));
                case FastenerKind.HoseClamp: return new FastenerSpec(kind, "opaski ślimakowe", 0.009f, 0.0007f, 1f, new Color(0.70f, 0.70f, 0.68f));
                case FastenerKind.ScrewClamp: return new FastenerSpec(kind, "zaciski śrubowe", 0.008f, 0.0012f, 1f, new Color(0.22f, 0.22f, 0.23f));
                case FastenerKind.Screws: return new FastenerSpec(kind, "śruby (przykręcona)", 0.007f, 0.0015f, 1f, new Color(0.45f, 0.45f, 0.46f));
                case FastenerKind.Tape: return new FastenerSpec(kind, "taśma", 0.025f, 0.0004f, 3.4f, new Color(0.30f, 0.33f, 0.24f));
                default: return new FastenerSpec(FastenerKind.ZipTie, "trytytki", 0.0048f, 0.0013f, 1f, new Color(0.08f, 0.08f, 0.08f));
            }
        }

        /// <summary>Rodzaje opasek do menu stołu z opaskami (zacisk śrubowy i śruby to mocowania szyn).</summary>
        public static readonly FastenerKind[] All = { FastenerKind.ZipTie, FastenerKind.SteelZipTie, FastenerKind.HoseClamp, FastenerKind.Tape };
    }
}
