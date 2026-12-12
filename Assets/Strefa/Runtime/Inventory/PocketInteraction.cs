using System.Collections;
using System.Collections.Generic;
using Strefa.Body;
using Strefa.Debugging;
using Strefa.Player;
using Strefa.UI;
using Strefa.Player.Hands;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Kieszenie w pierwszej osobie, bez ekranu ekwipunku. Spojrzenie w dół włącza tryb kieszeni: broń schodzi
    /// do low ready, przy kieszeniach i ładownicach pojawiają się szare kropki ze stałymi numerami 1–9/0 (poza kadrem: numer przy krawędzi).
    /// Zawartość widać dopiero po spojrzeniu na kieszeń; F (interakcja) ją otwiera. Cyfry 1–9/0 to ładownice linii 2 (oporządzenie),
    /// działają też bez patrzenia; linia 1 (ubranie) nie ma cyfr – cała jest pod V (płaskie koło 2D, wybór kierunkiem myszy).
    /// Cyfra: jeden przedmiot → akcja domyślna; kilka → lista przy kieszeni i druga cyfra; przedmiot w ręce → schowaj.
    /// Lewa dłoń sięga do punktu kieszeni (cel IK przez ILeftHandGoal). PPM albo spojrzenie w górę zamyka listę i tryb.
    /// Przedmiot w świecie przed oczami i w zasięgu ręki (zdjęty plecak, zrzucony magazynek): bez numerów. Kieszeń wybiera się
    /// spojrzeniem (pojawia się wyraźny opis zawartości), potwierdza klawiszem interakcji F; przy kilku przedmiotach pierścień.
    /// Pozostałe widoczne kieszenie mają szarą, przygaszoną kropkę. Przy oglądanym plecaku są też symbole (strzałki obrotu, góra,
    /// położenie na plecach): spojrzenie na symbol i F zmienia widok (BackpackHandling.UseControl).
    /// Luźny przedmiot: spojrzenie i F bierze go do ręki. G upuszcza trzymany przedmiot.
    /// Pierścień kieszeni ma szerokość wg pojemności kieszeni (<see cref="RingSizing"/>). Otwarte menu (pierścień, schemat H, koło V)
    /// trzyma <see cref="PlayerInputReader.SetMenu"/> (klawisze idą do menu); mysz obraca kamerę, poza kołem V (wybór kierunkiem myszy) i H (plansza / dotyk).
    /// Ręka wg zegara (z góry, 12 na wprost): przód i lewa strona lewą ręką, od 1:30 do 6 prawą (puszcza chwyt,
    /// broń trzyma sama lewa). Zgodny magazynek z ładownicy nie trafia do ręki, tylko do broni (przeładowanie taktyczne).
    /// </summary>
    [DefaultExecutionOrder(30)]
    public sealed partial class PocketInteraction : MonoBehaviour, ILeftHandGoal, IRightHandGoal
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
        [SerializeField] private float enterPitch = 45f;
        [Tooltip("Pochylenie, poniżej którego tryb się wyłącza (histereza).")]
        [SerializeField] private float exitPitch = 38f;
        [SerializeField] private int fontSize = 13;
        [Tooltip("Przesunięcie kamery w trybie kieszeni, w układzie ciała (x w prawo, y w górę, z do przodu). " +
                 "Podniesienie oka trzyma kamerę z dala od kamizelki (bez przycinania brył).")]
        [SerializeField] private Vector3 viewOffset = Vector3.zero; // kamera zostaje w oczach (bez przesunięcia przy patrzeniu na kieszenie)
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
        [Tooltip("Największy kąt od kierunku patrzenia do kieszeni na ciele (ładownicy), żeby była „wskazana”.")]
        [SerializeField] private float bodyGazeAngle = 8f;
        [Tooltip("Wskazana kieszeń na ciele zostaje wskazana, dopóki kąt nie przekroczy tej wartości (histereza: drobny ruch głowy jej nie gasi).")]
        [SerializeField] private float bodyGazeRelease = 14f;
        [Tooltip("Tryb kieszeni na ciele: ile skrętu w bok przejmuje tułów (reszta to głowa). Mało, żeby ładownice na tułowiu nie uciekały spod wzroku.")]
        [Range(0f, 1f)] [SerializeField] private float pocketTorsoYawScale = 0.1f;
        [Tooltip("Ile pochylenia przejmuje tułów przy plecaku na ziemi (postać nachyla się nad nim).")]
        [Range(0f, 1.5f)] [SerializeField] private float groundTorsoPitchScale = 1f;
        [SerializeField] private float dotSize = 10f;
        [Tooltip("Linia 2 (oporządzenie): ładownice, których kropka leży w tym kręgu wokół środka ekranu, pokazują numer klawisza. Promień jako ułamek wysokości ekranu (0,3 = 30% wysokości, około 22 cm na monitorze 27\").")]
        [Range(0.05f, 0.6f)] [SerializeField] private float numberCircleRadius = 0.3f;
        [SerializeField] private float controlIconSize = 34f;

        [Header("Ruch dłoni")]
        [SerializeField] private float moveTime = 0.3f;
        [SerializeField] private float blendTimeout = 1f;
        [Tooltip("Od którego kąta (zegar z góry, 0 = na wprost, 45 = 1:30) kieszeń obsługuje prawa ręka.")]
        [SerializeField] private float rightHandFromDegrees = 45f;
        [Tooltip("Postawa broni przy patrzeniu na kieszenie, sięganiu i z przedmiotem w drugiej ręce (broń w jednej ręce). Low ready: broń nisko, nie zasłania ładownic.")]
        [SerializeField] private ReadyStance reachStance = ReadyStance.LowReady;
        [Tooltip("Prawa dłoń przy boku (układ gracza), gdy trzyma przedmiot.")]
        [SerializeField] private Vector3 rightHandRest = new Vector3(0.20f, 1.00f, 0.22f);
        [Tooltip("Narzędzie w dłoni (broń na pasie): dłoń względem oka w układzie ciała (lewa; prawa odbita), żeby narzędzie było w kadrze.")]
        [SerializeField] private Vector3 heldToolOffset = new Vector3(-0.15f, -0.22f, 0.42f);
        [SerializeField] private Vector3 heldToolEuler = new Vector3(35f, 15f, 0f);

        [Header("Sięganie do ładownic")]
        [Tooltip("Droga dłoni do otworu ładownicy na ciele: łuk wokół tułowia, czas od długości drogi, zasięg ręki.")]
        [SerializeField] private ReachSettings reachSettings = new ReachSettings();
        [Tooltip("Zapas zasięgu ręki (bark wychodzi do przodu i w dół, tułów lekko się pochyla – np. kieszeń cargo na udzie): długość ręki × tyle.")]
        [SerializeField] private float reachArmScale = 1.25f;

        [Header("Przedramię (Tab)")]
        [Tooltip("Nadgarstek lewej ręki przed oczami, w układzie oka (x w prawo, y w górę, z do przodu).")]
        [SerializeField] private Vector3 forearmWrist = new Vector3(0.03f, -0.05f, 0.30f);
        [Tooltip("Obrót dłoni względem kierunku „od oka do nadgarstka” (grzbiet dłoni do oczu, palce w prawo).")]
        [SerializeField] private Vector3 forearmHandEuler = Vector3.zero;
        [Tooltip("Podpowiedź łokcia przy uniesionym przedramieniu, w układzie oka (łokieć w lewo i w dół).")]
        [SerializeField] private Vector3 forearmElbowHint = new Vector3(-0.6f, -0.35f, 0.25f);

        // Linia 1: kieszenie ubrania; linia 2: oporządzenie (kamizelka, rig, ładownice). Cyfry działają na aktywnej linii (Alt krótko przełącza).
        private readonly PocketHotkeyMap _line1 = new PocketHotkeyMap(), _line2 = new PocketHotkeyMap();
        private InventoryLine _activeLine = InventoryLine.Clothing;
        private PocketHotkeyMap _hotkeys => _activeLine == InventoryLine.Combat ? _line2 : _line1;
        private ILeftHandGoal _fallbackGoal;
        private const int SlotCountGuard = PocketHotkeyMap.SlotCount;
        private bool _modeActive;
        private float _viewBlend;
        private readonly RingSession _radial = new RingSession();
        private readonly List<Pocket> _line1Pockets = new List<Pocket>();
        /// <summary>Koło całej linii 1 (V): płaskie, bez obrotu, działa bez trybu kieszeni (bez patrzenia w dół).</summary>
        private readonly FlatWheel _wheel = new FlatWheel();
        private readonly List<CombinedPockets.Slot> _wheelSlots = new List<CombinedPockets.Slot>();
        private bool _wheelOpen;
        private int _wheelOpenedFrame = -1;
        private GUIStyle _wheelStyle;
        /// <summary>Klucz blokady menu dla schematu (H) i koła (V).</summary>
        private readonly object _schematicMenu = new object(), _wheelMenu = new object();
        /// <summary>Pierścień otwarty cyfrą przy schemacie ciała (H): też działa bez trybu kieszeni.</summary>
        private bool _schematicRing;
        private bool _schematicOpen;
        private readonly List<SchematicMarker> _schematic = new List<SchematicMarker>();
        private readonly List<SchematicPocket> _schematicInput = new List<SchematicPocket>();
        private GUIStyle _schematicStyle, _schematicKeyStyle;
        [Tooltip("Pierścień wyboru z kieszeni: czas obrotu o jedną rzecz (s). Im więcej rzeczy, tym dłużej się szuka.")]
        [SerializeField] private float ringStepTime = 1f;
        private bool _busy;
        private readonly bool[] _goalActive = new bool[2];
        private readonly Vector3[] _goalPos = new Vector3[2];
        private readonly Quaternion[] _goalRot = new Quaternion[2];
        private Hand _hand, _heldHand;
        private ItemInstance _held;
        private Pocket _heldFrom; // kieszeń, z której wzięto trzymany przedmiot (tam wraca pod V)
        private GameObject _heldVisual;
        private string _lastMessage = "";
        private GUIStyle _iconStyle;
        private WorldItem _focus;
        private Pocket _gazePocket;
        private readonly List<Transform> _gazeAnchors = new List<Transform>();
        /// <summary>Wskazane wejście komory (indeks w <see cref="WorldItem.Entries"/> przedmiotu przed oczami; −1 brak).</summary>
        private int _gazeEntry = -1;
        /// <summary>Wejście, którym otwarto komorę: tam sięga ręka (komora z kilkoma wejściami).</summary>
        private Pocket _entryPocket;
        private Transform _entryAnchor;
        /// <summary>Przegródki organizerów otwartych z pierścienia → kieszeń, w której leży organizer (tam sięga ręka).</summary>
        private readonly Dictionary<Pocket, Pocket> _organizerParent = new Dictionary<Pocket, Pocket>();
        private GUIStyle _gazeStyle, _numberStyle;
        private Pocket _bodyGaze;
        private int _gazeControl = -1;
        private readonly List<Vector3> _focusPoints = new List<Vector3>();
        private readonly QuickAccess _quick = new QuickAccess();
        private (Vector3 pos, Quaternion rot)? _toolPose;
        private bool _toolSlung;

        public bool ModeActive => _modeActive;
        /// <summary>Inny system ma pod F cel poza ciałem gracza (np. martwe ciało do przeszukania); wtedy F bez kieszeni w spojrzeniu nie podpowiada.</summary>
        public bool ExternalInteractTarget { get; set; }
        /// <summary>Inny system trzyma postać nad czymś na ziemi (przeszukanie ciała): tułów nachyla się jak nad plecakiem na ziemi.</summary>
        public bool ExternalGroundView { get; set; }
        /// <summary>Wychylenie kamery (układ ciała) od innego systemu (przeszukanie ciała), dodawane jak wychylenie nad plecakiem.</summary>
        public Vector3 ExternalViewLean { get; set; }
        /// <summary>Lewe przedramię uniesione przed oczy (Tab, po dojściu ręki).</summary>
        public bool ForearmRaised => _forearmRaised;
        private bool _forearmRaised, _forearmPhase, _forearmPending;
        private float _elbowBlend;
        /// <summary>Dłoń sięga albo wykonuje akcję.</summary>
        public bool Busy => _busy;
        /// <summary>Ręce zajęte przez inny system (np. zdejmowanie plecaka): cyfry nieaktywne, broń w low ready.</summary>
        public bool ExternalBusy { get; set; }
        /// <summary>Przedmiot w świecie, który przejął cyfry (null = kieszenie na ciele).</summary>
        public WorldItem Focus => _focus;
        /// <summary>Kieszeń przedmiotu w świecie, na którą gracz patrzy (null = żadna).</summary>
        public Pocket GazePocket => _gazePocket;
        /// <summary>Wskazane wejście kieszeni przedmiotu w świecie (dane wejścia albo null = jedyne, z góry).</summary>
        public PocketEntry GazeEntry => _focus != null && _gazeEntry >= 0 && _gazeEntry < _focus.Entries.Count ? _focus.Entries[_gazeEntry].Entry : null;
        public ItemInstance Held => _held;
        /// <summary>Ręka, w której jest trzymany przedmiot.</summary>
        public Hand HeldHand => _heldHand;
        /// <summary>Plecak trzymany w rękach (lewa go trzyma, prawa sięga do komór).</summary>
        public bool BackpackInHands => backpack != null && backpack.InHands;
        /// <summary>Plecak oglądany (w ręce albo na ziemi przed postacią): tryb kieszeni włączony, wzrok na plecaku.</summary>
        public bool BackpackOpen => backpack != null && backpack.Current != null;
        /// <summary>Indeks symbolu przy plecaku, na który gracz patrzy (-1 = żaden).</summary>
        public int GazeControl => _gazeControl;
        /// <summary>Numery aktywnej linii (1: ubranie, 2: oporządzenie).</summary>
        public PocketHotkeyMap Hotkeys => _hotkeys;
        public PocketHotkeyMap HotkeysOf(InventoryLine line) => line == InventoryLine.Combat ? _line2 : _line1;
        /// <summary>Linia, na którą działają cyfry: 1 ubranie (domyślnie), 2 oporządzenie.</summary>
        public InventoryLine ActiveLine => _activeLine;

        /// <summary>Ustawia linię, na którą działają cyfry (1 ubranie, 2 oporządzenie); zmiana zamyka listę i wskazanie.</summary>
        public void SetLine(InventoryLine line)
        {
            if (line == _activeLine) return;
            _activeLine = line;
            _bodyGaze = null;
        }
        /// <summary>W dłoni jest narzędzie (tag „Tool”): broń wisi na pasie.</summary>
        public bool HoldsTool => ToolRules.IsTool(_held);
        /// <summary>Szybki dostęp: wybrane narzędzie i jego kieszeń.</summary>
        public QuickAccess Quick => _quick;

        /// <summary>
        /// Cel dłoni z narzędziem ustawiany przez inny system (np. łom w szczelinie drzwi); null oddaje dłoń do pozy z narzędziem.
        /// Działa, gdy w dłoni jest narzędzie i dłoń nie wykonuje innej sekwencji.
        /// </summary>
        public void SetToolPose((Vector3, Quaternion)? pose) => _toolPose = pose;

        /// <summary>Broń została na pasie po innej czynności (plecak), a w dłoni jest narzędzie: od teraz broń wraca dopiero po schowaniu narzędzia.</summary>
        public void AdoptSling() { if (HoldsTwoHanded) _toolSlung = true; }

        /// <summary>W dłoni przedmiot na dwie ręce (łom, wytrychy, lina): broń na pasie. Inne systemy oddają wtedy pas kieszeniom.</summary>
        public bool HoldsTwoHanded => HandRules.NeedsBothHands(_held);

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
        private void OnDisable()
        {
            if (equipment != null) equipment.Changed -= RefreshHotkeys;
            CloseWheel();
            SetSchematic(false);
        }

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

        /// <summary>Numery dla kieszeni dostępnych bez zdejmowania (plecak pomijany), osobno dla linii 1 (ubranie) i 2 (oporządzenie).</summary>
        public void RefreshHotkeys()
        {
            if (equipment == null) return;
            var clothing = new List<(Pocket, Vector3)>();
            var combat = new List<(Pocket, Vector3)>();
            foreach (var (owner, pocket) in equipment.Worn.Pockets())
            {
                var anchor = equipment.AnchorOf(pocket);
                if (anchor == null) continue;
                var line = InventoryLines.LineOf(WornSet.WearableOf(owner));
                if (line == InventoryLine.Backpack) continue;
                (line == InventoryLine.Combat ? combat : clothing).Add((pocket, transform.InverseTransformPoint(anchor.position)));
            }
            _line1.Refresh(clothing);
            _line1Pockets.Clear();
            foreach (var (pocket, _) in clothing) _line1Pockets.Add(pocket);
            _line2.Refresh(combat);
        }

        private void Update()
        {
            if (input == null || look == null || equipment == null) return;

            float down = -look.State.CameraPitch;
            bool reloading = reload != null && reload.IsReloading;
            if (!_modeActive && (down >= enterPitch || BackpackOpen) && !reloading) _modeActive = true;
            else if (_modeActive && ((down < exitPitch && !BackpackOpen) || reloading)) { _modeActive = false; _radial.Close(); }

            if (_modeActive && input.AimPressedThisFrame && !BackpackOpen && !_radial.IsOpen) { _modeActive = false; }

            _viewBlend = Mathf.MoveTowards(_viewBlend, _modeActive ? 1f : 0f, viewBlendSpeed * Time.deltaTime);
            float blend = Mathf.SmoothStep(0f, 1f, _viewBlend);
            if (bodySolver != null)
            {
                // Oko zostaje w głowie (bez cofania za kamizelkę). Przy kieszeniach na ciele tułów prawie się nie skręca,
                // więc ładownice na nim nie uciekają spod wzroku, gdy głowa obraca się w ich stronę.
                bodySolver.ViewOffset = viewOffset * blend + (backpack != null ? backpack.ViewLean : Vector3.zero) + ExternalViewLean;
                bool overGround = (BackpackOpen && !BackpackInHands) || ExternalGroundView;
                bodySolver.TorsoPitchScale = Mathf.Lerp(1f, overGround ? groundTorsoPitchScale : torsoPitchScale, blend);
                bodySolver.TorsoYawScale = Mathf.Lerp(1f, BackpackOpen || ExternalGroundView ? 1f : pocketTorsoYawScale, blend);
                look.HoldBody = _modeActive && !BackpackOpen && !ExternalGroundView;
            }

            _elbowBlend = Mathf.MoveTowards(_elbowBlend, _forearmPhase ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, moveTime));
            if (bodySolver != null)
            {
                // Łokieć: przedramię przed oczami (Tab) albo sięganie za siebie (łokieć w bok i do tyłu), silniejsze wygrywa.
                float forearm = Mathf.SmoothStep(0f, 1f, _elbowBlend);
                if (forearm >= _reachElbow[0])
                {
                    bodySolver.LeftElbowHintWeight = forearm;
                    if (eye != null) bodySolver.LeftElbowHintOverride = eye.TransformPoint(forearmElbowHint);
                }
                else { bodySolver.LeftElbowHintWeight = _reachElbow[0]; bodySolver.LeftElbowHintOverride = _reachElbowHint[0]; }
                bodySolver.RightElbowHintWeight = _reachElbow[1];
                bodySolver.RightElbowHintOverride = _reachElbowHint[1];
                bodySolver.LeftTaskCurl = _curl[0];
                bodySolver.RightTaskCurl = _curl[1];
            }

            TickTouchFrozen();
            bool busy = _busy || ExternalBusy;
            if (handler != null)
            {
                // Ręka przy kieszeniach albo z przedmiotem (broń w jednej ręce): broń w postawie sięgania (domyślnie low ready, nie zasłania kadru).
                bool oneHanded = _held != null && !_toolSlung;
                if (_modeActive || busy || oneHanded || _touchOn || _touchFrozen) handler.Hands.ClaimStance(this, reachStance);
                else handler.Hands.ReleaseStance(this);
                // Przedmiot w jednej ręce: ręka zostaje zajęta (np. po odłożeniu plecaka, który miał ręce w trakcie wyjmowania).
                if (oneHanded && !_busy) handler.Hands.ClaimHand(this, _heldHand, HandUse.Item);
            }
            if (reload != null) reload.InputBlocked = _modeActive || busy || _held != null || BackpackInHands || _radial.IsOpen;

            var focus = _modeActive && !_busy ? FindFocus() : (_busy ? _focus : null);
            if (focus != _focus && !_radial.IsOpen) _focus = focus;
            _gazeControl = _focus != null && !_busy && BackpackOpen && _focus == backpack.Current && viewCamera != null
                ? backpack.PickControl(viewCamera.transform.position, viewCamera.transform.forward, controlGazeAngle) : -1;
            var gaze = _gazeControl >= 0 ? null : _focus != null && !_busy ? FindGazePocket() : (_busy ? _gazePocket : null);
            if (gaze != _gazePocket) _gazePocket = gaze;

            var bodyGaze = _modeActive && _focus == null && !_busy ? FindBodyGaze() : (_busy ? _bodyGaze : null);
            if (bodyGaze != _bodyGaze) _bodyGaze = bodyGaze;

            // Koło linii 1 (V): mysz wybiera kierunkiem, F/LPM bierze, R/PPM/Esc/V zamyka.
            if (_wheelOpen)
            {
                if (busy || BackpackOpen || _held != null) CloseWheel();
                else { SetSchematic(false); TickWheel(); return; }
            }

            // Otwarty pierścień (wybór z kieszeni): przejmuje mysz, E/Q obraca, F/LPM zatwierdza, R/PPM/Esc cofa albo zamyka.
            if (_radial.IsOpen)
            {
                bool free = _schematicRing;
                if (busy || (!_modeActive && !free) || (free && BackpackOpen)) _radial.Close();
                else { SetSchematic(false); _radial.Tick(); return; }
            }
            _schematicRing = false;

            // Linia 2 (oporządzenie) działa, dopóki trwa freelook (lewy Alt przytrzymany); bez freelooka linia 1 (ubranie).
            if (!_busy) SetLine(InventoryLines.LineFor(input.Freelook)); // sięganie w trakcie kończy się na swojej linii
            if (!busy && input.ForearmHeld && !_forearmPhase && !_forearmPending && !BackpackOpen && !reloading) { StartForearm(); busy = _busy || ExternalBusy; }
            if (!busy && input.QuickAccessPressedThisFrame) OnQuickAccess();
            if (!busy && _held != null && input.LineRingPressedThisFrame) ReturnHeld();
            else if (!busy && input.LineRingPressedThisFrame) { OpenLineWheel(); if (_wheelOpen) { SetSchematic(false); return; } }
            // H przytrzymane: plansza albo dotyk (U przełącza); cyfra sięga do ładownicy linii 2 jak w trybie kieszeni.
            TickVariantKey();
            SetSchematic((input.SchematicHeld || ForceSchematic) && !busy && !BackpackOpen);
            if (_schematicOpen) RefreshSchematic();
            if (TickSchematicVariant()) return;
            if (_schematicOpen && !_modeActive && input.DigitPressedThisFrame >= 0)
            {
                OnDigit(input.DigitPressedThisFrame);
                _schematicRing = _radial.IsOpen;
            }
            if (_modeActive && !busy && input.InteractPressedThisFrame) { if (_focus != null) OnInteract(); else OnBodyInteract(); }
            // Cyfry: ładownice linii 2 (przy przedmiocie w świecie wybór jest wzrokiem i F).
            if (_modeActive && !busy && input.DigitPressedThisFrame >= 0 && _focus == null) OnDigit(input.DigitPressedThisFrame);
            if (!busy && _held != null && input.DropPressedThisFrame) DropHeld();

            DebugOverlay.SetLine("Kieszenie (tryb)", $"{(_modeActive ? (_focus != null ? $"patrzysz na: {_focus.DisplayName}" : "patrzysz na kieszenie") : "—")}{(_busy ? ", sięgam" : "")}" +
                $"{(_held != null ? $", w ręce: {_held}" : "")}{(string.IsNullOrEmpty(_lastMessage) ? "" : $" | {_lastMessage}")}");
        }

        /// <summary>Kieszeń pod cyfrą: przedmiotu w świecie przed oczami albo ładownica linii 2 (linia 1 nie ma cyfr, jest pod V).</summary>
        private Pocket Target(int digit)
        {
            if (_focus == null) return _line2[digit];
            return digit >= 0 && digit < _focus.Pockets.Count ? _focus.Pockets[digit] : null;
        }

        /// <summary>Punkt kieszeni: na ciele albo na przedmiocie w świecie.</summary>
        private Transform AnchorOf(Pocket pocket)
        {
            if (pocket == null) return null;
            if (_organizerParent.TryGetValue(pocket, out var parent)) return AnchorOf(parent);
            if (pocket == _entryPocket && _entryAnchor != null) return _entryAnchor;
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
            _gazeEntry = -1;
            if (!_focus.IsContainer) return _focus.Pockets.Count > 0 ? _focus.Pockets[0] : null;
            // Kropki to wejścia: komora z kilkoma wejściami (góra, bok, spód) ma kilka.
            var entries = _focus.Entries;
            _gazeAnchors.Clear();
            foreach (var e in entries) _gazeAnchors.Add(e.Anchor);
            var cam = viewCamera.transform;
            int i = WorldItem.PickPocket(cam.position, cam.forward, _gazeAnchors, pocketGazeAngle, MinFacing());
            _gazeEntry = i;
            return i >= 0 ? entries[i].Pocket : null;
        }

        /// <summary>Jak bardzo ściana kieszeni musi patrzeć na oko: plecak w ręce obraca się skokowo, więc i kieszenie na skos się liczą.</summary>
        private float MinFacing() => _focus != null && _focus.IsHeld ? -0.1f : 0.2f;

        /// <summary>F przy przedmiocie w świecie: symbol widoku plecaka, albo schowaj trzymany, albo menu kołowe z zawartością kieszeni.</summary>
        private void OnInteract()
        {
            if (_gazeControl >= 0 && backpack != null) { backpack.UseControl(_gazeControl); return; }
            var target = _gazePocket;
            if (target == null) { _lastMessage = "spójrz na kieszeń albo strzałkę"; return; }
            // Ręka sięga do wskazanego wejścia (góra, bok, spód).
            var entry = _gazeEntry >= 0 && _gazeEntry < _focus.Entries.Count ? _focus.Entries[_gazeEntry] : default;
            _entryPocket = entry.Pocket == target ? target : null;
            _entryAnchor = entry.Pocket == target ? entry.Anchor : null;
            if (AnchorOf(target) == null) return;
            if (HeldSwapRules.StoreDirectly(_held, target)) { StartCoroutine(StoreRoutine(target)); return; }
            if (target.IsEmpty) { _lastMessage = $"{target.Spec.DisplayName}: pusta"; return; }
            OpenRadial(target, _focus.IsContainer ? PocketLayers.Title(target.Spec, entry.Entry) : _focus.DisplayName, entry.Pocket == target ? entry.Side : EntrySide.Top);
        }

        /// <summary>Kieszeń na ciele (ładownica), na którą patrzy gracz: najbliżej kierunku patrzenia, nie dalej niż bodyGazeAngle.</summary>
        private Pocket FindBodyGaze()
        {
            if (viewCamera == null) return null;
            var cam = viewCamera.transform;
            int current = _bodyGaze != null ? _hotkeys.IndexOf(_bodyGaze) : -1;
            var angles = new float[PocketHotkeyMap.SlotCount];
            for (int i = 0; i < angles.Length; i++)
            {
                var pocket = _hotkeys[i];
                var anchor = pocket != null ? equipment.AnchorOf(pocket) : null;
                angles[i] = anchor != null ? Vector3.Angle(cam.forward, anchor.position - cam.position) : float.MaxValue;
            }
            int pick = GazePick.Choose(angles, current, bodyGazeAngle, bodyGazeRelease);
            return pick >= 0 ? _hotkeys[pick] : null;
        }

        /// <summary>F przy kieszeni na ciele: schowaj trzymany albo menu kołowe z zawartością.</summary>
        private void OnBodyInteract()
        {
            if (_bodyGaze == null) { if (!HoldsTool && !ExternalInteractTarget) _lastMessage = "spójrz na kieszeń albo użyj cyfry"; return; } // z narzędziem F może iść do drzwi
            if (AnchorOf(_bodyGaze) == null) return;
            if (HeldSwapRules.StoreDirectly(_held, _bodyGaze)) { StartCoroutine(StoreRoutine(_bodyGaze)); return; }
            if (_bodyGaze.IsEmpty) { _lastMessage = $"{_bodyGaze.Spec.DisplayName}: pusta"; return; }
            OpenRadial(_bodyGaze, _bodyGaze.Spec.DisplayName);
        }

        /// <summary>Zabiera przedmiot z dłoni bez upuszczania go w świecie (np. lina zawiązana na punkcie kotwicznym).</summary>
        /// <param name="keepSling">Ręce dalej zajęte (np. lina zawiązana, ale trzymana do zjazdu): broń zostaje na pasie do <see cref="EndExternalHold"/>.</param>
        public ItemInstance TakeHeld(bool keepSling = false)
        {
            if (_held == null) return null;
            var item = _held;
            _held = null;
            _heldFrom = null;
            HideHeld();
            _toolPose = null;
            if (!(keepSling && _toolSlung)) ReleaseHands();
            return item;
        }

        /// <summary>
        /// Przedmiot prosto do prawej ręki (np. ze zbrojowni testowej, gdy nigdzie się nie mieści); przy przedmiocie na dwie ręce broń idzie na pas.
        /// False, gdy ręka jest zajęta albo trwa sięganie.
        /// </summary>
        public bool TryGiveToHand(ItemInstance item)
        {
            if (item == null || _held != null || _busy || BackpackOpen) return false;
            _held = item;
            _heldFrom = null;
            _heldHand = Hand.Right;
            _toolPose = null;
            if (ToolRules.IsTool(item)) _quick.Remember(item, null);
            ShowHeld(item, Hand.Right);
            // Przedmiot na dwie ręce: broń na pas; jednoręczny: prawa trzyma przedmiot, broń zostaje w lewej za łoże.
            if (HandRules.NeedsBothHands(item)) StartCoroutine(SlingRoutine(true));
            else if (handler != null) handler.Hands.ClaimHand(this, Hand.Right, HandUse.Item);
            _lastMessage = $"W ręce: {item.Definition.DisplayName}";
            return true;
        }

        /// <summary>Inny system skończył trzymać coś w rękach (lina po zjeździe albo puszczona): broń wraca z pasa, jeśli dłoń jest pusta.</summary>
        public void EndExternalHold()
        {
            if (_held == null && _toolSlung && !_busy) UnslingNow();
        }

        /// <summary>
        /// V z przedmiotem w ręce: wraca do kieszeni, z której go wzięto (a gdy tam nie wejdzie albo jej nie ma pod ręką,
        /// do pierwszej kieszeni na ciele z miejscem). Bez miejsca zostaje w ręce z komunikatem.
        /// </summary>
        private void ReturnHeld()
        {
            if (_held == null || BackpackInHands) { if (BackpackInHands) _lastMessage = "Ręce zajęte plecakiem"; return; }
            var target = ReturnTarget();
            if (target == null) { _lastMessage = $"{_held.Definition.DisplayName}: brak miejsca w kieszeniach, upuść (G)"; return; }
            StartCoroutine(StoreRoutine(target));
        }

        /// <summary>Kieszeń, do której wraca trzymany przedmiot: pochodzenia, a gdy tam nie wejdzie – pierwsza na ciele z miejscem; null: nigdzie.</summary>
        private Pocket ReturnTarget()
        {
            if (_held == null) return null;
            var origin = _heldFrom != null && AnchorOf(_heldFrom) != null ? _heldFrom : null;
            var fallback = new List<Pocket>(_line1Pockets);
            fallback.AddRange(BodyPockets());
            var target = HandReturn.Target(origin, fallback, _held);
            return target != null && AnchorOf(target) != null ? target : null;
        }

        /// <summary>
        /// Sięgnięcie po kolejny przedmiot z czymś w dłoni: trzymany wraca z animacją do kieszeni pochodzenia (albo pierwszej z miejscem),
        /// potem dłoń sięga po wybrany. Bez miejsca trzymany zostaje w dłoni z komunikatem.
        /// </summary>
        private void SwapThenPick(Pocket pocket, ItemInstance item)
        {
            if (BackpackInHands) { _lastMessage = "Ręce zajęte plecakiem"; return; }
            var target = ReturnTarget();
            if (HeldSwapRules.Decide(_held, target) == HeldSwap.Refuse)
            {
                _lastMessage = $"{_held.Definition.DisplayName}: brak miejsca w kieszeniach – schowaj ręcznie albo upuść (G)";
                return;
            }
            StartCoroutine(SwapRoutine(target, pocket, item));
        }

        private IEnumerator SwapRoutine(Pocket returnTo, Pocket pocket, ItemInstance item)
        {
            yield return StoreRoutine(returnTo);
            if (_held != null) yield break; // nie zmieścił się: komunikat z chowania
            if (pocket.Contains(item)) Pick(pocket, item);
        }

        /// <summary>Kieszeń, z której wzięto trzymany przedmiot (null: nie z kieszeni); do testów.</summary>
        public Pocket HeldFrom => _heldFrom;

        private void DropHeld()
        {
            var hand = _heldHand == Hand.Right ? rightHand : leftHand;
            var at = _heldVisual != null ? _heldVisual.transform : (hand != null ? hand : transform);
            WorldItem.Spawn(_held, at.position, at.rotation, equipment.GreyboxMaterial, null, transform.forward * 0.5f);
            _lastMessage = $"Upuszczono: {_held.Definition.DisplayName}";
            if (_quick.Tool == _held) _quick.Forget();
            _held = null;
            _heldFrom = null;
            HideHeld();
            ReleaseHands();
        }

        private void OnDigit(int digit)
        {
            // Każda kieszeń z numerem jest pod ręką; ta poza kadrem (np. biodrowa – nie widać jej przy wysuniętej
            // głowie) ma ikonę przy krawędzi ekranu i też da się ją wybrać.
            UsePocket(Target(digit));
        }

        /// <summary>
        /// Pierścień z zawartością kieszeni: każdy przedmiot zajmuje łuk proporcjonalny do swoich kratek, wolne kratki to pusty łuk.
        /// Zatwierdzony przedmiot idzie tą samą drogą co cyfra (przeładowanie, akcja, do ręki).
        /// </summary>
        private void OpenRadial(Pocket pocket, string title, EntrySide side = EntrySide.Top, int select = 0)
        {
            // Warstwy: od wejścia (z góry od wierzchu, z dołu od spodu, z boku od środka).
            var items = PocketLayers.Order(pocket, side);
            var entries = new List<RadialEntry>();
            foreach (var item in items)
                entries.Add(new RadialEntry(Label(item), RadialIcons.For(item.Definition), true, CombinedPockets.CellsOf(item), item));
            // Przedmiot w dłoni: ostatnia pozycja chowa go tutaj (wybór innej rzeczy oddaje trzymany do kieszeni pochodzenia).
            var heldHere = _held != null && pocket.CanAdd(_held) ? _held : null;
            if (heldHere != null)
                entries.Add(new RadialEntry($"Schowaj tutaj: {heldHere.Definition.DisplayName}", RadialIcons.For(heldHere.Definition), true, CombinedPockets.CellsOf(heldHere), heldHere));
            // Kieszeń pod okryciem wierzchnim (płaszcz, rozpięta kurtka): dostępna, ale szuka się w niej wolniej.
            var veil = equipment != null ? equipment.Worn.VeiledBy(pocket) : null;
            if (veil != null) title = $"{title} (pod: {veil.Definition.DisplayName})";
            _radial.StepTime = ringStepTime * (veil != null ? WornSet.VeiledStepFactor : 1f);
            _radial.Width = RingSizing.WidthFor(Capacity(pocket));
            _radial.ModelMaterial = equipment != null ? equipment.GreyboxMaterial : null;
            _organizerRing = false;
            _radial.Open(input, look, title, entries, index =>
            {
                if (index < items.Count && pocket.Contains(items[index]))
                    Choose(pocket, items[index], () => OpenRadial(pocket, title, side, index));
                else if (index == items.Count && heldHere != null && _held == heldHere)
                    StartCoroutine(StoreRoutine(pocket));
            }, pocket.FreeCells, select);
        }

        /// <summary>Napis pozycji: organizer dostaje znak, że otwiera się dalej.</summary>
        private static string Label(ItemInstance item) => OrganizerDefinition.Is(item) ? $"{item} »" : item.ToString();

        /// <summary>Wybór z pierścienia: organizer otwiera swój pierścień (PPM wraca do <paramref name="reopenParent"/>), reszta jak cyfra.</summary>
        private void Choose(Pocket pocket, ItemInstance item, System.Action reopenParent)
        {
            if (OrganizerDefinition.Is(item)) { OpenOrganizer(pocket, item, reopenParent); return; }
            Pick(pocket, item);
        }

        /// <summary>
        /// Zagnieżdżony pierścień organizera: wszystkie przegródki jak jedna kieszeń plus „Weź całą”. PPM / Esc wraca do pierścienia komory
        /// (na tej samej pozycji). Ręka sięga do komory, w której leży organizer.
        /// </summary>
        private void OpenOrganizer(Pocket parent, ItemInstance organizer, System.Action reopenParent, int select = 0)
        {
            var pockets = new List<Pocket>(InventoryQuery.PocketsOf(organizer));
            foreach (var p in pockets) _organizerParent[p] = parent;
            var slots = CombinedPockets.Items(pockets);
            var entries = new List<RadialEntry>();
            foreach (var s in slots) entries.Add(new RadialEntry(Label(s.Item), RadialIcons.For(s.Item.Definition), true, s.Cells, s.Item));
            entries.Add(new RadialEntry($"Weź całą: {organizer.Definition.DisplayName}", RadialIcons.For(organizer.Definition), true, 1f, organizer));
            _radial.StepTime = ringStepTime;
            int capacity = 0;
            foreach (var p in pockets) capacity += Capacity(p);
            _radial.Width = RingSizing.WidthFor(capacity);
            _radial.ModelMaterial = equipment != null ? equipment.GreyboxMaterial : null;
            _radial.Open(input, look, organizer.Definition.DisplayName, entries, index =>
            {
                if (index >= slots.Count) { if (parent.Contains(organizer)) Pick(parent, organizer); return; }
                var s = slots[index];
                if (s.Pocket.Contains(s.Item))
                    Choose(s.Pocket, s.Item, () => OpenOrganizer(parent, organizer, reopenParent, index));
            }, CombinedPockets.FreeCells(pockets), select, reopenParent);
            _organizerRing = _radial.IsOpen;
        }

        /// <summary>Pojemność kieszeni w kratkach (rozmiar pierścienia).</summary>
        private static int Capacity(Pocket pocket) => pocket.Spec.Grid.x * pocket.Spec.Grid.y;

        /// <summary>Otwarty pierścień organizera (tytuł = nazwa organizera); do testów.</summary>
        public bool OrganizerRingOpen => _radial.IsOpen && _organizerRing;
        private bool _organizerRing;

        /// <summary>
        /// V: płaskie koło z całą linią 1 – wszystkie kieszenie ubrania jako jedna kieszeń, przedmioty równo wokół środka ekranu.
        /// Bez patrzenia w dół i bez obrotu z opóźnieniem (wzięcie z ubrania nie wymaga przeszukiwania); wybrany przedmiot idzie tą samą drogą co cyfra.
        /// </summary>
        private void OpenLineWheel()
        {
            if (BackpackOpen) { _lastMessage = "najpierw odłóż albo załóż plecak"; return; }
            if (_held != null) { _lastMessage = "ręka zajęta – V chowa przedmiot, G upuszcza"; return; }
            _wheelSlots.Clear();
            _wheelSlots.AddRange(CombinedPockets.Items(_line1Pockets));
            if (_wheelSlots.Count == 0) { _lastMessage = "linia 1: pusto"; return; }
            _wheel.Radius = Screen.height * 0.12f;
            _wheel.Open(_wheelSlots.Count);
            _wheelOpen = true;
            _wheelOpenedFrame = Time.frameCount;
            if (look != null) look.MouseCaptured = true;
            input.HandsBusy = true;
            input.SetMenu(_wheelMenu, true);
            input.BlockLook(_wheelMenu, true); // na chwilę koła mysz wybiera kierunek, kamera stoi
        }

        private void CloseWheel()
        {
            if (!_wheelOpen) return;
            _wheelOpen = false;
            if (look != null) look.MouseCaptured = false;
            if (input != null) { input.HandsBusy = false; input.SetMenu(_wheelMenu, false); input.BlockLook(_wheelMenu, false); }
        }

        private void TickWheel()
        {
            if (Time.frameCount == _wheelOpenedFrame) return; // V, które otworzyło koło, nie zamyka go od razu
            _wheel.Move(input.PointerDelta);
            if (input.MenuBackPressedThisFrame || input.RightClickPressedThisFrame || input.CancelPressedThisFrame || input.LineRingPressedThisFrame)
            {
                CloseWheel();
                return;
            }
            if ((input.MenuConfirmPressedThisFrame || input.LeftClickPressedThisFrame) && _wheel.Hover >= 0)
            {
                var s = _wheelSlots[_wheel.Hover];
                CloseWheel();
                if (s.Pocket.Contains(s.Item)) Pick(s.Pocket, s.Item);
            }
        }

        /// <summary>Wskazuje pozycję koła linii 1 (do testów: zamiast ruchu myszy).</summary>
        public void PointWheel(Vector2 direction) { if (_wheelOpen) _wheel.Move(direction.normalized * _wheel.Radius * 2f); }

        /// <summary>Koło linii 1 (V) otwarte.</summary>
        public bool LineWheelOpen => _wheelOpen;
        /// <summary>Model koła linii 1 (wskazana pozycja); do testów.</summary>
        public FlatWheel LineWheel => _wheel;
        /// <summary>Przedmioty w kole linii 1 (kolejność pozycji).</summary>
        public IReadOnlyList<CombinedPockets.Slot> LineWheelSlots => _wheelSlots;

        /// <summary>Schemat ciała (H przytrzymane) widoczny.</summary>
        public bool SchematicOpen => _schematicOpen;
        /// <summary>Znaczniki ostatnio pokazanego schematu (do testów i podglądu).</summary>
        public IReadOnlyList<SchematicMarker> Schematic => _schematic;

        /// <summary>Znaczniki kieszeni obu linii z punktów na ciele (układ postaci: od stóp, x w prawo).</summary>
        private void RefreshSchematic()
        {
            _schematicInput.Clear();
            foreach (var line in new[] { InventoryLine.Clothing, InventoryLine.Combat })
            {
                var map = HotkeysOf(line);
                for (int i = 0; i < PocketHotkeyMap.SlotCount; i++)
                {
                    var pocket = map[i];
                    var anchor = pocket != null && equipment != null ? equipment.AnchorOf(pocket) : null;
                    if (anchor == null) continue;
                    var names = new List<string>();
                    foreach (var item in pocket.Items)
                        names.Add(string.IsNullOrEmpty(item.Definition.ShortName) ? item.Definition.DisplayName : item.Definition.ShortName);
                    _schematicInput.Add(new SchematicPocket(i, line == InventoryLine.Combat ? 2 : 1, pocket.Spec.DisplayName,
                        transform.InverseTransformPoint(anchor.position), names, equipment.Worn.IsVeiled(pocket)));
                }
            }
            // Wysokość postaci z wysokości oczu (oczy ok. 93% wzrostu).
            float eye = viewCamera != null ? transform.InverseTransformPoint(viewCamera.transform.position).y : 1.65f;
            _schematic.Clear();
            _schematic.AddRange(BodySchematic.Layout(_schematicInput, eye / 0.93f));
        }

        /// <summary>Kieszenie linii 1 (ubranie) w kolejności numerów.</summary>
        public IReadOnlyList<Pocket> Line1Pockets => _line1Pockets;

        /// <summary>Pierścień kieszeni (model obrotu i wyboru; do testów i podglądu).</summary>
        public RingSession Ring => _radial;

        /// <summary>Menu kołowe kieszeni jest otwarte (mysz i strzał zajęte).</summary>
        public bool RadialOpen => _radial.IsOpen;

        /// <summary>Wybrany przedmiot: zgodny magazynek z kieszeni na ciele → przeładowanie (taktyczne, gdy jest wpięty); reszta → akcja przedmiotu.</summary>
        private void Pick(Pocket pocket, ItemInstance item)
        {
            if (_held != null) { SwapThenPick(pocket, item); return; }
            if (TryReloadWith(pocket, item)) return;
            StartCoroutine(TakeRoutine(pocket, item));
        }

        private bool TryReloadWith(Pocket pocket, ItemInstance item)
        {
            if (supply == null || reload == null || handler == null || reload.IsReloading) return false;
            if (BackpackInHands || handler.SlingWeight > 0.05f) return false;
            if (equipment.AnchorOf(pocket) == null) return false; // tylko kieszenie na ciele (nie plecak na ziemi)
            if (!MagazineRules.Compatible(item, handler.Ammo.Capacity, handler.Ammo.Caliber)) return false;
            var magazine = supply.Select(pocket, item);
            if (magazine == null || !reload.BeginWith(magazine)) return false;
            _lastMessage = handler.Ammo.MagazineInserted ? $"Przeładowanie taktyczne: {item}" : $"Wpinam: {item}";
            _modeActive = false;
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
            var hand = ReachHand(anchor);
            if (hand == null) { _lastMessage = "obie ręce zajęte"; yield break; }
            _hand = hand.Value;
            if (OutOfReach(anchor, _hand)) { _lastMessage = $"{pocket.Spec.DisplayName}: poza zasięgiem ręki"; ClearTouchHandoff(); yield break; }
            _busy = true;
            bool tool = action.Motion == ActionMotion.TakeToHand && ToolRules.IsTool(item);
            bool twoHands = action.Motion == ActionMotion.TakeToHand && HandRules.NeedsBothHands(item);

            if (twoHands && !_toolSlung && !BackpackOpen)
            {
                // Przedmiot na dwie ręce: najpierw broń na pas (jak przy zdejmowaniu plecaka), potem dłoń do kieszeni.
                yield return SlingRoutine(true);
                yield return Travel(() => RestPose(_hand), () => PocketPose(anchor), anchor, true);
            }
            else if (!_toolSlung)
            {
                // Dłoń puszcza broń i idzie łukiem do otworu kieszeni (waga sama przenika od chwytu do drogi).
                yield return ReachFromWeapon(anchor);
            }
            else yield return Travel(() => RestPose(_hand), () => PocketPose(anchor), anchor, true);
            yield return Grip(anchor);

            if (!pocket.Contains(item))
            {
                if (_toolSlung) { yield return Travel(() => PocketPose(anchor), () => RestPose(_hand), anchor, false); ClearGoal(); yield return SlingRoutine(false); }
                else yield return BackFromPocket(anchor, () => PocketPose(anchor));
                _busy = false;
                yield break;
            }

            switch (action.Motion)
            {
                case ActionMotion.TakeToHand:
                    // Poza z chwili wyjęcia: luźny przedmiot z ziemi znika razem ze swoim punktem.
                    var taken = PocketPose(anchor);
                    pocket.Remove(item);
                    _held = item;
                    _heldFrom = pocket;
                    _heldHand = _hand;
                    // Ręka trzyma przedmiot (przy narzędziu broń jest już na pasie z żądaniem obu rąk).
                    if (!_toolSlung) handler.Hands.ClaimHand(this, _hand, HandUse.Item);
                    _toolPose = null;
                    if (tool) _quick.Remember(item, equipment.AnchorOf(pocket) != null ? pocket : null);
                    ShowHeld(item, _hand);
                    _lastMessage = $"Wzięto ({(_hand == Hand.Right ? "prawa" : "lewa")}): {item.Definition.DisplayName}{(tool ? "  (Y: z powrotem broń)" : "  (V: z powrotem do kieszeni)")}";
                    yield return Travel(() => taken, () => HeldRestPose(_hand), anchor, false);
                    ClearGoal();
                    break;

                default:
                    string refusal = action.Refusal(item, equipment);
                    if (refusal != null)
                    {
                        // Czynność nic nie da (np. opatrunek, gdy nic nie krwawi): przedmiot zostaje w kieszeni.
                        _lastMessage = refusal;
                        if (_toolSlung) { yield return Travel(() => PocketPose(anchor), () => RestPose(_hand), anchor, false); ClearGoal(); yield return SlingRoutine(false); }
                        else yield return BackFromPocket(anchor, () => PocketPose(anchor));
                        break;
                    }
                    ShowHeld(item, _hand);
                    System.Func<(Vector3, Quaternion)> use = action.Motion == ActionMotion.ConsumeAtMouth
                        ? (System.Func<(Vector3, Quaternion)>)(() => MouthPose(_hand)) : () => FrontPose(_hand);
                    yield return Travel(() => PocketPose(anchor), use, anchor, false);
                    yield return Hold(use, action.DurationFor(equipment));
                    _lastMessage = action.Apply(item, pocket, equipment) ?? "";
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
            if (OutOfReach(anchor, _heldHand)) { _lastMessage = $"{pocket.Spec.DisplayName}: poza zasięgiem ręki"; yield break; }
            _busy = true;
            _hand = _heldHand;
            _toolPose = null;
            yield return Travel(() => HeldRestPose(_hand), () => PocketPose(anchor), anchor, true);
            yield return Grip(anchor, true);
            if (pocket.CanAdd(_held) && pocket.TryAdd(_held))
            {
                _lastMessage = $"Schowano: {_held.Definition.DisplayName} → {pocket.Spec.DisplayName}";
                if (ToolRules.IsTool(_held) && equipment.AnchorOf(pocket) != null) _quick.Remember(_held, pocket);
                _held = null;
                _heldFrom = null;
                HideHeld();
                if (_toolSlung)
                {
                    // Narzędzie schowane: dłoń wraca przy bok, broń z pasa do rąk.
                    yield return Travel(() => PocketPose(anchor), () => RestPose(_hand), anchor, false);
                    ClearGoal();
                    yield return SlingRoutine(false);
                }
                else yield return BackFromPocket(anchor, () => PocketPose(anchor));
            }
            else
            {
                _lastMessage = $"{_held.Definition.DisplayName} nie mieści się w: {pocket.Spec.DisplayName}";
                yield return Travel(() => PocketPose(anchor), () => HeldRestPose(_hand), anchor, false);
                ClearGoal();
            }
            _busy = false;
        }

        /// <summary>Dłoń puszcza broń: lewa łoże (kolba zostaje w dołku), prawa chwyt (broń przejmuje lewa, lufą w dół).</summary>
        private IEnumerator Release(System.Func<(Vector3, Quaternion)> goal)
        {
            // Żądanie ręki: lewa puszcza łoże (kolba zostaje), prawa chwyt (broń w lewej za łoże). Odmowa (ręce ma np. plecak)
            // niczego nie zmienia: broń i tak jest wtedy na pasie, dłonie z niej zeszły.
            handler.Hands.ClaimHand(this, _hand, HandUse.Reach);
            if (_hand == Hand.Left)
            {
                for (float t = 0f; t < blendTimeout && handler.LeftHandWeight > 0.02f; t += Time.deltaTime) { SetGoal(goal()); yield return null; }
            }
            else
            {
                for (float t = 0f; t < blendTimeout && handler.RightHandWeight > 0.02f; t += Time.deltaTime) { SetGoal(goal()); yield return null; }
            }
        }

        /// <summary>Dłoń wraca na broń (cel stoi w miejscu, waga przenika do chwytu); z plecakiem w rękach wraca na plecak.</summary>
        private IEnumerator BackToWeapon(System.Func<(Vector3, Quaternion)> from)
        {
            if (_hand == Hand.Right && BackpackInHands)
            {
                // Broń wisi na ramieniu: prawa wraca przy bok (albo na plecak, jeśli go trzyma); broń odda plecak.
                handler.Hands.ReleaseHand(this, Hand.Right);
                yield return Move(from, () => RestPose(Hand.Right), moveTime);
                ClearGoal();
                yield break;
            }
            handler.Hands.ReleaseHand(this, _hand);
            if (_hand == Hand.Left)
            {
                for (float t = 0f; t < blendTimeout && handler.LeftHandWeight < 0.98f; t += Time.deltaTime) { SetGoal(from()); yield return null; }
            }
            else
            {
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

        private void ClearGoal()
        {
            int i = (int)_hand;
            _goalActive[i] = false;
            _curl[i] = -1f;
            _reachElbow[i] = 0f;
        }

        public bool TryGetLeftHandGoal(out Vector3 position, out Quaternion rotation)
        {
            if (_goalActive[0]) { position = _goalPos[0]; rotation = _goalRot[0]; return true; }
            if (TryHeldGoal(Hand.Left, out position, out rotation)) return true;
            if (backpack != null && backpack.TryGetHoldPose(Hand.Left, out position, out rotation)) return true;
            if (_fallbackGoal != null) return _fallbackGoal.TryGetLeftHandGoal(out position, out rotation);
            position = default; rotation = Quaternion.identity;
            return false;
        }

        public bool TryGetRightHandGoal(out Vector3 position, out Quaternion rotation)
        {
            if (_goalActive[1]) { position = _goalPos[1]; rotation = _goalRot[1]; return true; }
            if (TryHeldGoal(Hand.Right, out position, out rotation)) return true;
            if (backpack != null && backpack.TryGetHoldPose(Hand.Right, out position, out rotation)) return true;
            position = default; rotation = Quaternion.identity;
            return false;
        }

        /// <summary>Dłoń z narzędziem (broń na pasie): poza z innego systemu (np. łom przy drzwiach) albo narzędzie przed sobą.</summary>
        private bool TryHeldGoal(Hand hand, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (_held == null || !_toolSlung || hand != _heldHand || _busy) return false;
            (position, rotation) = _toolPose ?? HeldRestPose(hand);
            return true;
        }

        /// <summary>Poza dłoni trzymającej przedmiot: narzędzie przed sobą, nisko w kadrze; inne przedmioty przy boku.</summary>
        private (Vector3, Quaternion) HeldRestPose(Hand hand)
        {
            if (!ToolRules.IsTool(_held) || eye == null || BackpackInHands) return RestPose(hand);
            var body = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            var pos = eye.position + body * Mirror(heldToolOffset, hand);
            // Narzędzie wychodzi wzdłuż osi Z dłoni (HeldVisuals): do przodu i w dół, lekko do środka.
            var euler = hand == Hand.Right ? new Vector3(heldToolEuler.x, -heldToolEuler.y, -heldToolEuler.z) : heldToolEuler;
            return (pos, body * Quaternion.Euler(euler));
        }

        /// <summary>Przedmiot opuścił dłoń bez sekwencji (upuszczony, zabrany przez linę): broń wraca do rąk.</summary>
        private void ReleaseHands()
        {
            _toolPose = null;
            if (_toolSlung) { UnslingNow(); return; }
            if (handler != null) handler.Hands.ReleaseHand(this, _heldHand);
        }

        // --- Broń na pas przy narzędziu w dłoni ---

        private IEnumerator SlingRoutine(bool slung)
        {
            if (handler == null) yield break;
            if (!slung && BackpackOpen)
            {
                // Plecak w rękach/na ziemi: broń zostaje na pasie, steruje nią plecak.
                _toolSlung = false;
                handler.Hands.ReleaseHands(this, keepSlung: true);
                yield break;
            }
            _toolSlung = slung;
            if (slung) handler.Hands.ClaimFreeHands(this);
            else Unsling();
            for (float t = 0f; t < blendTimeout * 2f && (slung ? handler.SlingWeight < 0.95f : handler.SlingWeight > 0.05f); t += Time.deltaTime) yield return null;
        }

        private void UnslingNow()
        {
            _toolSlung = false;
            if (handler == null) return;
            if (BackpackOpen) { handler.Hands.ReleaseHands(this, keepSlung: true); return; }
            Unsling();
        }

        /// <summary>
        /// Broń z pasa do rąk: koniec żądania pasu kieszeni, a gdy pas przejęto od plecaka (<see cref="AdoptSling"/>, cel
        /// bezpośredni) – broń w obu rękach także w celach bezpośrednich.
        /// </summary>
        private void Unsling()
        {
            handler.Hands.ReleaseHands(this);
            handler.Hands.SetDirect(Strefa.Player.Hands.WeaponAnchorTargets.Ready);
        }

        // --- Szybki dostęp (Y): broń ↔ wybrane narzędzie ---

        private List<Pocket> BodyPockets()
        {
            var list = new List<Pocket>(PocketHotkeyMap.SlotCount);
            for (int i = 0; i < PocketHotkeyMap.SlotCount; i++) list.Add(_line1[i]);
            for (int i = 0; i < PocketHotkeyMap.SlotCount; i++) list.Add(_line2[i]);
            return list;
        }

        private void OnQuickAccess()
        {
            if (reload != null && reload.IsReloading) return;
            if (BackpackInHands) { _lastMessage = "Ręce zajęte plecakiem"; return; }
            var pockets = BodyPockets();
            if (_held != null)
            {
                if (!HoldsTool) { _lastMessage = $"W ręce: {_held.Definition.DisplayName}. Schowaj go (cyfra) albo upuść (G)"; return; }
                int home = _quick.FindHome(pockets, _held);
                if (home < 0) { _lastMessage = $"{_held.Definition.DisplayName}: brak miejsca w kieszeniach na ciele"; return; }
                StartCoroutine(StoreRoutine(pockets[home]));
                return;
            }
            int source = _quick.FindSource(pockets, out var item);
            if (source < 0) { _lastMessage = "Szybki dostęp: brak narzędzia w kieszeniach na ciele"; return; }
            StartCoroutine(TakeRoutine(pockets[source], item));
        }

        // --- Przedramię (Tab): lewa ręka unosi przedramię przed oczy ---

        private void StartForearm()
        {
            // Lewa dłoń zajęta (albo prawa trzyma coś, a broń jest tylko w lewej): najpierw chowa przedmiot, potem unosi przedramię.
            // Narzędzie w prawej przy broni na pasie nie przeszkadza: lewa jest wolna.
            if (_held != null && (_heldHand == Hand.Left || !_toolSlung))
            {
                var pockets = BodyPockets();
                int home = _quick.FindHome(pockets, _held);
                if (home < 0) { _lastMessage = $"W lewej ręce: {_held.Definition.DisplayName}. Nie ma gdzie schować, upuść (G)"; return; }
                StartCoroutine(StowThenForearm(pockets[home]));
                return;
            }
            StartCoroutine(ForearmRoutine());
        }

        private IEnumerator StowThenForearm(Pocket home)
        {
            _forearmPending = true; // bez ponownego startu w trakcie chowania
            yield return StoreRoutine(home);
            _forearmPending = false;
            if (_held == null && input.ForearmHeld && !BackpackOpen) yield return ForearmRoutine();
        }

        private IEnumerator ForearmRoutine()
        {
            _busy = true;
            _forearmPhase = true;
            _hand = Hand.Left;
            if (_toolSlung) yield return Move(() => RestPose(Hand.Left), ForearmPose, moveTime);
            else
            {
                yield return Release(ForearmPose);
                yield return Hold(ForearmPose, moveTime * 0.5f);
            }
            _forearmRaised = true;
            _lastMessage = equipment.Forearm.IsEmpty ? "Przedramię: nic nie założone" : "";
            while (input.ForearmHeld && !BackpackOpen && !ExternalBusy)
            {
                SetGoal(ForearmPose());
                yield return null;
            }
            _forearmRaised = false;
            _forearmPhase = false;
            _hand = Hand.Left;
            if (_toolSlung) { yield return Move(ForearmPose, () => RestPose(Hand.Left), moveTime); ClearGoal(); }
            else yield return BackToWeapon(ForearmPose);
            _busy = false;
        }

        /// <summary>Lewa dłoń z przedramieniem poziomo przed oczami: grzbiet nadgarstka do oczu, palce w prawo.</summary>
        private (Vector3, Quaternion) ForearmPose()
        {
            if (eye == null) return RestPose(Hand.Left);
            var pos = eye.TransformPoint(forearmWrist);
            var dir = pos - eye.position;
            if (dir.sqrMagnitude < 1e-6f) dir = eye.forward;
            return (pos, Quaternion.LookRotation(dir.normalized, -eye.up) * Quaternion.Euler(forearmHandEuler));
        }

        private (Vector3, Quaternion) PocketPose(Transform anchor)
        {
            if (anchor == null) return RestPose(_hand);
            // Plecak w ręce: dłoń wchodzi do kieszeni od strony jej ściany (bok, przód), wnętrzem do plecaka.
            var owner = anchor.GetComponentInParent<WorldItem>();
            if (owner != null && owner.IsHeld)
                return (anchor.position + anchor.forward * 0.04f, Quaternion.LookRotation(-anchor.forward, Vector3.up) * HandPoses.Palm(_hand));
            if (IsBodyAnchor(anchor))
            {
                // Kieszeń na ciele: nadgarstek nad otworem (górna krawędź od zewnątrz), wnętrze dłoni do ładownicy, palce w dół.
                var o = OpeningLocal(anchor);
                return (transform.TransformPoint(ReachPath.WristAt(o, reachSettings)), transform.rotation * ReachPath.HandRotation(o, HandPoses.Palm(_hand)));
            }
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
            var go = HeldVisuals.Build(item, equipment.GreyboxMaterial);
            go.transform.SetParent(bone, false);
            go.transform.localPosition = Mirror(new Vector3(-0.07f, -0.05f, 0f), hand);
            go.transform.localRotation = Quaternion.identity;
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
                var entries = _focus.Entries;
                for (int k = 0; k < entries.Count; k++)
                {
                    var a = entries[k].Anchor;
                    if (a == null || Vector3.Dot(a.forward, (eyePos - a.position).normalized) < minFacing) continue;
                    if (!TryGuiPoint(a.position, out var gp)) continue;
                    bool lit = k == _gazeEntry;
                    float dot = lit ? dotSize * 1.6f : dotSize;
                    DrawIcon(GazeIcons.Dot, gp, dot,lit ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(0.62f, 0.62f, 0.6f, 0.5f));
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
                var label = new GUIContent($"[F] {BackpackHandling.ControlLabel(backpack.Controls[_gazeControl], _focus.IsHeld)}");
                Vector2 ls = _gazeStyle.CalcSize(label);
                GUI.Box(new Rect((Screen.width - ls.x) * 0.5f, Screen.height * 0.5f + 24f, ls.x, ls.y), label, _gazeStyle);
                return;
            }

            if (_gazePocket == null) return;
            DrawPocketLabel(_focus.IsContainer ? PocketLayers.Title(_gazePocket.Spec, GazeEntry) : _focus.DisplayName, _gazePocket, _focus.IsContainer);
        }

        /// <summary>Wyraźny opis wskazanej kieszeni pod celownikiem: nazwa, zawartość (z numerami, gdy lista otwarta) i akcja [F].</summary>
        private void DrawPocketLabel(string name, Pocket pocket, bool listContents)
        {
            _gazeStyle ??= new GUIStyle(GUI.skin.box) { fontSize = gazeFontSize, alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(12, 12, 8, 8) };
            string action = _held != null ? $"[F] schowaj: {_held.Definition.DisplayName}"
                : pocket.IsEmpty ? "" : "[F] wybierz";
            var sb = new System.Text.StringBuilder(name).Append('\n');
            if (listContents)
            {
                if (pocket.IsEmpty) sb.Append("pusta");
                else
                {
                    int n = 0;
                    // Kolejność jak na pierścieniu od wskazanego wejścia.
                    var side = _focus != null && GazeEntry != null ? GazeEntry.Side : EntrySide.Top;
                    foreach (var item in PocketLayers.Order(pocket, side))
                    {
                        if (n > 0) sb.Append('\n');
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

        /// <summary>Schemat ciała (IMGUI, placeholder): półprzezroczysta sylwetka w pozie T, czerwone znaczniki z numerem, opisy w kolumnach.</summary>
        private void DrawSchematic()
        {
            _schematicStyle ??= new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft, wordWrap = false, padding = new RectOffset(8, 8, 4, 4), richText = true };
            _schematicKeyStyle ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(fontSize * 0.9f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float size = Screen.height * 0.78f;
            float cx = Screen.width * 0.5f, feet = Screen.height * 0.5f + size * 0.5f;
            Vector2 Gui(Vector2 p) => new Vector2(cx + p.x * size, feet - p.y * size);
            var old = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(new Rect(cx - size * 0.5f, feet - size, size, size), Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.88f, 0.85f, 0.28f);
            foreach (var r in BodySchematic.Body)
            {
                var a = Gui(new Vector2(r.xMin, r.yMax));
                GUI.DrawTexture(new Rect(a.x, a.y, r.width * size, r.height * size), Texture2D.whiteTexture);
            }
            GUI.color = old;
            var head = Gui(new Vector2(BodySchematic.Head.x, BodySchematic.Head.y));
            DrawIcon(GazeIcons.Dot, head, BodySchematic.Head.z * 2f * size, new Color(0.85f, 0.88f, 0.85f, 0.28f));

            var title = new GUIContent("Kieszenie (widok od tyłu)   czerwone: linia 1   żółte: linia 2 (cyfra sięga)   kreski: pod okryciem\n" +
                                       "mysz: dłoń po planszy, F / LPM sięga do kieszeni pod dłonią, U: dotyk");
            Vector2 ts = _iconStyle.CalcSize(title);
            GUI.Box(new Rect(cx - ts.x * 0.5f, feet - size - ts.y - 6f, ts.x, ts.y), title, _iconStyle);

            float marker = Mathf.Max(22f, size * 0.042f);
            for (int mi = 0; mi < _schematic.Count; mi++)
            {
                var m = _schematic[mi];
                var p = Gui(m.Point);
                bool line2 = m.Pocket.Line == 2;
                bool hover = mi == _boardHover;
                if (hover) DrawIcon(GazeIcons.Dot, p, marker * 1.9f, new Color(1f, 1f, 1f, 0.9f)); // pod dłonią: biała obwódka
                // Linia 1 czerwona, linia 2 żółta (wyraźnie inna).
                var color = line2 ? new Color(1f, 0.84f, 0.1f, 0.95f) : new Color(0.9f, 0.12f, 0.1f, 0.95f);
                var text = new GUIContent($"<b>{m.Key}</b>  {m.Pocket.Name}{(m.Pocket.Veiled ? "  <i>(pod okryciem)</i>" : "")}\n{m.Contents}");
                Vector2 ls = _schematicStyle.CalcSize(text);
                var l = Gui(m.Label);
                var rect = new Rect(m.Side < 0 ? l.x - ls.x : l.x, l.y - ls.y * 0.5f, ls.x, ls.y);
                DrawLine(p, new Vector2(m.Side < 0 ? rect.xMax : rect.xMin, l.y), new Color(color.r, color.g, color.b, 0.55f), 2f);
                GUI.color = new Color(0.07f, 0.07f, 0.07f, 0.85f); // nieprzezroczyste tło (pod spodem bywa nakładka debug)
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = old;
                GUI.Box(rect, text, _schematicStyle);
                DrawIcon(GazeIcons.Dot, p, marker, color);
                if (m.Back) DrawIcon(GazeIcons.Dot, p, marker * 0.55f, new Color(0.1f, 0.1f, 0.1f, 0.9f)); // z tyłu: pusty środek
                if (m.Pocket.Veiled)
                {
                    // Zasłonięta okryciem: kreskowanie ukośne przez znacznik.
                    float h = marker * 0.5f;
                    var hatch = new Color(0.05f, 0.05f, 0.05f, 0.9f);
                    for (int k = -1; k <= 1; k++)
                    {
                        float o = k * h * 0.6f;
                        float half = h * 0.8f - Mathf.Abs(o) * 0.55f;
                        DrawLine(p + new Vector2(o - half * 0.7f, half * 0.7f), p + new Vector2(o + half * 0.7f, -half * 0.7f), hatch, 2f);
                    }
                }
                _schematicKeyStyle.normal.textColor = line2 && !m.Back ? Color.black : Color.white;
                if (line2) GUI.Label(new Rect(p.x - marker, p.y - marker * 0.5f, marker * 2f, marker), m.Key, _schematicKeyStyle); // linia 1 bez numerów
            }
            // Znacznik dłoni (kursor planszy): jasna dłoń z ciemnym środkiem.
            var hand = Gui(_boardCursor);
            DrawIcon(GazeIcons.Dot, hand, marker * 1.3f, new Color(0.93f, 0.8f, 0.66f, 0.95f));
            DrawIcon(GazeIcons.Dot, hand, marker * 0.45f, new Color(0.25f, 0.18f, 0.12f, 0.95f));
        }

        /// <summary>Koło linii 1 (IMGUI, placeholder): ikony przedmiotów równo wokół środka ekranu, wskazana większa, nazwa w środku.</summary>
        private void DrawWheel()
        {
            _wheelStyle ??= new GUIStyle(GUI.skin.box) { fontSize = gazeFontSize, alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(12, 12, 8, 8) };
            var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float r = Screen.height * 0.27f, icon = Screen.height * 0.075f;
            DrawIcon(GazeIcons.Dot, c, r * 2.5f, new Color(0f, 0f, 0f, 0.35f));
            int n = _wheelSlots.Count;
            for (int i = 0; i < n; i++)
            {
                var d = FlatWheel.DirectionOf(i, n);
                var p = c + new Vector2(d.x, -d.y) * r;
                bool lit = i == _wheel.Hover;
                float size = lit ? icon * 1.35f : icon;
                DrawIcon(GazeIcons.Dot, p, size * 1.35f, lit ? new Color(0.95f, 0.82f, 0.45f, 0.9f) : new Color(0.1f, 0.1f, 0.1f, 0.6f));
                var def = _wheelSlots[i].Item.Definition;
                var kind = RadialIcons.For(def);
                DrawIcon(RadialIcons.Texture(kind), p, size, RadialIcons.ColorOf(kind));
            }
            // Kierunek myszy: kreska od środka.
            if (_wheel.Cursor.sqrMagnitude > 1f)
            {
                var k = _wheel.Cursor / Mathf.Max(1f, _wheel.Radius) * r * 0.55f;
                DrawLine(c, c + new Vector2(k.x, -k.y), new Color(1f, 0.92f, 0.55f, 0.8f), 3f);
            }
            string name = _wheel.Hover >= 0 ? _wheelSlots[_wheel.Hover].Item.ToString() : "wskaż myszą";
            var content = new GUIContent($"{InventoryLines.Label(InventoryLine.Clothing)}\n{name}\nmysz: wskaż   F / LPM: weź   R / PPM / V: zamknij");
            Vector2 sz = _wheelStyle.CalcSize(content);
            GUI.Box(new Rect(c.x - sz.x * 0.5f, c.y - sz.y * 0.5f, sz.x, sz.y), content, _wheelStyle);
        }

        private static void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            var matrix = GUI.matrix;
            var old = GUI.color;
            GUI.color = color;
            Vector2 d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, d.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = old;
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
            GUI.depth = _schematicOpen ? -10 : 0; // schemat nad nakładką debug
            if (_iconStyle == null)
            {
                _iconStyle = new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 3, 3) };
            }

            if (_held != null)
            {
                string hint = _modeActive ? "V: z powrotem do kieszeni, albo wybierz kieszeń" : "V: z powrotem do kieszeni, G: upuść";
                var c = new GUIContent($"W ręce: {_held}  ({hint})");
                Vector2 size = _iconStyle.CalcSize(c);
                GUI.Box(new Rect(16, Screen.height - size.y - 16, size.x, size.y), c, _iconStyle);
            }

            // Aktywna linia ekwipunku (linia 2 tylko w trakcie freelooka).
            var lineLabel = new GUIContent(InventoryLines.Label(_activeLine) + (_activeLine == InventoryLine.Combat ? "   (freelook)" : "   (V: koło linii 1, cyfry: linia 2)"));
            Vector2 lineSize = _iconStyle.CalcSize(lineLabel);
            GUI.Box(new Rect(16, Screen.height - lineSize.y - (_held != null ? 50f : 16f), lineSize.x, lineSize.y), lineLabel, _iconStyle);

            if (_wheelOpen) { DrawWheel(); return; }
            if (_schematicOpen && !_radial.IsOpen) { if (touchVariant == TouchVariant.Touch) DrawTouch(); else DrawSchematic(); return; }
            if (!_modeActive || ExternalGroundView) return; // nad ciałem cele rysuje przeszukanie (BodySearch)
            if (_radial.IsOpen) return; // pierścień jest w 3D
            if (_focus != null) { DrawFocusGui(); return; }
            // Kieszenie na ciele: szara kropka bez zawartości; wskazana wzrokiem świeci i ma opis jak przy plecaku (F otwiera).
            // Linia 1 (ubranie): same kropki, bez numerów (cała linia jest pod V). Linia 2 (oporządzenie): numer przy ładownicach,
            // których kropka jest w kręgu wokół środka ekranu (cyfry działają zawsze); poza kręgiem i poza kadrem sama kropka / numer przy krawędzi.
            // Linia nieaktywna dla wzroku (Alt przełącza) jest przygaszona.
            _numberStyle ??= new GUIStyle(GUI.skin.label) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft };
            var placed = new List<Rect>();
            var screen = new Vector2(Screen.width, Screen.height);
            foreach (var line in new[] { InventoryLine.Clothing, InventoryLine.Combat })
            {
                var map = HotkeysOf(line);
                bool gazeLine = line == _activeLine;
                for (int i = 0; i < PocketHotkeyMap.SlotCount; i++)
                {
                    var pocket = map[i];
                    if (pocket == null || !TryScreenPoint(pocket, out var p, out bool onScreen)) continue;
                    bool lit = pocket == _bodyGaze;
                    float dot = lit ? dotSize * 1.6f : gazeLine ? dotSize : dotSize * 0.8f;
                    var dotColor = lit ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(0.62f, 0.62f, 0.6f, gazeLine ? 0.5f : 0.35f);
                    if (onScreen) DrawIcon(GazeIcons.Dot, p, dot, dotColor);
                    if (line == InventoryLine.Clothing) continue;
                    bool inCircle = onScreen && InventoryLines.InNumberCircle(p, screen, numberCircleRadius);
                    if (onScreen && !inCircle) continue;
                    Rect rect;
                    if (onScreen) rect = new Rect(p.x + dot * 0.5f + 3f, p.y - 9f, 24f, 18f);
                    else
                    {
                        // Poza kadrem: sam numer przy krawędzi, cyfra nadal działa.
                        rect = new Rect(Mathf.Clamp(p.x - 16f, 2f, Screen.width - 34f), Mathf.Min(p.y - 9f, Screen.height - 20f), 32f, 18f);
                        for (int guard = 0; guard < SlotCountGuard && placed.Exists(r => r.Overlaps(rect)); guard++) rect.y -= 20f;
                        placed.Add(rect);
                    }
                    var old = GUI.color;
                    GUI.color = lit ? new Color(1f, 0.92f, 0.55f, 1f) : new Color(0.8f, 0.8f, 0.78f, gazeLine ? 0.6f : 0.45f);
                    GUI.Label(rect, onScreen ? PocketHotkeyMap.Label(i) : $"{PocketHotkeyMap.Label(i)} ↓", _numberStyle);
                    GUI.color = old;
                }
            }

            GUI.Box(new Rect(Screen.width * 0.5f - 3f, Screen.height * 0.5f - 3f, 6f, 6f), GUIContent.none);
            if (_bodyGaze != null) DrawPocketLabel(_bodyGaze.Spec.DisplayName, _bodyGaze, true);
        }
    }
}
