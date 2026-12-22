using Strefa.World;
using UnityEngine;

namespace Strefa.UI
{
    /// <summary>Co gracz zrobił na ekranie leczenia w tym rysowaniu.</summary>
    public struct TreatmentInput
    {
        /// <summary>Wybrany wiersz albo -1.</summary>
        public int Choice;
        /// <summary>Przerwij zabieg albo zamknij ekran.</summary>
        public bool Back;
        /// <summary>Kursor na planszy zabiegu (0..1, y w dół).</summary>
        public Vector2 Cursor;
        public bool Pressed;
        public bool Held;
    }

    /// <summary>Wymienialny widok leczenia (dziś placeholder IMGUI <see cref="TreatmentGuiView"/>); wołany w OnGUI.</summary>
    public interface ITreatmentView
    {
        TreatmentInput Draw(TreatmentSession session);
    }
}
