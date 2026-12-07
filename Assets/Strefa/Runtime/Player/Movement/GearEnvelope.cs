using System;
using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Wymiary sylwetki bez sprzętu w trzech postawach (m, układ gracza: x w prawo, y w górę, z do przodu).</summary>
    [Serializable]
    public sealed class EnvelopeSettings
    {
        [Tooltip("Szerokość barków i łokci na stojąco i w kucaniu.")] public float BodyWidth = 0.46f;
        [Tooltip("Grubość tułowia (klatka–plecy).")] public float BodyDepth = 0.28f;
        public float StandHeight = 1.8f;
        public float CrouchHeight = 1.2f;
        [Tooltip("Wysokość barków na stojąco i w kucaniu: od nich liczy się plecak wystający ponad barki.")]
        public float StandShoulders = 1.5f;
        public float CrouchShoulders = 1.0f;
        [Tooltip("Odstęp spodu obrysu od ziemi na stojąco i w kucaniu (stopnie schodów, krawężniki pokonują nogi).")]
        public float StandClearance = 0.35f;
        [Tooltip("Sprzęt na sobie (plecak, kamizelka) poszerza obrys i może zahaczać w ciasnych przejściach. " +
                 "Na razie wyłączone (decyzja z testów 2026-12-07): obrys to samo ciało w postawie. Do powrotu przy projektowaniu map.")]
        public bool GearCatches = false;

        [Header("Leżenie")]
        [Tooltip("Grubość leżącego ciała bez sprzętu.")] public float ProneThickness = 0.28f;
        [Tooltip("Najniższa przestrzeń dla głowy przy czołganiu (głowa uniesiona, żeby widzieć).")] public float ProneHeadroom = 0.4f;
        [Tooltip("Szerokość z łokciami.")] public float ProneWidth = 0.6f;
        [Tooltip("Głowa i ręce przed środkiem kapsuły.")] public float ProneFront = 0.55f;
        [Tooltip("Nogi za środkiem kapsuły.")] public float ProneBack = 1.45f;
        [Tooltip("Odstęp spodu obrysu od ziemi w leżeniu.")] public float ProneClearance = 0.1f;
    }

    /// <summary>Prostopadłościan obrysu w układzie gracza.</summary>
    public readonly struct EnvelopeBox
    {
        public readonly Vector3 Center;
        public readonly Vector3 HalfExtents;
        public EnvelopeBox(Vector3 center, Vector3 halfExtents) { Center = center; HalfExtents = halfExtents; }
        public static EnvelopeBox FromMinMax(Vector3 min, Vector3 max) => new EnvelopeBox((min + max) * 0.5f, (max - min) * 0.5f);
        public Vector3 Min => Center - HalfExtents;
        public Vector3 Max => Center + HalfExtents;
        public float Front => Center.z + HalfExtents.z;
        public float Top => Center.y + HalfExtents.y;
        public override string ToString() => $"{HalfExtents.x * 2f:0.00} × {Max.y:0.00} × {HalfExtents.z * 2f:0.00} m";
    }

    /// <summary>Obrys postaci ze sprzętem dla postawy (logika bez MonoBehaviour).</summary>
    public static class EnvelopeMath
    {
        public static EnvelopeBox Box(Stance stance, GearBulk bulk, EnvelopeSettings s)
        {
            if (stance == Stance.Prone)
            {
                // Leży na brzuchu: ładownice z przodu unoszą ciało, plecak dokłada się na wierzch; głowa uniesiona.
                float top = Mathf.Max(s.ProneHeadroom, bulk.Front + s.ProneThickness + bulk.Back);
                float half = s.ProneWidth * 0.5f + bulk.Side;
                return FromMinMax(new Vector3(-half, s.ProneClearance, -s.ProneBack), new Vector3(half, top, s.ProneFront));
            }
            bool crouch = stance == Stance.Crouch;
            float height = Mathf.Max(crouch ? s.CrouchHeight : s.StandHeight, (crouch ? s.CrouchShoulders : s.StandShoulders) + bulk.Top);
            float w = s.BodyWidth * 0.5f + bulk.Side;
            float d = s.BodyDepth * 0.5f;
            return FromMinMax(new Vector3(-w, s.StandClearance, -(d + bulk.Back)), new Vector3(w, height, d + bulk.Front));
        }

        private static EnvelopeBox FromMinMax(Vector3 min, Vector3 max) => EnvelopeBox.FromMinMax(min, max);

        /// <summary>Czy obrys mieści się w otworze o szerokości i wysokości (m), z podłogą na poziomie stóp.</summary>
        public static bool FitsOpening(EnvelopeBox box, float width, float height) => box.HalfExtents.x * 2f <= width && box.Max.y <= height;

        /// <summary>Obrys wszystkiego, co postać ma na sobie.</summary>
        public static GearBulk BulkOf(IEnumerable<ItemInstance> worn, ItemInstance except = null)
        {
            var total = default(GearBulk);
            if (worn == null) return total;
            foreach (var item in worn)
                if (item != null && item != except && item.Definition is WearableDefinition w) total = GearBulk.Combine(total, w.Bulk);
            return total;
        }
    }

    /// <summary>Dlaczego ostatni ruch się nie zmieścił.</summary>
    public enum EnvelopeBlock { None, Backpack, Gear, Stand, Crouch, ProneWithoutPack, Body }

    /// <summary>
    /// Obrys postaci ze sprzętem jako filtr ruchu: przed każdym krokiem sprawdza prostopadłościan sylwetki z plecakiem, kamizelką
    /// i pchanym plecakiem (<see cref="PackDrag"/>) w nowym miejscu. Nie zmieści się: ruch stoi i jest powód (plecak, sprzęt, za nisko na stojąco).
    /// Bryły, w których obrys już tkwi (np. rampa pod nogami leżącej postaci), nie blokują.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class GearEnvelope : MonoBehaviour, IMoveFilter
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Equipment equipment;
        [SerializeField] private EnvelopeSettings settings = new EnvelopeSettings();
        [Tooltip("Jak długo po zablokowaniu widać podpowiedź (s).")]
        [SerializeField] private float hintTime = 1.5f;
        [Tooltip("Jak daleko przed sobą (m) sprawdzać przejście dla podpowiedzi.")]
        [SerializeField] private float lookAhead = 0.3f;

        private PackDrag _drag;
        private readonly Collider[] _hits = new Collider[32];
        private readonly HashSet<Collider> _already = new HashSet<Collider>();
        private GearBulk _bulk, _bulkWithoutPack;
        private ItemInstance _pack;
        private float _bulkTimer, _blockTimer;
        private GUIStyle _style;

        public EnvelopeSettings Settings => settings;
        public GearBulk Bulk => _bulk;
        /// <summary>Powód ostatniej blokady (w oknie <see cref="hintTime"/>), inaczej None.</summary>
        public EnvelopeBlock LastBlock { get; private set; }
        /// <summary>Niedawno plecak na plecach nie zmieścił się w przejściu (bez niego by przeszedł).</summary>
        public bool RecentlyBlockedByPack => _blockTimer > 0f && (LastBlock == EnvelopeBlock.Backpack || LastBlock == EnvelopeBlock.ProneWithoutPack);

        public void Configure(PlayerMotor playerMotor, Equipment playerEquipment) { motor = playerMotor; equipment = playerEquipment; }

        private void Awake() => _drag = GetComponent<PackDrag>();

        private void OnEnable() { if (motor != null) motor.MoveFilter = this; }
        private void OnDisable() { if (motor != null && ReferenceEquals(motor.MoveFilter, this)) motor.MoveFilter = null; }
        private void OnDestroy() => DebugOverlay.RemoveLine("Obrys");

        private void Update()
        {
            if (motor != null && motor.MoveFilter == null) motor.MoveFilter = this;
            if ((_bulkTimer -= Time.deltaTime) <= 0f) { _bulkTimer = 0.25f; RefreshBulk(); }
            if (_blockTimer > 0f) { _blockTimer -= Time.deltaTime; if (_blockTimer <= 0f) LastBlock = EnvelopeBlock.None; }
            var box = BodyBox();
            DebugOverlay.SetLine("Obrys", $"{box} ({_bulk}){(_drag != null && _drag.Dragging ? ", plecak pchany przed sobą" : "")}");
        }

        private void RefreshBulk()
        {
            _pack = null;
            if (equipment == null) { _bulk = _bulkWithoutPack = default; return; }
            foreach (var item in equipment.Items) if (item.Definition is BackpackDefinition) { _pack = item; break; }
            if (!settings.GearCatches) { _bulk = _bulkWithoutPack = default; return; }
            _bulk = EnvelopeMath.BulkOf(equipment.Items);
            _bulkWithoutPack = EnvelopeMath.BulkOf(equipment.Items, _pack);
        }

        /// <summary>Obrys ciała ze sprzętem w obecnej postawie (układ gracza).</summary>
        public EnvelopeBox BodyBox() => EnvelopeMath.Box(CurrentStance(), _bulk, settings);

        /// <summary>Postawa obrysu: przejście do leżenia liczy się od połowy.</summary>
        private Stance CurrentStance()
        {
            if (motor == null) return Stance.Stand;
            if (motor.ProneAmount > 0.5f) return Stance.Prone;
            return motor.Stance == Stance.Stand && motor.CrouchAmount < 0.5f ? Stance.Stand : Stance.Crouch;
        }

        public Vector3 Filter(Vector3 delta)
        {
            if (!isActiveAndEnabled) return delta;
            RefreshBulkIfChanged();
            var stance = CurrentStance();
            var body = EnvelopeMath.Box(stance, _bulk, settings);
            var packBox = default(EnvelopeBox);
            bool hasPackBox = _drag != null && _drag.TryGetLocalBox(out packBox);

            // Bryły, w których obrys już jest, nie blokują (wyjście z nich jest dozwolone).
            _already.Clear();
            Collect(transform.position, body, _already);
            if (hasPackBox) Collect(transform.position, packBox, _already);

            // Podpowiedź z wyprzedzeniem: kapsuła często zatrzymuje się przed obrysem, więc sprawdzamy kawałek dalej w kierunku ruchu.
            Vector3 forward = transform.forward;
            if (Vector3.Dot(delta, forward) > 0f)
            {
                var ahead = transform.position + delta.normalized * lookAhead;
                if (!Fits(ahead, body, hasPackBox, packBox)) Diagnose(ahead, stance, hasPackBox, packBox);
            }

            Vector3 target = transform.position + delta;
            if (Fits(target, body, hasPackBox, packBox)) return delta;

            // Ślizg wzdłuż przeszkody: osobno w bok i w przód ciała.
            Vector3 right = transform.right;
            Vector3 along = forward * Vector3.Dot(delta, forward), side = right * Vector3.Dot(delta, right);
            Vector3 allowed = Vector3.zero;
            if (along.sqrMagnitude > 1e-10f && Fits(transform.position + along, body, hasPackBox, packBox)) allowed = along;
            else if (side.sqrMagnitude > 1e-10f && Fits(transform.position + side, body, hasPackBox, packBox)) allowed = side;
            return allowed;
        }

        private void RefreshBulkIfChanged()
        {
            if (equipment == null) return;
            ItemInstance pack = null;
            foreach (var item in equipment.Items) if (item.Definition is BackpackDefinition) { pack = item; break; }
            if (pack != _pack) RefreshBulk();
        }

        private void Diagnose(Vector3 target, Stance stance, bool hasPackBox, EnvelopeBox packBox)
        {
            var block = EnvelopeBlock.Body;
            // Przed sobą tylko ściana (nic by nie pomogło): bez podpowiedzi, poprzednia gaśnie sama.
            if (_pack != null && Fits(target, EnvelopeMath.Box(stance, _bulkWithoutPack, settings), hasPackBox, packBox)) block = EnvelopeBlock.Backpack;
            else if (!_bulk.IsZero && Fits(target, EnvelopeMath.Box(stance, default, settings), hasPackBox, packBox)) block = EnvelopeBlock.Gear;
            else if (stance == Stance.Stand && Fits(target, EnvelopeMath.Box(Stance.Crouch, _bulk, settings), hasPackBox, packBox)) block = EnvelopeBlock.Stand;
            else if (stance != Stance.Prone && Fits(target, EnvelopeMath.Box(Stance.Prone, _bulk, settings), hasPackBox, packBox)) block = EnvelopeBlock.Crouch;
            else if (stance != Stance.Prone && _pack != null && Fits(target, EnvelopeMath.Box(Stance.Prone, _bulkWithoutPack, settings), hasPackBox, packBox))
                block = EnvelopeBlock.ProneWithoutPack;
            if (block == EnvelopeBlock.Body) return;
            LastBlock = block;
            _blockTimer = hintTime;
        }

        /// <summary>Czy w obecnym miejscu zmieści się sylwetka z obrysem <paramref name="bulk"/> w postawie <paramref name="stance"/> (np. przed założeniem plecaka).</summary>
        public bool FitsHere(GearBulk bulk, Stance stance)
        {
            _already.Clear();
            return Free(transform.position, EnvelopeMath.Box(stance, bulk, settings));
        }

        /// <summary>Obrys z dodatkowym elementem (np. plecak, który postać chce założyć).</summary>
        public GearBulk BulkWith(WearableDefinition extra) => extra != null && settings.GearCatches ? GearBulk.Combine(_bulk, extra.Bulk) : _bulk;

        private bool Fits(Vector3 feet, EnvelopeBox body, bool hasPackBox, EnvelopeBox packBox) =>
            Free(feet, body) && (!hasPackBox || Free(feet, packBox));

        private bool Free(Vector3 feet, EnvelopeBox box)
        {
            var rot = transform.rotation;
            int n = Physics.OverlapBoxNonAlloc(feet + rot * box.Center, box.HalfExtents * 0.98f, _hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Blocks(_hits[i]) && !_already.Contains(_hits[i])) return false;
            return true;
        }

        private void Collect(Vector3 feet, EnvelopeBox box, HashSet<Collider> into)
        {
            var rot = transform.rotation;
            int n = Physics.OverlapBoxNonAlloc(feet + rot * box.Center, box.HalfExtents * 0.98f, _hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Blocks(_hits[i])) into.Add(_hits[i]);
        }

        /// <summary>Blokują bryły świata; nie blokuje własne ciało ani luźne przedmioty z fizyką (magazynek na ziemi).</summary>
        private bool Blocks(Collider c)
        {
            if (c == null || c.transform.IsChildOf(transform)) return false;
            var body = c.attachedRigidbody;
            return body == null || body.isKinematic;
        }

        public static string BlockHint(EnvelopeBlock block) => block switch
        {
            EnvelopeBlock.Backpack => "Plecak nie przejdzie. B: zdejmij go i pchaj przed sobą",
            EnvelopeBlock.Gear => "Sprzęt na sobie zahacza. Za ciasno",
            EnvelopeBlock.Stand => "Za nisko na stojąco. C: kucnij",
            EnvelopeBlock.Crouch => "Za nisko. Z: połóż się i czołgaj",
            EnvelopeBlock.ProneWithoutPack => "Tylko na leżąco i bez plecaka. Z: połóż się, B: plecak przed sobą",
            _ => null,
        };

        private void OnGUI()
        {
            if (_blockTimer <= 0f || (_drag != null && _drag.Dragging && (LastBlock == EnvelopeBlock.Backpack || LastBlock == EnvelopeBlock.ProneWithoutPack))) return;
            string hint = BlockHint(LastBlock);
            if (hint == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            GUI.Label(new Rect(0, Screen.height * 0.62f, Screen.width, 24), hint, _style);
        }
    }
}
