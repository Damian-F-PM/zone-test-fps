using Strefa.Debugging;
using Strefa.Player;
using Strefa.Player.Hands;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Stan broni: pozycja ready (kółko myszy), płynne przejścia, sway, oraz wagi zaczepienia:
    /// kolba w dołku ↔ broń w prawej dłoni, i lewa dłoń na łożu ↔ wolna.
    /// Samo ustawienie broni i rąk robi FirstPersonBodySolver.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class WeaponHandler : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private LookController look;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform holder;
        [SerializeField] private WeaponRig weapon;
        [SerializeField] private ReadyStance stance = ReadyStance.Forward;

        [SerializeField] private WeaponAmmo ammo = new WeaponAmmo();

        [Header("Tryb postaw: walka / patrol")]
        [SerializeField] private CombatModeSettings combatMode = new CombatModeSettings();
        private readonly CombatModeModel _combat = new CombatModeModel();
        private readonly object _patrolSling = new object();
        private float _adsBoost = 1f;

        [Header("Kolizja lufy")]
        [SerializeField] private WeaponCollisionSettings collision = new WeaponCollisionSettings();
        [SerializeField] private Transform shoulderPocket;
        [SerializeField] private LayerMask collisionMask = ~0;

        /// <summary>Kto ma ręce: żądania systemów rozstrzygnięte w cele zaczepienia (pas, prawa dłoń, kolba, lewa dłoń) i postawę.</summary>
        private readonly HandsModel _hands = new HandsModel();

        private WeaponPoseSmoother _smoother;
        private Vector2 _sway, _swayVelocity;
        private bool _initialized;
        private float _retract;
        private ReadyStance? _forced;
        private float _penetration;
        private readonly WeaponRecoil _recoil = new WeaponRecoil();

        /// <summary>Pozycja wybrana przez gracza (kółko myszy).</summary>
        public ReadyStance Stance => stance;
        /// <summary>Pozycja faktyczna: wymuszona przez przeszkodę albo wybrana przez gracza.</summary>
        public ReadyStance EffectiveStance => ReadyStanceLogic.Effective(stance, _forced, StanceOverride, motor != null && motor.TacticalSprint,
            AimRequested && RightHandWeight > 0.95f && SlingWeight < 0.05f && _hands.Targets.RightHand > 0.95f && _hands.Targets.Sling < 0.05f);
        /// <summary>Pozycja narzucona przez inny system (np. low ready przy patrzeniu na kieszenie); przeszkoda ma pierwszeństwo.</summary>
        public ReadyStance? StanceOverride { get => _hands.StanceOverride; set => _hands.SetDirectStance(value); }
        /// <summary>Tryb postaw (walka / patrol) i noszenie broni z niego.</summary>
        public CombatModeModel Combat => _combat;
        public CombatModeSettings CombatSettings => combatMode;
        public WeaponCarry Carry { get; private set; } = WeaponCarry.Forward;
        /// <summary>Broń przy biodrze (patrol): strzał z biodra, bez obciążenia rąk jak przy broni w górze.</summary>
        public bool HipCarry => Carry == WeaponCarry.Hip;
        /// <summary>Model rąk: żądania (pas, obie ręce, jedna ręka, postawa) zamiast bezpośrednich celów.</summary>
        public HandsModel Hands => _hands;
        public ReadyStance? ForcedStance => _forced;
        /// <summary>0 = biodro, 1 = pełne celowanie przez przyrządy.</summary>
        public float AdsWeight { get; private set; }
        public bool AimRequested { get; private set; }
        /// <summary>Celowanie bez PPM (narzędzia: zrzuty i kalibracja chwytów).</summary>
        public bool ForceAim { get; set; }
        public WeaponRecoil Recoil => _recoil;
        public WeaponAmmo Ammo => ammo;
        /// <summary>Cel lewej dłoni, gdy nie trzyma łoża (przeładowanie). Null = dłoń opuszczona przy boku.</summary>
        public ILeftHandGoal LeftHandGoal { get; set; }
        public float Retract => _retract;
        public bool CanFire => ReadyStanceLogic.CanFire(EffectiveStance) && _retract < 0.01f && ShoulderWeight > 0.95f && LeftHandWeight > 0.95f
                               && RightHandWeight > 0.95f && SlingWeight < 0.05f;
        /// <summary>Cel prawej dłoni, gdy puściła chwyt (np. sięga do prawej kieszeni). Null = dłoń przy boku.</summary>
        public IRightHandGoal RightHandGoal { get; set; }
        /// <summary>1 = prawa dłoń na chwycie; 0 = puściła (broń trzyma sama lewa na łożu, lufą w dół).</summary>
        public float RightHandWeight { get; private set; } = 1f;
        /// <summary>1 = broń przewieszona na prawe ramię (umowny pas dwupunktowy; obie ręce wolne, np. plecak w rękach).</summary>
        public float SlingWeight { get; private set; }

        /// <summary>Prawa dłoń na chwyt (1) albo wolna (0). Cel bezpośredni; nowe systemy składają żądania w <see cref="Hands"/>.</summary>
        public void SetRightHandTarget(float value) => _hands.SetDirectRightHand(value);
        /// <summary>Broń na pas (1) albo w ręce (0). Cel bezpośredni; nowe systemy składają żądania w <see cref="Hands"/>.</summary>
        public void SetSlingTarget(float value) => _hands.SetDirectSling(value);
        public WeaponRig Weapon => weapon;
        public Transform Holder => holder;

        /// <summary>Bieżąca poza z kolbą w dołku (układ celowania), z swayem.</summary>
        public Vector3 ShoulderPosition => _smoother.Position + Vector3.back * _retract + _vitalsPosition + TiredStockOffset;
        public Quaternion ShoulderRotation => _smoother.Rotation * SwayRotation;
        /// <summary>Sway zmniejszony w celowaniu.</summary>
        public Quaternion SwayRotation
        {
            get
            {
                float scale = weapon != null && weapon.Definition != null ? Mathf.Lerp(1f, weapon.Definition.AdsSwayScale, AdsWeight) : 1f;
                return Quaternion.Euler(-_sway.y * scale, _sway.x * scale, 0f) * _vitalsRotation;
            }
        }

        private Quaternion _vitalsRotation = Quaternion.identity;
        private Vector3 _vitalsPosition;
        private float _adsSpeedScale = 1f, _recoilRecoveryScale = 1f;
        private float _gripFatigueTarget;

        /// <summary>0 = chwyt wypoczęty (dłoń daleko na łożu, pochylenie), 1 = zmęczony (dłoń przy gnieździe, wyprostowany); wygładzone.</summary>
        public float GripFatigue { get; private set; }
        /// <summary>0..1: broń w górze przed sobą (nie low/high ready, nie na pasie, kolba w dołku, obie dłonie); wygładzone.</summary>
        public float RaisedWeight { get; private set; }
        /// <summary>Pochylenie tułowia do przodu przy strzelaniu (stopnie); stosuje je solver ciała.</summary>
        public float ShootingLean => weapon != null && weapon.Definition != null ? weapon.Definition.RestedLean * (1f - GripFatigue) * RaisedWeight : 0f;
        private Vector3 TiredStockOffset => weapon != null && weapon.Definition != null ? weapon.Definition.TiredStockOffset * GripFatigue : Vector3.zero;

        /// <summary>Chwyt od zmęczenia (ustawia <see cref="WeaponSway"/> z kanału statusów).</summary>
        public void SetGripFatigue(float value) => _gripFatigueTarget = Mathf.Clamp01(value);

        /// <summary>Mnożnik z chwytu: płynnie między wartością wypoczętą a zmęczoną.</summary>
        public float GripScale(float rested, float tired) => Mathf.Lerp(rested, tired, GripFatigue);
        /// <summary>W ADS: przesunięcie broni względem idealnego ustawienia przyrządów przed okiem (zła pozycja strzelecka).</summary>
        public Vector3 AdsEyeOffset { get; private set; }

        /// <summary>
        /// Odchyłka od statusów gracza (ustawia <see cref="WeaponSway"/>): obrót już przeskalowany w ADS, przesunięcie kolby
        /// w dołku, przesunięcie przyrządów w ADS i mnożniki szybkości ADS oraz powrotu po odrzucie.
        /// </summary>
        public void SetVitalsSway(Quaternion rotation, Vector3 shoulderOffset, Vector3 adsEyeOffset, float adsSpeedScale, float recoilRecoveryScale)
        {
            _vitalsRotation = rotation;
            _vitalsPosition = shoulderOffset;
            AdsEyeOffset = adsEyeOffset;
            _adsSpeedScale = Mathf.Max(0.05f, adsSpeedScale);
            _recoilRecoveryScale = Mathf.Max(0.05f, recoilRecoveryScale);
        }
        public float ShoulderWeight { get; private set; } = 1f;
        public float LeftHandWeight { get; private set; } = 1f;

        /// <summary>Ustawia cele wag kolby i lewej dłoni (np. sekwencja przeładowania). Cel bezpośredni, jak <see cref="SetRightHandTarget"/>.</summary>
        public void SetAnchorTargets(float shoulder, float leftHand) => _hands.SetDirectAnchors(shoulder, leftHand);

        public void Configure(PlayerInputReader reader, LookController lookController, PlayerMotor playerMotor, Transform weaponHolder, WeaponRig rig, Transform pocket)
        {
            input = reader; look = lookController; motor = playerMotor; holder = weaponHolder; weapon = rig; shoulderPocket = pocket;
        }

        /// <summary>Impuls odrzutu po strzale (wywołuje WeaponShooter).</summary>
        public void AddRecoil() => AddRecoil(ShotMomentum);

        internal void AddRecoil(float momentum)
        {
            if (weapon == null || weapon.Definition == null) return;
            var def = weapon.Definition;
            _recoil.Fire(def.Forcing, momentum, Random.Range(-1f, 1f));
            LastShotTime = Time.time;
        }

        /// <summary>Pęd odrzutu strzału (N·s): amunicja z kalibru broni (albo z definicji), razy mnożnik części (hamulec, tłumik, kolba).</summary>
        public float ShotMomentum
        {
            get
            {
                if (weapon == null || weapon.Definition == null) return 0f;
                var f = weapon.Definition.Forcing;
                if (!AmmoRecoilTable.TryMomentum(weapon.Caliber, f.GasVelocityFactor, out float p))
                    p = RecoilForcing.Momentum(f.BulletMass, f.MuzzleVelocity, f.PowderMass, f.GasVelocityFactor);
                return p * weapon.RecoilScale;
            }
        }

        public float LastShotTime { get; private set; } = -10f;

        /// <summary>Parametry obiektu odrzutu z broni, chwytu i zmęczenia (co klatkę).</summary>
        private void UpdateRecoilPlant(WeaponDefinition def)
        {
            var p = _recoil.Plant;
            p.Mass = Mathf.Max(0.3f, weapon.Mass);
            p.Inertia = p.Mass * def.GyrationRadius * def.GyrationRadius;
            p.BoreHeight = def.BoreHeight;
            p.YawTorqueRatio = def.YawTorqueRatio;
            p.LinearPid = def.LinearPid; p.PitchPid = def.PitchPid; p.YawPid = def.YawPid;
            p.Gain = GripScale(def.RestedGripGain, def.TiredGripGain) * _recoilRecoveryScale;
        }

        private void Update()
        {
            if (weapon == null || weapon.Definition == null) { if (look != null) look.FreeAimActive = 0f; return; }
            var def = weapon.Definition;
            float dt = Time.deltaTime;

            if (input != null && input.StanceSteps != 0) stance = ReadyStanceLogic.Apply(stance, input.StanceSteps);
            // PPM z low/high ready od razu wyprowadza broń przed siebie (celowanie ma pierwszeństwo nad przejściami postaw).
            if (input != null && input.AimPressedThisFrame) stance = ReadyStance.Forward;
            AimRequested = ForceAim || (input != null && input.Aim);
            UpdateCombatMode();

            UpdateCollision(def, dt);

            var target = def.PoseFor(Carry);
            if (!_initialized) { _smoother.Snap(target); _initialized = true; }
            _smoother.Step(target, dt, def.PositionSmoothTime, def.RotationSharpness);

            float sensitivity = look != null ? look.Settings.Sensitivity * look.SensitivityScale : 0.1f;
            Vector2 lookDeg = input != null && !input.Freelook ? input.LookDelta * sensitivity : Vector2.zero;
            // Swobodne celowanie ma własną bezwładność broni względem kamery, więc kołysanie od myszy wtedy odpada.
            bool freeAim = look != null && look.FreeAimEnabled;
            Vector2 swayTarget = freeAim && !HipCarry ? Vector2.zero : Vector2.ClampMagnitude(-lookDeg * def.SwayPerDegree, def.MaxSwayDegrees);
            if (HipCarry) swayTarget *= combatMode.HipSwayScale; // przy biodrze lufa mocno się kołysze
            _sway = Vector2.SmoothDamp(_sway, swayTarget, ref _swayVelocity, def.SwaySmoothTime, Mathf.Infinity, dt);

            var anchors = _hands.Targets;
            ShoulderWeight = Mathf.MoveTowards(ShoulderWeight, anchors.Shoulder, def.AnchorBlendSpeed * dt);
            LeftHandWeight = Mathf.MoveTowards(LeftHandWeight, anchors.LeftHand, def.AnchorBlendSpeed * dt);
            RightHandWeight = Mathf.MoveTowards(RightHandWeight, anchors.RightHand, def.AnchorBlendSpeed * dt);
            SlingWeight = Mathf.MoveTowards(SlingWeight, anchors.Sling, def.AnchorBlendSpeed * 0.6f * dt);
            // Dłoń przesuwa się po łożu w ok. 0,6 s; pochylenie idzie za bronią w górze.
            GripFatigue = Mathf.MoveTowards(GripFatigue, _gripFatigueTarget, dt / 0.6f);
            bool raised = EffectiveStance == ReadyStance.Forward && !HipCarry && SlingWeight < 0.05f && RightHandWeight > 0.95f && LeftHandWeight > 0.95f;
            RaisedWeight = Mathf.MoveTowards(RaisedWeight, raised ? ShoulderWeight : 0f, 3f * dt);

            bool sprinting = input != null && input.Sprint && motor != null && motor.IsMoving;
            bool aiming = AimRequested && RightHandWeight > 0.95f && SlingWeight < 0.05f
                          && AdsMath.CanAim(EffectiveStance, _forced.HasValue, _retract, anchors.Shoulder, LeftHandWeight, sprinting);
            AdsWeight = Mathf.MoveTowards(AdsWeight, aiming ? 1f : 0f, def.AdsSpeed * weapon.AdsSpeedScale * _adsSpeedScale
                * GripScale(def.RestedAdsSpeedScale, def.TiredAdsSpeedScale) * (aiming ? _adsBoost : 1f) * dt);
            if (!AimRequested || AdsWeight >= 1f) _adsBoost = 1f;
            if (look != null)
            {
                look.FreeAimAds = AdsWeight;
                look.FreeAimActive = RaisedWeight;
                look.FreeAimMass = weapon.Mass;
            }
            UpdateRecoilPlant(def);
            _recoil.Step(dt);

            DebugOverlay.SetLine("Tryb postaw", _combat.Mode == CombatMode.Patrol
                ? $"patrol, {CombatModeModel.DisplayName(Carry)}"
                : $"walka, {CombatModeModel.DisplayName(Carry)} (patrol za {_combat.TimeToPatrol(Time.time, combatMode):0} s)");
            DebugOverlay.SetLine("Broń", $"{def.DisplayName}, ogień {Weapon.Selector.CurrentName} (X), {ReadyStanceLogic.DisplayName(EffectiveStance)}{(_forced.HasValue ? " (wymuszona przez przeszkodę)" : "")}{(CanFire ? "" : ", strzał zablokowany")}");
            DebugOverlay.SetLine("Lufa", $"długość {weapon.Length:0.00} m{(weapon.SuppressorAttached ? " z tłumikiem" : "")}, wnikanie {_penetration * 100f:0} cm, cofnięcie {_retract * 100f:0} cm");
            DebugOverlay.SetLine("Kolba w dołku / lewa dłoń", $"{ShoulderWeight:0.00} / {LeftHandWeight:0.00}, prawa {RightHandWeight:0.00}, pas {SlingWeight:0.00}");
            DebugOverlay.SetLine("Chwyt", $"{(GripFatigue < 0.5f ? "wypoczęty, dłoń daleko na łożu" : "zmęczony, dłoń przy gnieździe")} ({GripFatigue:0.00}), pochylenie {ShootingLean:0.0}°");
            DebugOverlay.SetLine("Celowanie (ADS)", AimRequested && !aiming ? $"{AdsWeight:0.00}, zablokowane" : $"{AdsWeight:0.00}");
        }
    
        private void OnDisable()
        {
            if (look != null) look.FreeAimActive = 0f;
        }

        /// <summary>
        /// Tryb walki / patrolu (PPM albo strzał = walka, po <see cref="CombatModeSettings.PatrolAfter"/> s patrol) i noszenie broni.
        /// Patrol: low ready → compressed low ready, przed siebie → biodro, high ready (wybrane przez gracza) → karabin na prawe ramię (pas).
        /// Wejście w celowanie z compressed low ready albo z biodra jest szybsze.
        /// </summary>
        private void UpdateCombatMode()
        {
            var before = Carry;
            var mode = _combat.Tick(Time.time, AimRequested, LastShotTime, combatMode);
            var effective = EffectiveStance;
            var carry = CombatModeModel.CarryFor(mode, effective);
            // Na ramię tylko z high ready wybranego przez gracza (nie w sprincie taktycznym, nie przy przeszkodzie ani postawie narzuconej).
            if (carry == WeaponCarry.Slung && (stance != ReadyStance.HighReady || _forced.HasValue || StanceOverride.HasValue)) carry = WeaponCarry.HighReady;
            Carry = carry;
            bool sling = carry == WeaponCarry.Slung;
            if (sling && !_hands.Holds(_patrolSling)) _hands.ClaimSling(_patrolSling);
            else if (!sling && _hands.Holds(_patrolSling)) _hands.Release(_patrolSling);
            if (AimRequested && before != carry) _adsBoost = CombatModeModel.AdsSpeedFrom(before, combatMode);
        }

        /// <summary>Tryb postaw wymuszony (debug, zrzuty).</summary>
        public void ForceCombatMode(CombatMode mode) { _combat.Force(mode, Time.time, combatMode); UpdateCombatMode(); }

        /// <summary>Sprawdza drogę lufy w pozie „przed siebie” i decyduje o cofnięciu lub wymuszonej pozycji.</summary>
        private void UpdateCollision(WeaponDefinition def, float dt)
        {
            if (shoulderPocket == null || look == null) { _penetration = 0f; _forced = null; _retract = Mathf.MoveTowards(_retract, 0f, collision.RetractSpeed * dt); return; }

            Quaternion aim = look.State.WeaponRotation;
            Vector3 pocket = shoulderPocket.position;
            float length = weapon.Length;
            Transform ignore = transform;

            float free = WeaponCollision.Measure(pocket, aim * Vector3.forward, length, collision.ProbeRadius, collisionMask, ignore, collision.ProbeBackOffset);
            _penetration = length - free;

            bool PoseClear(WeaponPose pose)
            {
                Vector3 start = pocket + aim * pose.Position;
                Vector3 dir = aim * pose.Rotation * Vector3.forward;
                return WeaponCollision.Measure(start, dir, length, collision.ProbeRadius, collisionMask, ignore) >= length - 0.005f;
            }

            bool needsChoice = _penetration > collision.MaxRetract && !_forced.HasValue;
            bool lowClear = needsChoice && PoseClear(def.LowReadyPose);
            bool highClear = needsChoice && !lowClear && PoseClear(def.HighReadyPose);
            var (retract, forced) = WeaponCollision.Decide(_penetration, _forced, lowClear, highClear, collision);
            _forced = forced;
            _retract = Mathf.MoveTowards(_retract, retract, collision.RetractSpeed * dt);
        }
    }
}
