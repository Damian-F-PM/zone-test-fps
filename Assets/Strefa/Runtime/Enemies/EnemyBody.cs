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
    /// potem ragdoll (ciała segmentów przestają być kinematyczne). Po przeszukaniu (<see cref="LayOut"/>) ciało leży na plecach
    /// w stałej pozie, kinematyczne, a plecak leży obok jako zwykły plecak. Etap 5: ranny na ziemi (<see cref="EnemyVitals.Downed"/>)
    /// leży na plecach w stałej pozie (kinematyczny, dalej przyjmuje kule), poddany stoi z rękami w górze (<see cref="HandsUp"/>).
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
        [Tooltip("Poddanie: ramiona w górę o tyle stopni ponad poziom (oś Z kości ramienia, do sprawdzenia w Unity).")]
        public float HandsUpAngle = 60f;

        private Transform[] _bones;
        private Vector3[] _restPositions;
        private Quaternion[] _restRotations;
        private float _groundY;

        public EnemyVitals Vitals => vitals;
        public Equipment Equipment => equipment;
        public bool Dead => vitals.Dead;
        /// <summary>Ranny na ziemi (żyje, nie walczy).</summary>
        public bool Downed => vitals.Downed;
        /// <summary>Ciało leży w pozie rannego (po <see cref="LieDown"/>).</summary>
        public bool Lying { get; private set; }
        /// <summary>Ciało ułożone do przeszukania (po mrugnięciu).</summary>
        public bool LaidOut { get; private set; }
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
        /// Ranny na ziemi: kości z pozy spoczynkowej, ręce od tułowia, ciało na plecach w miejscu, gdzie stał (głową w tył),
        /// kinematyczne. Ratownik przesuwa je potem całe (<see cref="DragTo"/>).
        /// </summary>
        public void LieDown()
        {
            if (Lying || hips == null || _bones == null) return;
            Lying = true;
            if (animator != null) animator.enabled = false;
            foreach (var rig in GetComponentsInChildren<UnityEngine.Animations.Rigging.RigBuilder>(true)) rig.enabled = false;
            Vector3 at = hips.position;
            Vector3 along = -transform.forward;
            along.y = 0f;
            if (along.sqrMagnitude < 1e-4f) along = Vector3.back;
            along.Normalize();
            foreach (var b in bodies)
            {
                if (b == null) continue;
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None;
            }
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i] != null) _bones[i].SetLocalPositionAndRotation(_restPositions[i], _restRotations[i]);
            if (leftUpperArm != null) leftUpperArm.localRotation = Quaternion.Euler(0f, 0f, LaidArmAngle);
            if (rightUpperArm != null) rightUpperArm.localRotation = Quaternion.Euler(0f, 0f, -LaidArmAngle);
            transform.rotation = Quaternion.LookRotation(Vector3.up, along);
            var target = new Vector3(at.x, _groundY + LaidHipsHeight, at.z);
            transform.position += target - hips.position;
            Physics.SyncTransforms();
        }

        /// <summary>Ciągnięty ranny: biodra w punkcie <paramref name="hipsAt"/> (na ziemi), głową w stronę <paramref name="headToward"/>.</summary>
        public void DragTo(Vector3 hipsAt, Vector3 headToward)
        {
            if (!Lying || Dead || hips == null) return;
            Vector3 along = headToward - hipsAt;
            along.y = 0f;
            if (along.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(Vector3.up, along.normalized);
            var target = new Vector3(hipsAt.x, _groundY + LaidHipsHeight, hipsAt.z);
            transform.position += target - hips.position;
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
        /// Ciało do przeszukania (pod mrugnięciem): ragdoll zatrzymany (kinematyczny), stała poza na plecach z rękami odchylonymi
        /// od tułowia, w miejscu, gdzie upadły biodra, głową tam, gdzie leżała. Plecak odpięty i położony obok jako plecak w świecie.
        /// Zwraca plecak w świecie albo null.
        /// </summary>
        public WorldItem LayOut()
        {
            if (!Dead || LaidOut || hips == null || _bones == null) return null;
            LaidOut = true;
            Vector3 fallen = hips.position;
            Vector3 along = head != null ? head.position - hips.position : transform.up;
            along.y = 0f;
            if (along.sqrMagnitude < 1e-4f) along = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.forward;
            along.Normalize();

            foreach (var b in bodies)
            {
                if (b == null) continue;
                if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None; // interpolacja nie cofnie przestawionych kości
            }
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i] != null) _bones[i].SetLocalPositionAndRotation(_restPositions[i], _restRotations[i]);
            if (leftUpperArm != null) leftUpperArm.localRotation = Quaternion.Euler(0f, 0f, LaidArmAngle);
            if (rightUpperArm != null) rightUpperArm.localRotation = Quaternion.Euler(0f, 0f, -LaidArmAngle);

            // Na plecach: przód postaci (+Z) do nieba, głowa (+Y) wzdłuż ziemi tam, gdzie upadła.
            transform.rotation = Quaternion.LookRotation(Vector3.up, along);
            var target = new Vector3(fallen.x, _groundY + LaidHipsHeight, fallen.z);
            transform.position += target - hips.position;
            Physics.SyncTransforms();
            return DetachBackpack(fallen, along);
        }

        private WorldItem DetachBackpack(Vector3 at, Vector3 along)
        {
            if (equipment == null) return null;
            var pack = CorpseSearch.Backpack(equipment.Worn);
            if (pack == null || !equipment.TakeOff(pack)) return null;
            var side = Vector3.Cross(Vector3.up, along).normalized;
            var position = new Vector3(at.x, _groundY + 0.3f, at.z) + side * BackpackOffset;
            return WorldItem.Spawn(pack, position, Quaternion.LookRotation(-side, Vector3.up), equipment.GreyboxMaterial);
        }
    }
}
