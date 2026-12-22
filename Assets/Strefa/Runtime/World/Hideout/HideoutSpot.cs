using System.Collections.Generic;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Punkt w scenie, z którego otwiera się ekran hideoutu (na razie stół w scenie testowej). Obsługa: <see cref="HideoutInteraction"/>.</summary>
    public sealed class HideoutSpot : MonoBehaviour
    {
        public string Label = "Hideout";
        [Tooltip("Instrukcje rozbierania broni znane na stole do czyszczenia.")]
        public List<FieldStripProcedure> Procedures = new List<FieldStripProcedure>();
    }
}
