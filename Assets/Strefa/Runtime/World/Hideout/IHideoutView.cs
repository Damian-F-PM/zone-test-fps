using Strefa.Weapons;
using UnityEngine;

namespace Strefa.World
{
    public enum CleaningCommand { None, SelectTool, ToggleDirection, Finish }

    /// <summary>
    /// Rysowanie hideoutu, oddzielone od mechaniki (dziś IMGUI, później scena diegetyczna). Widok pokazuje model i oddaje wybór gracza;
    /// niczego sam nie zmienia. Metody Draw wołane są z OnGUI.
    /// </summary>
    public interface IHideoutView
    {
        void DrawPrompt(string text);
        /// <summary>Lista stacji. Zwraca true i akcję, gdy gracz coś wybrał.</summary>
        bool DrawHub(HideoutScreen screen, string message, out HideoutAction action);
        CleaningCommand DrawCleaning(CleaningSession session, out CleanTool tool);
        /// <summary>Położenie kursora (piksele, y w górę) na macie; false, gdy kursor jest poza matą.</summary>
        bool ToBoard(Vector2 screenPoint, out Vector2 board);
    }
}
