using Strefa.Inventory;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Punkt kotwiczny postawiony przez projektanta (kaloryfer, rura, belka, hak). Lina idzie od tego obiektu do krawędzi
    /// (<see cref="Edge"/>, przód krawędzi = na zewnątrz, w przepaść) i zwisa pionowo. Ocena punktu jest widoczna,
    /// prawdziwy stan losuje się przy kotwiczeniu (<see cref="AnchorModel"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RopeAnchor : MonoBehaviour
    {
        public string Label = "Punkt kotwiczny";
        public AnchorSpec Spec = new AnchorSpec();
        [Tooltip("Punkt na krawędzi, przez który lina schodzi w dół; oś Z wskazuje na zewnątrz.")]
        public Transform Edge;
        public Material RopeMaterial;

        private LineRenderer _line;
        private static readonly System.Collections.Generic.List<RopeAnchor> AllAnchors = new System.Collections.Generic.List<RopeAnchor>();

        public static System.Collections.Generic.IReadOnlyList<RopeAnchor> All => AllAnchors;

        private void OnEnable() { if (!AllAnchors.Contains(this)) AllAnchors.Add(this); }
        private void OnDisable() => AllAnchors.Remove(this);

        public AnchorModel Model { get; private set; }
        public ItemInstance RopeItem { get; private set; }
        public bool Deployed => RopeItem != null;
        /// <summary>Długość liny zwisającej poniżej krawędzi (m).</summary>
        public float HangingLength { get; private set; }
        public Vector3 EdgePoint => Edge != null ? Edge.position : transform.position;
        public Vector3 Outward
        {
            get
            {
                var f = Edge != null ? Edge.forward : transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
            }
        }
        /// <summary>Lina zużyta między punktem a krawędzią (m).</summary>
        public float Setback => Vector3.Distance(transform.position, EdgePoint);
        public string GradeLabel => Spec.Grade switch { AnchorGrade.Solid => "pewny", AnchorGrade.Uncertain => "niepewny", _ => "słaby" };

        /// <summary>Wiąże linę. <paramref name="roll"/> 0..1 losuje, czy punkt puści.</summary>
        public void Deploy(ItemInstance rope, float ropeLength, float roll)
        {
            RopeItem = rope;
            Model = new AnchorModel(Spec, roll);
            HangingLength = Mathf.Max(0f, ropeLength - Setback);
            ShowLine(null);
        }

        /// <summary>Zwija linę i oddaje przedmiot.</summary>
        public ItemInstance Retrieve()
        {
            var rope = RopeItem;
            RopeItem = null;
            Model = null;
            HangingLength = 0f;
            if (_line != null) _line.enabled = false;
            return rope;
        }

        /// <summary>Linia liny; <paramref name="hands"/> = gdzie wisi gracz (null = luźno do końca).</summary>
        public void ShowLine(Vector3? hands)
        {
            if (!Deployed) return;
            if (_line == null)
            {
                var go = new GameObject("Rope");
                go.transform.SetParent(transform, false);
                _line = go.AddComponent<LineRenderer>();
                _line.widthMultiplier = 0.03f;
                _line.useWorldSpace = true;
                _line.numCapVertices = 2;
                if (RopeMaterial != null) _line.sharedMaterial = RopeMaterial;
            }
            _line.enabled = true;
            var lip = EdgePoint + Outward * 0.05f;
            var end = lip + Vector3.down * HangingLength;
            if (hands.HasValue)
            {
                _line.positionCount = 4;
                _line.SetPosition(0, transform.position);
                _line.SetPosition(1, lip);
                _line.SetPosition(2, hands.Value);
                _line.SetPosition(3, new Vector3(hands.Value.x, Mathf.Min(end.y, hands.Value.y), hands.Value.z));
            }
            else
            {
                _line.positionCount = 3;
                _line.SetPosition(0, transform.position);
                _line.SetPosition(1, lip);
                _line.SetPosition(2, end);
            }
        }

        public static RopeAnchor FromCollider(Collider collider) => collider != null ? collider.GetComponentInParent<RopeAnchor>() : null;
    }
}
