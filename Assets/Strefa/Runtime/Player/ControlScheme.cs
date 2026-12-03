using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Surowy stan klawiszy w klatce (przed rozdzieleniem na świat i menu).</summary>
    public struct RawControls
    {
        /// <summary>F: interakcja (wciśnięte w tej klatce / przytrzymane).</summary>
        public bool Use, UseHeld;
        /// <summary>E / Q: obrót pierścienia w przód / wstecz.</summary>
        public bool Next, Prev;
        /// <summary>R: przeładowanie albo „wstecz” w menu.</summary>
        public bool Reload;
        /// <summary>K: kopniak.</summary>
        public bool Kick;
        /// <summary>Ruch myszy.</summary>
        public Vector2 Mouse;
    }

    /// <summary>Wejście po rozdzieleniu: akcje w świecie (gdy menu zamknięte) albo w menu (pierścień, schemat, koło linii 1).</summary>
    public struct RoutedControls
    {
        public bool Interact, InteractHeld, Reload, Kick;
        public Vector2 Look;
        public bool MenuNext, MenuPrev, MenuConfirm, MenuBack;
    }

    /// <summary>
    /// Układ klawiszy (czysty C#): F to interakcja w całej grze (drzwi, stanowiska, lina, kieszenie), K kopniak.
    /// Przy otwartym menu ekwipunku (pierścień, schemat H, koło linii 1) te same klawisze działają w menu:
    /// E / Q obracają, F zatwierdza, R cofa / zamyka; F, R i K nie trafiają wtedy do świata.
    /// Mysz dalej obraca kamerę (grzebanie w ekwipunku nie zatrzymuje rozglądania się); kamerę stopuje tylko
    /// blokada kamery (koło linii 1, gdzie mysz wybiera kierunkiem).
    /// </summary>
    public static class ControlScheme
    {
        public static RoutedControls Route(in RawControls raw, bool menuOpen, bool lookBlocked = false)
        {
            if (menuOpen)
                return new RoutedControls
                {
                    MenuNext = raw.Next, MenuPrev = raw.Prev, MenuConfirm = raw.Use, MenuBack = raw.Reload,
                    Look = lookBlocked ? Vector2.zero : raw.Mouse,
                };
            return new RoutedControls
            {
                Interact = raw.Use, InteractHeld = raw.UseHeld, Reload = raw.Reload, Kick = raw.Kick, Look = lookBlocked ? Vector2.zero : raw.Mouse,
            };
        }
    }

    /// <summary>Kto trzyma otwarte menu (pierścień, schemat, koło) albo blokadę kamery: stan trwa, póki ktokolwiek go trzyma.</summary>
    public sealed class MenuLocks
    {
        private readonly HashSet<object> _owners = new HashSet<object>();
        public bool Any => _owners.Count > 0;
        public bool Holds(object owner) => owner != null && _owners.Contains(owner);

        public void Set(object owner, bool open)
        {
            if (owner == null) return;
            if (open) _owners.Add(owner); else _owners.Remove(owner);
        }
    }
}
