using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using Strefa.Vitals;
using Strefa.Weapons;
using Strefa.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Prowadzi wyprawę w scenie (model <see cref="Expedition"/>): stół odprawy (F), obszary wyjścia (mapa podróży), podróż z zegarem,
    /// niewyspaniem i zdarzeniami, ekran obozu (noc, sen z zapisem), przeniesienie gracza do lokacji, cel kontraktu, raport w bazie albo po śmierci.
    /// Dodaje się sam do obiektu z <see cref="ExpeditionSite"/> po załadowaniu sceny (generator sceny go nie zna).
    /// Ekrany rysuje wymienialny widok <see cref="IExpeditionView"/>; dane ekranów liczą modele z <c>ExpeditionScreens</c>.
    /// </summary>
    [DefaultExecutionOrder(9)]
    public sealed class ExpeditionDirector : MonoBehaviour
    {
        [Tooltip("Zasięg wzroku do stołu odprawy (m).")]
        public float Reach = 3f;
        public float FadeOutSeconds = 0.25f;
        public float FadeInSeconds = 0.5f;
        [Tooltip("Zaciemnienie tła pod ekranem zdarzenia.")]
        [Range(0f, 1f)] public float EventDim = 0.55f;
        [Tooltip("Definicje przedmiotów dawanych przez zdarzenia, gdyby nie było ich w scenie (szukane też wśród wczytanych assetów).")]
        public List<ItemDefinition> ExtraItems = new List<ItemDefinition>();

        private ExpeditionSite _site;
        private Expedition _x;
        private IExpeditionView _view = new ExpeditionGuiView();

        private PlayerMotor _motor;
        private PlayerInputReader _input;
        private LookController _look;
        private PocketInteraction _pockets;
        private Equipment _equipment;
        private BackpackHandling _backpack;
        private PlayerVitals _vitals;
        private PlayerWounds _wounds;
        private Transform _eye;

        private readonly List<ExpeditionExit> _exits = new List<ExpeditionExit>();
        private readonly List<string> _gained = new List<string>();
        private Dictionary<string, ItemDefinition> _itemCache;

        private ExpeditionScreenKind _screen;
        private BriefingScreen _briefing;
        private TravelMapScreen _mapScreen;
        private EventScreen _eventScreen;
        private CampScreen _campScreen;
        private CampSettings _camp;
        private string _campMessage;
        private TreatmentPanel _treatment;
        /// <summary>Stan z ostatniego noclegu tej wyprawy (tylko w pamięci); śmierć do niego wraca.</summary>
        private CampSave _save;
        private ReportScreen _reportScreen;
        private ExpeditionReport _report;
        private ExpeditionCommand _queued;

        private BriefingTable _focus;
        private bool _setInteractTarget;
        private bool _exitLatch;
        private bool _transition;
        private float _fade;
        private bool _carrying;
        private float _pollTimer;

        private bool _uiOn, _prevHandsBusy, _prevPocketsBusy, _prevLocked, _prevMouseCaptured;

        private Func<bool> _deathHandler;

        private bool _clockStarted;
        private int _startDay;
        private float _startSecond;

        /// <summary>Model bieżącej wyprawy (null przed startem albo bez treści w <see cref="ExpeditionSite"/>).</summary>
        public Expedition Expedition => _x;
        public ExpeditionScreenKind CurrentScreen => _screen;
        /// <summary>Raport po zakończeniu (null w trakcie).</summary>
        public ExpeditionReport Report => _report;
        /// <summary>Gracz ma teraz przy sobie przedmiot celu kontraktu.</summary>
        public bool CarryingObjective => _carrying;
        /// <summary>Widok ekranów (domyślnie placeholder IMGUI); podmiana nie zmienia mechaniki.</summary>
        public IExpeditionView View { get => _view; set => _view = value ?? new ExpeditionGuiView(); }

        // ---------- Samodzielny start ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        /// <summary>Dodaje komponent do obiektu z <see cref="ExpeditionSite"/>, jeśli scena go ma, a komponentu jeszcze nie ma.</summary>
        public static ExpeditionDirector Ensure()
        {
            var existing = FindAnyObjectByType<ExpeditionDirector>();
            if (existing != null) return existing;
            var site = FindAnyObjectByType<ExpeditionSite>();
            if (site == null) return null;
            return site.gameObject.AddComponent<ExpeditionDirector>();
        }

        private void Start()
        {
            _site = GetComponent<ExpeditionSite>();
            if (_site == null) _site = FindAnyObjectByType<ExpeditionSite>();
            if (_site == null || _site.Map == null)
            {
                Debug.LogWarning("[Strefa] Wyprawa: brak ExpeditionSite albo mapy podróży, komponent wyłączony.");
                enabled = false;
                return;
            }
            _camp = _site.Camp != null ? _site.Camp : CampSettings.CreateDefault();
            FindPlayer();
            _x = new Expedition(_site.Map, _site.Contract, _site.Event, Environment.TickCount);
            _exits.Clear();
            _exits.AddRange(FindObjectsByType<ExpeditionExit>(FindObjectsSortMode.None));
            TeleportTo(_site.BaseSpawn);
            Show("Baza organizacji. Kontrakt czeka na stole odprawy.", 5f);
        }

        private void FindPlayer()
        {
            _motor = FindAnyObjectByType<PlayerMotor>();
            var root = _motor != null ? _motor.gameObject : null;
            _input = Find<PlayerInputReader>(root);
            _look = Find<LookController>(root);
            _pockets = Find<PocketInteraction>(root);
            _equipment = Find<Equipment>(root);
            _backpack = Find<BackpackHandling>(root);
            _vitals = Find<PlayerVitals>(root);
            _wounds = Find<PlayerWounds>(root);
            _eye = _look != null ? _look.CameraTransform : null;
            if (_eye == null && Camera.main != null) _eye = Camera.main.transform;
            if (_motor == null) Debug.LogWarning("[Strefa] Wyprawa: brak gracza (PlayerMotor) w scenie.");
        }

        private static T Find<T>(GameObject root) where T : Component
        {
            T c = root != null ? root.GetComponentInChildren<T>(true) : null;
            if (c == null) c = FindAnyObjectByType<T>();
            return c;
        }

        private void OnDisable()
        {
            ApplyUi(false);
            SetInteractTarget(false);
        }

        private void OnDestroy()
        {
            if (_wounds != null && _deathHandler != null && _wounds.DeathHandler == _deathHandler) _wounds.DeathHandler = null;
        }

        // ---------- Pętla ----------

        private void Update()
        {
            if (_x == null) return;
            HookDeath();
            if (_transition) return;
            if (_treatment != null && _treatment.Blocks) { _queued = ExpeditionCommand.None; return; }
            PollObjective();
            if (_screen != ExpeditionScreenKind.None)
            {
                SetInteractTarget(false);
                _focus = null;
                if (_screen == ExpeditionScreenKind.Camp) RefreshCamp();
                var cmd = _queued;
                _queued = ExpeditionCommand.None;
                if (cmd.IsNone) cmd = _view.ReadKeys(_screen, _screen != ExpeditionScreenKind.Map || (_mapScreen != null && _mapScreen.CanGoBack));
                if (!cmd.IsNone) Handle(cmd);
                return;
            }
            UpdateTable();
            UpdateExits();
        }

        private void UpdateTable()
        {
            _focus = null;
            if (_eye == null || _input == null) { SetInteractTarget(false); return; }
            bool pocketsMode = _pockets != null && (_pockets.ModeActive || _pockets.Busy || _pockets.ExternalBusy);
            _focus = pocketsMode ? null : FindTable();
            SetInteractTarget(_focus != null);
            if (_focus != null && _input.InteractPressedThisFrame) OpenBriefing();
        }

        private BriefingTable FindTable()
        {
            var hits = Physics.RaycastAll(_eye.position, _eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            BriefingTable best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider == null || h.distance >= bestDistance) continue;
                if (_motor != null && h.collider.transform.IsChildOf(_motor.transform)) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<BriefingTable>();
            }
            return best;
        }

        private void SetInteractTarget(bool on)
        {
            if (_pockets == null || on == _setInteractTarget) return;
            _pockets.ExternalInteractTarget = on;
            _setInteractTarget = on;
        }

        private void UpdateExits()
        {
            if (_motor == null) return;
            Vector3 feet = _motor.transform.position;
            ExpeditionExit at = null;
            foreach (var e in _exits)
                if (e != null && e.isActiveAndEnabled && InExit(e, feet)) { at = e; break; }
            if (at == null) { _exitLatch = false; return; }
            if (_exitLatch) return;
            _exitLatch = true;
            switch (ExpeditionRules.OnExit(_x.Phase))
            {
                case ExitResponse.NeedBriefing: Show(ExpeditionRules.NeedBriefingText); break;
                case ExitResponse.OpenMap: OpenMap(); break;
            }
        }

        private static bool InExit(ExpeditionExit exit, Vector3 feet)
        {
            if (exit.Contains(feet)) return true;
            var c = exit.GetComponent<Collider>();
            if (c == null || !c.enabled || !c.isTrigger) return false;
            if (c is MeshCollider mesh && !mesh.convex) return c.bounds.Contains(feet + Vector3.up * 0.5f);
            Vector3 p = feet + Vector3.up * 0.5f;
            return (c.ClosestPoint(p) - p).sqrMagnitude < 1e-6f;
        }

        // ---------- Ekrany ----------

        /// <summary>Otwiera ekran odprawy (kontrakt; przyjęcie tylko w fazie odprawy).</summary>
        public void OpenBriefing()
        {
            if (_x == null || _x.Phase == ExpeditionPhase.Report) return;
            _briefing = BriefingScreen.Build(_x.Contract, _x.Map, _x.Phase != ExpeditionPhase.Briefing);
            SetScreen(ExpeditionScreenKind.Briefing);
        }

        /// <summary>Otwiera mapę podróży w bieżącym punkcie (jak wejście w obszar wyjścia). False, gdy faza na to nie pozwala.</summary>
        public bool OpenMap()
        {
            if (_x == null) return false;
            if (_wounds != null && _wounds.Status != null && _wounds.Status.BleedsUntilDressed)
            {
                Show("Krwawisz. Opatrz się, zanim ruszysz w drogę.", 4f);
                return false;
            }
            bool departed = _x.Departed;
            if (!_x.OpenMap()) return false;
            if (!departed && _x.Departed) StartClock();
            ShowMap();
            return true;
        }

        private void ShowMap()
        {
            _mapScreen = TravelMapScreen.Build(_x, Clock);
            SetScreen(ExpeditionScreenKind.Map);
        }

        private void ShowEvent()
        {
            _eventScreen = EventScreen.Build(_x.PendingEvent, HasItem, ItemName);
            SetScreen(ExpeditionScreenKind.Event);
        }

        /// <summary>Ekran obozu na czarnym tle; <paramref name="message"/> to wynik ostatniej czynności.</summary>
        private void ShowCamp(string message = "")
        {
            _campMessage = message;
            _fade = 1f;
            RefreshCamp();
            SetScreen(ExpeditionScreenKind.Camp);
        }

        /// <summary>Zegar i rany płyną przy otwartym ekranie, więc model liczy się od nowa.</summary>
        private void RefreshCamp() =>
            _campScreen = CampScreen.Build(_camp, _x.Node?.Name, GameClock.Current, _wounds != null ? _wounds.Status : null, Weapon() != null, _campMessage);

        private ModularWeapon Weapon() => _motor != null ? _motor.GetComponentInChildren<ModularWeapon>(true) : null;

        private void DoCampActivity(int index)
        {
            var activity = _campScreen?.ActivityAt(index);
            if (activity == null || _vitals == null) return;
            if (activity.Kind == CampActivityKind.TreatWounds)
            {
                _campMessage = "";
                if (_treatment == null) _treatment = gameObject.AddComponent<TreatmentPanel>();
                _treatment.Open(new TreatmentSession(_camp, _vitals.Model, GameClock.Current, HasItem, RemoveItem, seed: Environment.TickCount));
                return;
            }
            _campMessage = CampNight.Apply(_camp, activity, _vitals.Model, GameClock.Current);
            var status = _wounds != null ? _wounds.Status : null;
            if (status != null && status.Dead) return; // obsłuży OnDeath
            if (activity.Kind == CampActivityKind.ServiceWeapon) Weapon().Clean();
            if (activity.Kind == CampActivityKind.Sleep)
            {
                _save = CampSave.Capture(_vitals.Model, GameClock.Current, _x.NodeId);
                _x.Note($"Nocleg: {_x.Node?.Name}.");
                _campMessage += " Stan zapisany.";
            }
            RefreshCamp();
        }

        private void Handle(ExpeditionCommand cmd)
        {
            switch (_screen)
            {
                case ExpeditionScreenKind.Briefing:
                    if (cmd.Kind == ExpeditionCommandKind.Accept && _briefing != null && _briefing.CanAccept)
                    {
                        _x.AcceptContract();
                        CloseScreen();
                        Show("Kontrakt przyjęty. Spakuj się i wyjdź bramą.", 5f);
                    }
                    else if (cmd.Kind == ExpeditionCommandKind.Back) CloseScreen();
                    break;
                case ExpeditionScreenKind.Map:
                    if (cmd.Kind == ExpeditionCommandKind.Choose)
                    {
                        var route = _mapScreen?.RouteAt(cmd.Index);
                        if (route != null) StartCoroutine(TravelRoutine(route));
                    }
                    else if (cmd.Kind == ExpeditionCommandKind.Back && _x.CloseMap())
                    {
                        if (_x.Phase == ExpeditionPhase.Camp) { ShowCamp(); break; }
                        CloseScreen();
                        _exitLatch = true;
                    }
                    break;
                case ExpeditionScreenKind.Event:
                    if (cmd.Kind == ExpeditionCommandKind.Choose && _eventScreen != null && _eventScreen.OptionForKey(cmd.Index) >= 0)
                        StartCoroutine(ChooseRoutine(cmd.Index));
                    break;
                case ExpeditionScreenKind.Camp:
                    if (cmd.Kind == ExpeditionCommandKind.Choose) DoCampActivity(cmd.Index);
                    else if (cmd.Kind == ExpeditionCommandKind.Back) OpenMap();
                    break;
                case ExpeditionScreenKind.Report:
                    if (cmd.Kind == ExpeditionCommandKind.Restart) Restart();
                    break;
            }
        }

        private void SetScreen(ExpeditionScreenKind kind)
        {
            _screen = kind;
            _queued = ExpeditionCommand.None;
            ApplyUi(kind != ExpeditionScreenKind.None);
        }

        private void CloseScreen()
        {
            SetScreen(ExpeditionScreenKind.None);
            _briefing = null;
            _mapScreen = null;
            _eventScreen = null;
            _campScreen = null;
        }

        /// <summary>Ekran otwarty: kursor wolny, kieszenie i ręce zajęte, ruch i obrót wyłączone. Zamknięcie przywraca poprzedni stan.</summary>
        private void ApplyUi(bool on)
        {
            if (on == _uiOn) return;
            _uiOn = on;
            if (on)
            {
                if (_input != null) { _prevHandsBusy = _input.HandsBusy; _input.UiCursor = true; _input.HandsBusy = true; _input.SetMenu(this, true); }
                if (_pockets != null) { _prevPocketsBusy = _pockets.ExternalBusy; _pockets.ExternalBusy = true; }
                if (_motor != null) { _prevLocked = _motor.MovementLocked; _motor.MovementLocked = true; }
                if (_look != null) { _prevMouseCaptured = _look.MouseCaptured; _look.MouseCaptured = true; }
            }
            else
            {
                if (_input != null) { _input.UiCursor = false; _input.HandsBusy = _prevHandsBusy; _input.SetMenu(this, false); }
                if (_pockets != null) { _pockets.ExternalBusy = _prevPocketsBusy; _pockets.RefreshHotkeys(); }
                if (_motor != null) _motor.MovementLocked = _prevLocked;
                if (_look != null) _look.MouseCaptured = _prevMouseCaptured;
            }
        }

        // ---------- Podróż i zdarzenia ----------

        private IEnumerator TravelRoutine(TravelRoute route)
        {
            _transition = true;
            yield return Fade(_fade, 1f, FadeOutSeconds);
            TravelStep step = default;
            bool ok = true;
            try { step = _x.Travel(route); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            if (ok)
            {
                AdvanceClock(step.Hours);
                AddFatigue(step.Fatigue);
                if (step.Event != null)
                {
                    ShowEvent();
                    yield return Fade(1f, EventDim, FadeInSeconds);
                    _transition = false;
                    yield break;
                }
                TeleportForArrival();
                AfterArrival();
            }
            if (_x.Phase != ExpeditionPhase.Camp) yield return Fade(1f, 0f, FadeInSeconds); // obóz zostaje na czarnym tle
            _transition = false;
        }

        private IEnumerator ChooseRoutine(int index)
        {
            _transition = true;
            yield return Fade(_fade, 1f, FadeOutSeconds);
            EventOutcome outcome = default;
            bool ok = true;
            try { outcome = _x.Choose(index, HasItem); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            if (ok)
            {
                TeleportForArrival();
                string message = ApplyOutcome(outcome);
                AdvanceClock(outcome.Hours);
                AddFatigue(outcome.Fatigue);
                AfterArrival();
                if (_x.Phase == ExpeditionPhase.Camp) ShowCamp(message); // skutek zdarzenia widać na ekranie obozu
                else if (!string.IsNullOrEmpty(message)) Show(message, 8f);
            }
            if (_x.Phase != ExpeditionPhase.Camp) yield return Fade(1f, 0f, FadeInSeconds); // obóz zostaje na czarnym tle
            _transition = false;
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            float t = 0f;
            while (seconds > 0f && t < seconds)
            {
                t += Time.unscaledDeltaTime;
                _fade = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            _fade = to;
        }

        /// <summary>Po dotarciu: przeniesienie do sceny punktu (baza, lokacja); punkt po drodze zostaje na mapie, a w obozie postać czeka w bazie pod ekranem.</summary>
        private void TeleportForArrival()
        {
            switch (_x.Phase)
            {
                case ExpeditionPhase.Report:
                case ExpeditionPhase.Preparing:
                case ExpeditionPhase.Camp:
                    TeleportTo(_site.BaseSpawn);
                    break;
                case ExpeditionPhase.Location:
                    var spawn = _site.SpawnFor(_x.Node);
                    if (spawn != null) TeleportTo(spawn);
                    else Debug.LogWarning($"[Strefa] Wyprawa: brak miejsca w scenie dla punktu „{_x.NodeId}”.");
                    break;
            }
        }

        private void AfterArrival()
        {
            switch (_x.Phase)
            {
                case ExpeditionPhase.Map: ShowMap(); break;
                case ExpeditionPhase.Camp: ShowCamp(); break;
                case ExpeditionPhase.Report: FinishReport(); break;
                default:
                    CloseScreen();
                    _exitLatch = true;
                    Show($"{_x.Node?.Name ?? _x.NodeId}   {Clock}", 5f);
                    break;
            }
        }

        private string ApplyOutcome(EventOutcome o)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(o.Option?.Result)) parts.Add(o.Option.Result);
            if (!string.IsNullOrEmpty(o.ConsumeItemId))
            {
                string name = ItemName(o.ConsumeItemId);
                if (RemoveItem(o.ConsumeItemId)) parts.Add($"Zużyte: {name}.");
                else Debug.LogWarning($"[Strefa] Wyprawa: nie udało się zabrać przedmiotu „{o.ConsumeItemId}”.");
            }
            if (!string.IsNullOrEmpty(o.GiveItemId)) parts.Add(GiveItem(o.GiveItemId));
            if (!string.IsNullOrEmpty(o.WoundId) && _wounds != null)
            {
                var part = ExpeditionRules.WoundPart(o.WoundPart, UnityEngine.Random.value);
                var wound = _wounds.Inflict(o.WoundId, part);
                if (wound != null && wound.Definition != null) parts.Add($"{wound.Definition.DisplayName}: {WoundDefinition.PartName(part)}.");
            }
            return string.Join(" ", parts);
        }

        private void AdvanceClock(float hours)
        {
            if (hours > 0f) CampNight.Pass(_vitals != null ? _vitals.Model : null, GameClock.Current, hours); // ciało żyje też w drodze
        }

        private void AddFatigue(float fatigue)
        {
            var sleep = _vitals != null ? _vitals.Get<SleepDebtStatus>() : null;
            if (sleep != null && fatigue > 0f) sleep.Value = ExpeditionRules.AddFatigue(sleep.Value, fatigue);
        }

        private void TeleportTo(Transform spawn)
        {
            if (spawn == null || _motor == null) return;
            _motor.Teleport(spawn.position);
            if (_look != null) _look.SetBodyYaw(spawn.eulerAngles.y);
            _exitLatch = true;
        }

        private void StartClock()
        {
            var c = GameClock.Current;
            _clockStarted = true;
            _startDay = c.Day;
            _startSecond = c.SecondOfDay;
        }

        private float TotalHours
        {
            get
            {
                if (!_clockStarted) return _x.TravelHours;
                var c = GameClock.Current;
                return Mathf.Max(_x.TravelHours, ExpeditionRules.ElapsedHours(_startDay, _startSecond, c.Day, c.SecondOfDay));
            }
        }

        private static string Clock
        {
            get { var c = GameClock.Current; return $"dzień {c.Day + 1}, {c}"; }
        }

        // ---------- Przedmioty ----------

        private static bool Matches(ItemInstance item, string id) => item != null && item.Definition != null && item.Definition.Id == id;

        /// <summary>Wszystko, co gracz ma przy sobie: w ręce, założone (z kieszeniami i ładownicami), na przedramieniu, plecak w rękach.</summary>
        private IEnumerable<ItemInstance> Carried()
        {
            if (_pockets != null && _pockets.Held != null)
                foreach (var i in InventoryQuery.CarriedItems(_pockets.Held)) yield return i;
            if (_equipment != null)
            {
                foreach (var root in _equipment.Items)
                    foreach (var i in InventoryQuery.CarriedItems(root)) yield return i;
                foreach (var (_, item) in _equipment.Forearm.Worn())
                    if (item != null) yield return item;
            }
            if (_backpack != null && _backpack.Current != null)
                foreach (var i in InventoryQuery.CarriedItems(_backpack.Current.Item)) yield return i;
        }

        private bool HasItem(string id) => !string.IsNullOrEmpty(id) && Carried().Any(i => Matches(i, id));

        private string ItemName(string id)
        {
            var def = ResolveItem(id);
            return def != null && !string.IsNullOrEmpty(def.DisplayName) ? def.DisplayName : id;
        }

        private ItemDefinition ResolveItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var i in Carried()) if (Matches(i, id)) return i.Definition;
            foreach (var d in ExtraItems) if (d != null && d.Id == id) return d;
            if (_itemCache == null)
            {
                _itemCache = new Dictionary<string, ItemDefinition>();
                foreach (var d in Resources.FindObjectsOfTypeAll<ItemDefinition>())
                    if (d != null && !string.IsNullOrEmpty(d.Id) && !_itemCache.ContainsKey(d.Id)) _itemCache[d.Id] = d;
            }
            return _itemCache.TryGetValue(id, out var found) ? found : null;
        }

        /// <summary>Daje przedmiot: kieszeń na ciele (plecak na końcu), a gdy nie ma miejsca, kładzie u stóp.</summary>
        private string GiveItem(string id)
        {
            var def = ResolveItem(id);
            if (def == null)
            {
                Debug.LogWarning($"[Strefa] Wyprawa: brak definicji przedmiotu „{id}” (dodaj ją do ExtraItems albo do sceny).");
                return "";
            }
            var item = def.CreateItem(1);
            _gained.Add(id);
            InventoryLine line = InventoryLine.Clothing;
            var pocket = _equipment != null ? Armory.StoreOnBody(_equipment, item, out line) : null;
            if (pocket != null)
            {
                if (_pockets != null) _pockets.RefreshHotkeys();
                return $"Dostajesz: {def.DisplayName} ({Armory.Describe(pocket, line)}).";
            }
            if (_motor == null) return "";
            var t = _motor.transform;
            WorldItem.Spawn(item, t.position + t.forward * 0.5f + Vector3.up * 0.3f, t.rotation, _equipment != null ? _equipment.GreyboxMaterial : null);
            return $"Dostajesz: {def.DisplayName} (nie ma miejsca, leży u stóp).";
        }

        /// <summary>Zabiera jedną sztukę przedmiotu o id: z ręki, z kieszeni (rekurencyjnie), z przedramienia, z plecaka w rękach.</summary>
        private bool RemoveItem(string id)
        {
            if (_pockets != null && Matches(_pockets.Held, id))
            {
                var held = _pockets.Held;
                if (held.Count > 1) held.Count--;
                else _pockets.TakeHeld();
                return true;
            }
            if (_equipment != null)
            {
                foreach (var root in _equipment.Items.ToList())
                    if (RemoveFrom(root, id)) { if (_pockets != null) _pockets.RefreshHotkeys(); return true; }
                foreach (var (slot, item) in _equipment.Forearm.Worn().ToList())
                    if (Matches(item, id)) { _equipment.Forearm.Remove(slot); return true; }
            }
            if (_backpack != null && _backpack.Current != null && RemoveFrom(_backpack.Current.Item, id)) return true;
            return false;
        }

        private static bool RemoveFrom(ItemInstance container, string id)
        {
            if (container == null) return false;
            foreach (var pocket in InventoryQuery.PocketsOf(container).ToList())
                foreach (var item in pocket.Items.ToList())
                {
                    if (Matches(item, id))
                    {
                        if (item.Count > 1) item.Count--;
                        else pocket.Remove(item);
                        return true;
                    }
                    if (RemoveFrom(item, id)) return true;
                }
            return false;
        }

        // ---------- Cel, raport, śmierć ----------

        private void PollObjective()
        {
            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = 0.25f;
            string id = _x.Contract != null ? _x.Contract.ObjectiveItemId : null;
            _carrying = HasItem(id);
            if (_carrying && !_x.ObjectiveTaken)
            {
                _x.TakeObjective();
                string name = _x.Contract != null && !string.IsNullOrEmpty(_x.Contract.ObjectiveName) ? _x.Contract.ObjectiveName : ItemName(id);
                Show($"Masz: {name}. Wracaj do bazy.", 5f);
            }
        }

        private void FinishReport()
        {
            string id = _x.Contract != null ? _x.Contract.ObjectiveItemId : null;
            bool delivered = !_x.Died && HasItem(id);
            var brought = new List<string>();
            if (delivered) brought.Add(_x.Contract != null && !string.IsNullOrEmpty(_x.Contract.ObjectiveName) ? _x.Contract.ObjectiveName : ItemName(id));
            if (!_x.Died)
                foreach (var g in _gained.Distinct())
                    if (g != id && HasItem(g)) brought.Add(ItemName(g));
            var wounds = new List<string>();
            var status = _wounds != null ? _wounds.Status : null;
            if (status != null)
                foreach (var w in status.Wounds)
                    if (w != null && w.Definition != null) wounds.Add($"{w.Definition.DisplayName} ({WoundDefinition.PartName(w.Part)})");
            _report = _x.BuildReport(delivered, TotalHours, brought, wounds);
            _reportScreen = ReportScreen.Build(_report);
            SetScreen(ExpeditionScreenKind.Report);
        }

        /// <summary>Wpina się w <see cref="PlayerWounds.DeathHandler"/>.</summary>
        private void HookDeath()
        {
            if (_wounds == null) return;
            _deathHandler ??= OnDeath;
            _wounds.DeathHandler = _deathHandler;
        }

        /// <summary>Śmierć: powrót do noclegu z tej wyprawy, a bez niego koniec wyprawy raportem. True, żeby <see cref="PlayerWounds"/> nie leczył wszystkiego pod raportem.</summary>
        private bool OnDeath()
        {
            if (_x == null) return false;
            if (_x.Phase == ExpeditionPhase.Report) return true;
            StopAllCoroutines();
            _transition = false;
            _fade = 0f;
            if (LoadSave()) return true;
            _x.Die("wykrwawienie");
            FinishReport();
            return true;
        }

        /// <summary>Przywraca stan z ostatniego noclegu i otwiera obóz; false, gdy w tej wyprawie nie było noclegu.</summary>
        private bool LoadSave()
        {
            if (_save == null || _vitals == null) return false;
            const string note = "Śmierć: powrót do ostatniego noclegu.";
            if (!_x.Relocate(_save.NodeId, note)) return false;
            int missing = _save.Restore(_vitals.Model, GameClock.Current, id => _wounds.Catalog != null ? _wounds.Catalog.Get(id) : null);
            if (missing > 0) Debug.LogWarning($"[Strefa] Nocleg: {missing} nieznanych ran pominięto.");
            CloseScreen();
            TeleportForArrival();
            ShowCamp(note);
            return true;
        }

        /// <summary>„Jeszcze raz”: wczytuje bieżącą scenę od nowa (nowa wyprawa).</summary>
        public void Restart()
        {
            ApplyUi(false);
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (scene.buildIndex < 0 && !string.IsNullOrEmpty(scene.path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        private void Show(string text, float seconds = 4f)
        {
            if (_wounds != null) _wounds.Show(text, seconds);
            else Debug.Log($"[Strefa] {text}");
        }

        // ---------- Rysowanie ----------

        private void OnGUI()
        {
            if (_x == null || _view == null) return;
            GUI.depth = -10;
            _view.DrawHud(ExpeditionRules.HudLine(_x, _carrying, Clock));
            if (_screen == ExpeditionScreenKind.None && _focus != null && !_transition) _view.DrawHint($"{_focus.Label}   F: odprawa");
            _view.DrawFade(_fade);
            if (_treatment != null && _treatment.IsOpen) return; // ekran leczenia zasłania obóz
            var cmd = ExpeditionCommand.None;
            switch (_screen)
            {
                case ExpeditionScreenKind.Briefing: if (_briefing != null) cmd = _view.DrawBriefing(_briefing); break;
                case ExpeditionScreenKind.Map: if (_mapScreen != null) cmd = _view.DrawMap(_mapScreen); break;
                case ExpeditionScreenKind.Event: if (_eventScreen != null) cmd = _view.DrawEvent(_eventScreen); break;
                case ExpeditionScreenKind.Camp: if (_campScreen != null) cmd = _view.DrawCamp(_campScreen); break;
                case ExpeditionScreenKind.Report: if (_reportScreen != null) cmd = _view.DrawReport(_reportScreen); break;
            }
            if (!cmd.IsNone && !_transition) _queued = cmd;
        }
    }
}
