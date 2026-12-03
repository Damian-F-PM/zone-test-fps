using System.Collections.Generic;
using Strefa.World;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Urządzenia na lewym przedramieniu (greybox): pasek i tarcza na grzbiecie przedramienia, w miejscu slotu.
    /// Zegarek pokazuje czas gry (<see cref="GameClock"/>) wskazówkami, kompas igłą wskazuje północ świata (+Z).
    /// Ramka liczona po IK rąk (LateUpdate po <c>FirstPersonBodySolver</c>): oś przedramienia od łokcia do nadgarstka, grzbiet dłoni na zewnątrz.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class ForearmView : MonoBehaviour
    {
        [SerializeField] private Equipment equipment;
        [SerializeField] private Transform lowerArm;
        [SerializeField] private Transform hand;
        [SerializeField] private Transform eye;
        [SerializeField] private Material material;
        [Tooltip("Grzbiet dłoni w układzie kości dłoni (kierunek, w który patrzy tarcza zegarka).")]
        [SerializeField] private Vector3 handBackAxis = Vector3.back;
        [Tooltip("Promień przedramienia (m): tarcza leży na grzbiecie, tyle od osi kości.")]
        [SerializeField] private float armRadius = 0.032f;

        private sealed class Device
        {
            public int Slot;
            public ItemInstance Item;
            public WristDeviceKind Kind;
            public GameObject Root;
            public Transform HourHand, MinuteHand, Needle;
        }

        private readonly List<Device> _devices = new List<Device>();
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

        /// <summary>Kąt igły kompasu w ostatniej klatce (stopnie od godziny 12 tarczy; NaN bez kompasu).</summary>
        public float NeedleAngle { get; private set; } = float.NaN;
        /// <summary>Kąt wskazówki minutowej w ostatniej klatce (NaN bez zegarka).</summary>
        public float MinuteAngle { get; private set; } = float.NaN;
        public int DeviceCount => _devices.Count;

        /// <summary>Tarcza urządzenia w slocie (do testów i kamery); null, gdy pusty.</summary>
        public Transform DeviceRoot(int slot)
        {
            foreach (var d in _devices) if (d.Slot == slot) return d.Root.transform;
            return null;
        }

        public void Configure(Equipment playerEquipment, Transform lowerArmBone, Transform handBone, Transform eyePoint, Material greybox)
        {
            equipment = playerEquipment; lowerArm = lowerArmBone; hand = handBone; eye = eyePoint; material = greybox;
        }

        private void OnEnable() { if (equipment != null) equipment.Changed += Rebuild; }
        private void OnDisable() { if (equipment != null) equipment.Changed -= Rebuild; }
        private void Start() => Rebuild();

        private void OnDestroy()
        {
            Clear();
            foreach (var m in _materials.Values) if (m != null) Destroy(m);
            _materials.Clear();
        }

        private void Clear()
        {
            foreach (var d in _devices) if (d.Root != null) Destroy(d.Root);
            _devices.Clear();
        }

        /// <summary>Odbudowuje modele po zmianie ekwipunku (tylko gdy zmienił się zestaw urządzeń).</summary>
        public void Rebuild()
        {
            if (equipment == null) return;
            var forearm = equipment.Forearm;
            bool same = true;
            int count = 0;
            foreach (var (slot, item) in forearm.Worn())
            {
                count++;
                if (!_devices.Exists(d => d.Slot == slot && d.Item == item)) same = false;
            }
            if (same && count == _devices.Count) return;
            Clear();
            foreach (var (slot, item) in forearm.Worn())
            {
                var kind = WristDevice.Of(item)?.Kind ?? WristDeviceKind.Watch;
                _devices.Add(Build(slot, item, kind));
            }
            LateUpdate();
        }

        private Device Build(int slot, ItemInstance item, WristDeviceKind kind)
        {
            var d = new Device { Slot = slot, Item = item, Kind = kind, Root = new GameObject($"Forearm_{equipment.Forearm.Spec(slot).Id}_{item.Definition.Id}") };
            d.Root.transform.SetParent(transform, false);
            var black = new Color(0.08f, 0.08f, 0.08f);
            // Pasek dookoła przedramienia (oś X ramki wzdłuż ręki), od grzbietu do wnętrza.
            Part(d.Root.transform, PrimitiveType.Cube, new Vector3(0f, -armRadius, 0f), new Vector3(0.018f, armRadius * 2f + 0.006f, armRadius * 2f + 0.01f), black);
            switch (kind)
            {
                case WristDeviceKind.Watch:
                    Part(d.Root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.004f, 0f), new Vector3(0.038f, 0.004f, 0.038f), black);
                    Part(d.Root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.0085f, 0f), new Vector3(0.032f, 0.0006f, 0.032f), new Color(0.92f, 0.9f, 0.82f));
                    for (int h = 0; h < 12; h++)
                    {
                        var dir = Quaternion.AngleAxis(h * 30f, Vector3.up) * Vector3.forward;
                        bool big = h % 3 == 0;
                        Part(d.Root.transform, PrimitiveType.Cube, new Vector3(0f, 0.0093f, 0f) + dir * 0.0135f,
                            big ? new Vector3(0.0022f, 0.0006f, 0.004f) : new Vector3(0.0012f, 0.0006f, 0.0025f), black, Quaternion.AngleAxis(h * 30f, Vector3.up));
                    }
                    d.HourHand = Hand(d.Root.transform, 0.0098f, 0.0085f, 0.0026f, black);
                    d.MinuteHand = Hand(d.Root.transform, 0.0102f, 0.0125f, 0.0016f, black);
                    break;
                case WristDeviceKind.Compass:
                    var olive = new Color(0.3f, 0.33f, 0.22f);
                    Part(d.Root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(0.044f, 0.005f, 0.044f), olive);
                    Part(d.Root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.0103f, 0f), new Vector3(0.037f, 0.0006f, 0.037f), new Color(0.85f, 0.85f, 0.8f));
                    // Kreska godziny 12 (kierunek odczytu) na obudowie.
                    Part(d.Root.transform, PrimitiveType.Cube, new Vector3(0f, 0.0105f, 0.0205f), new Vector3(0.003f, 0.001f, 0.005f), new Color(0.95f, 0.75f, 0.1f));
                    d.Needle = new GameObject("Needle").transform;
                    d.Needle.SetParent(d.Root.transform, false);
                    d.Needle.localPosition = new Vector3(0f, 0.0112f, 0f);
                    Part(d.Needle, PrimitiveType.Cube, new Vector3(0f, 0f, 0.0075f), new Vector3(0.004f, 0.0008f, 0.015f), new Color(0.85f, 0.1f, 0.08f));
                    Part(d.Needle, PrimitiveType.Cube, new Vector3(0f, 0f, -0.0075f), new Vector3(0.004f, 0.0008f, 0.015f), new Color(0.95f, 0.95f, 0.95f));
                    Part(d.Needle, PrimitiveType.Cylinder, new Vector3(0f, 0.0006f, 0f), new Vector3(0.004f, 0.0006f, 0.004f), black);
                    break;
                default:
                    // Panel detektora (na razie tylko slot): płaska skrzynka z ekranem.
                    Part(d.Root.transform, PrimitiveType.Cube, new Vector3(0f, 0.008f, 0f), new Vector3(0.07f, 0.016f, 0.05f), new Color(0.2f, 0.2f, 0.2f));
                    Part(d.Root.transform, PrimitiveType.Cube, new Vector3(0f, 0.0165f, 0f), new Vector3(0.05f, 0.001f, 0.035f), new Color(0.15f, 0.35f, 0.2f));
                    break;
            }
            return d;
        }

        private Transform Hand(Transform parent, float height, float length, float width, Color color)
        {
            var pivot = new GameObject("Hand").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0f, height, 0f);
            Part(pivot, PrimitiveType.Cube, new Vector3(0f, 0f, length * 0.5f - 0.001f), new Vector3(width, 0.0006f, length), color);
            return pivot;
        }

        private void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            // Cylinder Unity ma wysokość 2: przy nim skala Y to połowa grubości.
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = Tinted(color);
        }

        private Material Tinted(Color color)
        {
            if (_materials.TryGetValue(color, out var m)) return m;
            if (material == null) return null;
            m = new Material(material) { name = $"{material.name}_forearm" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color); else m.color = color;
            _materials[color] = m;
            return m;
        }

        /// <summary>Ramka slotu: X wzdłuż przedramienia do dłoni (godzina 3), Y na zewnątrz grzbietu (normalna tarczy), Z godzina 12.</summary>
        public bool TryGetSlotFrame(float along, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (lowerArm == null || hand == null) return false;
            Vector3 axis = hand.position - lowerArm.position;
            if (axis.sqrMagnitude < 1e-6f) return false;
            axis.Normalize();
            Vector3 back = Vector3.ProjectOnPlane(hand.TransformDirection(handBackAxis), axis);
            if (back.sqrMagnitude < 1e-6f) back = Vector3.ProjectOnPlane(Vector3.up, axis);
            back.Normalize();
            Vector3 twelve = Vector3.Cross(axis, back);
            position = Vector3.Lerp(lowerArm.position, hand.position, along) + back * armRadius;
            rotation = Quaternion.LookRotation(twelve, back);
            return true;
        }

        private void LateUpdate()
        {
            if (equipment == null) return;
            NeedleAngle = float.NaN;
            MinuteAngle = float.NaN;
            var clock = GameClock.Current;
            foreach (var d in _devices)
            {
                if (d.Root == null) continue;
                if (TryGetSlotFrame(equipment.Forearm.Spec(d.Slot).Along, out var pos, out var rot))
                    d.Root.transform.SetPositionAndRotation(pos, rot);
                if (d.HourHand != null)
                {
                    var (h, m) = WristInstruments.WatchHands(clock.Hours);
                    d.HourHand.localRotation = Quaternion.AngleAxis(h, Vector3.up);
                    d.MinuteHand.localRotation = Quaternion.AngleAxis(m, Vector3.up);
                    MinuteAngle = m;
                }
                if (d.Needle != null)
                {
                    var t = d.Root.transform;
                    float a = WristInstruments.NeedleAngle(t.forward, t.up);
                    d.Needle.localRotation = Quaternion.AngleAxis(a, Vector3.up);
                    NeedleAngle = a;
                }
            }
        }
    }
}
