using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Drzwi na zawiasie: ten obiekt jest osią obrotu, skrzydło (z kolizją) jest dzieckiem. Logika w <see cref="DoorModel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Door : MonoBehaviour
    {
        public string Label = "Drzwi";
        public DoorSpec Spec = new DoorSpec();
        [Tooltip("Kąt otwarcia wokół osi Y (°); znak wybiera stronę.")]
        public float OpenAngle = -95f;
        [Min(1f)] public float SwingSpeed = 220f;
        [Tooltip("Punkt zamka od strony gracza (szczelina przy klamce): tu idzie łom i wytrych. Bez niego oś drzwi na wysokości 1 m.")]
        public Transform LockPoint;

        /// <summary>Położenie zamka w świecie (cel dłoni z narzędziem).</summary>
        public Vector3 LockPosition => LockPoint != null ? LockPoint.position : transform.position + Vector3.up;

        private DoorModel _model;
        private Quaternion _closed;
        private bool _closedCaptured;
        private float _angle;

        public DoorModel Model => _model ??= new DoorModel(Spec);

        private void Awake() => Capture();

        private void Capture()
        {
            if (_closedCaptured) return;
            _closed = transform.localRotation;
            _closedCaptured = true;
        }

        private void Update()
        {
            Capture();
            float target = Model.IsOpen ? OpenAngle : 0f;
            if (Mathf.Approximately(_angle, target)) return;
            _angle = Mathf.MoveTowards(_angle, target, SwingSpeed * Time.deltaTime);
            transform.localRotation = _closed * Quaternion.Euler(0f, _angle, 0f);
        }

        public static Door FromCollider(Collider collider) => collider != null ? collider.GetComponentInParent<Door>() : null;
    }
}
