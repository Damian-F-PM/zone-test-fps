using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>
    /// Ciało przeciwnika (manekin, etap 1): spina model ran (<see cref="EnemyVitals"/>) ze sceną. Przyjmuje trafienia pociskiem
    /// (<see cref="IBulletReceiver"/>) przez segmenty ciała (<see cref="HitSegment"/>), czyta pancerz z ekwipunku (właściwość
    /// ochrony balistycznej w strefie) i rozstrzyga ranę w <see cref="HitResolver"/> (pancerz i energia: <see cref="Ballistics"/>). Śmierć: najpierw wyłącza Animator i rig IK,
    /// potem ragdoll (ciała segmentów przestają być kinematyczne). Przy przeszukaniu (<see cref="LayOut"/>, obrót: <see cref="SetSearchPose"/>) ciało leży na plecach albo w innej pozie
    /// w stałej pozie, kinematyczne, a plecak leży obok jako zwykły plecak. Etap 5: ranny na ziemi (<see cref="EnemyVitals.Downed"/>)
    /// pada jak ragdoll i zastyga tam, gdzie upadł (kinematyczny, dalej przyjmuje kule), poddany stoi z rękami w górze (<see cref="HandsUp"/>).
    /// </summary>
    public sealed class EnemyBody : MonoBehaviour, IBulletReceiver
    {
        private static readonly List<EnemyBody> AllBodies = new List<EnemyBody>();
        /// <summary>Wszyscy przeciwnicy w scenie (wyszukiwanie ciała do przeszukania).</summary>
        public static IReadOnlyList<EnemyBody> All => AllBodies;

        public string DisplayName = "Przeciwnik";
        [SerializeField] private Animator animator;
        [SerializeField] private Equipment equipment;
        [SerializeField] private WoundCatalog wounds;
        [Tooltip("Właściwość ochrony balistycznej (J) w strefach elementów zakładanych (płyta, wkład miękki, hełm).")]
        [SerializeField] private PropertyDefinition ballisticProtection;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftUpperArm;
        [SerializeField] private Transform rightUpperArm;
        [SerializeField] private Rigidbody[] bodies = new Rigidbody[0];
        [SerializeField] private EnemyVitals vitals = new EnemyVitals();

        [Tooltip("Pchnięcie trafionego segmentu przy śmierci (N·s).")]
        public float DeathImpulse = 12f;
        [Tooltip("Pchnięcie martwego ciała kolejnym trafieniem (N·s).")]
        public float CorpseImpulse = 4f;
        [Tooltip("Ułożone ciało: ręce od tułowia (°).")]
        public float LaidArmAngle = 45f;
        [Tooltip("Ułożone ciało: wysokość stawu bioder nad ziemią (m).")]
        public float LaidHipsHeight = 0.12f;
        [Tooltip("Plecak obok ułożonego ciała: odległość w bok od bioder (m).")]
        public float BackpackOffset = 0.95f;
        [Tooltip("Plecak obok ułożonego ciała: przesunięcie w stronę nóg (m), żeby nie zajmował miejsca, gdzie gracz klęka przy boku.")]
        public float BackpackBackOffset = 0.7f;
        [Tooltip("Ciało do przeszukania na boku: wysokość stawu bioder nad ziemią (m).")]
        public float SideHipsHeight = 0.2f;
        [Tooltip("Ranny na ziemi: najdłuższy czas upadku ragdolla, po którym ciało zastyga (s).")]
        public float DownedSettleTime = 2.5f;
        [Tooltip("Poddanie: ramiona w górę o tyle stopni ponad poziom (oś Z kości ramienia, do sprawdzenia w Unity).")]
        public float HandsUpAngle = 60f;

        private Transform[] _bones;
        private Vector3[] _restPositions;
        private Quaternion[] _restRotations;
        private float _groundY;
        private bool _settling;
        private float _settleTimer;
        private Vector3 _laidAt, _laidAlong = Vector3.forward;

        public EnemyVitals Vitals => vitals;
        public Equipment Equipment => equipment;
        public bool Dead => vitals.Dead;
        /// <summary>Ranny na ziemi (żyje, nie walczy).</summary>
        public bool Downed => vitals.Downed;
        /// <summary>Ciało leży w pozie rannego (po <see cref="LieDown"/>).</summary>
        public bool Lying { get; private set; }
        /// <summary>Ciało ułożone do przeszukania (po mrugnięciu).</summary>
        public bool LaidOut { get; private set; }
        /// <summary>Do przeszukania: martwy albo ranny na ziemi (nie walczy, wykrwawia się).</summary>
        public bool Searchable => Dead || (Downed && Lying);
        /// <summary>Poza ułożonego ciała (obrót przy przeszukaniu, <see cref="SetSearchPose"/>).</summary>
        public CorpsePose SearchPose { get; private set; }
        /// <summary>Ułożone ciało: kierunek od bioder do głowy (poziomy, jednostkowy).</summary>
        public Vector3 LaidAlong => _laidAlong;
        /// <summary>Ułożone ciało: miejsce bioder na ziemi.</summary>
        public Vector3 LaidAt => _laidAt;
        public Transform Hips => hips;
        public Transform Head => head;
        /// <summary>Ciała ragdolla (kinematyczne za życia).</summary>
        public IReadOnlyList<Rigidbody> Bodies => bodies;
        public event System.Action<EnemyBody> Died;
        /// <summary>Padł ranny (przed ułożeniem w pozie leżącej: komponent żołnierza wyłącza najpierw agenta).</summary>
        public event System.Action<EnemyBody> WentDown;
        /// <summary>Żywy przeciwnik dostał kulą (po rozstrzygnięciu rany, przed ewentualną śmiercią).</summary>
        public event System.Action<EnemyBody, BulletHit> Hurt;

        public void Configure(Animator humanoid, Equipment gear, WoundCatalog woundCatalog, PropertyDefinition protection,
            Transform hipsBone, Transform headBone, Transform leftArm, Transform rightArm, Rigidbody[] ragdoll)
        {
            animator = humanoid; equipment = gear; wounds = woundCatalog; ballisticProtection = protection;
            hips = hipsBone; head = headBone; leftUpperArm = leftArm; rightUpperArm = rightArm; bodies = ragdoll ?? new Rigidbody[0];
        }

        private void Awake()
        {
            _groundY = transform.position.y;
            if (hips == null) return;
            _bones = hips.GetComponentsInChildren<Transform>(true);
            _restPositions = new Vector3[_bones.Length];
            _restRotations = new Quaternion[_bones.Length];
            for (int i = 0; i < _bones.Length; i++) { _restPositions[i] = _bones[i].localPosition; _restRotations[i] = _bones[i].localRotation; }
        }

        private void OnEnable() { if (!AllBodies.Contains(this)) AllBodies.Add(this); }
        private void OnDisable() => AllBodies.Remove(this);
        private void OnDestroy() => DebugOverlay.RemoveLine(OverlayKey);

        private string OverlayKey => $"Przeciwnik: {DisplayName}";

        private void Update()
        {
            if (Dead) return;
            TickSettle();
            vitals.Tick(Time.deltaTime);
            if (Dead) Die(null, Vector3.zero, Vector3.zero);
            else CheckDowned();
        }

        private void CheckDowned()
        {
            if (!vitals.Downed || Lying) return;
            DebugOverlay.SetLine(OverlayKey, vitals.Describe());
            WentDown?.Invoke(this);
            LieDown();
        }

        /// <summary>Ochrona balistyczna strefy (J) z założonych elementów; 0 bez pancerza.</summary>
        public float Protection(BodyZone zone)
        {
            return new WornArmorQuery(equipment != null ? equipment.Worn : null, ballisticProtection).Protection(zone);
        }

        public void ReceiveBullet(in BulletHit hit)
        {
            if (LaidOut) return;
            if (Dead)
            {
                if (hit.Body != null && !hit.Body.isKinematic) hit.Body.AddForceAtPosition(hit.Direction * CorpseImpulse, hit.Point, ForceMode.Impulse);
                return;
            }
            var segment = hit.Collider != null ? hit.Collider.GetComponent<HitSegment>() : null;
            if (segment == null) return;

            float energy = Ballistics.MuzzleEnergy(hit.Caliber);
            var zone = Ballistics.ArmorZone(segment.Zone, Ballistics.FromBehind(hit.Direction, segment.transform.forward));
            float protection = Protection(zone);
            var critical = segment.CriticalAlong(hit.Point, hit.Direction);
            var outcome = HitResolver.Resolve(segment.Part, critical, energy, protection);
            vitals.Apply(outcome, wounds);
            DebugOverlay.SetLine(OverlayKey, $"{outcome.Describe()} | {vitals.Describe()}");
            Hurt?.Invoke(this, hit);
            if (Dead) Die(hit.Body, hit.Point, hit.Direction);
            else CheckDowned();
        }

        /// <summary>
        /// Ranny na ziemi: pada jak ragdoll (Animator i rig IK wyłączone, ciała segmentów z fizyką), a po upadku
        /// (<see cref="DownedSettleTime"/> albo gdy ciała zasną) zastyga kinematycznie tam, gdzie leży: dalej przyjmuje kule,
        /// a ratownik przesuwa go całego (<see cref="DragTo"/>). Stała poza na plecach jest tylko dla przeszukania (<see cref="LayOut"/>).
        /// </summary>
        public void LieDown()
        {
            if (Lying || hips == null) return;
            Lying = true;
            if (animator != null) animator.enabled = false;
            foreach (var rig in GetComponentsInChildren<UnityEngine.Animations.Rigging.RigBuilder>(true)) rig.enabled = false;
            foreach (var b in bodies)
            {
                if (b == null) continue;
                b.isKinematic = false;
                b.detectCollisions = true;
                b.interpolation = RigidbodyInterpolation.Interpolate;
            }
            _settling = true;
            _settleTimer = 0f;
        }

        /// <summary>Ranny upadł: ciała segmentów stają się kinematyczne w pozie, w której leżą.</summary>
        private void TickSettle()
        {
            if (!_settling) return;
            _settleTimer += Time.deltaTime;
            bool asleep = _settleTimer > 0.3f;
            if (asleep)
                foreach (var b in bodies)
                    if (b != null && !b.isKinematic && !b.IsSleeping()) { asleep = false; break; }
            if (asleep || _settleTimer >= DownedSettleTime) Freeze();
        }

        private void Freeze()
        {
            _settling = false;
            foreach (var b in bodies)
            {
                if (b == null) continue;
                if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None; // interpolacja cofałaby ciało przesuwane przez ratownika
            }
        }

        /// <summary>
        /// Ciągnięty ranny: biodra w punkcie <paramref name="hipsAt"/> (wysokość bez zmian), głową w stronę <paramref name="headToward"/>.
        /// Ciało zachowuje pozę, w której upadło: obrót tylko wokół pionu przez biodra.
        /// </summary>
        public void DragTo(Vector3 hipsAt, Vector3 headToward)
        {
            if (!Lying || Dead || LaidOut || hips == null) return;
            if (_settling) Freeze();
            Vector3 want = headToward - hipsAt;
            want.y = 0f;
            Vector3 now = head != null ? head.position - hips.position : Vector3.zero;
            now.y = 0f;
            if (want.sqrMagnitude > 1e-4f && now.sqrMagnitude > 1e-4f)
                transform.RotateAround(hips.position, Vector3.up, Vector3.SignedAngle(now, want, Vector3.up));
            transform.position += new Vector3(hipsAt.x - hips.position.x, 0f, hipsAt.z - hips.position.z);
        }

        /// <summary>Poddanie: ramiona w górę (stała poza; Animator wyłączony, żeby jej nie nadpisał).</summary>
        public void HandsUp()
        {
            if (animator != null) animator.enabled = false;
            if (leftUpperArm != null) leftUpperArm.localRotation = Quaternion.Euler(0f, 0f, -HandsUpAngle);
            if (rightUpperArm != null) rightUpperArm.localRotation = Quaternion.Euler(0f, 0f, HandsUpAngle);
        }

        /// <summary>
        /// Zabity poza bańką (etap 6): ciało stawiane przy wejściu w bańkę od razu jako martwe (ragdoll pada w miejscu), z całym
        /// ekwipunkiem do przeszukania.
        /// </summary>
        public void KillOffline(string cause)
        {
            if (Dead) return;
            vitals.Kill(cause);
            Die(null, Vector3.zero, Vector3.zero);
        }

        /// <summary>
        /// Rany z żetonu poza bańką (uproszczenie): ciężkość powyżej 0,1 to postrzał w kończynę, od 0,6 dodatkowo draśnięcie.
        /// <paramref name="seed"/> wybiera kończynę.
        /// </summary>
        public void InflictOfflineWounds(float severity, int seed)
        {
            if (Dead || severity <= 0.1f) return;
            var limbs = new[] { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };
            int k = ((seed % limbs.Length) + limbs.Length) % limbs.Length;
            vitals.Apply(new HitOutcome(Ballistics.Gunshot, limbs[k], false, false, CriticalKind.None), wounds);
            if (severity >= 0.6f) vitals.Apply(new HitOutcome(Ballistics.Scratch, limbs[(k + 1) % limbs.Length], false, false, CriticalKind.None), wounds);
            DebugOverlay.SetLine(OverlayKey, $"rany sprzed wejścia w bańkę | {vitals.Describe()}");
        }

        /// <summary>Śmierć: Animator i rig IK wyłączone przed fizyką, potem ragdoll z pchnięciem trafionego segmentu.</summary>
        private void Die(Rigidbody hitBody, Vector3 point, Vector3 direction)
        {
            if (LaidOut)
            {
                // Ranny ułożony do przeszukania umiera w tej pozie: ciało zostaje kinematyczne, bez ragdolla.
                _settling = false;
                DebugOverlay.SetLine(OverlayKey, vitals.Describe());
                Died?.Invoke(this);
                return;
            }
            _settling = false;
            if (animator != null) animator.enabled = false;
            foreach (var rig in GetComponentsInChildren<UnityEngine.Animations.Rigging.RigBuilder>(true)) rig.enabled = false;
            foreach (var b in bodies)
            {
                if (b == null) continue;
                b.isKinematic = false;
                b.detectCollisions = true;
            }
            if (hitBody != null && direction != Vector3.zero) hitBody.AddForceAtPosition(direction * DeathImpulse, point, ForceMode.Impulse);
            DebugOverlay.SetLine(OverlayKey, vitals.Describe());
            Debug.Log($"[Strefa] {DisplayName}: {vitals.Describe()}", this);
            Died?.Invoke(this);
        }

        /// <summary>
        /// Ciało do przeszukania (pod mrugnięciem): ragdoll zatrzymany (kinematyczny), poza 0 z przeszukania (<see cref="CorpsePose.Back"/>:
        /// na plecach, ręce odchylone od tułowia), w miejscu, gdzie upadły biodra, głową tam, gdzie leżała. Plecak odpięty i położony
        /// obok jako plecak w świecie. Zwraca plecak w świecie albo null.
        /// </summary>
        public WorldItem LayOut()
        {
            if (!Searchable || LaidOut || hips == null || _bones == null) return null;
            LaidOut = true;
            Vector3 fallen = hips.position;
            Vector3 along = head != null ? head.position - hips.position : transform.up;
            along.y = 0f;
            if (along.sqrMagnitude < 1e-4f) along = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.forward;
            along.Normalize();
            _laidAt = new Vector3(fallen.x, _groundY, fallen.z);
            _laidAlong = along;

            foreach (var b in bodies)
            {
                if (b == null) continue;
                if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None; // interpolacja nie cofnie przestawionych kości
            }
            ApplyPose(CorpsePose.Back);
            return DetachBackpack(fallen, along);
        }

        /// <summary>
        /// Obrót ułożonego ciała do innej pozy przeszukania (pod mrugnięciem): kości z pozy spoczynkowej, ręce od tułowia, biodra
        /// w tym samym miejscu, głowa w tę samą stronę. False, gdy ciało nie jest ułożone.
        /// </summary>
        public bool SetSearchPose(CorpsePose pose)
        {
            if (!Dead || !LaidOut || hips == null || _bones == null) return false;
            ApplyPose(pose);
            return true;
        }

        private void ApplyPose(CorpsePose pose)
        {
            SearchPose = pose;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i] != null) _bones[i].SetLocalPositionAndRotation(_restPositions[i], _restRotations[i]);
            if (leftUpperArm != null) leftUpperArm.localRotation = Quaternion.Euler(0f, 0f, LaidArmAngle);
            if (rightUpperArm != null) rightUpperArm.localRotation = Quaternion.Euler(0f, 0f, -LaidArmAngle);

            // Głowa (+Y postaci) wzdłuż ziemi tam, gdzie upadła; przód (+Z) do nieba (plecy), do ziemi (brzuch) albo w bok:
            // na lewym boku prawa strona (+X) patrzy w niebo, więc przód w prawo od osi (patrząc z góry), na prawym odwrotnie.
            Vector3 side = Vector3.Cross(Vector3.up, _laidAlong);
            Vector3 front = pose switch
            {
                CorpsePose.Belly => Vector3.down,
                CorpsePose.LeftSide => side,
                CorpsePose.RightSide => -side,
                _ => Vector3.up,
            };
            transform.rotation = Quaternion.LookRotation(front, _laidAlong);
            float height = pose == CorpsePose.LeftSide || pose == CorpsePose.RightSide ? SideHipsHeight : LaidHipsHeight;
            var target = new Vector3(_laidAt.x, _groundY + height, _laidAt.z);
            transform.position += target - hips.position;
            Physics.SyncTransforms();
        }

        private WorldItem DetachBackpack(Vector3 at, Vector3 along)
        {
            if (equipment == null) return null;
            var pack = CorpseSearch.Backpack(equipment.Worn);
            if (pack == null || !equipment.TakeOff(pack)) return null;
            var side = Vector3.Cross(Vector3.up, along).normalized;
            var position = new Vector3(at.x, _groundY + 0.3f, at.z) + side * BackpackOffset - along * BackpackBackOffset;
            return WorldItem.Spawn(pack, position, Quaternion.LookRotation(-side, Vector3.up), equipment.GreyboxMaterial);
        }
    }
}
