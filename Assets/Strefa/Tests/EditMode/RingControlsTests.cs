using NUnit.Framework;
using Strefa.Player;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Tests
{
    /// <summary>Sterowanie menu ekwipunku: F interakcja / zatwierdzenie, E/Q obrót, R wstecz, mysz obraca kamerę (poza kołem V), rozmiar pierścienia, koło linii 1.</summary>
    public class RingControlsTests
    {
        [Test]
        public void Route_WorldWhenMenuClosed()
        {
            var raw = new RawControls { Use = true, UseHeld = true, Reload = true, Kick = true, Next = true, Prev = true, Mouse = new Vector2(3f, -2f) };
            var r = ControlScheme.Route(raw, false);
            Assert.IsTrue(r.Interact && r.InteractHeld, "F: interakcja w świecie");
            Assert.IsTrue(r.Reload, "R: przeładowanie");
            Assert.IsTrue(r.Kick, "K: kopniak");
            Assert.AreEqual(new Vector2(3f, -2f), r.Look, "mysz obraca kamerę");
            Assert.IsFalse(r.MenuNext || r.MenuPrev || r.MenuConfirm || r.MenuBack, "bez menu E/Q/F/R nic nie robią w menu");
        }

        [Test]
        public void Route_MenuTakesKeysAndMouse()
        {
            var raw = new RawControls { Use = true, UseHeld = true, Reload = true, Kick = true, Next = true, Prev = true, Mouse = new Vector2(3f, -2f) };
            var r = ControlScheme.Route(raw, true);
            Assert.IsTrue(r.MenuConfirm, "F zatwierdza");
            Assert.IsTrue(r.MenuBack, "R cofa / zamyka");
            Assert.IsTrue(r.MenuNext && r.MenuPrev, "E / Q obracają");
            Assert.IsFalse(r.Interact || r.InteractHeld, "F nie trafia do świata (drzwi, stanowiska)");
            Assert.IsFalse(r.Reload, "R w menu nie przeładowuje");
            Assert.IsFalse(r.Kick);
            Assert.AreEqual(new Vector2(3f, -2f), r.Look, "przy grzebaniu w ekwipunku mysz dalej obraca kamerę");
        }

        [Test]
        public void Route_LookBlockedOnlyByExplicitBlock()
        {
            var raw = new RawControls { Use = true, Mouse = new Vector2(3f, -2f) };
            var wheel = ControlScheme.Route(raw, true, lookBlocked: true);
            Assert.AreEqual(Vector2.zero, wheel.Look, "koło linii 1: mysz wybiera kierunek, kamera stoi");
            Assert.IsTrue(wheel.MenuConfirm, "F dalej zatwierdza");
            Assert.AreEqual(Vector2.zero, ControlScheme.Route(raw, false, lookBlocked: true).Look);
            Assert.AreEqual(raw.Mouse, ControlScheme.Route(raw, false).Look);
        }

        [Test]
        public void MenuLocks_OpenWhileAnyOwnerHolds()
        {
            var locks = new MenuLocks();
            object ring = new object(), schematic = new object();
            Assert.IsFalse(locks.Any);
            locks.Set(ring, true);
            locks.Set(schematic, true);
            locks.Set(ring, false);
            Assert.IsTrue(locks.Any, "schemat dalej trzyma");
            locks.Set(schematic, false);
            locks.Set(schematic, false);
            Assert.IsFalse(locks.Any);
            locks.Set(null, true);
            Assert.IsFalse(locks.Any);
        }

        [Test]
        public void RingWidth_GrowsWithCapacity_WithinScreen()
        {
            float pouch = RingSizing.WidthFor(1), small = RingSizing.WidthFor(4), chamber = RingSizing.WidthFor(16), big = RingSizing.WidthFor(48);
            Assert.Less(pouch, small);
            Assert.Less(small, chamber, "komora plecaka większa niż kieszonka");
            Assert.LessOrEqual(chamber, big);
            Assert.GreaterOrEqual(RingSizing.WidthFor(0), RingSizing.MinWidth);
            Assert.AreEqual(RingSizing.MaxWidth, RingSizing.WidthFor(1000), 1e-5f, "zawsze mieści się na ekranie");
            Assert.Greater(chamber / pouch, 1.6f, "różnica widoczna na pierwszy rzut oka");
        }

        [Test]
        public void FlatWheel_EvenSpacing_PickByDirection()
        {
            Assert.AreEqual(0f, FlatWheel.AngleOf(0, 4));
            Assert.AreEqual(90f, FlatWheel.AngleOf(1, 4), "zgodnie z ruchem wskazówek: druga po prawej");
            Assert.AreEqual(0, FlatWheel.Pick(Vector2.up, 4));
            Assert.AreEqual(1, FlatWheel.Pick(Vector2.right, 4));
            Assert.AreEqual(2, FlatWheel.Pick(Vector2.down, 4));
            Assert.AreEqual(3, FlatWheel.Pick(Vector2.left, 4));
            Assert.AreEqual(0, FlatWheel.Pick(new Vector2(-0.3f, 1f), 4), "lekko w lewo od góry: dalej pierwsza");
            Assert.AreEqual(-1, FlatWheel.Pick(Vector2.up, 0));
            var d = FlatWheel.DirectionOf(1, 4);
            Assert.AreEqual(1f, d.x, 1e-5f);
        }

        [Test]
        public void FlatWheel_MouseMovesCursor_DeadZoneAtCenter_NoDelay()
        {
            var w = new FlatWheel { Radius = 100f, DeadZone = 0.3f };
            w.Open(6);
            Assert.AreEqual(-1, w.Hover, "na starcie nic nie wskazane");
            Assert.AreEqual(-1, w.Move(new Vector2(10f, 0f)), "mały ruch: martwa strefa");
            Assert.AreEqual(1, w.Move(new Vector2(50f, 30f)), "wybór od razu, bez obrotu");
            w.Move(new Vector2(-500f, 0f));
            Assert.AreEqual(100f, w.Cursor.magnitude, 1e-3f, "kursor przycięty do promienia");
            Assert.AreEqual(Mathf.RoundToInt(FlatWheel.AngleOf(w.Hover, 6) / 60f), w.Hover);
            w.Open(3);
            Assert.AreEqual(-1, w.Hover, "ponowne otwarcie zeruje");
        }
    }
}
