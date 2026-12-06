using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Weapons;
using Strefa.World;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>
    /// Plecak pchany przed sobą: gdy plecak na plecach nie mieści się w przejściu (albo postać leży), B zdejmuje go i kładzie
    /// na ziemi przed głową; postać przesuwa go przed sobą (wolniej, głośniej, broń na pasie). Obrys plecaka liczy się
    /// w <see cref="GearEnvelope"/>, więc plecak musi zmieścić się w przejściu tak jak ciało.
    /// B zakłada plecak z powrotem (gdy jest miejsce na obrys z plecakiem), G zostawia go na ziemi.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class PackDrag : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Equipment equipment;
        [SerializeField] private GearEnvelope envelope;
        [SerializeField] private BackpackHandling backpack;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private PocketInteraction pockets;

        [Tooltip("Mnożnik prędkości z plecakiem pchanym przed sobą.")]
        [SerializeField] private float speedScale = 0.5f;
        [Tooltip("Odstęp plecaka od obrysu ciała (m).")]
        [SerializeField] private float gap = 0.05f;
        [Tooltip("Co tyle metrów plecak szoruje (hałas).")]
        [SerializeField] private float noiseStep = 0.75f;
        [Tooltip("Zasięg hałasu szorowania (m).")]
        [SerializeField] private float noiseRadius = 4f;

        private WorldItem _pack;
        private Bounds _rotated;
        private Vector3 _local;
        private Vector3 _last;
        private float _distance, _messageTimer;
        private string _message;
        private bool _setHandsBusy;
        private GUIStyle _style;

        /// <summary>Plecak leży przed postacią i jedzie razem z nią.</summary>
        public bool Dragging => _pack != null;
        public WorldItem Pack => _pack;

        public void Configure(PlayerInputReader reader, PlayerMotor playerMotor, Equipment playerEquipment, GearEnvelope gearEnvelope,
            BackpackHandling backpackHandling, WeaponHandler weaponHandler, PocketInteraction pocketInteraction)
        {
            input = reader; motor = playerMotor; equipment = playerEquipment; envelope = gearEnvelope; backpack = backpackHandling;
            handler = weaponHandler; pockets = pocketInteraction;
        }

        /// <summary>Obrys pchanego plecaka w układzie gracza.</summary>
        public bool TryGetLocalBox(out EnvelopeBox box)
        {
            box = default;
            if (_pack == null) return false;
            box = new EnvelopeBox(_local + _rotated.center, _rotated.extents);
            return true;
        }

        private ItemInstance WornBackpack()
        {
            if (equipment == null) return null;
            foreach (var item in equipment.Items) if (item.Definition is BackpackDefinition) return item;
            return null;
        }

        private void Update()
        {
            if (input == null || motor == null || equipment == null) return;
            _messageTimer -= Time.deltaTime;
            var worn = WornBackpack();
            bool offer = !Dragging && worn != null && (motor.Prone || (envelope != null && envelope.RecentlyBlockedByPack));
            bool idle = backpack == null || backpack.State == BackpackState.None;
            if (backpack != null) backpack.Suspend(this, Dragging || (offer && idle));

            if (Dragging)
            {
                Place();
                MakeNoise();
                if (input.BackpackPressedThisFrame) TryPutOn();
                else if (input.DropPressedThisFrame) Leave();
                DebugOverlay.SetLine("Plecak przed sobą", "B: załóż, G: zostaw");
                return;
            }
            DebugOverlay.RemoveLine("Plecak przed sobą");
            if (!offer || !idle || !input.BackpackPressedThisFrame || motor.ExternalControl) return;
            if (pockets != null && (pockets.Busy || pockets.Held != null)) { Show("Ręce zajęte: schowaj to, co trzymasz"); return; }
            Begin(worn);
        }

        private void Begin(ItemInstance worn)
        {
            if (!equipment.TakeOff(worn)) return;
            _pack = WorldItem.Spawn(worn, transform.position, transform.rotation, equipment.GreyboxMaterial);
            _pack.SetHeld(transform);
            // Leży na plecach (szelki do ziemi), góra plecaka do postaci.
            var rot = Quaternion.Euler(-90f, 0f, 0f);
            _pack.transform.localRotation = rot;
            _rotated = RotatedBounds(_pack.LocalBounds, rot);
            Place();
            _last = transform.position;
            _distance = 0f;
            Sling(true);
            motor.SpeedScale = speedScale;
            Show("Plecak przed tobą: pchasz go, idąc. B: załóż, G: zostaw");
        }

        /// <summary>Plecak na ziemi tuż przed obrysem ciała (w obecnej postawie).</summary>
        private void Place()
        {
            if (_pack == null) return;
            float front = envelope != null ? envelope.BodyBox().Front : 0.5f;
            _local = new Vector3(-_rotated.center.x, 0.01f - _rotated.min.y, front + gap - _rotated.min.z);
            _pack.transform.localPosition = _local;
        }

        private void MakeNoise()
        {
            var p = transform.position;
            var d = p - _last; d.y = 0f;
            _last = p;
            _distance += Mathf.Min(d.magnitude, 1f);
            if (_distance < noiseStep) return;
            _distance -= noiseStep;
            NoiseBus.Emit(_pack.transform.position, noiseRadius, "plecak szoruje po ziemi");
        }

        private void TryPutOn()
        {
            var def = _pack.Item?.Definition as WearableDefinition;
            if (!equipment.CanWear(_pack.Item, out _)) { Show("Nie da się założyć: coś koliduje"); return; }
            if (envelope != null && !envelope.FitsHere(envelope.BulkWith(def), StanceNow())) { Show("Za ciasno, żeby założyć plecak. Wyjdź z przejścia"); return; }
            var item = _pack.Release();
            _pack = null;
            equipment.TryWear(item);
            End();
        }

        private void Leave()
        {
            var lying = _pack;
            _pack = null;
            if (lying != null) lying.SetFree();
            End();
            Show("Plecak został na ziemi (B przy nim: załóż)");
        }

        private void End()
        {
            if (motor != null) motor.SpeedScale = 1f;
            if (input != null) Sling(false);
        }

        private Stance StanceNow() => motor.ProneAmount > 0.5f ? Stance.Prone : motor.Stance;

        /// <summary>Broń na pas na czas pchania plecaka (obie ręce przy plecaku), potem z powrotem.</summary>
        private void Sling(bool slung)
        {
            if (slung && !input.HandsBusy) { input.HandsBusy = true; _setHandsBusy = true; }
            if (!slung && _setHandsBusy) { input.HandsBusy = false; _setHandsBusy = false; }
            if (handler == null) return;
            if (!slung && pockets != null && pockets.HoldsTool) { pockets.AdoptSling(); return; }
            handler.SetSlingTarget(slung ? 1f : 0f);
            handler.SetRightHandTarget(slung ? 0f : 1f);
            handler.SetAnchorTargets(slung ? 0f : 1f, slung ? 0f : 1f);
        }

        public static Bounds RotatedBounds(Bounds b, Quaternion rot)
        {
            var result = new Bounds(rot * b.center, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                result.Encapsulate(rot * corner);
            }
            return result;
        }

        private void Show(string text) { _message = text; _messageTimer = 3f; }

        private void OnDisable()
        {
            if (backpack != null) backpack.Suspend(this, false);
            if (_pack != null) Leave();
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Plecak przed sobą");

        private void OnGUI()
        {
            string text = _messageTimer > 0f ? _message : null;
            if (text == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            GUI.Label(new Rect(0, Screen.height * 0.65f, Screen.width, 24), text, _style);
        }
    }
}
