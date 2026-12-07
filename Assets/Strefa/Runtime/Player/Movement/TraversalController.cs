using System;
using System.Collections;
using Strefa.Inventory;
using Strefa.Vitals;
using Strefa.Weapons;
using Strefa.World;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Co postać robi z przeszkodą przed sobą po spacji.</summary>
    public enum TraversalKind
    {
        /// <summary>Brak przeszkody albo za niska: zwykły skok.</summary>
        None,
        /// <summary>Przeskok przez niską i cienką przeszkodę (murek, barierka): szybko, broń w rękach.</summary>
        Vault,
        /// <summary>Wejście na niską, szeroką przeszkodę (skrzynia, rampa załadunkowa).</summary>
        MantleLow,
        /// <summary>Przejście górą przez wysoką cienką przeszkodę (płot, siatka): wolno, broń na pas.</summary>
        ClimbOver,
        /// <summary>Podciągnięcie na wysoką, szeroką przeszkodę (mur, dach garażu): broń na pas.</summary>
        MantleHigh,
        /// <summary>Za wysoko, żeby sięgnąć.</summary>
        TooHigh,
        /// <summary>Wysoka przeszkoda, a postać ma za ciężki ładunek albo duży plecak.</summary>
        TooHeavy,
    }

    [Serializable]
    public sealed class TraversalSettings
    {
        [Tooltip("Do tej wysokości (m) przeszkoda to krawężnik: spacja skacze.")] public float MinHeight = 0.35f;
        [Tooltip("Do tej wysokości przeskok albo wejście bez odkładania broni.")] public float VaultMax = 1.15f;
        [Tooltip("Najwyższa przeszkoda, na którą postać się wespnie (ręce na krawędzi).")] public float ClimbMax = 2.1f;
        [Tooltip("Przeszkoda cieńsza niż tyle (m) to płot albo murek: przechodzi się na drugą stronę; grubsza: wchodzi się na nią.")] public float ThinMax = 0.6f;
        [Tooltip("Jak daleko przed sobą (m) szukać przeszkody.")] public float ProbeDistance = 0.9f;
        [Tooltip("Powyżej tego obciążenia (1 = masa komfortowa) nie da się wspiąć na wysoką przeszkodę.")] public float ClimbLoadLimit = 1.1f;
        [Tooltip("Duży plecak (stelaż) nie przejdzie górą przez płot ani na mur: trzeba go przerzucić albo zdjąć.")] public bool LargePackBlocksClimb = true;
        [Tooltip("B przed cienką przeszkodą co najmniej tej wysokości (m) przerzuca plecak na drugą stronę (niżej B zdejmuje plecak jak zwykle).")]
        public float ThrowMinHeight = 0.9f;

        [Header("Czasy (s), bez obciążenia")]
        public float VaultTime = 0.55f;
        public float MantleLowTime = 0.8f;
        public float ClimbOverTime = 1.8f;
        public float MantleHighTime = 1.4f;
        [Tooltip("Pełne obciążenie wydłuża czas o tyle (0,6 = o 60%).")] public float LoadTimeFactor = 0.6f;

        [Header("Upadek")]
        [Tooltip("Upadek z większej wysokości (m) bez obciążenia to twarde lądowanie (rana nogi); z obciążeniem próg spada.")]
        public float HardLanding = 2.5f;
        [Tooltip("O ile pełne obciążenie obniża próg twardego lądowania: próg / (1 + k · obciążenie).")]
        public float LandingLoadFactor = 0.3f;
        [Tooltip("Od tej wysokości lądowanie słychać (m).")] public float NoisyLanding = 1.0f;
    }

    /// <summary>Wymiary przeszkody przed postacią (z promieni).</summary>
    public struct ObstacleProbe
    {
        public bool Found;
        /// <summary>Wysokość wierzchu nad stopami (m).</summary>
        public float Height;
        /// <summary>Odległość od stóp do przedniej ściany (m, w poziomie).</summary>
        public float Distance;
        /// <summary>Grubość (m); <see cref="TraversalSettings.ThinMax"/> i więcej to „szeroka”.</summary>
        public float Depth;
        /// <summary>Wysokość ziemi za cienką przeszkodą względem stóp (m, ujemna niżej); NaN, gdy nie ma ziemi w zasięgu.</summary>
        public float LandHeight;
        public bool WallAbove;
    }

    /// <summary>Logika przeskoków i wspinania (bez MonoBehaviour).</summary>
    public static class ObstacleMath
    {
        public static TraversalKind Classify(ObstacleProbe p, float load, bool largePack, TraversalSettings s)
        {
            if (!p.Found) return TraversalKind.None;
            if (p.WallAbove || p.Height > s.ClimbMax) return TraversalKind.TooHigh;
            if (p.Height < s.MinHeight) return TraversalKind.None;
            bool thin = p.Depth < s.ThinMax;
            if (p.Height <= s.VaultMax) return thin ? TraversalKind.Vault : TraversalKind.MantleLow;
            if (load > s.ClimbLoadLimit || (largePack && s.LargePackBlocksClimb)) return TraversalKind.TooHeavy;
            return thin ? TraversalKind.ClimbOver : TraversalKind.MantleHigh;
        }

        /// <summary>Czy przez przeszkodę przed sobą da się przerzucić plecak (cienka, w zasięgu rąk, nie za niska).</summary>
        public static bool CanThrowPackOver(ObstacleProbe p, TraversalSettings s) =>
            p.Found && !p.WallAbove && p.Depth < s.ThinMax && p.Height >= s.ThrowMinHeight && p.Height <= s.ClimbMax;

        /// <summary>Czas pokonania przeszkody: bazowy wydłużony przez obciążenie.</summary>
        public static float Duration(TraversalKind kind, float load, TraversalSettings s)
        {
            float t = kind switch
            {
                TraversalKind.Vault => s.VaultTime,
                TraversalKind.MantleLow => s.MantleLowTime,
                TraversalKind.ClimbOver => s.ClimbOverTime,
                TraversalKind.MantleHigh => s.MantleHighTime,
                _ => 0f,
            };
            return t * (1f + s.LoadTimeFactor * Mathf.Max(0f, load));
        }

        /// <summary>Broń idzie na pas (obie ręce na krawędzi), czy zostaje w rękach.</summary>
        public static bool NeedsBothHands(TraversalKind kind) => kind == TraversalKind.ClimbOver || kind == TraversalKind.MantleHigh;

        /// <summary>Próg twardego lądowania (m) przy obciążeniu.</summary>
        public static float HardLandingHeight(float load, TraversalSettings s) => s.HardLanding / (1f + s.LandingLoadFactor * Mathf.Max(0f, load));

        /// <summary>Rana po upadku z wysokości: brak (null), stłuczenie, skręcenie (dwa progi), złamanie (trzy progi) — jak przy linie.</summary>
        public static string LandingWound(float drop, float threshold)
        {
            if (drop < threshold) return null;
            if (drop >= threshold * 3f) return "fracture";
            return drop >= threshold * 2f ? "sprain" : "bruise";
        }

        /// <summary>
        /// Tor stóp przy pokonywaniu przeszkody w chwili <paramref name="t"/> (0..1): najpierw w górę przy ścianie (do <paramref name="riseShare"/>),
        /// potem nad krawędzią do celu. Wszystko w układzie: x = 0, y w górę, z do przodu od startu.
        /// </summary>
        public static Vector3 Path(Vector3 start, Vector3 rise, Vector3 end, float riseShare, float t)
        {
            t = Mathf.Clamp01(t);
            if (t < riseShare) return Vector3.Lerp(start, rise, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(1e-4f, riseShare)));
            float k = Mathf.SmoothStep(0f, 1f, (t - riseShare) / Mathf.Max(1e-4f, 1f - riseShare));
            // Nad krawędzią stopy lekko podnoszą się ponad wierzch, potem schodzą do celu.
            var lift = Vector3.up * (0.12f * Mathf.Sin(k * Mathf.PI));
            return Vector3.Lerp(rise, end, k) + lift;
        }
    }

    /// <summary>
    /// Spacja: z leżenia na kucanie, przeszkoda przed sobą (przeskok, wejście, przejście przez płot, podciągnięcie), z kucania wstanie,
    /// inaczej skok. Wysokie przeszkody wymagają obu rąk (broń na pas) i nie pozwalają na duży plecak ani za ciężki ładunek:
    /// przy cienkiej przeszkodzie B przerzuca plecak na drugą stronę. Liczy też upadki: twarde lądowanie to rana nogi (jak przy linie).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class TraversalController : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private LookController look;
        [SerializeField] private Equipment equipment;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private WeaponHandler handler;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private BackpackHandling backpack;
        [SerializeField] private TraversalSettings settings = new TraversalSettings();

        private PackDrag _drag;
        private RopeInteraction _rope;
        private PlayerWounds _wounds;
        private CharacterController _controller;
        private bool _busy, _airborne;
        private float _peak, _messageTimer, _throwTimer;
        private string _message;
        private Vector3 _throwTarget;
        private float _throwHeight;
        private readonly object _effort = new object();
        private readonly Collider[] _overlap = new Collider[8];
        private GUIStyle _style;

        public TraversalSettings Settings => settings;
        /// <summary>Przeskok albo wspinanie w toku.</summary>
        public bool Busy => _busy;

        public void Configure(PlayerInputReader reader, PlayerMotor playerMotor, LookController lookController, Equipment playerEquipment,
            PlayerVitals playerVitals, WeaponHandler weaponHandler, PocketInteraction pocketInteraction, BackpackHandling backpackHandling)
        {
            input = reader; motor = playerMotor; look = lookController; equipment = playerEquipment; vitals = playerVitals;
            handler = weaponHandler; pockets = pocketInteraction; backpack = backpackHandling;
        }

        private void Start()
        {
            _drag = GetComponent<PackDrag>();
            _rope = GetComponent<RopeInteraction>();
            _wounds = GetComponent<PlayerWounds>();
            _controller = GetComponent<CharacterController>();
        }

        private float Load => motor != null ? Mathf.Max(0f, motor.LoadRatio) : 0f;

        private ItemInstance WornBackpack()
        {
            if (equipment == null) return null;
            foreach (var item in equipment.Items) if (item.Definition is BackpackDefinition) return item;
            return null;
        }

        private void Update()
        {
            if (input == null || motor == null) return;
            float dt = Time.deltaTime;
            _messageTimer -= dt;
            _throwTimer -= dt;
            TrackLanding();

            bool throwOffer = _throwTimer > 0f && WornBackpack() != null && !_busy;
            if (backpack != null) backpack.Suspend(this, throwOffer);
            // B przed płotem przerzuca plecak (także bez wcześniejszej spacji). Ten skrypt działa przed BackpackHandling,
            // więc wstrzymanie zdejmowania plecaka obowiązuje już w tej klatce i rzucony plecak nie wraca od razu na plecy.
            if (input.BackpackPressedThisFrame && (throwOffer || TryAimThrow())) { ThrowPack(); return; }

            if (_busy || !input.JumpPressedThisFrame) return;
            if (motor.ExternalControl || motor.MovementLocked || input.MenuOpen || input.UiCursor) return;
            if (motor.Prone) { motor.SetStance(Stance.Crouch); return; }
            if (!motor.Grounded) return;

            var probe = Probe();
            var kind = ObstacleMath.Classify(probe, Load, WornBackpack()?.Definition is BackpackDefinition { Large: true }, settings);
            switch (kind)
            {
                case TraversalKind.None:
                    if (motor.Crouched) motor.SetStance(Stance.Stand);
                    else if (_drag == null || !_drag.Dragging) motor.RequestJump();
                    return;
                case TraversalKind.TooHigh:
                    Show("Za wysoko, żeby sięgnąć krawędzi");
                    return;
                case TraversalKind.TooHeavy:
                    bool large = WornBackpack()?.Definition is BackpackDefinition { Large: true };
                    if (probe.Depth < settings.ThinMax && WornBackpack() != null)
                    {
                        _throwTimer = 5f;
                        _throwTarget = ThrowPoint(probe);
                        _throwHeight = probe.Height;
                        Show(large ? "Z dużym plecakiem nie przejdziesz górą. B: przerzuć plecak na drugą stronę" : "Za ciężko, żeby przejść górą. B: przerzuć plecak na drugą stronę", 5f);
                    }
                    else Show(large ? "Z dużym plecakiem się nie wespniesz. Zdejmij go (B)" : "Za ciężko, żeby się wspiąć. Odłóż część rzeczy");
                    return;
            }
            if (_drag != null && _drag.Dragging) { Show("Najpierw załóż plecak (B) albo go zostaw (G)"); return; }
            if (backpack != null && backpack.State != BackpackState.None) { Show("Ręce zajęte plecakiem"); return; }
            if (pockets != null && (pockets.Busy || (ObstacleMath.NeedsBothHands(kind) && pockets.Held != null && !pockets.HoldsTool)))
            {
                Show("Ręce zajęte: schowaj to, co trzymasz");
                return;
            }
            StartCoroutine(Traverse(kind, probe));
        }

        // --- Pomiar przeszkody ---

        private Vector3 Forward()
        {
            float yaw = look != null ? look.State.AimYaw : transform.eulerAngles.y;
            return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        }

        private static bool Ray(Vector3 from, Vector3 dir, float length, out RaycastHit hit, Transform self)
        {
            var hits = Physics.RaycastAll(from, dir, length, ~0, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(self)) continue;
                var body = h.collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                if (h.distance < best) { best = h.distance; hit = h; }
            }
            return best < float.MaxValue;
        }

        private ObstacleProbe Probe()
        {
            var p = new ObstacleProbe { LandHeight = float.NaN };
            var feet = transform.position;
            var fwd = Forward();
            float reach = settings.ProbeDistance + (_controller != null ? _controller.radius : 0.3f);
            float d = float.MaxValue;
            foreach (float h in new[] { 0.4f, 0.8f, 1.2f, 1.6f, 2.0f })
                if (Ray(feet + Vector3.up * h, fwd, reach, out var hit, transform)) d = Mathf.Min(d, hit.distance);
            if (d == float.MaxValue) return p;
            p.Found = true;
            p.Distance = d;
            // Ściana ponad zasięgiem rąk tuż za przednią krawędzią: za wysoko.
            if (Ray(feet + Vector3.up * (settings.ClimbMax + 0.15f), fwd, d + 0.35f, out _, transform)) { p.WallAbove = true; p.Height = settings.ClimbMax + 0.15f; return p; }
            float top = settings.ClimbMax + 0.25f;
            if (!Ray(feet + fwd * (d + 0.03f) + Vector3.up * top, Vector3.down, top + 0.5f, out var topHit, transform)) { p.Found = false; return p; }
            p.Height = topHit.point.y - feet.y;
            if (p.Height < settings.MinHeight) return p;
            // Grubość: gdzie kończy się wierzch.
            p.Depth = 1.2f;
            for (float x = 0.18f; x <= 1.2f; x += 0.1f)
            {
                bool onTop = Ray(feet + fwd * (d + x) + Vector3.up * (p.Height + 0.3f), Vector3.down, 0.55f, out var h2, transform)
                    && h2.point.y - feet.y > p.Height - 0.25f;
                if (!onTop) { p.Depth = x - 0.05f; break; }
            }
            if (p.Depth < settings.ThinMax && Ray(feet + fwd * (d + p.Depth + 0.45f) + Vector3.up * (p.Height + 0.3f), Vector3.down, p.Height + 6f, out var land, transform))
                p.LandHeight = land.point.y - feet.y;
            return p;
        }

        private bool HasRoom(Vector3 feet, float height)
        {
            const float r = 0.3f * 0.95f;
            var bottom = feet + Vector3.up * (r + 0.05f);
            var top = feet + Vector3.up * Mathf.Max(r + 0.06f, height - r);
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, _overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (_overlap[i].transform.IsChildOf(transform)) continue;
                var body = _overlap[i].attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                return false;
            }
            return true;
        }

        // --- Wykonanie ---

        private IEnumerator Traverse(TraversalKind kind, ObstacleProbe p)
        {
            var feet = transform.position;
            var fwd = Forward();
            bool thin = kind == TraversalKind.Vault || kind == TraversalKind.ClimbOver;
            float radius = _controller != null ? _controller.radius : 0.3f;
            var rise = feet + fwd * Mathf.Max(0f, p.Distance - radius) + Vector3.up * (p.Height + 0.05f);
            Vector3 end;
            bool crouchAtEnd = false;
            if (thin)
            {
                float land = float.IsNaN(p.LandHeight) ? -6f : p.LandHeight;
                // Wysoki skok w dół: postać zsuwa się po drugiej stronie i spada (upadek liczy TrackLanding).
                float endHeight = p.Height - land > 1.3f ? p.Height - 1.0f : land;
                end = feet + fwd * (p.Distance + p.Depth + radius + 0.1f) + Vector3.up * endHeight;
                if (!HasRoom(end, motor.Settings.CrouchHeight)) { Show("Po drugiej stronie nie ma miejsca"); yield break; }
            }
            else
            {
                end = feet + fwd * (p.Distance + Mathf.Min(0.5f, p.Depth * 0.5f)) + Vector3.up * p.Height;
                if (!HasRoom(end, motor.Settings.StandHeight))
                {
                    if (!HasRoom(end, motor.Settings.CrouchHeight)) { Show("Na górze nie ma miejsca"); yield break; }
                    crouchAtEnd = true;
                }
            }

            _busy = true;
            motor.ExternalControl = true;
            motor.StanceLocked = true;
            bool hands = ObstacleMath.NeedsBothHands(kind);
            bool slung = hands && Sling(true);
            float duration = ObstacleMath.Duration(kind, Load, settings);
            float riseShare = kind == TraversalKind.Vault ? 0.35f : kind == TraversalKind.MantleLow ? 0.5f : 0.6f;
            if (crouchAtEnd) motor.SetStance(Stance.Crouch);
            NoiseBus.Emit(feet, hands ? 7f : 5f, kind == TraversalKind.ClimbOver ? "przechodzenie przez płot" : hands ? "wspinanie" : "przeskok");
            if (hands && vitals != null) vitals.Model.AddModifier(_effort, VitalChannels.HeartRateOffset, 12f, 8f);

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                motor.Teleport(ObstacleMath.Path(feet, rise, end, riseShare, t / duration));
                yield return null;
            }
            motor.Teleport(end);

            motor.ExternalControl = false;
            motor.StanceLocked = false;
            if (slung) Sling(false);
            // Zeskok z zawieszenia po drugiej stronie płotu liczy się od miejsca, gdzie postać puściła krawędź.
            _airborne = true;
            _peak = end.y;
            _busy = false;
        }

        /// <summary>Broń na pas (obie ręce wolne) albo z powrotem. Zwraca, czy coś zmieniono.</summary>
        private bool Sling(bool slung)
        {
            if (handler == null) return false;
            if (slung && handler.SlingWeight > 0.95f) return false; // już na pasie
            if (!slung && pockets != null && pockets.HoldsTool) { pockets.AdoptSling(); return true; }
            handler.SetSlingTarget(slung ? 1f : 0f);
            handler.SetRightHandTarget(slung ? 0f : 1f);
            handler.SetAnchorTargets(slung ? 0f : 1f, slung ? 0f : 1f);
            return true;
        }

        private Vector3 ThrowPoint(ObstacleProbe p) =>
            transform.position + Forward() * (p.Distance + p.Depth + 0.6f) + Vector3.up * (p.Height + 0.4f);

        /// <summary>B przy płocie bez wcześniejszej spacji: jest cienka przeszkoda przed sobą, więc cel rzutu po drugiej stronie.</summary>
        private bool TryAimThrow()
        {
            if (_busy || WornBackpack() == null || !motor.Grounded || motor.Prone || motor.ExternalControl || input.MenuOpen || input.UiCursor) return false;
            if (_drag != null && _drag.Dragging) return false;
            if (backpack != null && backpack.State != BackpackState.None) return false;
            var probe = Probe();
            if (!ObstacleMath.CanThrowPackOver(probe, settings)) return false;
            _throwTarget = ThrowPoint(probe);
            _throwHeight = probe.Height;
            return true;
        }

        private void ThrowPack()
        {
            _throwTimer = 0f;
            // Wstrzymanie BackpackHandling zostaje do następnej klatki: inaczej to samo wciśnięcie B podniosłoby
            // rzucony plecak z powrotem (leży w zasięgu rąk) i założyło go na plecy.
            if (backpack != null) backpack.Suspend(this, true);
            var pack = WornBackpack();
            if (pack == null || (pockets != null && pockets.Busy)) return;
            if (!equipment.TakeOff(pack)) return;
            var start = transform.position + Vector3.up * Mathf.Max(1.6f, _throwHeight + 0.35f) + Forward() * 0.1f;
            var world = WorldItem.Spawn(pack, start, transform.rotation, equipment.GreyboxMaterial,
                velocity: (_throwTarget - start).normalized * 3.5f + Vector3.up * 2f);
            if (world == null) return;
            NoiseBus.Emit(_throwTarget, 6f, "przerzucony plecak");
            Show("Plecak po drugiej stronie. Spacja: przejdź, potem B przy plecaku: załóż", 4f);
        }

        // --- Upadek ---

        private void TrackLanding()
        {
            if (motor.ExternalControl || (_rope != null && _rope.HandlesFall)) { _airborne = false; return; }
            float y = transform.position.y;
            if (!motor.Grounded)
            {
                if (!_airborne) { _airborne = true; _peak = y; }
                else _peak = Mathf.Max(_peak, y);
                return;
            }
            if (!_airborne) return;
            _airborne = false;
            float drop = _peak - y;
            if (drop < settings.NoisyLanding) return;
            float threshold = ObstacleMath.HardLandingHeight(Load, settings);
            string wound = ObstacleMath.LandingWound(drop, threshold);
            NoiseBus.Emit(transform.position, wound != null ? 12f : 6f, "lądowanie");
            if (wound == null) return;
            Show(wound == "bruise" ? $"Twarde lądowanie z {drop:0.0} m." : $"Bardzo twarde lądowanie z {drop:0.0} m.", 4f);
            if (_wounds != null) _wounds.Inflict(wound, PlayerWounds.RandomLeg());
            if (vitals != null) vitals.Model.AddModifier(_effort, VitalChannels.HeartRateOffset, wound == "bruise" ? 20f : 35f, 10f);
        }

        private void Show(string text, float seconds = 2.5f) { _message = text; _messageTimer = seconds; }

        private void OnDisable()
        {
            if (backpack != null) backpack.Suspend(this, false);
            if (_busy && motor != null) { motor.ExternalControl = false; motor.StanceLocked = false; _busy = false; }
        }

        private void OnGUI()
        {
            if (_messageTimer <= 0f || string.IsNullOrEmpty(_message)) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            GUI.Label(new Rect(0, Screen.height * 0.59f, Screen.width, 24), _message, _style);
        }
    }
}
