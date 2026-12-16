using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Po IK ustawia klucze korekcyjne rąk (<see cref="Equipment.UpdateCorrectives"/>) i wagi map zmarszczek
    /// (<see cref="Equipment.UpdateWrinkles"/>); dodawany przez Equipment.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class EquipmentCorrectives : MonoBehaviour
    {
        private Equipment _equipment;
        private void LateUpdate()
        {
            if (_equipment == null && !TryGetComponent(out _equipment)) return;
            _equipment.UpdateCorrectives();
            _equipment.UpdateWrinkles();
        }
    }
}
