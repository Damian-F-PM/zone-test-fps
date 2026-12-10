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

        [Header("Poza")]
        [Tooltip("Wysokość oczu stojącego (m); wzrok liczony z tej wysokości także w kucnięciu (wychyla się zza osłony).")]
        public float EyeHeight = 1.62f;
        public Vector3 PivotStand = new Vector3(0.14f, 1.42f, 0.12f);
        public Vector3 PivotCrouch = new Vector3(0.14f, 0.98f, 0.18f);
        [Tooltip("Kucnięcie: przesunięcie bioder i obrót ud i łydek (°, lokalnie).")]
        public Vector3 CrouchHipsOffset = new Vector3(0f, -0.45f, 0f);
        public Vector3 CrouchThighEuler = new Vector3(-90f, 0f, 0f);
        public Vector3 CrouchShinEuler = new Vector3(90f, 0f, 0f);
        [Tooltip("Pochylenie broni (°): low ready w dół, high ready w górę.")]
        public float LowReadyPitch = 40f;
        public float HighReadyPitch = -50f;
        public LayerMask Mask = ~0;
        public int MaxMarks = 24;

        private static int _spawned;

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
        private bool _crouched, _sawLast, _inCover;
        private int _coverIndex = -1, _bestCover = -1;
        private float _lastUnderFire = float.NegativeInfinity, _aimReadyAt, _nextShot, _reloadDoneAt = -1f;
        private int _burstLeft;
        private Vector3 _destination;
        private bool _hasDestination;
        private readonly MuzzleFlash _flash = new MuzzleFlash();
        private ImpactMarks _marks;
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        private string OverlayKey => $"Żołnierz: {(body != null ? body.DisplayName : name)}";
        public PerceptionModel Perception => _perception;
        public SoldierBrain Brain => _brain;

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
            _ammo = new EnemyAmmo(magazineCapacity, magazineCapacity, spare);
            if (agent != null) { agent.speed = profile.WalkSpeed; agent.updateRotation = true; }
        }

        private void OnEnable()
        {
            NoiseBus.Emitted += OnNoise;
            if (body != null) { body.Died += OnDied; body.Hurt += OnHurt; }
        }

        private void OnDisable()
        {
            NoiseBus.Emitted -= OnNoise;
            if (body != null) { body.Died -= OnDied; body.Hurt -= OnHurt; }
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
            if (!Alive || !FindPlayer()) return;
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

        private SightInput Sight()
        {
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
            _perception.Tick(Sight(), _probe, now, dt);
            bool sees = _perception.SeesPlayer && _perception.Alertness == Alertness.Combat;
            if (sees)
            {
                director.NoteSeen(now);
                if (!_sawLast) { director.Spotted(_id); _aimReadyAt = now + profile.Fire.AimDelay; }
            }
            else if (_sawLast) director.Release(_id);
            _sawLast = sees;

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
                UnderFire = now - _lastUnderFire < profile.Fire.UnderFireSeconds,
            };
            var previous = _brain.Current;
            var action = _brain.Decide(context, now);
            if (action != previous) Enter(previous, action, now);

            DebugOverlay.SetLine(OverlayKey,
                $"{AlertnessLogic.DisplayName(_perception.Alertness)} ({_perception.Awareness:0.00}), {SoldierBrain.DisplayName(action)}" +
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
                    face = _player.transform.position;
                    if (now >= _aimReadyAt) ShootTick(now);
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
            if (_burstLeft <= 0) _burstLeft = Random.Range(fire.BurstMin, Mathf.Max(fire.BurstMin, fire.BurstMax) + 1);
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
            var sight = Sight();
            Vector3 aim = _probe.Clear(origin, sight.PlayerCenter) ? sight.PlayerCenter : sight.PlayerHead;
            _flash.Fire(from, now);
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
            }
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
            if (weaponPivot == null) return;
            Vector3 local = _crouched ? PivotCrouch : PivotStand;
            weaponPivot.localPosition = Vector3.Lerp(weaponPivot.localPosition, local, Mathf.Clamp01(dt * 8f));
            Quaternion target;
            if (stance == ReadyStance.Forward && _player != null)
            {
                Vector3 to = Sight().PlayerCenter - weaponPivot.position;
                target = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : transform.rotation;
            }
            else target = transform.rotation * Quaternion.Euler(stance == ReadyStance.LowReady ? LowReadyPitch : HighReadyPitch, 0f, 0f);
            weaponPivot.rotation = Quaternion.RotateTowards(weaponPivot.rotation, target, 300f * dt);
        }

        // ---------- zdarzenia ----------

        private void OnNoise(NoiseEvent e)
        {
            if (!Alive || _player == null) return;
            bool shot = e.Source == WeaponShooter.ShotNoiseSource;
            float now = Time.time;
            if (!_perception.Hear(Eye, e.Position, e.Radius, now, shot ? 2.5f : 1f)) return;
            if (shot && Vector3.Distance(e.Position, transform.position) < profile.Fire.UnderFireRadius
                && _perception.Alertness == Alertness.Combat) _lastUnderFire = now;
        }

        private void OnHurt(EnemyBody enemy, BulletHit hit)
        {
            float now = Time.time;
            _lastUnderFire = now;
            // Trafiony wie mniej więcej, skąd strzelano (ukryte uproszczenie: pozycja gracza z promieniem).
            if (_player != null) _perception.Alert(_player.transform.position, profile.Perception.HeardUncertainty, now);
        }

        private void OnDied(EnemyBody enemy)
        {
            if (_id != 0) CombatDirector.Shared.Release(_id);
            if (agent != null) agent.enabled = false;
            foreach (var rb in body.Bodies) if (rb != null) rb.interpolation = RigidbodyInterpolation.Interpolate;
            DebugOverlay.SetLine(OverlayKey, "nie żyje");
            // Broń wypada z rąk.
            if (weaponPivot != null)
            {
                weaponPivot.SetParent(null, true);
                var box = weaponPivot.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0f, 0.3f);
                box.size = new Vector3(0.06f, 0.2f, 0.9f);
                var weaponBody = weaponPivot.gameObject.AddComponent<Rigidbody>();
                weaponBody.mass = 3.5f;
            }
            enabled = false;
        }

        // ---------- fizyka ----------

        /// <summary>Najbliższe trafienie promienia z pominięciem własnych colliderów (i gracza, gdy <paramref name="skipPlayer"/>).</summary>
        private bool FirstHit(Vector3 origin, Vector3 dir, float range, bool skipPlayer, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(origin, dir, _hits, range, Mask, QueryTriggerInteraction.Ignore);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var t = _hits[i].collider.transform;
                if (t.IsChildOf(transform) || (weaponPivot != null && t.IsChildOf(weaponPivot))) continue;
                if (skipPlayer && _player != null && t.IsChildOf(_player.transform)) continue;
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
                return _owner._player != null && hit.collider.transform.IsChildOf(_owner._player.transform);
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
