using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Zwykły przedmiot bez własnej kategorii (woda, bandaż, granat, naboje luzem); zachowanie z komponentów.</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Przedmiot", fileName = "Item")]
    public sealed class SimpleItemDefinition : ItemDefinition { }
}
