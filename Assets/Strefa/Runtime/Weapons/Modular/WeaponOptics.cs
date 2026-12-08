using System;
using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Mounting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Weapons
{
    /// <summary>Punkty części optycznych (w układzie części).</summary>
    public static class OpticsAnchors
    {
        /// <summary>Wylot wiązki lasera (+Z = kierunek wiązki).</summary>
        public const string LaserEmitter = "LaserEmitter";
        /// <summary>Kropka kolimatora na osi optycznej (na przedniej szybce).</summary>
        public const string Reticle = "Reticle";
        /// <summary>Okular lunety (tu jest obraz z obiektywu), +Z do przodu.</summary>
        public const string ScopeEyepiece = "ScopeEyepiece";
        /// <summary>Obiektyw lunety (stąd patrzy kamera obrazu w obrazie).</summary>
        public const string ScopeObjective = "ScopeObjective";
    }

    /// <summary>Laser na szynie: widzialny (czerwona kropka) albo podczerwień (widać tylko w podglądzie IR, klawisz N).</summary>
    [Serializable]
    public sealed class LaserComponent : ItemComponent
    {
        public bool Infrared;
        public Color Color = new Color(1f, 0.1f, 0.05f);
        [Min(1f)] public float Range = 120f;
    }

    /// <summary>Kolimator: czerwona kropka na osi optycznej w otwartym tubusie (cel widać przez tubus).</summary>
    [Serializable]
    public sealed class ReflexSightComponent : ItemComponent
    {
        public Color DotColor = new Color(1f, 0.08f, 0.05f);
        [Tooltip("Średnica kropki (m) na szybce.")]
        public float DotSize = 0.0011f;
    }

    /// <summary>Luneta: obraz w obrazie. Na okularze obraz z kamery przy obiektywie, powiększony; reszta ekranu bez zmian.</summary>
    [Serializable]
    public sealed class ScopeComponent : ItemComponent
    {
        [Min(1f)] public float Magnification = 4f;
        [Tooltip("Promień widocznego obrazu na okularze (m).")]
        public float EyepieceRadius = 0.016f;
        [Min(64)] public int Resolution = 512;
    }

    /// <summary>Laser zbudowany na broni.</summary>
    public sealed class BuiltLaser
    {
        public LaserComponent Laser;
        public Transform Emitter;
        public LineRenderer Beam;
        public Transform Dot;
        public string Name;
    }

    /// <summary>Luneta zbudowana na broni.</summary>
    public sealed class BuiltScope
    {
        public ScopeComponent Scope;
        public Camera Camera;
        public RenderTexture Texture;
        public Renderer Lens;
        public Material LensMaterial;
        public Transform Eyepiece;
        public string Name;
    }

    /// <summary>Lasery, kolimatory i lunety z części broni (siatki i obiekty). Przebudowa razem z bronią.</summary>
    public sealed class WeaponOpticsSet
    {
        public readonly List<BuiltLaser> Lasers = new List<BuiltLaser>();
        public readonly List<BuiltScope> Scopes = new List<BuiltScope>();
        public readonly List<string> Sights = new List<string>();
    }

    public static class WeaponOpticsBuilder
    {
        public const string RootName = "Optics";
        public static readonly Color DarkGlass = new Color(0.04f, 0.05f, 0.07f);
        private static readonly Dictionary<Color, Material> Unlits = new Dictionary<Color, Material>();
        private static Material _beam;

        public static WeaponOpticsSet Build(Transform weapon, List<PlacedPart> layout, Vector3 offset)
        {
            var set = new WeaponOpticsSet();
            var old = weapon.Find(RootName);
            if (old != null)
            {
                foreach (var cam in old.GetComponentsInChildren<Camera>(true))
                    if (cam.targetTexture != null) { var rt = cam.targetTexture; cam.targetTexture = null; Kill(rt); }
                old.SetParent(null, false);
                Kill(old.gameObject);
            }
            Transform root = null;
            Transform Root()
            {
                if (root != null) return root;
                root = new GameObject(RootName).transform;
                root.SetParent(weapon, false);
                return root;
            }
            Transform Point(PlacedPart p, PartAnchor a, string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(Root(), false);
                t.localPosition = p.TransformPoint(a.Position) + offset;
                t.localRotation = p.Rotation * a.Rotation;
                return t;
            }

            foreach (var p in layout)
            {
                var laser = p.Definition.FindComponent<LaserComponent>();
                if (laser != null && p.Definition.TryGetAnchor(OpticsAnchors.LaserEmitter, out var emitter))
                    set.Lasers.Add(BuildLaser(Point(p, emitter, p.Definition.Id + "_laser"), laser, p.Definition.DisplayName));

                var reflex = p.Definition.FindComponent<ReflexSightComponent>();
                if (reflex != null && p.Definition.TryGetAnchor(OpticsAnchors.Reticle, out var reticle))
                {
                    var t = Point(p, reticle, p.Definition.Id + "_dot");
                    var dot = new GameObject("Dot");
                    dot.transform.SetParent(t, false);
                    dot.transform.localScale = Vector3.one * reflex.DotSize;
                    dot.AddComponent<MeshFilter>().sharedMesh = StrapMeshBuilder.Disk(0.5f, 12);
                    var r = dot.AddComponent<MeshRenderer>();
                    r.sharedMaterial = Unlit(reflex.DotColor);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    set.Sights.Add(p.Definition.DisplayName);
                }

                var scope = p.Definition.FindComponent<ScopeComponent>();
                if (scope != null && p.Definition.TryGetAnchor(OpticsAnchors.ScopeEyepiece, out var eyepiece)
                    && p.Definition.TryGetAnchor(OpticsAnchors.ScopeObjective, out var objective))
                    set.Scopes.Add(BuildScope(Point(p, eyepiece, p.Definition.Id + "_eyepiece"), Point(p, objective, p.Definition.Id + "_objective"),
                        scope, p.Definition.DisplayName));
            }
            return set;
        }

        private static BuiltLaser BuildLaser(Transform emitter, LaserComponent laser, string name)
        {
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(emitter, false);
            var beam = beamGo.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = 0.0012f;
            beam.endWidth = 0.004f;
            beam.numCapVertices = 0;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.sharedMaterial = BeamMaterial();
            beam.enabled = false;

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Dot";
            var col = dot.GetComponent<Collider>();
            col.enabled = false;
            Kill(col);
            dot.transform.SetParent(emitter, false);
            var r = dot.GetComponent<Renderer>();
            r.sharedMaterial = Unlit(laser.Color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot.SetActive(false);
            return new BuiltLaser { Laser = laser, Emitter = emitter, Beam = beam, Dot = dot.transform, Name = name };
        }

        private static BuiltScope BuildScope(Transform eyepiece, Transform objective, ScopeComponent scope, string name)
        {
            var lens = new GameObject("Lens");
            lens.transform.SetParent(eyepiece, false);
            lens.AddComponent<MeshFilter>().sharedMesh = StrapMeshBuilder.Disk(scope.EyepieceRadius, 40);
            var r = lens.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mat = new Material(Unlit(Color.white)) { name = "ScopeLens" };
            SetColor(mat, DarkGlass);
            r.sharedMaterial = mat;

            // Krzyż siatki tuż przed obrazem (od strony oka), cienkie czarne kreski i grubsze na brzegach.
            var reticle = new MeshData();
            float R = scope.EyepieceRadius;
            reticle.Box(new Vector3(0f, 0f, -0.0004f), Vector3.right * R, Vector3.up * 0.00007f, Vector3.forward * 0.0001f);
            reticle.Box(new Vector3(0f, 0f, -0.0004f), Vector3.right * 0.00007f, Vector3.up * R, Vector3.forward * 0.0001f);
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down })
            {
                var side = new Vector3(Mathf.Abs(d.y), Mathf.Abs(d.x), 0f);
                reticle.Box(d * R * 0.7f + Vector3.back * 0.0005f, d * R * 0.3f, side * 0.00035f, Vector3.forward * 0.0001f);
            }
            var cross = new GameObject("Reticle");
            cross.transform.SetParent(eyepiece, false);
            cross.AddComponent<MeshFilter>().sharedMesh = reticle.ToMesh("ScopeReticle");
            var cr = cross.AddComponent<MeshRenderer>();
            cr.sharedMaterial = Unlit(Color.black);
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var camGo = new GameObject("ScopeCamera");
            camGo.transform.SetParent(objective, false);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            cam.fieldOfView = 10f;
            cam.aspect = 1f;
            return new BuiltScope { Scope = scope, Camera = cam, Lens = r, LensMaterial = mat, Eyepiece = eyepiece, Name = name };
        }

        /// <summary>Kąt widzenia kamery lunety: krążek okularu o promieniu r widziany z odległości d ma kąt 2·atan(r/d); luneta pokazuje go powiększony.</summary>
        public static float ScopeFov(float eyepieceRadius, float eyeDistance, float magnification)
        {
            float half = Mathf.Atan(eyepieceRadius / Mathf.Max(0.005f, eyeDistance));
            return 2f * Mathf.Atan(Mathf.Tan(half) / Mathf.Max(1f, magnification)) * Mathf.Rad2Deg;
        }

        public static Material Unlit(Color c)
        {
            if (Unlits.TryGetValue(c, out var m) && m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            m = new Material(shader) { name = $"Unlit_{ColorUtility.ToHtmlStringRGB(c)}" };
            SetColor(m, c);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            Unlits[c] = m;
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        public static void SetTexture(Material m, Texture t)
        {
            m.mainTexture = t;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        }

        private static Material BeamMaterial()
        {
            if (_beam != null) return _beam;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _beam = new Material(shader) { name = "LaserBeam" };
            return _beam;
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }
    }

    /// <summary>
    /// Działanie optyki broni w grze: lasery (J włącza / wyłącza, kropka w miejscu trafienia promienia; laser IR widać
    /// tylko w podglądzie IR, klawisz N) i lunety (kamera przy obiektywie renderuje do tekstury na okularze tylko
    /// w trakcie celowania; kąt kamery z odległości oka od okularu i powiększenia, główna kamera bez zmian).
    /// </summary>
    [RequireComponent(typeof(ModularWeapon))]
    public sealed class WeaponOptics : MonoBehaviour
    {
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Od jakiego stopnia celowania luneta pokazuje obraz.")]
        [Range(0f, 1f)] public float ScopeFromAds = 0.6f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private WeaponHandler _handler;
        private Camera _main;
        private GUIStyle _style;

        /// <summary>Lasery włączone (J).</summary>
        public bool LasersOn { get; set; }
        /// <summary>Podgląd w podczerwieni (N): widać laser IR, obraz zielony.</summary>
        public bool InfraredView { get; set; }

        public void Configure(ModularWeapon modular) => weapon = modular;

        private void Awake() { if (weapon == null) weapon = GetComponent<ModularWeapon>(); }

        private void Start() => _handler = GetComponentInParent<WeaponHandler>();

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.jKey.wasPressedThisFrame) LasersOn = !LasersOn;
                if (k.nKey.wasPressedThisFrame) InfraredView = !InfraredView;
            }
            WriteOverlay();
        }

        private void LateUpdate()
        {
            var optics = weapon != null ? weapon.Optics : null;
            if (optics == null) return;
            foreach (var l in optics.Lasers) UpdateLaser(l);
            if (_main == null || !_main.isActiveAndEnabled) _main = Camera.main;
            float ads = _handler != null ? _handler.AdsWeight : 0f;
            foreach (var s in optics.Scopes) UpdateScope(s, ads);
        }

        private void UpdateLaser(BuiltLaser l)
        {
            if (l.Emitter == null) return;
            bool visible = LasersOn && (!l.Laser.Infrared || InfraredView);
            if (!visible)
            {
                if (l.Beam != null) l.Beam.enabled = false;
                if (l.Dot != null) l.Dot.gameObject.SetActive(false);
                return;
            }
            Vector3 from = l.Emitter.position, dir = l.Emitter.forward;
            bool hit = Cast(from, dir, l.Laser.Range, out var point);
            Vector3 to = hit ? point : from + dir * l.Laser.Range;
            var c = l.Laser.Color;
            // Wiązkę widzialnego lasera ledwo widać (kropka jest ważna), w podglądzie IR wiązka świeci.
            float alpha = l.Laser.Infrared ? 0.55f : 0.12f;
            l.Beam.enabled = true;
            l.Beam.SetPosition(0, from);
            l.Beam.SetPosition(1, to);
            l.Beam.startColor = new Color(c.r, c.g, c.b, alpha);
            l.Beam.endColor = new Color(c.r, c.g, c.b, alpha * 0.4f);
            l.Dot.gameObject.SetActive(hit);
            if (hit)
            {
                l.Dot.position = point - dir * 0.002f;
                float d = Vector3.Distance(from, point);
                l.Dot.localScale = Vector3.one * (0.005f + d * 0.0012f) / Mathf.Max(0.0001f, l.Emitter.lossyScale.x);
            }
        }

        private bool Cast(Vector3 from, Vector3 dir, float range, out Vector3 point)
        {
            point = default;
            int n = Physics.RaycastNonAlloc(from, dir, _hits, range, ~0, QueryTriggerInteraction.Ignore);
            var own = transform.root;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(own)) continue;
                if (h.distance < best) { best = h.distance; point = h.point; }
            }
            return best < float.MaxValue;
        }

        private void UpdateScope(BuiltScope s, float ads)
        {
            if (s.Camera == null) return;
            bool on = ads >= ScopeFromAds && _main != null;
            if (on && s.Texture == null)
            {
                s.Texture = new RenderTexture(s.Scope.Resolution, s.Scope.Resolution, 16) { name = "ScopeView" };
                s.Camera.targetTexture = s.Texture;
            }
            s.Camera.enabled = on;
            if (on)
            {
                float d = Vector3.Distance(_main.transform.position, s.Eyepiece.position);
                s.Camera.fieldOfView = WeaponOpticsBuilder.ScopeFov(s.Scope.EyepieceRadius, d, s.Scope.Magnification);
                s.Camera.aspect = 1f;
                WeaponOpticsBuilder.SetTexture(s.LensMaterial, s.Texture);
                WeaponOpticsBuilder.SetColor(s.LensMaterial, Color.white);
            }
            else
            {
                WeaponOpticsBuilder.SetTexture(s.LensMaterial, null);
                WeaponOpticsBuilder.SetColor(s.LensMaterial, WeaponOpticsBuilder.DarkGlass);
            }
        }

        private void OnDisable()
        {
            var optics = weapon != null ? weapon.Optics : null;
            if (optics == null) return;
            foreach (var s in optics.Scopes) if (s.Camera != null) s.Camera.enabled = false;
        }

        private void OnGUI()
        {
            if (!InfraredView) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = new Color(0.6f, 1f, 0.6f) } };
            var old = GUI.color;
            GUI.color = new Color(0.1f, 0.9f, 0.2f, 0.22f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(20f, Screen.height - 60f, 400f, 22f), "Podgląd IR (N): widać laser podczerwieni", _style);
        }

        private void WriteOverlay()
        {
            var optics = weapon != null ? weapon.Optics : null;
            if (optics == null || (optics.Lasers.Count == 0 && optics.Scopes.Count == 0 && optics.Sights.Count == 0)) return;
            var parts = new List<string>();
            foreach (var l in optics.Lasers) parts.Add($"{l.Name}{(l.Laser.Infrared ? " (IR)" : "")}");
            foreach (var s in optics.Sights) parts.Add(s);
            foreach (var s in optics.Scopes) parts.Add($"{s.Name} {s.Scope.Magnification:0}×");
            DebugOverlay.SetLine("Optyka (J laser, N podgląd IR)",
                $"{string.Join(", ", parts)}; lasery {(LasersOn ? "włączone" : "wyłączone")}{(InfraredView ? ", podgląd IR" : "")}");
        }
    }
}
