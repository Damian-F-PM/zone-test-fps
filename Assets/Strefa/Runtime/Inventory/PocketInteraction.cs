using System.Collections;
using System.Collections.Generic;
using Strefa.Body;
using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kieszenie w pierwszej osobie, bez ekranu ekwipunku. Spojrzenie w dół włącza tryb kieszeni: broń schodzi
    /// do low ready, przy kieszeniach pojawiają się ikony ze stałymi numerami 1–9/0 (kieszeń poza kadrem: ikona przy krawędzi).
    /// Cyfra: jeden przedmiot → akcja domyślna; kilka → lista przy kieszeni i druga cyfra; przedmiot w ręce → schowaj.
    /// Lewa dłoń sięga do punktu kieszeni (cel IK przez ILeftHandGoal). PPM albo spojrzenie w górę zamyka listę i tryb.
    /// Przedmiot w świecie przed oczami i w zasięgu ręki (zdjęty plecak, zrzucony magazynek): bez numerów. Kieszeń wybiera się
    /// spojrzeniem (pojawia się wyraźny opis zawartości), potwierdza klawiszem interakcji E; przy kilku przedmiotach lista i cyfra.
    /// Pozostałe widoczne kieszenie mają szarą, przygaszoną kropkę. Przy oglądanym plecaku są też symbole (strzałki obrotu, góra,
    /// położenie na plecach): spojrzenie na symbol i E zmienia widok (BackpackHandling.UseControl).
    /// Luźny przedmiot: spojrzenie i E bierze go do ręki. G upuszcza trzymany przedmiot.
    /// Ręka wg zegara (z góry, 12 na wprost): przód i lewa strona lewą ręką, od 1:30 do 6 prawą (puszcza chwyt,
    /// broń trzyma sama lewa). Zgodny magazynek z ładownicy nie trafia do ręki, tylko do broni (przeładowanie taktyczne).
    /// </summary>
    [DefaultExecutionOrder(30)]
    public sealed class PocketInteraction : MonoBehaviour, ILeftHandGoal, IRightHandGoal
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private ReloadController reload;
        [SerializeField] private Equipment equipment;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform leftHandRest;
        [SerializeField] private Transform eye;
        [SerializeField] private Transform rightHand;
        [SerializeField] private MagazineSupply supply;
        [SerializeField] private BackpackHandling backpack;

        [Header("Tryb kieszeni")]
        [Tooltip("Pochylenie kamery w dół (stopnie), od którego włącza się tryb kieszeni.")]
        [SerializeField] private float enterPitch = 35f;
        [Tooltip("Pochylenie, poniżej którego tryb się wyłącza (histereza).")]
        [SerializeField] private float exitPitch = 28f;
        [SerializeField] private int fontSize = 13;
        [Tooltip("Przesunięcie kamery w trybie kieszeni, w układzie ciała (x w prawo, y w górę, z do przodu). " +
                 "Podniesienie oka trzyma kamerę z dala od kamizelki (bez przycinania brył).")]
        [SerializeField] private Vector3 viewOffset = new Vector3(0f, 0.08f, 0f);
        [Tooltip("Ile pochylenia przejmuje tułów w trybie kieszeni (0 = tułów prosty, patrzy sama głowa).")]
        [Range(0f, 1f)] [SerializeField] private float torsoPitchScale = 0.2f;
        [SerializeField] private float viewBlendSpeed = 4f;
        [SerializeField] private FirstPersonBodySolver bodySolver;

        [Header("Przedmioty w świecie")]
        [Tooltip("Zasięg ręki od ciała (m, w poziomie) dla przedmiotów na ziemi.")]
        [SerializeField] private float reach = 1.3f;
        [Tooltip("Największy kąt od kierunku patrzenia, przy którym przedmiot jest „przed oczami”.")]
        [SerializeField] private float focusAngle = 22f;
        [Tooltip("Kąt „przed oczami” dla plecaka trzymanego w rękach (jest niżej i bliżej niż przedmiot na ziemi).")]
        [SerializeField] private float heldFocusAngle = 40f;
        [Tooltip("Największy kąt od kierunku patrzenia do kieszeni przedmiotu w świecie, żeby była „wskazana”.")]
        [SerializeField] private float pocketGazeAngle = 9f;
        [SerializeField] private int gazeFontSize = 18;
        [Tooltip("Największy kąt od kierunku patrzenia do symbolu obrotu przy plecaku, żeby był „wskazany”.")]
        [SerializeField] private float controlGazeAngle = 6f;
        [SerializeField] private float dotSize = 10f;
        [SerializeField] private float controlIconSize = 34f;

        [Header("Ruch dłoni")]
        [SerializeField] private float moveTime = 0.3f;
        [SerializeField] private float blendTimeout = 1f;
        [Tooltip("Od którego kąta (zegar z góry, 0 = na wprost, 45 = 1:30) kieszeń obsługuje prawa ręka.")]
        [SerializeField] private float rightHandFromDegrees = 45f;
        [Tooltip("Prawa dłoń przy boku (układ gracza), gdy trzyma przedmiot.")]
        [SerializeField] private Vector3 rightHandRest = new Vector3(0.20f, 1.00f, 0.22f);

        private readonly PocketHotkeyMap _hotkeys = new PocketHotkeyMap();
        private ILeftHandGoal _fallbackGoal;
        private const int SlotCountGuard = PocketHotkeyMap.SlotCount;
        private bool _modeActive;
        private float _viewBlend;
        private Pocket _openPocket;
        private bool _busy;
        private readonly bool[] _goalActive = new bool[2];
        private readonly Vector3[] _goalPos = new Vector3[2];
        private readonly Quaternion[] _goalRot = new Quaternion[2];
        private Hand _hand, _heldHand;
        private ItemInstance _held;
        private GameObject _heldVisual;
        private string _lastMessage = "";
        private GUIStyle _iconStyle, _listStyle;
        private WorldItem _focus;
        private Pocket _gazePocket;
        private readonly List<Transform> _gazeAnchors = new List<Transform>();
        private GUIStyle _gazeStyle;
        private int _gazeControl = -1;
        private readonly List<Vector3> _focusPoints = new List<Vector3>();

        public bool ModeActive => _modeActive;
        /// <summary>Dłoń sięga albo wykonuje akcję.</summary>
        public bool Busy => _busy;
        /// <summary>Ręce zajęte przez inny system (np. zdejmowanie plecaka): cyfry nieaktywne, broń w low ready.</summary>
        public bool ExternalBusy { get; set; }
        /// <summary>Przedmiot w świecie, który przejął cyfry (null = kieszenie na ciele).</summary>
        public WorldItem Focus => _focus;
        /// <summary>Kieszeń przedmiotu w świecie, na którą gracz patrzy (null = żadna).</summary>
        public Pocket GazePocket => _gazePocket;
        public ItemInstance Held => _held;
        /// <summary>Ręka, w której jest trzymany przedmiot.</summary>
        public Hand HeldHand => _heldHand;
        /// <summary>Plecak trzymany w rękach (lewa go trzyma, prawa sięga do komór).</summary>
        public bool BackpackInHands => backpack != null && backpack.InHands;
        /// <summary>Plecak oglądany (w ręce albo na ziemi przed postacią): tryb kieszeni włączony, wzrok na plecaku.</summary>
        public bool BackpackOpen => backpack != null && backpack.Current != null;
        /// <summary>Indeks symbolu przy plecaku, na który gracz patrzy (-1 = żaden).</summary>
        public int GazeControl => _gazeControl;
        public PocketHotkeyMap Hotkeys => _hotkeys;

        public void SetBodySolver(FirstPersonBodySolver solver) => bodySolver = solver;

        public void SetHandsAndSources(Transform rightHandBone, MagazineSupply magazineSupply, BackpackHandling backpackHandling)
        {
            rightHand = rightHandBone; supply = magazineSupply; backpack = backpackHandling;
        }

        public void Configure(PlayerInputReader reader, LookController lookController, WeaponHandler weaponHandler, ReloadController reloadController,
            Equipment playerEquipment, Camera cam, Transform leftHandBone, Transform leftRest, Transform eyePoint)
        {
            input = reader; look = lookController; handler = weaponHandler; reload = reloadController;
            equipment = playerEquipment; viewCamera = cam; leftHand = leftHandBone; leftHandRest = leftRest; eye = eyePoint;
        }

        private void OnEnable() { if (equipment != null) equipment.Changed += RefreshHotkeys; }
        private void OnDisable() { if (equipment != null) equipment.Changed -= RefreshHotkeys; }

        private void Start()
        {
            // ReloadController ustawia się jako cel lewej dłoni w swoim Start (wcześniej); tu przejmujemy i przekazujemy dalej.
            if (handler != null)
            {
                _fallbackGoal = handler.LeftHandGoal;
                handler.LeftHandGoal = this;
                handler.RightHandGoal = this;
            }
            RefreshHotkeys();
        }

        /// <summary>Numery dla kieszeni dostępnych bez zdejmowania (plecak pomijany).</summary>
        public void RefreshHotkeys()
        {
            if (equipment == null) return;
            var list = new List<(Pocket, Vector3)>();
            foreach (var (_, pocket) in equipment.Worn.Pockets())
            {
                var anchor = equipment.AnchorOf(pocket);
                if (anchor != null) list.Add((pocket, transform.InverseTransformPoint(anchor.position)));
            }
            _hotkeys.Refresh(list);
            if (_openPocket != null && _hotkeys.IndexOf(_openPocket) < 0) _openPocket = null;
        }

        private void Update()
        {
            if (input == null || look == null || equipment == null) return;

            float down = -look.State.CameraPitch;
            bool reloading = reload != null && reload.IsReloading;
            if (!_modeActive && (down >= enterPitch || BackpackOpen) && !reloading) _modeActive = true;
            else if (_modeActive && ((down < exitPitch && !BackpackOpen) || reloading)) { _modeActive = false; _openPocket = null; }

            if (_modeActive && input.AimPressedThisFrame && !BackpackOpen) { _modeActive = false; _openPocket = null; }

            _viewBlend = Mathf.MoveTowards(_viewBlend, _modeActive ? 1f : 0f, viewBlendSpeed * Time.deltaTime);
            float blend = Mathf.SmoothStep(0f, 1f, _viewBlend);
            if (bodySolver != null)
            {
                bodySolver.ViewOffset = viewOffset * blend + (backpack != null ? backpack.ViewLean : Vector3.zero);
                bodySolver.TorsoPitchScale = Mathf.Lerp(1f, torsoPitchScale, blend);
            }

            bool busy = _busy || ExternalBusy;
            if (handler != null) handler.StanceOverride = _modeActive || busy ? ReadyStance.LowReady : (ReadyStance?)null;
            if (reload != null) reload.InputBlocked = _modeActive || busy || _held != null || BackpackInHands;

            var focus = _modeActive && !_busy ? FindFocus() : (_busy ? _focus : null);
            if (focus != _focus) { _focus = focus; _openPocket = null; }
            _gazeControl = _focus != null && !_busy && BackpackOpen && _focus == backpack.Current && viewCamera != null
                ? backpack.PickControl(viewCamera.transform.position, viewCamera.transform.forward, controlGazeAngle) : -1;
            var gaze = _gazeControl >= 0 ? null : _focus != null && !_busy ? FindGazePocket() : (_busy ? _gazePocket : null);
            if (gaze != _gazePocket) { _gazePocket = gaze; if (_openPocket != null && _openPocket != gaze && _focus != null) _openPocket = null; }

            if (_modeActive && !busy && input.InteractPressedThisFrame && _focus != null) OnInteract();
            // Cyfry: kieszenie na ciele, a przy przedmiocie w świecie tylko wybór z otwartej listy.
            if (_modeActive && !busy && input.DigitPressedThisFrame >= 0 && (_focus == null || _openPocket != null)) OnDigit(input.DigitPressedThisFrame);
            if (!busy && _held != null && input.DropPressedThisFrame) DropHeld();

            DebugOverlay.SetLine("Kieszenie (tryb)", $"{(_modeActive ? (_focus != null ? $"patrzysz na: {_focus.DisplayName}" : "patrzysz na kieszenie") : "—")}{(_busy ? ", sięgam" : "")}" +
                $"{(_held != null ? $", w ręce: {_held}" : "")}{(string.IsNullOrEmpty(_lastMessage) ? "" : $" | {_lastMessage}")}");
        }

        /// <summary>Kieszeń pod cyfrą: przedmiotu w świecie przed oczami albo na ciele.</summary>
        private Pocket Target(int digit)
        {
            if (_focus == null) return _hotkeys[digit];
            return digit >= 0 && digit < _focus.Pockets.Count ? _focus.Pockets[digit] : null;
        }

        /// <summary>Punkt kieszeni: na ciele albo na przedmiocie w świecie.</summary>
        private Transform AnchorOf(Pocket pocket)
        {
            if (pocket == null) return null;
            var anchor = equipment != null ? equipment.AnchorOf(pocket) : null;
            if (anchor != null) return anchor;
            if (_focus != null && (anchor = _focus.AnchorOf(pocket)) != null) return anchor;
            var owner = WorldItem.Owning(pocket);
            return owner != null ? owner.AnchorOf(pocket) : null;
        }

        private WorldItem FindFocus()
        {
            if (BackpackOpen) return backpack.Current; // oglądany plecak zawsze przed oczami
            var all = WorldItem.All;
            if (all.Count == 0 || viewCamera == null) return null;
            _focusPoints.Clear();
            foreach (var w in all) _focusPoints.Add(w.Center);
            var cam = viewCamera.transform;
            int i = WorldItem.PickFocus(cam.position, cam.forward, transform.position, _focusPoints, reach, focusAngle);
            // Plecak w rękach jest tuż pod brodą: przy zwykłym spojrzeniu w dół leży poza wąskim kątem, więc dostaje szerszy.
            if (i < 0 && BackpackInHands)
                for (int k = 0; k < all.Count; k++)
                    if (all[k].IsHeld && Vector3.Angle(cam.forward, _focusPoints[k] - cam.position) <= heldFocusAngle) { i = k; break; }
            if (i < 0) return null;
            // Kieszeń na ciele bliżej kierunku patrzenia wygrywa (magazynek pod stopami nie zabiera cyfr ładownicom).
            float itemAngle = Vector3.Angle(cam.forward, _focusPoints[i] - cam.position);
            for (int k = 0; k < PocketHotkeyMap.SlotCount; k++)
            {
                var anchor = _hotkeys[k] != null ? equipment.AnchorOf(_hotkeys[k]) : null;
                if (anchor != null && Vector3.Angle(cam.forward, anchor.position - cam.position) < itemAngle) return null;
            }
            return all[i];
        }

        /// <summary>Kieszeń przedmiotu w świecie wskazana wzrokiem (luźny przedmiot ma jedną „kieszeń na ziemi”).</summary>
        private Pocket FindGazePocket()
        {
            if (_focus == null || viewCamera == null) return null;
            if (!_focus.IsContainer) return _focus.Pockets.Count > 0 ? _focus.Pockets[0] : null;
            _gazeAnchors.Clear();
            foreach (var p in _focus.Pockets) _gazeAnchors.Add(_focus.AnchorOf(p));
            var cam = viewCamera.transform;
            int i = WorldItem.PickPocket(cam.position, cam.forward, _gazeAnchors, pocketGazeAngle, MinFacing());
            return i >= 0 ? _focus.Pockets[i] : null;
        }

        /// <summary>Jak bardzo ściana kieszeni musi patrzeć na oko: plecak w ręce obraca się skokowo, więc i kieszenie na skos się liczą.</summary>
        private float MinFacing() => _focus != null && _focus.IsHeld ? -0.1f : 0.2f;

        /// <summary>E przy przedmiocie w świecie: symbol widoku plecaka, albo schowaj trzymany, weź jedyny, otwórz listę (drugie E zamyka).</summary>
        private void OnInteract()
        {
            if (_gazeControl >= 0 && backpack != null) { _openPocket = null; backpack.UseControl(_gazeControl); return; }
            var target = _gazePocket;
            if (target == null) { _lastMessage = "spójrz na kieszeń albo strzałkę"; return; }
            if (_openPocket == target) { _openPocket = null; return; }
            if (AnchorOf(target) == null) return;
            if (_held != null) { StartCoroutine(StoreRoutine(target)); return; }
            int count = target.ItemCount;
            if (count == 0) { _lastMessage = $"{target.Spec.DisplayName}: pusta"; return; }
            if (count == 1) { foreach (var item in target.Items) { Pick(target, item); break; } return; }
            _openPocket = target;
        }

        private void DropHeld()
        {
            var hand = _heldHand == Hand.Right ? rightHand : leftHand;
            var at = _heldVisual != null ? _heldVisual.transform : (hand != null ? hand : transform);
            WorldItem.Spawn(_held, at.position, at.rotation, equipment.GreyboxMaterial, null, transform.forward * 0.5f);
            _lastMessage = $"Upuszczono: {_held.Definition.DisplayName}";
            _held = null;
            HideHeld();
            if (_heldHand == Hand.Right && !BackpackInHands) { handler.SetRightHandTarget(1f); handler.SetAnchorTargets(1f, 1f); }
            if (_heldHand == Hand.Left) handler.SetAnchorTargets(1f, 1f);
        }

        private void OnDigit(int digit)
        {
            if (_openPocket != null)
            {
                var items = new List<ItemInstance>(_openPocket.Items);
                var pocket = _openPocket;
                _openPocket = null;
                if (digit < items.Count) Pick(pocket, items[digit]);
                return;
            }

            // Każda kieszeń z numerem jest pod ręką; ta poza kadrem (np. biodrowa – nie widać jej przy wysuniętej
            // głowie) ma ikonę przy krawędzi ekranu i też da się ją wybrać.
            var target = Target(digit);
            if (target == null || AnchorOf(target) == null) return;

            if (_held != null) { StartCoroutine(StoreRoutine(target)); return; }
            int count = target.ItemCount;
            if (count == 0) { _lastMessage = $"{target.Spec.DisplayName}: pusta"; return; }
            if (count == 1) { foreach (var item in target.Items) { Pick(target, item); break; } return; }
            _openPocket = target;
        }

        /// <summary>Wybrany przedmiot: zgodny magazynek z kieszeni na ciele → przeładowanie (taktyczne, gdy jest wpięty); reszta → akcja przedmiotu.</summary>
        private void Pick(Pocket pocket, ItemInstance item)
        {
            if (TryReloadWith(pocket, item)) return;
            StartCoroutine(TakeRoutine(pocket, item));
        }

        private bool TryReloadWith(Pocket pocket, ItemInstance item)
        {
            if (supply == null || reload == null || handler == null || reload.IsReloading) return false;
            if (BackpackInHands || handler.SlingWeight > 0.05f) return false;
            if (equipment.AnchorOf(pocket) == null) return false; // tylko kieszenie na ciele (nie plecak na ziemi)
            if (!MagazineRules.Compatible(item, handler.Ammo.Capacity)) return false;
            var magazine = supply.Select(pocket, item);
            if (magazine == null || !reload.BeginWith(magazine)) return false;
            _lastMessage = handler.Ammo.MagazineInserted ? $"Przeładowanie taktyczne: {item}" : $"Wpinam: {item}";
            _modeActive = false;
            _openPocket = null;
            return true;
        }

        /// <summary>Ręka do kieszeni: z plecakiem w rękach zawsze prawa; inaczej zegar (prawa od godziny 1:30 do 6).</summary>
        private Hand HandFor(Transform anchor)
        {
            if (BackpackInHands) return Hand.Right;
            return HandPoses.SideFor(transform.InverseTransformPoint(anchor.position), rightHandFromDegrees);
        }

        // --- Sekwencje dłoni ---

        private IEnumerator TakeRoutine(Pocket pocket, ItemInstance item)
        {
            var anchor = AnchorOf(pocket);
            if (anchor == null) yield break;
            var action = ItemActions.DefaultFor(item);
            _busy = true;
            _hand = HandFor(anchor);

            // Dłoń puszcza broń i idzie do kieszeni (waga sama przenika od chwytu do celu).
            yield return Release(() => PocketPose(anchor));
            yield return Hold(() => PocketPose(anchor), 0.1f);

            if (!pocket.Contains(item)) { yield return BackToWeapon(() => PocketPose(anchor)); _busy = false; yield break; }

            switch (action.Motion)
            {
                case ActionMotion.TakeToHand:
                    // Poza z chwili wyjęcia: luźny przedmiot z ziemi znika razem ze swoim punktem.
                    var taken = PocketPose(anchor);
                    pocket.Remove(item);
                    _held = item;
                    _heldHand = _hand;
                    ShowHeld(item, _hand);
                    _lastMessage = $"Wzięto ({(_hand == Hand.Right ? "prawa" : "lewa")}): {item.Definition.DisplayName}";
                    yield return Move(() => taken, () => RestPose(_hand), moveTime);
                    ClearGoal();
                    break;

                default:
                    ShowHeld(item, _hand);
                    System.Func<(Vector3, Quaternion)> use = action.Motion == ActionMotion.ConsumeAtMouth
                        ? (System.Func<(Vector3, Quaternion)>)(() => MouthPose(_hand)) : () => FrontPose(_hand);
                    yield return Move(() => PocketPose(anchor), use, moveTime);
                    yield return Hold(use, action.Duration);
                    _lastMessage = action.Apply(item, pocket) ?? "";
                    HideHeld();
                    yield return BackToWeapon(use);
                    break;
            }
            _busy = false;
            RefreshHotkeys();
        }

        private IEnumerator StoreRoutine(Pocket pocket)
        {
            var anchor = AnchorOf(pocket);
            if (anchor == null || _held == null) yield break;
            _busy = true;
            _hand = _heldHand;
            yield return Move(() => RestPose(_hand), () => PocketPose(anchor), moveTime);
            yield return Hold(() => PocketPose(anchor), 0.1f);
            if (pocket.CanAdd(_held) && pocket.TryAdd(_held))
            {
                _lastMessage = $"Schowano: {_held.Definition.DisplayName} → {pocket.Spec.DisplayName}";
                _held = null;
                HideHeld();
                yield return BackToWeapon(() => PocketPose(anchor));
            }
            else
            {
                _lastMessage = $"{_held.Definition.DisplayName} nie mieści się w: {pocket.Spec.DisplayName}";
                yield return Move(() => PocketPose(anchor), () => RestPose(_hand), moveTime);
                ClearGoal();
            }
            _busy = false;
        }

        /// <summary>Dłoń puszcza broń: lewa łoże (kolba zostaje w dołku), prawa chwyt (broń przejmuje lewa, lufą w dół).</summary>
        private IEnumerator Release(System.Func<(Vector3, Quaternion)> goal)
        {
            if (_hand == Hand.Left)
            {
                handler.SetAnchorTargets(1f, 0f);
                for (float t = 0f; t < blendTimeout && handler.LeftHandWeight > 0.02f; t += Time.deltaTime) { SetGoal(goal()); yield return null; }
            }
            else
            {
                handler.SetRightHandTarget(0f);
                handler.SetAnchorTargets(0f, 1f);
                for (float t = 0f; t < blendTimeout && handler.RightHandWeight > 0.02f; t += Time.deltaTime) { SetGoal(goal()); yield return null; }
            }
        }

        /// <summary>Dłoń wraca na broń (cel stoi w miejscu, waga przenika do chwytu); z plecakiem w rękach wraca na plecak.</summary>
        private IEnumerator BackToWeapon(System.Func<(Vector3, Quaternion)> from)
        {
            if (_hand == Hand.Right && BackpackInHands)
            {
                // Broń wisi na ramieniu: prawa wraca przy bok (albo na plecak, jeśli go trzyma).
                yield return Move(from, () => RestPose(Hand.Right), moveTime);
                ClearGoal();
                yield break;
            }
            if (_hand == Hand.Left)
            {
                handler.SetAnchorTargets(1f, 1f);
                for (float t = 0f; t < blendTimeout && handler.LeftHandWeight < 0.98f; t += Time.deltaTime) { SetGoal(from()); yield return null; }
            }
            else
            {
                handler.SetRightHandTarget(1f);
                handler.SetAnchorTargets(1f, 1f);
                for (float t = 0f; t < blendTimeout && handler.RightHandWeight < 0.98f; t += Time.deltaTime) { SetGoal(from()); yield return null; }
            }
            ClearGoal();
        }

        private IEnumerator Move(System.Func<(Vector3, Quaternion)> from, System.Func<(Vector3, Quaternion)> to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                var (pa, ra) = from();
                var (pb, rb) = to();
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                SetGoal((Vector3.Lerp(pa, pb, k), Quaternion.Slerp(ra, rb, k)));
                yield return null;
            }
            SetGoal(to());
        }

        private IEnumerator Hold(System.Func<(Vector3, Quaternion)> pose, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                SetGoal(pose());
                yield return null;
            }
        }

        private void SetGoal((Vector3 pos, Quaternion rot) pose)
        {
            int i = (int)_hand;
            _goalActive[i] = true; _goalPos[i] = pose.pos; _goalRot[i] = pose.rot;
        }

        private void ClearGoal() => _goalActive[(int)_hand] = false;

        public bool TryGetLeftHandGoal(out Vector3 position, out Quaternion rotation)
        {
            if (_goalActive[0]) { position = _goalPos[0]; rotation = _goalRot[0]; return true; }
            if (backpack != null && backpack.TryGetHoldPose(Hand.Left, out position, out rotation)) return true;
            if (_fallbackGoal != null) return _fallbackGoal.TryGetLeftHandGoal(out position, out rotation);
            position = default; rotation = Quaternion.identity;
            return false;
        }

        public bool TryGetRightHandGoal(out Vector3 position, out Quaternion rotation)
        {
            if (_goalActive[1]) { position = _goalPos[1]; rotation = _goalRot[1]; return true; }
            if (backpack != null && backpack.TryGetHoldPose(Hand.Right, out position, out rotation)) return true;
            position = default; rotation = Quaternion.identity;
            return false;
        }

        private (Vector3, Quaternion) PocketPose(Transform anchor)
        {
            if (anchor == null) return RestPose(_hand);
            // Plecak w ręce: dłoń wchodzi do kieszeni od strony jej ściany (bok, przód), wnętrzem do plecaka.
            var owner = anchor.GetComponentInParent<WorldItem>();
            if (owner != null && owner.IsHeld)
                return (anchor.position + anchor.forward * 0.04f, Quaternion.LookRotation(-anchor.forward, Vector3.up) * HandPoses.Palm(_hand));
            return HandPoses.AtPocket(anchor, transform.forward, _hand);
        }

        private static Vector3 Mirror(Vector3 v, Hand hand) => hand == Hand.Right ? new Vector3(-v.x, v.y, v.z) : v;

        private (Vector3, Quaternion) MouthPose(Hand hand)
        {
            if (eye == null) return RestPose(hand);
            return (eye.TransformPoint(Mirror(new Vector3(-0.03f, -0.10f, 0.12f), hand)), eye.rotation * HandPoses.Palm(hand));
        }

        private (Vector3, Quaternion) FrontPose(Hand hand)
        {
            if (eye == null) return RestPose(hand);
            return (eye.TransformPoint(Mirror(new Vector3(-0.08f, -0.35f, 0.30f), hand)), eye.rotation * HandPoses.Palm(hand));
        }

        private (Vector3, Quaternion) RestPose(Hand hand)
        {
            if (BackpackInHands && backpack.TryGetHoldPose(hand, out var bp, out var br)) return (bp, br);
            if (hand == Hand.Right)
                return (transform.TransformPoint(rightHandRest), transform.rotation * Quaternion.Euler(0f, 0f, -90f));
            if (leftHandRest != null) return (leftHandRest.position, leftHandRest.rotation);
            return leftHand != null ? (leftHand.position, leftHand.rotation) : (transform.position, transform.rotation);
        }

        // --- Przedmiot w dłoni (greybox) ---

        private void ShowHeld(ItemInstance item, Hand hand)
        {
            HideHeld();
            var bone = hand == Hand.Right ? rightHand : leftHand;
            if (bone == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"Held_{item.Definition.Id}";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(bone, false);
            var size = item.Size;
            go.transform.localPosition = Mirror(new Vector3(-0.07f, -0.05f, 0f), hand);
            go.transform.localScale = new Vector3(0.04f * size.y + 0.02f, 0.04f, 0.05f * size.x + 0.02f);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (equipment.GreyboxMaterial != null) renderer.sharedMaterial = equipment.GreyboxMaterial;
            _heldVisual = go;
        }

        private void HideHeld()
        {
            if (_heldVisual != null) Object.Destroy(_heldVisual);
            _heldVisual = null;
        }

        // --- Przedmiot w świecie: opis wskazanej kieszeni (IMGUI, placeholder wyglądu) ---

        private void DrawFocusGui()
        {
            _gazeStyle ??= new GUIStyle(GUI.skin.box) { fontSize = gazeFontSize, alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(12, 12, 8, 8) };

            bool open = BackpackOpen && _focus == backpack.Current;
            string where = _focus.IsHeld ? "w ręce" : open ? $"na ziemi, {BackpackHandling.ViewName(backpack.View)}{(backpack.Laid ? ", na plecach" : "")}" : "na ziemi";
            string hint = _focus.Item.Definition is BackpackDefinition ? (_focus.IsHeld ? "  (B: załóż, G: odłóż)" : "  (B: załóż)") : "";
            var title = new GUIContent($"{_focus.DisplayName} – {where}{hint}");
            Vector2 ts = _iconStyle.CalcSize(title);
            GUI.Box(new Rect((Screen.width - ts.x) * 0.5f, 16, ts.x, ts.y), title, _iconStyle);

            // Kieszenie: wskazana jasna, pozostałe widoczne – szara, przygaszona kropka.
            if (_focus.IsContainer && viewCamera != null)
            {
                var eyePos = viewCamera.transform.position;
                float minFacing = MinFacing();
                foreach (var p in _focus.Pockets)
                {
                    var a = _focus.AnchorOf(p);
                    if (a == null || Vector3.Dot(a.forward, (eyePos - a.position).normalized) < minFacing) continue;
                    if (!TryGuiPoint(a.position, out var gp)) continue;
                    bool lit = p == _gazePocket;
                    float size = lit ? dotSize * 1.6f : dotSize;
                    DrawIcon(GazeIcons.Dot, gp, size, lit ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(0.62f, 0.62f, 0.6f, 0.5f));
                }
            }

            // Symbole widoku plecaka (strzałki obrotu, góra/dół, położenie).
            if (open)
            {
                var controls = backpack.Controls;
                var points = backpack.ControlPoints;
                for (int i = 0; i < controls.Count && i < points.Count; i++)
                {
                    if (!TryGuiPoint(points[i], out var gp)) continue;
                    bool lit = i == _gazeControl;
                    DrawControl(controls[i], gp, lit ? controlIconSize * 1.25f : controlIconSize,
                        lit ? new Color(1f, 0.92f, 0.55f, 1f) : new Color(0.85f, 0.85f, 0.82f, 0.7f));
                }
            }

            // Punkt wzroku na środku ekranu.
            GUI.Box(new Rect(Screen.width * 0.5f - 3f, Screen.height * 0.5f - 3f, 6f, 6f), GUIContent.none);

            if (open && _gazeControl >= 0 && _gazeControl < backpack.Controls.Count)
            {
                var label = new GUIContent($"[E] {BackpackHandling.ControlLabel(backpack.Controls[_gazeControl], _focus.IsHeld)}");
                Vector2 ls = _gazeStyle.CalcSize(label);
                GUI.Box(new Rect((Screen.width - ls.x) * 0.5f, Screen.height * 0.5f + 24f, ls.x, ls.y), label, _gazeStyle);
                return;
            }

            if (_gazePocket == null) return;
            string action = _held != null ? $"[E] schowaj: {_held.Definition.DisplayName}"
                : _gazePocket.IsEmpty ? "" : _gazePocket.ItemCount == 1 ? "[E] weź" : _openPocket == _gazePocket ? "[E] zamknij" : "[E] otwórz";
            string name = _focus.IsContainer ? _gazePocket.Spec.DisplayName : _focus.DisplayName;
            var sb = new System.Text.StringBuilder(name).Append('\n');
            if (_focus.IsContainer)
            {
                if (_gazePocket.IsEmpty) sb.Append("pusta");
                else
                {
                    int n = 0;
                    foreach (var item in _gazePocket.Items)
                    {
                        if (n > 0) sb.Append('\n');
                        if (_openPocket == _gazePocket) sb.Append(PocketHotkeyMap.Label(n)).Append("  ");
                        sb.Append(item);
                        if (++n >= PocketHotkeyMap.SlotCount) break;
                    }
                }
            }
            if (action.Length > 0) sb.Append('\n').Append(action);
            var content = new GUIContent(sb.ToString());
            Vector2 size = _gazeStyle.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.5f + 24f, size.x, size.y), content, _gazeStyle);
        }

        private bool TryGuiPoint(Vector3 world, out Vector2 gui)
        {
            gui = default;
            if (viewCamera == null) return false;
            Vector3 v = viewCamera.WorldToViewportPoint(world);
            if (v.z < 0.05f) return false;
            gui = new Vector2(v.x * Screen.width, (1f - v.y) * Screen.height);
            return true;
        }

        private static void DrawIcon(Texture2D tex, Vector2 center, float size, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), tex);
            GUI.color = old;
        }

        /// <summary>Symbol: obracana strzałka (w lewo – odbita), strzałka w górę/dół, położenie – obracana strzałka obrócona w dół.</summary>
        private static void DrawControl(ViewControl control, Vector2 center, float size, Color color)
        {
            var matrix = GUI.matrix;
            switch (control)
            {
                case ViewControl.TurnLeft: GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), center); DrawIcon(GazeIcons.TurnArrow, center, size, color); break;
                case ViewControl.TurnRight: DrawIcon(GazeIcons.TurnArrow, center, size, color); break;
                case ViewControl.Up: DrawIcon(GazeIcons.StraightArrow, center, size, color); break;
                case ViewControl.Down: GUIUtility.RotateAroundPivot(180f, center); DrawIcon(GazeIcons.StraightArrow, center, size, color); break;
                case ViewControl.LayOnBack: GUIUtility.RotateAroundPivot(90f, center); DrawIcon(GazeIcons.TurnArrow, center, size * 0.85f, color); break;
                default: GUIUtility.RotateAroundPivot(-90f, center); GUIUtility.ScaleAroundPivot(new Vector2(-1f, 1f), center); DrawIcon(GazeIcons.TurnArrow, center, size * 0.85f, color); break;
            }
            GUI.matrix = matrix;
        }

        // --- Ikony (IMGUI, placeholder wyglądu) ---

        /// <summary>Punkt ikony w układzie GUI. Kieszeń poza kadrem przypinana do krawędzi (onScreen = false).</summary>
        private bool TryScreenPoint(Pocket pocket, out Vector2 guiPoint, out bool onScreen)
        {
            guiPoint = default; onScreen = false;
            var anchor = AnchorOf(pocket);
            if (anchor == null || viewCamera == null) return false;
            Vector3 v = viewCamera.WorldToViewportPoint(anchor.position);
            if (v.z < 0.05f) { v.x = 1f - v.x; v.y = -1f; } // za kamerą: odbicie i w dół (kieszenie są pod nami)
            onScreen = v.x >= 0.02f && v.x <= 0.98f && v.y >= 0.02f && v.y <= 0.98f;
            float x = Mathf.Clamp(v.x, 0.04f, 0.96f), y = Mathf.Clamp(v.y, 0.04f, 0.96f);
            guiPoint = new Vector2(x * Screen.width, (1f - y) * Screen.height);
            return true;
        }

        private void OnGUI()
        {
            if (equipment == null) return;
            if (_iconStyle == null)
            {
                _iconStyle = new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 3, 3) };
                _listStyle = new GUIStyle(_iconStyle) { alignment = TextAnchor.UpperLeft };
            }

            if (_held != null)
            {
                string hint = _modeActive ? "wybierz kieszeń, żeby schować" : "spójrz w dół, żeby schować";
                var c = new GUIContent($"W ręce: {_held}  ({hint})");
                Vector2 size = _iconStyle.CalcSize(c);
                GUI.Box(new Rect(16, Screen.height - size.y - 16, size.x, size.y), c, _iconStyle);
            }

            if (!_modeActive) return;
            if (_focus != null) { DrawFocusGui(); return; }
            var placed = new List<Rect>();
            for (int i = 0; i < PocketHotkeyMap.SlotCount; i++)
            {
                var pocket = Target(i);
                if (pocket == null || !TryScreenPoint(pocket, out var p, out bool onScreen)) continue;
                var content = new GUIContent($"{PocketHotkeyMap.Label(i)}  {PocketHotkeyMap.Summary(pocket)}{(onScreen ? "" : "  ↓")}");
                Vector2 size = _iconStyle.CalcSize(content);
                var rect = new Rect(p.x - size.x * 0.5f, p.y - size.y * 0.5f, size.x, size.y);
                rect.x = Mathf.Clamp(rect.x, 2f, Screen.width - size.x - 2f);
                rect.y = Mathf.Min(rect.y, Screen.height - size.y - 2f);
                // Ikony przy krawędzi często na siebie wchodzą: przesuwamy w górę, aż się nie nakładają.
                for (int guard = 0; guard < SlotCountGuard && placed.Exists(r => r.Overlaps(rect)); guard++) rect.y -= size.y + 2f;
                placed.Add(rect);
                GUI.Box(rect, content, _iconStyle);

                if (pocket == _openPocket)
                {
                    var lines = new System.Text.StringBuilder();
                    int n = 0;
                    foreach (var item in pocket.Items)
                    {
                        if (n >= PocketHotkeyMap.SlotCount) break;
                        if (n > 0) lines.Append('\n');
                        lines.Append(PocketHotkeyMap.Label(n)).Append("  ").Append(item);
                        n++;
                    }
                    var list = new GUIContent(lines.ToString());
                    Vector2 ls = _listStyle.CalcSize(list);
                    GUI.Box(new Rect(rect.xMax + 6, rect.y, ls.x, ls.y), list, _listStyle);
                }
            }
        }
    }
}
