using Strefa.Player;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Pole przeniesienia w scenie testowej (zamiast długich schodów): gracz, który na nie wejdzie, ląduje w <see cref="Target"/>.
    /// Tylko do sprawdzania mechanik, nie do gry.
    /// </summary>
    public sealed class TestTeleportPad : MonoBehaviour
    {
        public Transform Target;
        [Min(0.1f)] public float Radius = 0.6f;

        private static float _cooldownUntil;
        private PlayerMotor _player;

        private void Update()
        {
            if (Target == null || Time.time < _cooldownUntil) return;
            if (_player == null) _player = FindFirstObjectByType<PlayerMotor>();
            if (_player == null || _player.ExternalControl) return;
            var d = _player.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 1f) return;
            d.y = 0f;
            if (d.magnitude > Radius) return;
            _player.Teleport(Target.position);
            _cooldownUntil = Time.time + 1f;
        }
    }
}
