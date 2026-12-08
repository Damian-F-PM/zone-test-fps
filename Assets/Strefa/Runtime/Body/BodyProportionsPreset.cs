using System;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Wymiary postaci jako asset (parametry jako dane). Zmiana w inspektorze, także w trakcie gry, od razu
    /// przelicza każdą postać, która go używa (<see cref="BodyShape"/>), i zostaje po wyjściu z trybu gry.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Postać/Wymiary postaci", fileName = "BodyProportions")]
    public class BodyProportionsPreset : ScriptableObject
    {
        public BodyProportions Proportions = new BodyProportions();

        /// <summary>Wywoływane po każdej zmianie w inspektorze.</summary>
        public static event Action<BodyProportionsPreset> Changed;

        private void OnValidate() => Changed?.Invoke(this);
    }
}
