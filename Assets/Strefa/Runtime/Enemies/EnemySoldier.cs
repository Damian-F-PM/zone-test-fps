using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Vitals;
using Strefa.Weapons;
using Strefa.World;
using UnityEngine;
using UnityEngine.AI;

namespace Strefa.Enemies
{
    /// <summary>
    /// Żołnierz (etap 2): spina percepcję (<see cref="PerceptionModel"/>), mózg (<see cref="SoldierBrain"/>), amunicję
    /// (<see cref="EnemyAmmo"/>) i dyrektora walki (<see cref="CombatDirector"/>) ze sceną: ruch po NavMeshu (<see cref="NavMeshAgent"/>,
    /// stała poza bez animacji), kucnięcie jako niższa poza, broń w pozycji zależnej od czujności (low ready / high ready / przed siebie),
    /// strzały z wylotu (trafienie przez <see cref="IBulletReceiver"/> gracza, pudło: promień obok gracza i ślad), osłony z
    /// <see cref="CoverSet"/>. Myśli kilka razy na sekundę z przesunięciem fazy. Śmierć (<see cref="EnemyBody"/>) zatrzymuje mózg.
    /// Etap 4: frakcja i cel = najbliższy wrogi aktor (gracz albo żołnierz wrogiej frakcji, <see cref="Factions.Hostile"/>);
    /// w oddziale (<see cref="EnemySquad"/>) raportuje swoją wiedzę i dostaje rolę, rozkaz ruchu i wspólną wiedzę.
    /// Etap 5: raportuje rany (ciężkość, ranny na ziemi), czyta morale z oddziału (ostrożny, ucieczka, poddanie). Ranny na ziemi
    /// nie myśli (ciało leży, agent wyłączony, broń wypada); poddany rzuca broń, klęka z rękami w górze i nie jest już celem.
    /// Kule przelatujące obok (<see cref="ShotTraces"/>) to ostrzał.
    /// </summary>
    [RequireComponent(typeof(EnemyBody))]
    public sealed class EnemySoldier : MonoBehaviour
    {
        [SerializeField] private EnemyBody body;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private SoldierProfile profile;
        [SerializeField] private CoverSet cover;
        [Tooltip("Obrót broni (przy barku); dziecko: model broni z wylotem.")]
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private Transform muzzle;
        [Tooltip("Kaliber broni (tag amunicji) i pojemność magazynka; zapasowe magazynki liczone z ekwipunku.")]
        [SerializeField] private string caliber = "Ammo.556x45";
        [SerializeField] private int magazineCapacity = 30;
        [SerializeField] private Transform hips, leftThigh, rightThigh, leftShin, rightShin;
        [SerializeField] private FactionId faction = FactionId.Army;

        [Header("Poza")]
        [Tooltip("Wysokość oczu stojącego (m); wzrok liczony z tej wysokości także w kucnięciu (wychyla się zza osłony).")]
        public float EyeHeight = 1.62f;
        public Vector3 PivotStand = new Vector3(0.14f, 1.42f, 0.12f);
        public Vector3 PivotCrouch = new Vector3(0.14f, 0.98f, 0.18f);
        [Tooltip("Strzał od biodra (doktryna bandytów): broń niżej i bliżej tułowia.")]
        public bool HipFire;
        public Vector3 PivotHip = new Vector3(0.16f, 1.05f, 0.25f);
        [Tooltip("Kucnięcie: przesunięcie bioder i obrót ud i łydek (°, lokalnie).")]
        public Vector3 CrouchHipsOffset = new Vector3(0f, -0.45f, 0f);
        public Vector3 CrouchThighEuler = new Vector3(-90f, 0f, 0f);
        public Vector3 CrouchShinEuler = new Vector3(90f, 0f, 0f);
        [Tooltip("Pochylenie broni (°): low ready w dół, high ready w górę.")]
        public float LowReadyPitch = 40f;
        public float HighReadyPitch = -50f;
        public LayerMask Mask = ~0;
        public int MaxMarks = 24;
        [Tooltip("Kula bliżej niż tyle od tułowia (m) to ostrzał.")]
        public float NearMissRadius = 2f;

        private static int _spawned;
        /// <summary>Żywi żołnierze w scenie (kandydaci na cel dla wrogich frakcji).</summary>
        public static readonly List<EnemySoldier> Active = new List<EnemySoldier>();
        /// <summary>Źródło hałasu strzału przeciwnika: przedrostek + numer frakcji.</summary>
        public const string ShotNoisePrefix = "Strzał przeciwnika:";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActive() { Active.Clear(); WentDown = null; }

        /// <summary>Żołnierz wypadł z walki (ranny na ziemi albo zabity, raz): oddziały wrogich frakcji liczą to w morale.</summary>
        public static event System.Action<EnemySoldier> WentDown;

        private PerceptionModel _perception;
        private SoldierBrain _brain;
        private EnemyAmmo _ammo;
        private StaggeredTimer _timer;
        private Probe _probe;
        private int _id;
        private PlayerHitReceiver _player;
        private CharacterController _playerBody;
        private PlayerMotor _motor;
        private Vector3 _post;
        private Quaternion _postRotation;
        private Vector3 _hipsRest;
        private Quaternion _lThighRest, _rThighRest, _lShinRest, _rShinRest;
        private bool _crouched, _sawLast, _sawPlayerLast, _inCover;
        private Transform _target;
        private EnemySoldier _targetSoldier;
        private SquadMember _member;
        private SquadDoctrine _doctrine;
        private int _coverIndex = -1, _bestCover = -1;
        private float _lastUnderFire = float.NegativeInfinity, _aimReadyAt, _nextShot, _reloadDoneAt = -1f;
        private int _burstLeft;
        private Vector3 _destination;
        private bool _hasDestination;
        private readonly MuzzleFlash _flash = new MuzzleFlash();
        private ImpactMarks _marks;
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private bool _outReported, _weaponDropped, _surrendered;
        private int _startSpare;
        private float _pendingAmmo = -1f;
        private PrisonerFate _fate;

        private string OverlayKey => $"Żołnierz: {(body != null ? body.DisplayName : name)}";
        public PerceptionModel Perception => _perception;
        public SoldierBrain Brain => _brain;
        public FactionId Faction { get => faction; set => faction = value; }
        public bool IsAlive => Alive;
        public bool Crouched => _crouched;
        public bool IsDowned => body != null && body.Downed;
        public bool IsSurrendered => _surrendered && Alive;
        /// <summary>Walczy (żywy, nie leży, nie poddał się): tylko taki jest celem dla innych.</summary>
        public bool IsThreat => Alive && !IsDowned && !_surrendered;
        public PrisonerFate Fate => _fate;
        public EnemyBody Body => body;
        public string DisplayName => body != null ? body.DisplayName : name;

        /// <summary>Uciekł albo się poddał (złamany).</summary>
        public bool IsBroken => _member != null && _member.Morale != null && _member.Morale.Broken;
        /// <summary>Zwolniony jeniec albo poddany: nie wraca do oddziału.</summary>
        public bool IsPrisoner => _surrendered || _fate != PrisonerFate.None;

        /// <summary>Amunicja jako część zapasu z chwili startu (broń + zgodne magazynki); 1 przed startem.</summary>
        public float AmmoFraction => _ammo == null ? 1f
            : Mathf.Clamp01((_ammo.Rounds + _ammo.Spare * (float)_ammo.Capacity) / (_ammo.Capacity * (1f + _startSpare)));

        /// <summary>
        /// Amunicja z żetonu poza bańką: część zapasu (przed startem zapamiętana i ustawiana w <c>Start</c>). Magazynki w ekwipunku
        /// zostają pełne (łup się nie zgadza; zob. notatka).
        /// </summary>
        public void SetAmmoFraction(float fraction)
        {
            if (_ammo == null) { _pendingAmmo = Mathf.Clamp01(fraction); return; }
            int capacity = _ammo.Capacity;
            int want = Mathf.RoundToInt(Mathf.Clamp01(fraction) * capacity * (1 + _startSpare));
            int spare = Mathf.Min(_startSpare, want / capacity);
            int rounds = Mathf.Min(capacity, want - spare * capacity);
            if (rounds == 0 && spare > 0) { spare--; rounds = capacity; }
            _ammo = new EnemyAmmo(capacity, rounds, spare);
        }

        /// <summary>Zabity poza bańką: pada martwy od razu (bez zgłoszenia „wróg padł” innym oddziałom, to już było offline).</summary>
        public void SpawnDead(string cause)
        {
            _outReported = true;
            if (body != null) body.KillOffline(cause);
        }

        /// <summary>Dołącza do oddziału: model członka (raport i rozkazy) i doktryna (frakcja, czujność, ogień).</summary>
        public void JoinSquad(SquadMember member, SquadDoctrine doctrine)
        {
            _member = member;
            _doctrine = doctrine;
            if (doctrine == null) return;
            faction = doctrine.Faction;
            HipFire = doctrine.HipFire;
            if (_perception != null) _perception.NoticeScale = doctrine.NoticeScale;
        }

        public void Configure(EnemyBody enemy, NavMeshAgent navAgent, SoldierProfile soldierProfile, CoverSet covers, Transform pivot, Transform weaponMuzzle,
            string weaponCaliber, int capacity, Transform hipsBone, Transform leftUpperLeg, Transform rightUpperLeg, Transform leftLowerLeg, Transform rightLowerLeg)
        {
            body = enemy; agent = navAgent; profile = soldierProfile; cover = covers; weaponPivot = pivot; muzzle = weaponMuzzle;
            caliber = weaponCaliber; magazineCapacity = capacity;
            hips = hipsBone; leftThigh = leftUpperLeg; rightThigh = rightUpperLeg; leftShin = leftLowerLeg; rightShin = rightLowerLeg;
        }

        private void Awake()
        {
            if (body == null) body = GetComponent<EnemyBody>();
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (profile == null) profile = ScriptableObject.CreateInstance<SoldierProfile>();
            _perception = new PerceptionModel(profile.Perception);
            _brain = new SoldierBrain(profile.Weights);
            float interval = 1f / Mathf.Max(0.5f, profile.ThinkRate);
            _timer = new StaggeredTimer(interval, Time.time + StaggeredTimer.Offset(_spawned++, 5, interval));
            _probe = new Probe(this);
            _post = transform.position;
            _postRotation = transform.rotation;
            if (hips != null) _hipsRest = hips.localPosition;
            if (leftThigh != null) _lThighRest = leftThigh.localRotation;
            if (rightThigh != null) _rThighRest = rightThigh.localRotation;
            if (leftShin != null) _lShinRest = leftShin.localRotation;
            if (rightShin != null) _rShinRest = rightShin.localRotation;
            // Kości ragdolla przesuwa NavMeshAgent (przez korzeń) i poza: interpolacja ciał kinematycznych by je cofała.
            foreach (var rb in body.Bodies) if (rb != null) rb.interpolation = RigidbodyInterpolation.None;
        }

        private void Start()
        {
            _id = CombatDirector.Shared.Register();
            int spare = 0;
            var worn = body.Equipment != null ? body.Equipment.Worn : null;
            if (worn != null)
                foreach (var (_, pocket) in worn.Pockets())
                    foreach (var item in pocket.Items)
                        if (MagazineRules.Compatible(item, magazineCapacity, caliber) && item.GetState<MagazineState>().Rounds > 0) spare++;
            _startSpare = spare;
            _ammo = new EnemyAmmo(magazineCapacity, magazineCapacity, spare);
            if (_pendingAmmo >= 0f) { SetAmmoFraction(_pendingAmmo); _pendingAmmo = -1f; }
            if (agent != null) { agent.speed = profile.WalkSpeed; agent.updateRotation = true; }
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            NoiseBus.Emitted += OnNoise;
            ShotTraces.Fired += OnShotTrace;
            if (body != null) { body.Died += OnDied; body.Hurt += OnHurt; body.WentDown += OnWentDown; }
        }

        private void OnDisable()
        {
            Active.Remove(this);
            NoiseBus.Emitted -= OnNoise;
            ShotTraces.Fired -= OnShotTrace;
            if (body != null) { body.Died -= OnDied; body.Hurt -= OnHurt; body.WentDown -= OnWentDown; }
            if (_id != 0) CombatDirector.Shared.Release(_id);
        }

        private void OnDestroy()
        {
            DebugOverlay.RemoveLine(OverlayKey);
            DebugOverlay.RemoveLine("Dyrektor walki");
        }

        private Vector3 Eye => transform.position + Vector3.up * EyeHeight + transform.forward * 0.1f;
        private bool Alive => body != null && !body.Dead && _ammo != null;

        private void Update()
        {
            float now = Time.time;
            _flash.Tick(now);
            if (!Alive || IsDowned) return;
            if (_fate == PrisonerFate.Released) { ActReleased(); return; }
            FindPlayer();
            if (_timer.Due(now)) Think(now, _timer.Elapsed);
            Act(now, Time.deltaTime);
        }

        private bool FindPlayer()
        {
            if (_player != null) return true;
            _player = FindAnyObjectByType<PlayerHitReceiver>();
            if (_player == null) return false;
            _playerBody = _player.GetComponent<CharacterController>();
            _motor = _player.GetComponent<PlayerMotor>();
            return true;
        }

        /// <summary>Wzrok na bieżący cel (gracz albo wrogi żołnierz).</summary>
        private SightInput Sight()
        {
            if (_targetSoldier != null)
            {
                var t = _targetSoldier;
                Vector3 at = t.transform.position;
                return new SightInput
                {
                    Eye = Eye,
                    Forward = transform.forward,
                    PlayerHead = at + Vector3.up * (t._crouched ? 1.0f : 1.55f),
                    PlayerCenter = at + Vector3.up * (t._crouched ? 0.7f : 1.1f),
                    PlayerFeet = at,
                    PlayerLow = t._crouched,
                    PlayerSpeed = t.agent != null && t.agent.enabled ? t.agent.velocity.magnitude : 0f,
                };
            }
            Vector3 feet = _player.transform.position;
            Vector3 center = _playerBody != null ? _playerBody.bounds.center : feet + Vector3.up * 0.9f;
            float top = _playerBody != null ? _playerBody.bounds.max.y - 0.2f : center.y + 0.7f;
            return new SightInput
            {
                Eye = Eye,
                Forward = transform.forward,
                PlayerHead = new Vector3(center.x, top, center.z),
                PlayerCenter = center,
                PlayerFeet = feet,
                PlayerLow = _motor != null && _motor.Low,
                PlayerSpeed = _motor != null ? _motor.Speed : 0f,
            };
        }

        // ---------- myślenie (kilka razy na sekundę) ----------

        private void Think(float now, float dt)
        {
            var director = CombatDirector.Shared;
            SelectTarget();
            if (_target != null) _perception.Tick(Sight(), _probe, now, dt);
            bool sees = _target != null && _perception.SeesPlayer && _perception.Alertness == Alertness.Combat;
            bool seesPlayer = sees && _targetSoldier == null;
            if (seesPlayer)
            {
                director.NoteSeen(now);
                if (!_sawPlayerLast) director.Spotted(_id);
            }
            else if (_sawPlayerLast) director.Release(_id);
            if (sees && !_sawLast) _aimReadyAt = now + profile.Fire.AimDelay * (_doctrine != null ? _doctrine.AimDelayScale : 1f);
            _sawLast = sees;
            _sawPlayerLast = seesPlayer;

            bool underFire = now - _lastUnderFire < profile.Fire.UnderFireSeconds;
            if (_member != null)
            {
                // Raport do oddziału i wspólna wiedza z powrotem (z opóźnieniem liczonym w mózgu oddziału).
                _member.Position = transform.position;
                _member.Alive = true;
                _member.SeesEnemy = sees;
                _member.InCombat = _perception.Alertness == Alertness.Combat;
                _member.UnderFire = underFire;
                _member.HasContact = _perception.HasContact;
                _member.ContactPosition = _perception.AssumedPosition;
                _member.ContactUncertainty = _perception.ContactUncertainty;
                _member.ContactTime = _perception.LastContactTime;
                _member.Downed = false;
                _member.Wounded = body.Vitals.Severity;
                if (_member.Informed)
                    _perception.Inform(_member.InformedPosition, _member.InformedUncertainty, _member.InformedTime,
                        now - _member.InformedTime < profile.Perception.CombatMemorySeconds);
                if (_member.HasMove) _post = _member.MoveTo;
            }
            bool hasOrder = _member != null && _member.HasMove;

            UpdateCover();
            var context = new SoldierContext
            {
                Alertness = _perception.Alertness,
                SeesPlayer = sees,
                HasContact = _perception.HasContact,
                DistanceToAssumed = Flat(_perception.AssumedPosition - transform.position),
                InCover = _inCover,
                CoverAvailable = _bestCover >= 0,
                Rounds = _ammo.Rounds,
                Capacity = _ammo.Capacity,
                SpareMagazines = _ammo.Spare,
                UnderFire = underFire,
                Role = _member != null ? _member.Role : SquadRole.None,
                HasOrder = hasOrder,
                DistanceToOrder = hasOrder ? Flat(_member.MoveTo - transform.position) : 0f,
                Shaken = _member != null && _member.MoraleState >= MoraleState.Shaken && _member.MoraleState < MoraleState.Broken,
                Break = _member != null ? _member.Break : BreakKind.None,
            };
            if (_surrendered) context.Break = BreakKind.Surrender;
            var previous = _brain.Current;
            var action = _brain.Decide(context, now);
            if (action != previous) Enter(previous, action, now);

            DebugOverlay.SetLine(OverlayKey,
                $"{AlertnessLogic.DisplayName(_perception.Alertness)} ({_perception.Awareness:0.00}), {SoldierBrain.DisplayName(action)}" +
                (_member != null ? $", rola: {SquadBrain.DisplayName(_member.Role)}{(_member.IsLeader ? " (dowódca)" : "")}" : "") +
                (_targetSoldier != null ? $", cel: {_targetSoldier.name}" : "") +
                $"{(sees ? ", widzi" : "")}{(_inCover ? ", za osłoną" : "")}{(context.UnderFire ? ", pod ostrzałem" : "")}" +
                $" | wiedza: {(_perception.HasContact ? $"{context.DistanceToAssumed:0.0} m ±{_perception.Uncertainty(now):0.0} m" : "brak")}" +
                $" | {_ammo.Rounds}/{_ammo.Capacity} + {_ammo.Spare} mag. | {_brain.DescribeScores()}");
            DebugOverlay.SetLine("Dyrektor walki", director.Describe(now));
        }

        private void UpdateCover()
        {
            _bestCover = -1;
            _inCover = false;
            if (cover == null || !_perception.HasContact) return;
            Vector3 threat = _perception.AssumedPosition;
            var s = profile.Cover;
            if (_coverIndex >= 0 && _coverIndex < cover.Points.Count)
            {
                var point = cover.Points[_coverIndex];
                _inCover = Flat(point.Position - transform.position) < s.ArriveDistance && CoverScorer.Protects(point, threat, _probe, s);
            }
            if (_perception.Alertness == Alertness.Combat && !_inCover)
                _bestCover = CoverScorer.Best(cover.Points, transform.position, threat, _probe, s, out _);
        }

        private void Enter(SoldierAction from, SoldierAction to, float now)
        {
            if (from == SoldierAction.Reload) _reloadDoneAt = -1f;
            switch (to)
            {
                case SoldierAction.TakeCover:
                    _coverIndex = _bestCover;
                    if (_coverIndex >= 0) GoTo(cover.Points[_coverIndex].Position, profile.RunSpeed);
                    break;
                case SoldierAction.Investigate:
                    GoTo(_perception.AssumedPosition, _perception.Alertness == Alertness.Combat ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.Shoot:
                    _burstLeft = 0;
                    _nextShot = Mathf.Max(_nextShot, _aimReadyAt);
                    Stop();
                    break;
                case SoldierAction.Reload:
                    _reloadDoneAt = now + profile.Fire.ReloadSeconds;
                    Stop();
                    break;
                case SoldierAction.FollowOrder:
                case SoldierAction.Flee:
                    if (_member != null && _member.HasMove) GoTo(_member.MoveTo, _member.Run ? profile.RunSpeed : profile.WalkSpeed);
                    break;
                case SoldierAction.Surrender:
                    Surrender();
                    break;
                default:
                    if (_perception.Alertness == Alertness.Combat) Stop();
                    else GoTo(_post, profile.WalkSpeed);
                    break;
            }
            // Wyszedł z osłony, do której szedł: przy następnej osłonie wybierze od nowa.
            if (to != SoldierAction.TakeCover && !_inCover && from == SoldierAction.TakeCover) _coverIndex = -1;
        }

        // ---------- wykonanie (co klatkę) ----------

        private void Act(float now, float dt)
        {
            var action = _brain.Current;
            var alertness = _perception.Alertness;
            var stance = AlertnessLogic.Stance(alertness);
            if (alertness == Alertness.Calm && _member != null && _member.HighReady) stance = ReadyStance.HighReady;
            bool crouch = false;
            Vector3? face = _perception.HasContact && alertness != Alertness.Calm ? _perception.AssumedPosition : (Vector3?)null;

            switch (action)
            {
                case SoldierAction.Guard:
                    if (alertness == Alertness.Combat) { crouch = _inCover; Stop(); break; }
                    if (Flat(transform.position - _post) > 0.6f)
                    {
                        // Wraca na posterunek.
                        if (!Moving || Flat(_destination - _post) > 0.1f) GoTo(_post, profile.WalkSpeed);
                        face = null;
                    }
                    else
                    {
                        Stop();
                        if (face == null)
                        {
                            float sweep = Mathf.Sin(now * 2f * Mathf.PI / Mathf.Max(1f, profile.GuardSweepPeriod)) * profile.GuardSweepAngle;
                            Turn(_postRotation * Quaternion.Euler(0f, sweep, 0f), dt, 60f);
                        }
                    }
                    break;
                case SoldierAction.Investigate:
                    if (_hasDestination && Flat(_destination - _perception.AssumedPosition) > 1f)
                        GoTo(_perception.AssumedPosition, alertness == Alertness.Combat ? profile.RunSpeed : profile.WalkSpeed);
                    if (Moving) face = null;
                    break;
                case SoldierAction.TakeCover:
                    if (Arrived()) { Stop(); crouch = true; }
                    else face = null;
                    break;
                case SoldierAction.Shoot:
                    stance = ReadyStance.Forward;
                    face = _sawLast && _target != null ? _target.position : _perception.AssumedPosition;
                    if (now >= _aimReadyAt) ShootTick(now);
                    break;
                case SoldierAction.FollowOrder:
                case SoldierAction.Flee:
                    if (_member != null && _member.HasMove && (!_hasDestination || Flat(_destination - _member.MoveTo) > 0.75f))
                        GoTo(_member.MoveTo, _member.Run ? profile.RunSpeed : profile.WalkSpeed);
                    if (Moving || action == SoldierAction.Flee) face = null;
                    break;
                case SoldierAction.Surrender:
                    // Klęczy z rękami w górze, nie obraca się.
                    Stop();
                    crouch = true;
                    face = null;
                    break;
                case SoldierAction.Reload:
                    stance = ReadyStance.LowReady;
                    crouch = _inCover;
                    if (_reloadDoneAt > 0f && now >= _reloadDoneAt) FinishReload();
                    break;
            }

            if (face.HasValue && !Moving)
            {
                Vector3 to = face.Value - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) Turn(Quaternion.LookRotation(to), dt, 240f);
            }
            SetCrouch(crouch);
            AimWeapon(stance, dt);
        }

        private void ShootTick(float now)
        {
            if (now < _nextShot) return;
            var fire = profile.Fire;
            if (_burstLeft <= 0)
            {
                _burstLeft = Random.Range(fire.BurstMin, Mathf.Max(fire.BurstMin, fire.BurstMax) + 1);
                if (_doctrine != null) _burstLeft = Mathf.Max(1, Mathf.RoundToInt(_burstLeft * _doctrine.BurstScale));
            }
            if (!_ammo.Fire()) { _burstLeft = 0; return; }
            FireRound(now);
            _burstLeft--;
            _nextShot = now + (_burstLeft > 0 ? fire.RoundInterval : Random.Range(fire.BurstPauseMin, fire.BurstPauseMax));
            // Seria zza osłony: z powrotem za osłonę, następna decyzja za chwilę.
            if (_burstLeft == 0 && (_inCover || _ammo.Rounds == 0)) _brain.Interrupt(now);
        }

        private void FireRound(float now)
        {
            var fire = profile.Fire;
            Transform from = muzzle != null ? muzzle : transform;
            Vector3 origin = from.position;
            _flash.Fire(from, now);
            NoiseBus.Emit(origin, 60f, ShotNoisePrefix + (int)faction);
            if (!_sawLast || _target == null) { SuppressRound(origin); return; }
            var sight = Sight();
            Vector3 aim = _probe.Clear(origin, sight.PlayerCenter) ? sight.PlayerCenter : sight.PlayerHead;
            if (_targetSoldier != null) { SoldierRound(origin, aim); return; }
            var director = CombatDirector.Shared;
            var decision = director.Decide(_id, now, Vector3.Distance(origin, aim));
            if (decision.IsHit)
            {
                Vector3 dir = (aim - origin).normalized;
                Debug.DrawLine(origin, aim, Color.red, 1f);
                _player.ReceiveBullet(new BulletHit(aim, dir, null, null, caliber));
                director.ReportHit(now);
                return;
            }
            // Chybienie: kula przelatuje obok gracza i zostawia ślad tam, gdzie uderzy.
            Vector3 miss = NearMiss.Point(aim, Random.insideUnitSphere * fire.MissSpread, fire.MissMinOffset);
            Vector3 missDir = (miss - origin).normalized;
            if (FirstHit(origin, missDir, fire.Range, true, out var hit))
            {
                (_marks ??= new ImpactMarks(MaxMarks, 0.04f)).Place(hit.point, hit.normal);
                Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
                ShotTraces.Emit(origin, hit.point, ShotNoisePrefix + (int)faction);
            }
            else ShotTraces.Emit(origin, origin + missDir * fire.Range, ShotNoisePrefix + (int)faction);
        }

        /// <summary>Tłumienie: seria w zakładaną pozycję (z rozrzutem niepewności), bez trafień, tylko ślady.</summary>
        private void SuppressRound(Vector3 origin)
        {
            float spread = Mathf.Max(1f, _perception.Uncertainty(Time.time));
            Vector3 aim = _perception.AssumedPosition + Vector3.up * 1.0f + Random.insideUnitSphere * spread;
            Vector3 dir = (aim - origin).normalized;
            if (FirstHit(origin, dir, profile.Fire.Range, true, out var hit))
            {
                (_marks ??= new ImpactMarks(MaxMarks, 0.04f)).Place(hit.point, hit.normal);
                Debug.DrawLine(origin, hit.point, new Color(1f, 0.6f, 0.1f), 1f);
                ShotTraces.Emit(origin, hit.point, ShotNoisePrefix + (int)faction);
            }
            else ShotTraces.Emit(origin, origin + dir * profile.Fire.Range, ShotNoisePrefix + (int)faction);
        }

        /// <summary>Strzał do wrogiego żołnierza: szansa z profilu i doktryny, potem prawdziwy promień (trafia to, co na drodze).</summary>
        private void SoldierRound(Vector3 origin, Vector3 aim)
        {
            var fire = profile.Fire;
            float distance = Vector3.Distance(origin, aim);
            float chance = fire.NpcHitChance * (_doctrine != null ? _doctrine.AccuracyScale : 1f)
                * Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(10f, 50f, distance)) * (_targetSoldier._crouched ? 0.6f : 1f);
            Vector3 point = Random.value < chance ? aim : NearMiss.Point(aim, Random.insideUnitSphere * fire.MissSpread, fire.MissMinOffset);
            Vector3 dir = (point - origin).normalized;
            if (!FirstHit(origin, dir, fire.Range, false, out var hit)) { ShotTraces.Emit(origin, origin + dir * fire.Range, ShotNoisePrefix + (int)faction); return; }
            ShotTraces.Emit(origin, hit.point, ShotNoisePrefix + (int)faction);
            var receiver = hit.collider.GetComponentInParent<IBulletReceiver>();
            if (receiver != null && !hit.collider.transform.IsChildOf(transform))
            {
                Debug.DrawLine(origin, hit.point, Color.red, 1f);
                receiver.ReceiveBullet(new BulletHit(hit.point, dir, hit.collider, hit.rigidbody, caliber));
                return;
            }
            (_marks ??= new ImpactMarks(MaxMarks, 0.04f)).Place(hit.point, hit.normal);
            Debug.DrawLine(origin, hit.point, Color.yellow, 1f);
        }

        /// <summary>
        /// Cel: najbliższy wrogi aktor, którego widać (gracz albo żołnierz wrogiej frakcji); bieżący cel ma 5 m przewagi.
        /// Gdy nikogo nie widać: najbliższy wrogi (percepcja i tak go nie zobaczy, wiedza opada sama).
        /// </summary>
        private void SelectTarget()
        {
            Transform best = null;
            EnemySoldier bestSoldier = null;
            float bestScore = float.MaxValue;
            if (_player != null) Consider(_player.transform, null, ref best, ref bestSoldier, ref bestScore);
            foreach (var other in Active)
                if (other != null && other != this && other.IsThreat && Factions.Hostile(faction, other.faction))
                    Consider(other.transform, other, ref best, ref bestSoldier, ref bestScore);
            _target = best;
            _targetSoldier = bestSoldier;
        }

        private void Consider(Transform candidate, EnemySoldier soldier, ref Transform best, ref EnemySoldier bestSoldier, ref float bestScore)
        {
            var previous = _target;
            var previousSoldier = _targetSoldier;
            _target = candidate;
            _targetSoldier = soldier;
            bool visible = _perception.CanSee(Sight(), _probe);
            _target = previous;
            _targetSoldier = previousSoldier;
            float score = Flat(candidate.position - transform.position) - (visible ? 1000f : 0f) - (candidate == previous ? 5f : 0f);
            if (score < bestScore) { bestScore = score; best = candidate; bestSoldier = soldier; }
        }

        private void FinishReload()
        {
            _reloadDoneAt = -1f;
            int old = _ammo.Reload();
            if (old < 0) return;
            // Ten sam ruch w ekwipunku: najpełniejszy zgodny magazynek oddaje naboje, a wraca z resztką z broni (łup się zgadza).
            var worn = body.Equipment != null ? body.Equipment.Worn : null;
            if (worn == null) return;
            var pockets = new System.Collections.Generic.List<Pocket>();
            foreach (var (_, pocket) in worn.Pockets()) pockets.Add(pocket);
            var (_, item) = MagazineRules.PickFullest(pockets, magazineCapacity, 0, caliber);
            var state = item?.GetState<MagazineState>();
            if (state != null) state.Rounds = Mathf.Clamp(old, 0, state.Capacity);
        }

        // ---------- ruch i poza ----------

        private bool AgentReady => agent != null && agent.enabled && agent.isOnNavMesh;
        private bool Moving => AgentReady && !agent.isStopped && _hasDestination && !Arrived();

        private void GoTo(Vector3 destination, float speed)
        {
            if (!AgentReady) return;
            agent.speed = speed;
            agent.isStopped = false;
            agent.updateRotation = true;
            _hasDestination = agent.SetDestination(destination);
            _destination = destination;
        }

        private void Stop()
        {
            if (!AgentReady) return;
            agent.isStopped = true;
            agent.updateRotation = false;
        }

        private bool Arrived()
        {
            if (!AgentReady) return true;
            if (agent.pathPending) return false;
            return agent.remainingDistance <= agent.stoppingDistance + 0.25f || Flat(_destination - transform.position) < 0.4f;
        }

        private void Turn(Quaternion target, float dt, float degreesPerSecond) =>
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * dt);

        private void SetCrouch(bool crouch)
        {
            if (crouch == _crouched) return;
            _crouched = crouch;
            if (hips != null) hips.localPosition = crouch ? _hipsRest + CrouchHipsOffset : _hipsRest;
            if (leftThigh != null) leftThigh.localRotation = crouch ? _lThighRest * Quaternion.Euler(CrouchThighEuler) : _lThighRest;
            if (rightThigh != null) rightThigh.localRotation = crouch ? _rThighRest * Quaternion.Euler(CrouchThighEuler) : _rThighRest;
            if (leftShin != null) leftShin.localRotation = crouch ? _lShinRest * Quaternion.Euler(CrouchShinEuler) : _lShinRest;
            if (rightShin != null) rightShin.localRotation = crouch ? _rShinRest * Quaternion.Euler(CrouchShinEuler) : _rShinRest;
        }

        /// <summary>Broń przy barku: low ready w dół, high ready w górę, przed siebie wycelowana w gracza.</summary>
        private void AimWeapon(ReadyStance stance, float dt)
        {
            if (weaponPivot == null || _weaponDropped) return;
            Vector3 local = _crouched ? PivotCrouch : HipFire && stance == ReadyStance.Forward ? PivotHip : PivotStand;
            weaponPivot.localPosition = Vector3.Lerp(weaponPivot.localPosition, local, Mathf.Clamp01(dt * 8f));
            Quaternion target;
            if (stance == ReadyStance.Forward && (_target != null || _perception.HasContact))
            {
                Vector3 aimAt = _sawLast && _target != null ? Sight().PlayerCenter : _perception.AssumedPosition + Vector3.up;
                Vector3 to = aimAt - weaponPivot.position;
                target = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : transform.rotation;
            }
            else target = transform.rotation * Quaternion.Euler(stance == ReadyStance.LowReady ? LowReadyPitch : HighReadyPitch, 0f, 0f);
            weaponPivot.rotation = Quaternion.RotateTowards(weaponPivot.rotation, target, 300f * dt);
        }

        // ---------- zdarzenia ----------

        private void OnNoise(NoiseEvent e)
        {
            if (!Alive) return;
            bool enemyShot = TryShotFaction(e.Source, out var shooter);
            // Strzały własnej strony: wiedzę daje oddział, nie słuch (inaczej zakładałby wroga u kolegi).
            if (enemyShot && !Factions.Hostile(faction, shooter)) return;
            bool shot = enemyShot || e.Source == WeaponShooter.ShotNoiseSource;
            float now = Time.time;
            if (!_perception.Hear(Eye, e.Position, e.Radius, now, shot ? 2.5f : 1f)) return;
            if (shot && Vector3.Distance(e.Position, transform.position) < profile.Fire.UnderFireRadius
                && _perception.Alertness == Alertness.Combat) _lastUnderFire = now;
        }

        /// <summary>Kula przeleciała obok (gracza albo wrogiej frakcji): ostrzał, nawet bez trafienia.</summary>
        private void OnShotTrace(ShotTrace trace)
        {
            if (!Alive || IsDowned) return;
            bool enemyShot = TryShotFaction(trace.Source, out var shooter);
            if (enemyShot ? !Factions.Hostile(faction, shooter) : trace.Source != WeaponShooter.ShotNoiseSource) return;
            if (trace.PassesNear(transform.position + Vector3.up * 1.1f, NearMissRadius)) _lastUnderFire = Time.time;
        }

        private static bool TryShotFaction(string source, out FactionId shooter)
        {
            shooter = FactionId.Player;
            if (source == null || !source.StartsWith(ShotNoisePrefix)) return false;
            if (!int.TryParse(source.Substring(ShotNoisePrefix.Length), out int id)) return false;
            shooter = (FactionId)id;
            return true;
        }

        private void OnHurt(EnemyBody enemy, BulletHit hit)
        {
            float now = Time.time;
            _lastUnderFire = now;
            // Trafiony wie mniej więcej, skąd strzelano: gracz, gdy leży na linii kuli (ukryte uproszczenie), inaczej punkt
            // 20 m wstecz wzdłuż kuli z dużym promieniem.
            Vector3 back = -hit.Direction;
            if (_player != null && Vector3.Angle(back, _player.transform.position - hit.Point) < 15f)
                _perception.Alert(_player.transform.position, profile.Perception.HeardUncertainty, now);
            else if (back.sqrMagnitude > 0.5f)
                _perception.Alert(hit.Point + back * 20f, profile.Perception.HeardUncertainty * 2f, now);
        }

        private void OnDied(EnemyBody enemy)
        {
            if (_id != 0) CombatDirector.Shared.Release(_id);
            if (agent != null) agent.enabled = false;
            foreach (var rb in body.Bodies) if (rb != null) rb.interpolation = RigidbodyInterpolation.Interpolate;
            DebugOverlay.SetLine(OverlayKey, "nie żyje");
            DropWeapon();
            ReportOut();
            enabled = false;
        }

        /// <summary>Padł ranny: przed ułożeniem ciała agent stop (inaczej NavMeshAgent przestawia korzeń), broń wypada.</summary>
        private void OnWentDown(EnemyBody enemy)
        {
            if (_id != 0) CombatDirector.Shared.Release(_id);
            if (agent != null) agent.enabled = false;
            SetCrouch(false);
            DropWeapon();
            if (_member != null) { _member.Downed = true; _member.Wounded = body.Vitals.Severity; }
            DebugOverlay.SetLine(OverlayKey, "ranny na ziemi");
            ReportOut();
        }

        private void ReportOut()
        {
            if (_outReported) return;
            _outReported = true;
            WentDown?.Invoke(this);
        }

        /// <summary>Broń wypada z rąk (luźny przedmiot z fizyką; jeszcze nie przedmiot ekwipunku).</summary>
        private void DropWeapon()
        {
            if (_weaponDropped || weaponPivot == null) return;
            _weaponDropped = true;
            weaponPivot.SetParent(null, true);
            var box = weaponPivot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, 0.3f);
            box.size = new Vector3(0.06f, 0.2f, 0.9f);
            var weaponBody = weaponPivot.gameObject.AddComponent<Rigidbody>();
            weaponBody.mass = 3.5f;
        }

        /// <summary>Poddanie: broń na ziemię, ręce do góry, klęka; nie jest już celem ani strzelcem.</summary>
        private void Surrender()
        {
            if (_surrendered) return;
            _surrendered = true;
            if (_id != 0) CombatDirector.Shared.Release(_id);
            Stop();
            DropWeapon();
            body.HandsUp();
            DebugOverlay.SetLine(OverlayKey, "poddał się");
        }

        /// <summary>Gracz zdecydował o jeńcu (plansza przy F). Na razie tylko stan; zdarzenia fabularne później.</summary>
        public void SetFate(PrisonerFate fate, Vector3 player)
        {
            if (!IsSurrendered || _fate != PrisonerFate.None) return;
            _fate = fate;
            if (fate != PrisonerFate.Released) return;
            // Puszczony: odchodzi spokojnie od gracza.
            Vector3 away = transform.position - player;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            SetCrouch(false);
            GoTo(transform.position + away * 40f, profile.WalkSpeed);
        }

        private void ActReleased()
        {
            if (Arrived()) Stop();
        }

        // ---------- fizyka ----------

        /// <summary>Najbliższe trafienie promienia z pominięciem własnych colliderów (i celu, gdy <paramref name="skipTarget"/>).</summary>
        private bool FirstHit(Vector3 origin, Vector3 dir, float range, bool skipTarget, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(origin, dir, _hits, range, Mask, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var t = _hits[i].collider.transform;
                if (t.IsChildOf(transform) || (weaponPivot != null && t.IsChildOf(weaponPivot))) continue;
                if (skipTarget && _target != null && t.IsChildOf(_target)) continue;
                if (_hits[i].distance < bestDistance) { bestDistance = _hits[i].distance; best = _hits[i]; }
            }
            return bestDistance < float.MaxValue;
        }

        /// <summary>Raycasty percepcji i osłon (adapter dla czystych modeli).</summary>
        private sealed class Probe : ISightProbe, ICoverProbe
        {
            private readonly EnemySoldier _owner;
            public Probe(EnemySoldier owner) => _owner = owner;

            public bool Clear(Vector3 from, Vector3 to)
            {
                Vector3 d = to - from;
                float distance = d.magnitude;
                if (distance < 1e-3f) return true;
                if (!_owner.FirstHit(from, d / distance, distance, false, out var hit)) return true;
                return _owner._target != null && hit.collider.transform.IsChildOf(_owner._target);
            }

            public bool Blocked(Vector3 from, Vector3 to)
            {
                Vector3 d = to - from;
                float distance = d.magnitude;
                return distance > 1e-3f && _owner.FirstHit(from, d / distance, distance, true, out _);
            }
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private void OnDrawGizmos()
        {
            if (_perception == null || !_perception.HasContact) return;
            float now = Application.isPlaying ? Time.time : 0f;
            Gizmos.color = _perception.Alertness == Alertness.Combat ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.8f, 0.2f);
            Vector3 p = _perception.AssumedPosition + Vector3.up * 0.05f;
            Gizmos.DrawWireSphere(p, Mathf.Max(0.2f, _perception.Uncertainty(now)));
            Gizmos.DrawLine(transform.position + Vector3.up * EyeHeight, p);
        }
    }
}
