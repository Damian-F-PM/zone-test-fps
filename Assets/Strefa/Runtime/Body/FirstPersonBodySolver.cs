using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Łańcuch od ciała, co klatkę po nogach:
    /// 1) tułów (3 kręgi) skręca się do kierunku celowania w limitach, 2) szyja i głowa do kierunku wzroku,
    /// 3) kamera w oczach głowy (wygładzona pozycja, rotacja = kierunek wzroku; w celowaniu policzek przy kolbie, węższe FOV),
    /// 4) broń: kolba w dołku strzeleckim, przyrządy w oku (celowanie) albo w prawej dłoni (wagi), plus odrzut,
    /// 5) ręce przez IK do chwytów, palce w chwycie.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class FirstPersonBodySolver : MonoBehaviour
    {
        [SerializeField] private LookController look;
        [SerializeField] private WeaponHandler weapon;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private BodyLimits limits = new BodyLimits();
        [SerializeField] private float cameraSmoothTime = 0.02f;
        [Tooltip("W leżeniu tułów unosi się na łokciach o tyle stopni (głowa i oczy nad ziemią).")]
        [SerializeField] private float proneArch = 32f;
        [Tooltip("W leżeniu tułów przejmuje tylko tyle pochylenia celowania (reszta to szyja i głowa).")]
        [SerializeField] private float pronePitchShare = 0.3f;

        /// <summary>Jaką część długości ręki może zająć wypoczęte sięgnięcie lewej dłoni po łożu (reszta to zapas, żeby IK nie prostowało ręki do końca).</summary>
        private const float SupportReachShare = 0.95f;
        /// <summary>Jak <see cref="SupportReachShare"/>, przy pełnym celowaniu z kolbą.</summary>
        private const float AimReachShare = 0.85f;
        /// <summary>
        /// Lewa dłoń leży na lewym boku łoża, nie pod spodem: chwyt obraca się wokół osi łoża o tyle stopni, wnętrzem dłoni w prawo
        /// i w górę (palce przechodzą pod spodem na prawy bok, wierzch łoża wolny). Nie dotyczy chwytu przedniego (pionowego).
        /// </summary>
        public const float LeftHandCant = 30f;
        /// <summary>
        /// Łoże leży w lewej dłoni ukośnie (od kłębu małego palca do nasady wskazującego): oś knykci obraca się wokół wnętrza dłoni
        /// o tyle stopni, palcami do przodu, więc dłoń idzie wzdłuż broni, a nadgarstek jest w linii z przedramieniem.
        /// </summary>
        public const float LeftHandDiagonal = 40f;
        /// <summary>Ukosy lewej dłoni na łożu (stopnie) do wyboru co klatkę: ten, przy którym nadgarstek jest najmniej wygięty (<see cref="WristMath.Strain"/>). Ukos, przy którym knykieć wskazującego wchodziłby w łoże, odpada (<see cref="LeftKnuckleInGuard"/>).</summary>
        private static readonly float[] LeftDiagonalOptions = { 10f, 20f, 30f, 40f, 45f, 50f };
        /// <summary>Obroty lewej dłoni wokół łoża (stopnie) do wyboru razem z ukosem: przy stromym przedramieniu (celowanie) dłoń bardziej na boku.</summary>
        private static readonly float[] LeftCantOptions = { 20f, 30f, 45f };
        /// <summary>Koszt odejścia od <see cref="LeftHandDiagonal"/> (na stopień), żeby przy podobnym nadgarstku ukos się nie przełączał.</summary>
        private const float LeftDiagonalPreference = 0.05f;
        /// <summary>Od knykcia wskazującego do środka dłoni wzdłuż osi knykci (m): wokół tego punktu obraca się ukos lewej dłoni.</summary>
        private const float LeftGripMidSpan = 0.05f;
        /// <summary>Jaka część ukosu lewej dłoni wraca w walcu owijania palców (0 = walec wzdłuż knykci, 1 = oś łoża).</summary>
        private const float LeftWrapTowardGuard = 0.7f;
        /// <summary>Opuszka lewego kciuka najwyżej tyle promieni łoża nad jego osią (nie wychodzi na wierzch łoża).</summary>
        private const float LeftThumbMaxAbove = 0.5f;
        /// <summary>O tyle stopni tułów obraca się lewym barkiem do przodu z bronią z kolbą w ramieniu (postawa skośna strzelca).</summary>
        public const float StanceBlade = 20f;
        /// <summary>Postawa przy celowaniu z kolbą (pełna przy pełnym celowaniu): pochylenie tułowia do przodu (stopnie).</summary>
        public const float AimStanceLean = 10f;
        /// <summary>Głowa pochylona do kolby (stopnie w dół) i przechylona do niej (stopnie, + w prawo), względem kierunku wzroku.</summary>
        public const float AimStanceHeadTilt = 10f, AimStanceHeadRoll = -8f;
        /// <summary>Najwyżej o tyle (m) górna część ciała przesuwa się przy celowaniu, żeby oko trafiło w kamerę (policzek na kolbie).</summary>
        public const float AimStanceMaxShift = 0.16f;
        private Vector3 _aimStanceShift;


        [Header("Punkty")]
        [SerializeField] private Transform eyePoint;
        [SerializeField] private Transform shoulderPocket;
        [SerializeField] private Transform rightElbowHint, leftElbowHint, leftHandRest;

        [Header("Kości")]
        [SerializeField] private Transform[] spine = new Transform[3];
        [SerializeField] private Transform neck, head;

        /// <summary>Łokieć zgina przedramię do przodu z T-pozy (dłonie w dół): IK ustawia skręt ramienia i przedramienia jak w zawiasie,
        /// a skręt dłoni względem przedramienia (pronacja/supinacja) rozkłada <see cref="ArmTwist"/>.</summary>
        private static readonly Vector3 ElbowFlex = Vector3.forward;
        [SerializeField] private Transform rightUpperArm, rightLowerArm, rightHand;
        [SerializeField] private Transform leftUpperArm, leftLowerArm, leftHand;
        [SerializeField] private FingerRig rightFingers = new FingerRig();
        [SerializeField] private FingerRig leftFingers = new FingerRig { CurlAxis = new Vector3(0f, 0f, 1f), SpreadAxis = new Vector3(0f, 1f, 0f) };
        [SerializeField] private HandPose rightGrip = HandPose.RightGrip();
        [SerializeField] private HandPose leftSupport = HandPose.LeftSupport();
        [Header("Pozy dłoni z assetów (zastępują pola wyżej)")]
        [SerializeField] private HandPosePreset rightGripPreset;
        [SerializeField] private HandPosePreset leftSupportPreset;
        [Tooltip("Lewa dłoń na chwycie przednim (pionowym), zob. WeaponRig.LeftGripIsForegrip.")]
        [SerializeField] private HandPosePreset leftForegripPreset;
        [Tooltip("Palce owijają chwyt broni (promienie z WeaponRig); bez tego zgięcie jak w pozie.")]
        [SerializeField] private bool wrapGrips = true;

        public FingerRig RightFingers => rightFingers;
        public Transform RightHand => rightHand;
        public Transform LeftHand => leftHand;
        /// <summary>Cele nadgarstków z ostatniej klatki (dłonie na chwytach broni), do narzędzi i diagnostyki.</summary>
        public Vector3 RightWristTarget { get; private set; }
        public Vector3 LeftWristTarget { get; private set; }
        /// <summary>O ile (m) nadgarstek na zwykłym chwycie lewej dłoni jest dalej niż zasięg ręki (ujemne = zapas). Diagnostyka zrzutów.</summary>
        public float LeftReachDeficit { get; private set; }
        /// <summary>Kąty nadgarstków z ostatniej klatki (stopnie, <see cref="WristMath.WristAngles"/>): x = odchylenie (+ łokciowe), y = zgięcie (+ dłoniowe).</summary>
        public Vector2 LeftWristAngles { get; private set; }
        public Vector2 RightWristAngles { get; private set; }
        /// <summary>Lewy łokieć względem nadgarstka (m): w górę (ujemne = pod nadgarstkiem) i w lewo od niego. Diagnostyka zrzutów.</summary>
        public float LeftElbowAboveWrist { get; private set; }
        public float LeftElbowOut { get; private set; }
        /// <summary>O ile (m) lewa dłoń jest przed zwykłym punktem chwytu łoża (sięgnięcie wypoczęte, ujemne = cofnięta). Diagnostyka zrzutów.</summary>
        public float LeftGripAhead { get; private set; }
        /// <summary>Lewe przedramię do lufy (stopnie) i jego wznios w płaszczyźnie pionowej broni (+ = od łokcia w górę do dłoni). Diagnostyka zrzutów.</summary>
        public float LeftForearmToBarrel { get; private set; }
        public float LeftForearmRise { get; private set; }
        /// <summary>Prawy łokieć pod barkiem (m). Diagnostyka zrzutów.</summary>
        public float RightElbowBelowShoulder { get; private set; }
        /// <summary>Oko głowy względem kamery w jej układzie (m; x w prawo, y w górę, z do przodu). Diagnostyka zrzutów.</summary>
        public Vector3 EyeFromCamera { get; private set; }

        /// <summary>Ukos i obrót wokół łoża lewej dłoni wybrane w ostatniej klatce (stopnie).</summary>
        public float LeftDiagonalUsed { get; private set; }
        public float LeftCantUsed { get; private set; }

        /// <summary>
        /// O ile (m) knykieć wskazującego lewej dłoni (przy nadgarstku <paramref name="wrist"/> i obrocie <paramref name="targetRotation"/>)
        /// byłby bliżej osi łoża niż jego promień plus grubość palca, czyli wchodziłby w łoże (0 = nie wchodzi).
        /// </summary>
        private float LeftKnuckleInGuard(Quaternion targetRotation, Vector3 wrist, WeaponRig rig)
        {
            var index = leftFingers?.Bones != null && leftFingers.Bones.Length > 3 ? leftFingers.Bones[3] : null;
            if (index == null || leftHand == null || rig == null || rig.LeftGrip == null) return 0f;
            Vector3 knuckle = wrist + targetRotation * Quaternion.Inverse(leftHand.rotation) * (index.position - leftHand.position);
            Vector3 d = knuckle - rig.LeftGrip.position;
            float fromAxis = Vector3.ProjectOnPlane(d, rig.LeftGrip.up).magnitude;
            return Mathf.Max(0f, rig.SupportGripRadius + leftFingers.FingerRadius - fromAxis);
        }

        /// <summary>Kąty lewego nadgarstka, gdyby dłoń miała obrót <paramref name="targetRotation"/> przy przedramieniu <paramref name="forearm"/>.</summary>
        private Vector2 PredictLeftWrist(Vector3 forearm, Quaternion targetRotation)
        {
            if (leftFingers?.Bones == null || leftFingers.Bones.Length < 13 || leftHand == null) return Vector2.zero;
            var index = leftFingers.Bones[3]; var middle = leftFingers.Bones[6]; var little = leftFingers.Bones[12];
            if (index == null || middle == null || little == null) return Vector2.zero;
            Quaternion r = targetRotation * Quaternion.Inverse(leftHand.rotation);
            return WristMath.WristAngles(forearm, r * (middle.position - leftHand.position), r * leftHand.TransformDirection(leftFingers.PalmNormal),
                r * (little.position - index.position));
        }

        /// <summary>Kierunek nadgarstek → knykieć środkowego lewej dłoni po obrocie do <paramref name="targetRotation"/>.</summary>
        private Vector3 LeftHandDirection(Quaternion targetRotation)
        {
            var middle = leftFingers?.Bones != null && leftFingers.Bones.Length > 6 ? leftFingers.Bones[6] : null;
            if (leftHand == null || middle == null) return Vector3.zero;
            return targetRotation * Quaternion.Inverse(leftHand.rotation) * (middle.position - leftHand.position);
        }

        private static Vector2 MeasureWrist(FingerRig fingers, Transform lowerArm, Transform hand)
        {
            if (fingers?.Bones == null || fingers.Bones.Length < 13 || lowerArm == null || hand == null) return Vector2.zero;
            var index = fingers.Bones[3]; var middle = fingers.Bones[6]; var little = fingers.Bones[12];
            if (index == null || middle == null || little == null) return Vector2.zero;
            return WristMath.WristAngles(hand.position - lowerArm.position, middle.position - hand.position,
                hand.TransformDirection(fingers.PalmNormal), little.position - index.position);
        }
        public FingerRig LeftFingers => leftFingers;

        public void ConfigureHandPoses(HandPosePreset rightGripAsset, HandPosePreset leftSupportAsset, HandPosePreset leftForegripAsset)
        {
            rightGripPreset = rightGripAsset; leftSupportPreset = leftSupportAsset; leftForegripPreset = leftForegripAsset;
        }

        private HandPose RightGripPose => rightGripPreset != null ? rightGripPreset.Pose : rightGrip;
        private HandPose _rightPoseScratch;
        /// <summary>
        /// Chwyt pistoletowy leży w dłoni ukośnie (od nasady wskazującego do kłębu małego palca): dłoń prostuje się o tę część
        /// pochylenia chwytu, więc grzbiet dłoni i wskazujący idą prawie równolegle do lufy, a nadgarstek nie zadziera się w górę.
        /// Palce owijają walec przy wnętrzu dłoni (prawdziwy walec przy dole dłoni jest za daleko i palce wchodziły w dłoń).
        /// </summary>
        public const float RightGripDiagonal = 0.85f;
        /// <summary>Od knykcia wskazującego do środka chwytu w dłoni wzdłuż osi knykci (m).</summary>
        private const float RightGripMidSpan = 0.035f;
        /// <summary>Wyprostowany wskazujący dłoni MPFB przy chwycie pionowym celuje o tyle stopni w górę (rozstaw palców w spoczynku).</summary>
        private const float RightIndexRestRaise = 8f;

        /// <summary>
        /// Poza prawej dłoni dla tej broni: wskazujący leży poziomo wzdłuż szkieletu, więc odchyla się w stronę kciuka o tyle,
        /// o ile chwyt pistoletowy jest pochylony do tyłu (AR ok. 30°, pistolet ok. 15°, AUG prawie 0°).
        /// </summary>
        private HandPose RightPoseFor(WeaponRig rig)
        {
            var pose = RightGripPose;
            if (rig == null || rig.RightGrip == null) return pose;
            Vector3 axis = rig.transform.InverseTransformDirection(rig.RightGrip.up);
            float rake = Mathf.Atan2(-axis.z, -axis.y) * Mathf.Rad2Deg; // 0 = pionowo w dół, + = dolny koniec chwytu z tyłu
            _rightPoseScratch ??= pose.Clone();
            var p = _rightPoseScratch;
            p.Thumb = pose.Thumb; p.Index = pose.Index; p.Middle = pose.Middle; p.Ring = pose.Ring; p.Little = pose.Little;
            p.ThumbSpread = pose.ThumbSpread; p.MiddleSpread = pose.MiddleSpread; p.RingSpread = pose.RingSpread; p.LittleSpread = pose.LittleSpread;
            p.ThumbOpposition = pose.ThumbOpposition; p.Wrap = pose.Wrap;
            // Ukos dłoni (DiagonalPistolGrip) jest tylko na chwycie pistoletowym; na szyjce kolby (ok. 45°) całe pochylenie odrabia palec.
            float diagonal = -axis.y >= HandGripMath.DiagonalMinCos ? RightGripDiagonal : 0f;
            p.IndexSpread = pose.IndexSpread + Mathf.Clamp(rake * (1f - diagonal) - RightIndexRestRaise, -20f, 50f);
            return p;
        }
        /// <summary>
        /// Chwyt lewej dłoni obrócony wokół własnej osi (łoża) o <paramref name="degrees"/>, tak że kierunek od wnętrza dłoni
        /// do osi odchyla się w stronę <paramref name="right"/> (prawej strony broni). Dłoń zostaje na tym samym walcu.
        /// </summary>
        public static Quaternion CantedSupportGrip(Quaternion grip, Vector3 right, float degrees)
        {
            Vector3 axis = grip * Vector3.up;
            Vector3 palmToAxis = grip * Vector3.forward;
            float sign = Vector3.Dot(Vector3.Cross(axis, palmToAxis), right) >= 0f ? 1f : -1f;
            return Quaternion.AngleAxis(sign * degrees, axis) * grip;
        }
        /// <summary>
        /// Chwyt ukośny lewej dłoni: oś knykci obrócona wokół kierunku wnętrza dłoni o <paramref name="degrees"/> tak,
        /// że palce idą w stronę <paramref name="forward"/> (wylotu lufy).
        /// </summary>
        public static Quaternion DiagonalSupportGrip(Quaternion grip, Vector3 forward, float degrees)
        {
            Vector3 axis = grip * Vector3.up, palm = grip * Vector3.forward;
            Vector3 fingers = Vector3.Cross(axis, palm);
            float plus = Vector3.Dot(Quaternion.AngleAxis(degrees, palm) * fingers, forward);
            float minus = Vector3.Dot(Quaternion.AngleAxis(-degrees, palm) * fingers, forward);
            return Quaternion.AngleAxis(plus >= minus ? degrees : -degrees, palm) * grip;
        }

        /// <summary>
        /// Gdzie i jak ułożyć lewą dłoń na łożu (punkt knykcia wskazującego i obrót chwytu dla <see cref="HandGripMath.WristPose"/>):
        /// obrót wokół łoża, potem ukos wokół środka dłoni (środek dłoni zostaje na osi łoża). Chwyt przedni bez zmian.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) SupportHandGrip(Vector3 gripPosition, Quaternion grip, Transform weapon, bool foregrip)
            => SupportHandGrip(gripPosition, grip, weapon, foregrip, LeftHandDiagonal);

        /// <summary>Jak wyżej, z ukosem <paramref name="diagonalDegrees"/> zamiast <see cref="LeftHandDiagonal"/>.</summary>
        public static (Vector3 position, Quaternion rotation) SupportHandGrip(Vector3 gripPosition, Quaternion grip, Transform weapon, bool foregrip,
            float diagonalDegrees) => SupportHandGrip(gripPosition, grip, weapon, foregrip, diagonalDegrees, LeftHandCant);

        /// <summary>Jak wyżej, z ukosem i obrotem wokół łoża <paramref name="cantDegrees"/>.</summary>
        public static (Vector3 position, Quaternion rotation) SupportHandGrip(Vector3 gripPosition, Quaternion grip, Transform weapon, bool foregrip,
            float diagonalDegrees, float cantDegrees)
        {
            if (foregrip || weapon == null) return (gripPosition, grip);
            Quaternion canted = CantedSupportGrip(grip, weapon.right, cantDegrees);
            Quaternion diagonal = DiagonalSupportGrip(canted, weapon.forward, diagonalDegrees);
            Vector3 point = gripPosition + (canted * Vector3.up - diagonal * Vector3.up) * LeftGripMidSpan;
            return (point, diagonal);
        }
        private HandPose LeftSupportPose(WeaponRig rig) =>
            rig != null && rig.LeftGripIsForegrip && leftForegripPreset != null ? leftForegripPreset.Pose
            : leftSupportPreset != null ? leftSupportPreset.Pose : leftSupport;

        [Header("Broń bez prawej dłoni")]
        [Tooltip("Broń w samej lewej dłoni (prawa puściła chwyt): przesunięcie względem pozy w prawej dłoni (układ tułowia).")]
        [SerializeField] private Vector3 leftOnlyOffset = new Vector3(-0.08f, -0.10f, 0.02f);
        [Tooltip("Obrót broni w samej lewej dłoni względem pozy w prawej dłoni (stopnie; x > 0 = lufa w dół).")]
        [SerializeField] private Vector3 leftOnlyEuler = new Vector3(55f, -15f, 0f);
        [Tooltip("Broń przewieszona na prawe ramię (umowny pas dwupunktowy, obie ręce wolne): położenie stopki kolby względem dołka strzeleckiego (układ tułowia). Stopka za barkiem, lufa w dół wzdłuż prawego boku za ramieniem.")]
        [SerializeField] private Vector3 slungPosition = new Vector3(0.08f, -0.03f, -0.27f);
        [Tooltip("Broń przewieszona na prawe ramię: obrót w układzie tułowia (stopnie; x = 90 to lufa pionowo w dół).")]
        [SerializeField] private Vector3 slungEuler = new Vector3(82f, 23f, 23f);
        [Tooltip("Prawa dłoń przy boku (układ gracza), gdy puściła chwyt i nie ma zadania.")]
        [SerializeField] private Vector3 rightHandRest = new Vector3(0.22f, 0.95f, 0.08f);

        private Transform[] _restBones;
        private Quaternion[] _restRotations;
        private Vector3 _spineRestPosition;
        private Vector3 _cameraPosition, _cameraVelocity;
        private bool _cameraInitialized;
        private Camera _camera;
        private float _hipFov = 75f;
        private PlayerMotor _motor;

        public BodyLimits Limits => limits;

        public void ConfigurePoints(LookController lookController, WeaponHandler weaponHandler, Transform cam, Transform eye, Transform pocket,
            Transform rightHint, Transform leftHint, Transform leftRest)
        {
            look = lookController; weapon = weaponHandler; cameraTransform = cam; eyePoint = eye; shoulderPocket = pocket;
            rightElbowHint = rightHint; leftElbowHint = leftHint; leftHandRest = leftRest;
        }

        public void ConfigureBones(Transform[] spineBones, Transform neckBone, Transform headBone,
            Transform rUpper, Transform rLower, Transform rHand, Transform lUpper, Transform lLower, Transform lHand,
            Transform[] rightFingerBones, Transform[] leftFingerBones)
        {
            spine = spineBones; neck = neckBone; head = headBone;
            rightUpperArm = rUpper; rightLowerArm = rLower; rightHand = rHand;
            leftUpperArm = lUpper; leftLowerArm = lLower; leftHand = lHand;
            rightFingers.Bones = rightFingerBones; leftFingers.Bones = leftFingerBones;
        }

        /// <summary>Dodatkowe przesunięcie kamery w układzie ciała (m), np. cofnięcie oka przy patrzeniu na kieszenie.</summary>
        public Vector3 ViewOffset { get; set; }
        /// <summary>Ile pochylenia celowania przejmuje tułów (1 = jak zwykle). Przy patrzeniu na kieszenie tułów zostaje prosty, schyla się głowa.</summary>
        public float TorsoPitchScale { get; set; } = 1f;
        /// <summary>Ile skrętu celowania w bok przejmuje tułów (1 = jak zwykle). Przy patrzeniu na kieszenie skręca się głowa, nie tułów.</summary>
        public float TorsoYawScale { get; set; } = 1f;
        /// <summary>Wychylenie w bok (m, + w prawo), prostopadle do kierunku celowania; ustawia <see cref="LeanController"/>.</summary>
        public float LeanOffset { get; set; }
        /// <summary>Przechył tułowia przy wychyleniu (stopnie, + w prawo): łuk od nasady kręgosłupa; głowa, ręce i broń za nim.</summary>
        public float LeanRoll { get; set; }
        /// <summary>Przechył obrazu przy wychyleniu (stopnie, + w prawo), wokół osi patrzenia kamery.</summary>
        public float LeanCameraRoll { get; set; }
        /// <summary>Oko bez wychylenia z ostatniej klatki (świat): stąd sprawdza się miejsce po bokach.</summary>
        public Vector3 UnleanedEye { get; private set; }
        public bool HasUnleanedEye { get; private set; }

        private void Start()
        {
            _restBones = new[] { spine[0], spine[1], spine[2], neck, head, rightUpperArm, rightLowerArm, rightHand, leftUpperArm, leftLowerArm, leftHand };
            _restRotations = new Quaternion[_restBones.Length];
            for (int i = 0; i < _restBones.Length; i++) _restRotations[i] = _restBones[i] != null ? _restBones[i].localRotation : Quaternion.identity;
            if (spine[0] != null) _spineRestPosition = spine[0].localPosition;
            rightFingers.CaptureRest();
            leftFingers.CaptureRest();
            _camera = cameraTransform != null ? cameraTransform.GetComponent<Camera>() : null;
            _motor = GetComponent<PlayerMotor>();
            if (_camera != null) _hipFov = _camera.fieldOfView;
        }

        /// <summary>Wymiary postaci się zmieniły (<see cref="BodyShape"/>): nowa pozycja spoczynkowa nasady kręgosłupa.</summary>
        public void RefreshRestPosition()
        {
            if (spine != null && spine.Length > 0 && spine[0] != null) _spineRestPosition = spine[0].localPosition;
        }

        /// <summary>Podpowiedź łokcia lewej ręki ustawiana przez inny system (np. przedramię przed oczami), z wagą 0–1.</summary>
        public Vector3 LeftElbowHintOverride { get; set; }
        public float LeftElbowHintWeight { get; set; }

        /// <summary>Waga postawy przy celowaniu: celowanie bronią z kolbą w ramieniu, nie na leżąco (pistolety bez zmian).</summary>
        private float AimStanceWeight(float prone)
        {
            var r = weapon != null ? weapon.Weapon : null;
            if (r == null || r.Stockless) return 0f;
            return Mathf.SmoothStep(0f, 1f, weapon.AdsWeight) * weapon.ShoulderWeight * (1f - prone);
        }

        private void ApplySpineAndNeck(Quaternion body, Quaternion torso, Quaternion cameraRotation)
        {
            SpineSolver.ApplyChain(spine, limits.SpineWeights, body, torso);
            Quaternion gazeRelative = Quaternion.Inverse(body) * cameraRotation;
            Quaternion neckTotal = SpineSolver.NeckRotation(Quaternion.Inverse(torso) * gazeRelative, limits);
            SpineSolver.ApplyChain(new[] { neck, head }, new[] { limits.NeckShare, 1f - limits.NeckShare }, body * torso, neckTotal);
        }

        private void LateUpdate()
        {
            if (look == null || _restBones == null) return;
            for (int i = 0; i < _restBones.Length; i++) if (_restBones[i] != null) _restBones[i].localRotation = _restRotations[i];
            if (spine[0] != null) spine[0].localPosition = _spineRestPosition;

            var state = look.State;
            Quaternion body = state.BodyRotation;

            // 1) Tułów, 2) szyja i głowa: reszta do kierunku wzroku.
            // Leżenie: szkielet leży twarzą w dół (BodyRigController); tułów unosi się na łokciach i słabiej idzie za pochyleniem celowania.
            float prone = _motor != null ? Mathf.SmoothStep(0f, 1f, _motor.ProneAmount) : 0f;
            float pitchScale = TorsoPitchScale * Mathf.Lerp(1f, pronePitchShare, prone);
            // Wypoczęty strzelec z bronią przed sobą pochyla się lekko do przodu (zmęczony stoi prosto).
            float shootingLean = weapon != null ? weapon.ShootingLean * (1f - prone) : 0f;
            Quaternion torso = SpineSolver.TorsoRotation(Mathf.DeltaAngle(state.BodyYaw, state.AimYaw) * TorsoYawScale, state.AimPitch * pitchScale - shootingLean, limits);
            // Postawa skośna: z bronią z kolbą w ramieniu tułów obraca się lewym barkiem do przodu (jak strzelec), głowa dalej patrzy w cel.
            // Lewa ręka sięga wtedy dalej po łożu, a broń jest bliżej osi ciała.
            var bladeRig = weapon != null ? weapon.Weapon : null;
            float blade = bladeRig != null && !bladeRig.Stockless ? StanceBlade * weapon.ShoulderWeight * (1f - prone) : 0f;
            if (blade > 0f) torso *= Quaternion.Euler(0f, blade, 0f); // skręt wokół kręgosłupa
            if (prone > 0f) torso = Quaternion.Euler(-proneArch * prone, 0f, 0f) * torso;
            Quaternion cameraRotation = state.CameraRotation;
            ApplySpineAndNeck(body, torso, cameraRotation);
            Vector3 eyeUnleaned = eyePoint != null ? eyePoint.position : transform.position;
            UnleanedEye = eyeUnleaned; HasUnleanedEye = eyePoint != null;

            // Postawa przy celowaniu z kolbą (jak strzelec z M16 z boku): tułów lekko do przodu, barki niżej względem broni
            // (kolba wyżej w barku), głowa pochylona do kolby (policzek na kolbie). Kamera i broń zostają tam, gdzie celowanie
            // ich potrzebuje (oko sprzed tej postawy), ciało układa się wokół nich.
            Quaternion gaze = cameraRotation;
            float aimStance = AimStanceWeight(prone);
            if (aimStance > 0f)
            {
                for (int i = 0; i < 5; i++) if (_restBones[i] != null) _restBones[i].localRotation = _restRotations[i];
                torso = Quaternion.Euler(AimStanceLean * aimStance, 0f, 0f) * torso;
                gaze = cameraRotation * Quaternion.Euler(AimStanceHeadTilt * aimStance, 0f, AimStanceHeadRoll * aimStance);
                ApplySpineAndNeck(body, torso, gaze);
                // Górna część ciała przesuwa się tak, żeby oko głowy trafiło w kamerę (policzek na kolbie, kolba w dołku barku),
                // najwyżej o AimStanceMaxShift: barki schodzą, kolba jest wyżej w barku, a lewe przedramię idzie stromiej w górę do łoża.
                var stanceRig = weapon.Weapon;
                Vector3 camTarget = eyeUnleaned + (stanceRig.Definition != null ? state.AimRotation * (stanceRig.Definition.AdsCheekOffset * weapon.AdsWeight) : Vector3.zero);
                Vector3 toCamera = eyePoint != null ? camTarget - eyePoint.position : Vector3.zero;
                _aimStanceShift = Vector3.ClampMagnitude(toCamera, AimStanceMaxShift) * aimStance;
                if (spine[0] != null) spine[0].position += _aimStanceShift;
            }
            Vector3 eyeStanced = eyePoint != null ? eyePoint.position : transform.position;

            // Wychylenie: tułów przechyla się łukiem wokół nasady kręgosłupa (oś pozioma w kierunku celowania, bez względu na pochylenie),
            // głowa, barki, ręce i broń idą za nim. Ile przesunięcia w bok nie da sam łuk, dokłada przesunięcie górnej części ciała
            // w poziomie (w pionie zostaje lekkie obniżenie z łuku). Kamera jest w oczach: idzie za głową, a obraz przechyla się
            // tylko o LeanCameraRoll wokół własnej osi patrzenia (głowa częściowo się prostuje).
            Quaternion aimLean = LeanModel.RollRotation(LeanRoll);
            Vector3 leanRight = Quaternion.Euler(0f, state.AimYaw, 0f) * Vector3.right;
            Vector3 eyeLeaned = eyeStanced;
            if (LeanRoll != 0f || LeanOffset != 0f || LeanCameraRoll != 0f)
            {
                for (int i = 0; i < 5; i++) if (_restBones[i] != null) _restBones[i].localRotation = _restRotations[i];
                torso = LeanModel.BodyRollRotation(LeanRoll, Mathf.DeltaAngle(state.BodyYaw, state.AimYaw)) * torso;
                cameraRotation = LeanModel.CameraRotation(cameraRotation, LeanCameraRoll);
                ApplySpineAndNeck(body, torso, cameraRotation * Quaternion.Inverse(state.CameraRotation) * gaze);
                if (spine[0] != null && aimStance > 0f) spine[0].position += _aimStanceShift;
                if (eyePoint != null && spine[0] != null)
                {
                    float missing = LeanOffset - Vector3.Dot(eyePoint.position - eyeStanced, leanRight);
                    spine[0].position += leanRight * missing;
                }
                if (eyePoint != null) eyeLeaned = eyePoint.position;
            }

            var rig = weapon != null ? weapon.Weapon : null;
            var def = rig != null ? rig.Definition : null;
            float ads = weapon != null ? weapon.AdsWeight : 0f;
            Quaternion aim = state.AimRotation * aimLean;

            // 3) Kamera w oczach; w celowaniu oko idzie do kolby (policzek przy kolbie).
            if (cameraTransform != null && eyePoint != null)
            {
                // Broń bez kolby: oko zostaje na miejscu (nie ma do czego przyłożyć policzka).
                float cheek = rig != null && rig.Stockless ? 0f : ads;
                Vector3 eyeTarget = eyeUnleaned + (def != null ? aim * (def.AdsCheekOffset * cheek) : Vector3.zero) + body * ViewOffset;
                if (!_cameraInitialized) { _cameraPosition = eyeTarget; _cameraInitialized = true; }
                _cameraPosition = Vector3.SmoothDamp(_cameraPosition, eyeTarget, ref _cameraVelocity, cameraSmoothTime);
                // Wygładzane jest oko bez wychylenia; ruch głowy z wychylenia (wygładzony już w modelu) dochodzi bez opóźnienia,
                // więc skrócenie przy ścianie działa od razu.
                cameraTransform.SetPositionAndRotation(_cameraPosition + (eyeLeaned - eyeStanced), cameraRotation);
                EyeFromCamera = Quaternion.Inverse(cameraRotation) * (eyeLeaned - cameraTransform.position);
                if (_camera != null && def != null)
                {
                    _camera.fieldOfView = AdsMath.Fov(_hipFov, def.AdsFov, ads);
                    look.SensitivityScale = AdsMath.SensitivityScale(_hipFov, _camera.fieldOfView);
                }
            }

            // 4) Broń.
            if (rig != null && weapon.Holder != null && shoulderPocket != null && def != null)
            {
                var holder = weapon.Holder;
                var (shoulderPos, shoulderRot) = WeaponPoseMath.Compose(shoulderPocket.position, aim, weapon.ShoulderPosition, weapon.ShoulderRotation);
                // Broń bez kolby: w dołku jest wirtualny punkt za chwytem, więc broń jest przed ciałem w wyciągniętych rękach.
                shoulderPos -= shoulderRot * rig.ShoulderPoint;
                if (ads > 0f && rig.SightEye != null)
                {
                    // Punkt oka przyrządów względem uchwytu (stały, niezależny od bieżącej pozy).
                    Vector3 sightLocal = Quaternion.Inverse(holder.rotation) * (rig.SightEye.position - holder.position);
                    Quaternion sightLocalRot = Quaternion.Inverse(holder.rotation) * rig.SightEye.rotation;
                    Vector3 eye = cameraTransform != null ? _cameraPosition + (eyeLeaned - eyeStanced) : eyePoint.position;
                    var (adsPos, adsRot) = AdsMath.HolderPoseForSight(eye, aim * weapon.SwayRotation, sightLocal, sightLocalRot);
                    adsPos += aim * (Vector3.back * weapon.Retract + weapon.AdsEyeOffset);
                    float eased = Mathf.SmoothStep(0f, 1f, ads);
                    shoulderPos = Vector3.Lerp(shoulderPos, adsPos, eased);
                    shoulderRot = Quaternion.Slerp(shoulderRot, adsRot, eased);
                }
                var recoil = weapon.Recoil;
                shoulderPos += aim * recoil.Offset;
                shoulderRot *= recoil.Rotation;

                var held = def.HandHeldPose;
                var (handPos, handRot) = WeaponPoseMath.Compose(shoulderPocket.position, body * torso, held.Position, held.Rotation);
                float w = weapon.ShoulderWeight;
                Vector3 holderPos = Vector3.Lerp(handPos, shoulderPos, w);
                Quaternion holderRot = Quaternion.Slerp(handRot, shoulderRot, w);

                // Prawa dłoń puściła chwyt: broń w samej lewej, lufą w dół. Na pasie: zwisa na piersi.
                float rw = weapon.RightHandWeight, sling = weapon.SlingWeight;
                if (rw < 1f)
                {
                    var (lp, lr) = WeaponPoseMath.Compose(shoulderPocket.position, body * torso, held.Position + leftOnlyOffset, Quaternion.Euler(leftOnlyEuler) * held.Rotation);
                    float k = Mathf.SmoothStep(0f, 1f, 1f - rw);
                    holderPos = Vector3.Lerp(holderPos, lp, k);
                    holderRot = Quaternion.Slerp(holderRot, lr, k);
                }
                if (sling > 0f)
                {
                    var (sp, sr) = WeaponPoseMath.Compose(shoulderPocket.position, body * torso, slungPosition, Quaternion.Euler(slungEuler));
                    float k = Mathf.SmoothStep(0f, 1f, sling);
                    holderPos = Vector3.Lerp(holderPos, sp, k);
                    holderRot = Quaternion.Slerp(holderRot, sr, k);
                }
                holder.SetPositionAndRotation(holderPos, holderRot);

                // 5) Ręce.
                Vector3 rHint = rightElbowHint != null ? rightElbowHint.position : rightLowerArm.position + body * Vector3.down;
                float rGrip = rw * (1f - sling);
                Vector3 rFreePos = transform.TransformPoint(rightHandRest);
                Quaternion rFreeRot = transform.rotation * Quaternion.Euler(0f, 0f, -90f);
                Vector3 rGoalPos = default;
                Quaternion rGoalRot = Quaternion.identity;
                bool rightHasTask = rGrip < 1f && weapon.RightHandGoal != null && weapon.RightHandGoal.TryGetRightHandGoal(out rGoalPos, out rGoalRot);
                if (rightHasTask) { rFreePos = rGoalPos; rFreeRot = rGoalRot; }
                // Nadgarstek tam, gdzie wnętrze dłoni obejmuje walec chwytu (knykieć wskazującego w punkcie chwytu).
                Quaternion rHandGrip = HandGripMath.DiagonalPistolGrip(rig.RightGrip.rotation, rig.transform.up, RightGripDiagonal);
                // Obrót wokół środka chwytu w dłoni (palec środkowy), nie knykcia wskazującego: dół dłoni nie ucieka przed chwyt.
                Vector3 rHandPoint = rig.RightGrip.position + (rig.RightGrip.up - rHandGrip * Vector3.up) * RightGripMidSpan;
                var (rWrist, rWristRot) = HandGripMath.WristPose(rightFingers, rightHand, rHandPoint, rHandGrip, rig.RightGripRadius);
                RightWristTarget = rWrist;
                TwoBoneIK.Solve(rightUpperArm, rightLowerArm, rightHand, Vector3.Lerp(rFreePos, rWrist, rGrip), rHint, 1f, ElbowFlex);
                if (rightHand != null) rightHand.rotation = Quaternion.Slerp(rFreeRot, rWristRot, rGrip);

                // Bez prawej dłoni broń trzyma lewa (chyba że broń jest na pasie).
                float lw = Mathf.Max(weapon.LeftHandWeight, 1f - rw) * (1f - sling);
                Vector3 restPos = leftHandRest != null ? leftHandRest.position : leftHand.position;
                Quaternion restRot = leftHandRest != null ? leftHandRest.rotation : leftHand.rotation;
                // Gdy lewa dłoń ma zadanie (np. magazynek przy przeładowaniu), idzie tam zamiast przy bok.
                Vector3 goalPos = default;
                Quaternion goalRot = Quaternion.identity;
                bool leftHasTask = weapon.LeftHandGoal != null && weapon.LeftHandGoal.TryGetLeftHandGoal(out goalPos, out goalRot);
                if (leftHasTask)
                {
                    restPos = goalPos;
                    restRot = goalRot;
                }
                Vector3 lHint = leftElbowHint != null ? leftElbowHint.position : leftLowerArm.position + body * Vector3.down;
                if (LeftElbowHintWeight > 0f) lHint = Vector3.Lerp(lHint, LeftElbowHintOverride, LeftElbowHintWeight);
                // Wypoczęta dłoń sięga dalej po łożu, ale tylko na tyle, na ile pozwala długość ręki.
                float leftArm = Vector3.Distance(leftUpperArm.position, leftLowerArm.position) + Vector3.Distance(leftLowerArm.position, leftHand.position);
                // Zasięg liczony do nadgarstka: przesunięcie nadgarstek − punkt chwytu zależy tylko od obrotu chwytu, więc o tyle przesuwa się bark.
                var (lHandPoint, lHandGrip) = SupportHandGrip(rig.LeftGrip.position, rig.LeftGrip.rotation, rig.transform, rig.LeftGripIsForegrip);
                Vector3 wristFromGrip = HandGripMath.WristPose(leftFingers, leftHand, lHandPoint, lHandGrip, rig.SupportGripRadius).position
                                        - rig.LeftGrip.position;
                LeftReachDeficit = Vector3.Distance(rig.LeftGrip.position + wristFromGrip, leftUpperArm.position) - leftArm * 0.99f;
                // Przy celowaniu z kolbą ręka mniej wyprostowana (AimReachShare): dłoń trochę bliżej, łokieć niżej, przedramię stromiej.
                float reachShare = Mathf.Lerp(SupportReachShare, AimReachShare, aimStance);
                Vector3 supportPos = SupportGrip.WorldPosition(rig, weapon.GripFatigue, leftUpperArm.position - wristFromGrip, leftArm * reachShare, leftArm * 0.99f);
                var (lWrist, lWristRot) = HandGripMath.WristPose(leftFingers, leftHand, supportPos + (lHandPoint - rig.LeftGrip.position), lHandGrip, rig.SupportGripRadius);
                // Na łożu biegun łokcia wynika z ułożenia dłoni: łokieć obraca się wokół linii bark → nadgarstek tak, żeby przedramię
                // szło w stronę dłoni (nadgarstek prosty), ale nie w tułów i nie nad bark. Przedramię przed oczami (override) wygrywa.
                // Ukos dłoni na łożu dobiera się z kilku (LeftDiagonalOptions) tak, żeby nadgarstek był w granicach ruchu.
                Vector3 lHandDir = LeftHandDirection(lWristRot);
                LeftDiagonalUsed = rig.LeftGripIsForegrip ? 0f : LeftHandDiagonal;
                if (!rig.LeftGripIsForegrip && !leftHasTask && lHandDir != Vector3.zero)
                {
                    float upperLen = Vector3.Distance(leftUpperArm.position, leftLowerArm.position), lowerLen = Vector3.Distance(leftLowerArm.position, leftHand.position);
                    Vector3 bestHint = lHint;
                    float bestCost = float.PositiveInfinity;
                    foreach (float cant in LeftCantOptions)
                    foreach (float diag in LeftDiagonalOptions)
                    {
                        var (point, rot) = SupportHandGrip(rig.LeftGrip.position, rig.LeftGrip.rotation, rig.transform, false, diag, cant);
                        var (wrist, wristRot) = HandGripMath.WristPose(leftFingers, leftHand, supportPos + (point - rig.LeftGrip.position), rot, rig.SupportGripRadius);
                        Vector3 handDir = LeftHandDirection(wristRot);
                        if (handDir == Vector3.zero) continue;
                        Vector3 hint = WristMath.SwivelHint(leftUpperArm.position, wrist, handDir, body * Vector3.right, body * Vector3.up, lHint, upperLen, lowerLen);
                        Vector3 elbow = WristMath.Elbow(leftUpperArm.position, wrist, hint, upperLen, lowerLen);
                        Vector2 a = PredictLeftWrist(wrist - elbow, wristRot);
                        float cost = WristMath.Strain(a) + LeftDiagonalPreference * (Mathf.Abs(diag - LeftHandDiagonal) + Mathf.Abs(cant - LeftHandCant))
                                     + 1000f * LeftKnuckleInGuard(wristRot, wrist, rig);
                        if (cost < bestCost)
                        {
                            bestCost = cost; bestHint = hint; LeftDiagonalUsed = diag; LeftCantUsed = cant;
                            lHandPoint = point; lHandGrip = rot; lWrist = wrist; lWristRot = wristRot;
                        }
                    }
                    lHint = Vector3.Lerp(lHint, bestHint, lw * (1f - LeftElbowHintWeight));
                }
                LeftWristTarget = lWrist;
                TwoBoneIK.Solve(leftUpperArm, leftLowerArm, leftHand, Vector3.Lerp(restPos, lWrist, lw), lHint, 1f, ElbowFlex);
                if (leftHand != null) leftHand.rotation = Quaternion.Slerp(restRot, lWristRot, lw);
                LeftWristAngles = MeasureWrist(leftFingers, leftLowerArm, leftHand);
                LeftElbowAboveWrist = leftLowerArm != null && leftHand != null ? Vector3.Dot(leftLowerArm.position - leftHand.position, body * Vector3.up) : 0f;
                LeftElbowOut = leftLowerArm != null && leftHand != null ? Vector3.Dot(leftLowerArm.position - leftHand.position, body * Vector3.left) : 0f;
                LeftGripAhead = Vector3.Dot(supportPos - rig.LeftGrip.position, rig.transform.forward);
                RightWristAngles = MeasureWrist(rightFingers, rightLowerArm, rightHand);
                LeftForearmToBarrel = leftLowerArm != null && leftHand != null ? Vector3.Angle(leftHand.position - leftLowerArm.position, rig.transform.forward) : 0f;
                LeftForearmRise = leftLowerArm != null && leftHand != null
                    ? Vector3.SignedAngle(rig.transform.forward, Vector3.ProjectOnPlane(leftHand.position - leftLowerArm.position, rig.transform.right), -rig.transform.right) : 0f;
                RightElbowBelowShoulder = rightUpperArm != null && rightLowerArm != null ? Vector3.Dot(rightUpperArm.position - rightLowerArm.position, body * Vector3.up) : 0f;

                // Palce owijają chwyt (walec o promieniu chwytu broni przy wnętrzu dłoni), gdy dłoń jest na broni.
                GripCylinder? rCyl = wrapGrips && rGrip > 0.5f && !rightHasTask ? rightFingers.PalmGrip(rightHand, rig.RightGripRadius) : (GripCylinder?)null;
                rightFingers.Apply(RightPoseFor(rig), rightHasTask ? Mathf.Max(rGrip, 0.7f) : rGrip, rCyl);
                // Z zadaniem dłoń jest półzaciśnięta (trzyma magazynek), bez zadania otwarta.
                GripCylinder? lCyl = wrapGrips && lw > 0.5f && !leftHasTask ? leftFingers.PalmGrip(leftHand, rig.SupportGripRadius) : (GripCylinder?)null;
                // Dłoń leży na łożu ukośnie: walec do owijania (przy wnętrzu dłoni) obraca się w większości (LeftWrapTowardGuard) do osi łoża,
                // więc palce owijają łoże, a nie walec wzdłuż knykci (cały obrót: proste palce już dotykają łoża przy nasadzie wskazującego).
                if (lCyl.HasValue && !rig.LeftGripIsForegrip)
                {
                    var c = lCyl.Value;
                    Vector3 guard = rig.LeftGrip.up * Mathf.Sign(Vector3.Dot(rig.LeftGrip.up, c.Axis));
                    lCyl = new GripCylinder(c.Center, Vector3.Slerp(c.Axis, guard, LeftWrapTowardGuard), c.Radius);
                }
                leftFingers.Apply(LeftSupportPose(rig), leftHasTask ? Mathf.Max(lw, 0.7f) : lw, lCyl);
                // Kciuk i wskazujący domykają się opuszką na prawdziwym łożu (oś punktu chwytu, promień łoża): przy ukosie dłoni
                // wskazujący leży najdalej od walca przy wnętrzu dłoni, a kciuk leży wzdłuż lewego boku.
                if (lCyl.HasValue && !rig.LeftGripIsForegrip)
                {
                    var guardSurface = new GripCylinder(rig.LeftGrip.position, rig.LeftGrip.up, rig.SupportGripRadius);
                    leftFingers.WrapTipsTo(LeftSupportPose(rig), lw, guardSurface, 1, 2, 3, 4);
                    leftFingers.WrapThumbTo(LeftSupportPose(rig), lw, guardSurface, rig.transform.up, rig.SupportGripRadius * LeftThumbMaxAbove);
                }

                if (leftHand != null)
                    DebugOverlay.SetLine("Lewa dłoń: brak do chwytu", $"{Vector3.Distance(leftHand.position, lWrist) * 100f * lw:0.0} cm");
                if (rightHand != null)
                    DebugOverlay.SetLine("Prawa dłoń: brak do chwytu", $"{Vector3.Distance(rightHand.position, rWrist) * 100f:0.0} cm");
            }

            var (ty, tp) = SpineSolver.ToYawPitch(torso);
            DebugOverlay.SetLine("Tułów yaw/pitch", $"{ty:0.0} / {tp:0.0}");
        }
    }
}
