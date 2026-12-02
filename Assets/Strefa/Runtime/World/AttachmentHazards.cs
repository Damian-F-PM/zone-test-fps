using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Wady rzeczy przypiętych na zewnątrz (karabińczyki, troki; logika w <see cref="Attachments"/>): brzęk dokłada wkład do kanału
    /// <see cref="RattleChannel"/> (mnożnik hałasu kroków), a upadek, ostre lądowanie i zjazd na linie mogą je zerwać –
    /// spadają na ziemię jako <see cref="WorldItem"/>.
    /// </summary>
    public sealed class AttachmentHazards : MonoBehaviour
    {
        /// <summary>Mnożnik hałasu kroków od przypiętych rzeczy (iloczyn wkładów; 1 = cicho).</summary>
        public static readonly StatChannel RattleChannel = new StatChannel("attach_rattle", "Brzęk przypiętych rzeczy (mnożnik hałasu kroków)", ChannelAggregation.Product);

        [SerializeField] private Equipment equipment;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private RopeInteraction rope;

        [Tooltip("Spadek z tej wysokości (m) to ostre lądowanie.")]
        public float HardLandingHeight = 1.2f;
        [Tooltip("Spadek z tej wysokości (m) to upadek (pełna szansa odpadnięcia).")]
        public float FallHeight = 2.5f;
        [Tooltip("Co tyle metrów zjazdu na linie losowane jest odpadnięcie.")]
        public float RopeDescentStep = 3f;
        [Tooltip("Ziarno losowania (0 = losowe). Stałe ziarno daje powtarzalne odpadanie.")]
        public int Seed;

        private System.Random _random;
        private bool _airborne, _onRope;
        private float _peakY, _ropeY, _noiseTimer, _messageTimer;
        private string _message;
        private GUIStyle _style;
        private readonly object _source = new object();

        /// <summary>Ostatnio odpadnięte przedmioty (do komunikatu i testów).</summary>
        public readonly List<AttachDrop> LastDrops = new List<AttachDrop>();
        public string Message => _message;

        public void Configure(Equipment playerEquipment, PlayerMotor playerMotor, PlayerVitals playerVitals, RopeInteraction ropeInteraction)
        {
            equipment = playerEquipment; motor = playerMotor; vitals = playerVitals; rope = ropeInteraction;
        }

        private void Start() => _random = new System.Random(Seed != 0 ? Seed : System.Environment.TickCount);

        private void OnDestroy()
        {
            if (vitals != null) vitals.Model.RemoveSource(_source);
            DebugOverlay.RemoveLine("Przypięte");
        }

        private void Update()
        {
            if (equipment == null) return;
            if ((_noiseTimer -= Time.deltaTime) <= 0f) { _noiseTimer = 0.25f; UpdateNoise(); }
            _messageTimer -= Time.deltaTime;
            if (motor == null) return;

            bool onRope = rope != null && rope.OnRope;
            if (onRope)
            {
                if (!_onRope) { _onRope = true; _ropeY = transform.position.y; }
                _airborne = false;
                // Zjazd: każdy odcinek RopeDescentStep w dół to szansa odpadnięcia (wspinanie w górę nie liczy się).
                if (_ropeY - transform.position.y >= RopeDescentStep)
                {
                    _ropeY = transform.position.y;
                    Shake(AttachShock.RopeDescent);
                }
                else if (transform.position.y > _ropeY) _ropeY = transform.position.y;
                return;
            }
            _onRope = false;
            if (motor.ExternalControl) { _airborne = false; return; }

            float y = transform.position.y;
            if (!motor.Grounded)
            {
                if (!_airborne) { _airborne = true; _peakY = y; }
                else _peakY = Mathf.Max(_peakY, y);
                return;
            }
            if (!_airborne) return;
            _airborne = false;
            float drop = _peakY - y;
            if (drop >= FallHeight) Shake(AttachShock.Fall);
            else if (drop >= HardLandingHeight) Shake(AttachShock.HardLanding);
        }

        private void UpdateNoise()
        {
            float scale = Attachments.NoiseScale(equipment.Items);
            if (vitals != null)
            {
                vitals.Model.RemoveSource(_source);
                if (scale > 1.0001f) vitals.Model.AddModifier(_source, RattleChannel, scale);
            }
            int hanging = 0;
            foreach (var (_, p) in Attachments.Points(equipment.Items)) hanging += p.ItemCount;
            DebugOverlay.SetLine("Przypięte", hanging == 0 ? "—" : $"{hanging} na karabińczykach/trokach, kroki ×{scale:0.00}");
        }

        /// <summary>Losuje odpadnięcie przypiętych rzeczy przy zdarzeniu; odpadnięte kładzie na ziemi obok gracza.</summary>
        public List<AttachDrop> Shake(AttachShock shock)
        {
            _random ??= new System.Random(Seed != 0 ? Seed : System.Environment.TickCount);
            // Pozycje punktów zapamiętane przed wyjęciem (punkt zostaje, ale przedmiot spada spod niego).
            var anchors = new Dictionary<Pocket, Vector3>();
            foreach (var (_, p) in Attachments.Points(equipment.Items))
            {
                var a = equipment.AnchorOf(p);
                if (a != null) anchors[p] = a.position;
            }
            var drops = Attachments.Shake(equipment.Items, shock, _random);
            LastDrops.Clear();
            LastDrops.AddRange(drops);
            if (drops.Count == 0) return drops;
            var names = new List<string>();
            foreach (var d in drops)
            {
                var at = anchors.TryGetValue(d.Point, out var pos) ? pos : transform.position + Vector3.up;
                var away = transform.forward * -0.2f + Random.insideUnitSphere * 0.15f;
                away.y = 0f;
                WorldItem.Spawn(d.Item, at + away, Random.rotation, equipment.GreyboxMaterial, null, away * 2f + Vector3.down);
                names.Add($"{d.Item.Definition.DisplayName} ({Attachments.KindName(d.Point.Spec.Mount)})");
            }
            NoiseBus.Emit(transform.position, 6f, "upadek przypiętej rzeczy");
            _message = $"Odpadło: {string.Join(", ", names)}";
            _messageTimer = 4f;
            return drops;
        }

        private void OnGUI()
        {
            if (_messageTimer <= 0f || string.IsNullOrEmpty(_message)) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.85f, 0.5f) } };
            GUI.Label(new Rect(0f, Screen.height * 0.70f, Screen.width, 30f), _message, _style);
        }
    }
}
