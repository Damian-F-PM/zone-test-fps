using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Ustawia klucze korekcyjne rąk po IK (<see cref="Equipment.UpdateCorrectives"/>); dodawany przez Equipment.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class EquipmentCorrectives : MonoBehaviour
    {
        private Equipment _equipment;
        private void LateUpdate()
        {
            if (_equipment == null && !TryGetComponent(out _equipment)) return;
            _equipment.UpdateCorrectives();
        }
    }
}
