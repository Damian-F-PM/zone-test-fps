using System;
using System.Collections.Generic;
using System.Text;
using Strefa.Debugging;
using Strefa.Devices;
using Strefa.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Weapons
{
    /// <summary>
    /// Broń złożona z podzespołów (<see cref="DeviceAssembly"/>). Z drzewa części buduje placeholdery,
    /// ustawia punkty <see cref="WeaponRig"/> (wylot, oko, chwyty, magazynek) i przekazuje parametry
    /// (masa i jej rozkład, odrzut, ergonomia). Każdy strzał brudzi i zużywa podzespoły.
    /// Klawisze testowe: F4 następna konfiguracja, F5 czyszczenie, F2 brud +25%, Shift+F2 zużycie +20%.
    /// </summary>
    [RequireComponent(typeof(WeaponRig))]
    public sealed class ModularWeapon : MonoBehaviour
    {
        public const string PartsRootName = "Parts";

        [SerializeField] private WeaponRig rig;
        [SerializeField] private List<DevicePreset> presets = new List<DevicePreset>();
        [SerializeField] private int presetIndex;
        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material accentMaterial;
        [SerializeField] private bool debugKeys = true;
        [SerializeReference] private ItemInstance root;

        private DeviceAssembly _assembly;
        private float _dirtRate = 1f;

        /// <summary>Zmiana konfiguracji albo stanu części (dla systemu zacięć: ponowne losowanie).</summary>
        public event Action Changed;

        public DeviceAssembly Assembly => _assembly ??= root != null ? new DeviceAssembly(root) : null;
        public IReadOnlyList<DevicePreset> Presets => presets;
        public string PresetName => presetIndex >= 0 && presetIndex < presets.Count && presets[presetIndex] != null
            ? presets[presetIndex].DisplayName : "własna";
        public float Ergonomics { get; private set; } = 50f;
        public float Reliability { get; private set; } = 1f;
        public float DirtRate => _dirtRate;
        public IReadOnlyList<string> LastErrors => _errors;
        private readonly List<string> _errors = new List<string>();

        public void Configure(WeaponRig weaponRig, List<DevicePreset> configurations, Material body, Material accent)
        {
            rig = weaponRig;
            presets = configurations ?? new List<DevicePreset>();
            bodyMaterial = body;
            accentMaterial = accent;
        }

        /// <summary>Składa konfigurację o danym numerze z nowych części i przebudowuje broń.</summary>
        public bool BuildPreset(int index)
        {
            if (presets.Count == 0) return false;
            presetIndex = ((index % presets.Count) + presets.Count) % presets.Count;
            _errors.Clear();
            var built = presets[presetIndex] != null ? presets[presetIndex].Build(_errors) : null;
            foreach (var e in _errors) Debug.LogWarning($"[Strefa] {e}");
            if (built == null) return false;
            SetAssembly(built.Root);
            return true;
        }

        /// <summary>Podmienia całe drzewo części (np. po zmianach w warsztacie) i przebudowuje broń.</summary>
        public void SetAssembly(ItemInstance assemblyRoot)
        {
            root = assemblyRoot;
            _assembly = null;
            Rebuild();
        }

        /// <summary>Po montażu lub demontażu części w <see cref="Assembly"/>.</summary>
        public void Rebuild()
        {
            if (rig == null) rig = GetComponent<WeaponRig>();
            var assembly = Assembly;
            if (assembly == null) return;
            var layout = assembly.Layout();

            float buttZ = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Butt, out var butt, out _) ? butt.z : 0f;
            var offset = new Vector3(0f, 0f, -buttZ);

            BuildVisuals(layout, offset);
            PlacePoints(layout, offset);
            ApplyStats(assembly.Stats(), layout, offset);
            Changed?.Invoke();
        }

        /// <summary>Strzał: brud i zużycie wszystkich podzespołów ze stanem.</summary>
        public void RegisterShot()
        {
            Assembly?.ApplyUse(_dirtRate);
        }

        public void Clean()
        {
            Assembly?.Clean();
            Changed?.Invoke();
        }

        /// <summary>Test: dodaje brud albo zużycie wszystkim częściom ze stanem.</summary>
        public void AddCondition(float dirt, float wear)
        {
            if (Assembly == null) return;
            foreach (var p in Assembly.Layout())
            {
                var s = p.Item.GetState<PartConditionState>();
                if (s == null) continue;
                s.Dirt = Mathf.Clamp01(s.Dirt + dirt);
                s.Wear = Mathf.Clamp01(s.Wear + wear);
            }
            Changed?.Invoke();
        }

        private void Awake()
        {
            if (rig == null) rig = GetComponent<WeaponRig>();
            if (root == null && presets.Count > 0) BuildPreset(presetIndex);
            else if (Assembly != null) ApplyStats(Assembly.Stats(), Assembly.Layout(), Vector3.zero, keepCenterOfMass: true);
        }

        private void Update()
        {
            if (debugKeys) HandleDebugKeys();
            WriteOverlay();
        }

        private void HandleDebugKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f4Key.wasPressedThisFrame) BuildPreset(presetIndex + 1);
            if (k.f5Key.wasPressedThisFrame) Clean();
            if (k.f2Key.wasPressedThisFrame)
            {
                if (k.shiftKey.isPressed) AddCondition(0f, 0.2f);
                else AddCondition(0.25f, 0f);
            }
        }

        // ---------- Budowa ----------

        private void BuildVisuals(List<PlacedPart> layout, Vector3 offset)
        {
            var parts = transform.Find(PartsRootName);
            if (parts == null)
            {
                parts = new GameObject(PartsRootName).transform;
                parts.SetParent(transform, false);
            }
            for (int i = parts.childCount - 1; i >= 0; i--)
            {
                var child = parts.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }

            foreach (var p in layout)
            {
                if (p.Definition.Visuals.Count == 0) continue;
                var go = new GameObject(string.IsNullOrEmpty(p.Path) ? p.Definition.Id : p.Path.Replace('/', '.'));
                go.transform.SetParent(parts, false);
                go.transform.localPosition = p.Position + offset;
                go.transform.localRotation = p.Rotation;
                foreach (var v in p.Definition.Visuals) Box(go.transform, v);
            }
        }

        private void Box(Transform parent, PartVisualBox v)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Box";
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = v.Center;
            go.transform.localRotation = Quaternion.Euler(v.Euler);
            go.transform.localScale = v.Size;
            var r = go.GetComponent<Renderer>();
            var mat = v.Accent && accentMaterial != null ? accentMaterial : bodyMaterial;
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private void PlacePoints(List<PlacedPart> layout, Vector3 offset)
        {
            if (rig == null) return;
            Place(layout, offset, WeaponAnchors.Muzzle, rig.Muzzle);
            Place(layout, offset, WeaponAnchors.SightEye, rig.SightEye);
            Place(layout, offset, WeaponAnchors.RightGrip, rig.RightGrip);
            Place(layout, offset, WeaponAnchors.LeftGrip, rig.LeftGrip);
            Place(layout, offset, WeaponAnchors.MagazineGrip, rig.MagazineGrip);
            Place(layout, offset, WeaponAnchors.MagazineOut, rig.MagazineOut);
            Place(layout, offset, WeaponAnchors.BoltCatch, rig.BoltCatch);
            // Magazynek tylko, gdy siedzi w broni (w trakcie przeładowania jest w dłoni).
            if (rig.Magazine != null && rig.Magazine.parent == transform)
                Place(layout, offset, WeaponAnchors.Magazine, rig.Magazine);
            rig.RebaseMuzzle();
        }

        private static void Place(List<PlacedPart> layout, Vector3 offset, string anchor, Transform target)
        {
            if (target == null || !DeviceAssembly.TryGetAnchor(layout, anchor, out var pos, out var rot)) return;
            target.localPosition = pos + offset;
            target.localRotation = rot;
        }

        private void ApplyStats(PropertyTotals stats, List<PlacedPart> layout, Vector3 offset, bool keepCenterOfMass = false)
        {
            Ergonomics = WeaponStatIds.Get(stats, WeaponStatIds.Ergonomics, 50f);
            Reliability = WeaponStatIds.Get(stats, WeaponStatIds.Reliability, 1f);
            _dirtRate = WeaponStatIds.Get(stats, WeaponStatIds.DirtRate, 1f);
            if (rig == null) return;

            rig.RecoilScale = WeaponStatIds.Get(stats, WeaponStatIds.Recoil, 1f);
            rig.AdsSpeedScale = AdsSpeedFromErgonomics(Ergonomics);
            if (keepCenterOfMass) return;

            float mass = 0f, moment = 0f;
            foreach (var p in layout)
            {
                float m = PartMass(p.Definition);
                mass += m;
                moment += m * (PartCenter(p) + offset).z;
            }
            rig.MassOverride = mass;
            rig.CenterOfMassOverride = mass > 0f ? moment / mass : 0f;
        }

        /// <summary>Ergonomia 50 = szybkość celowania z definicji broni; 0 = 70%, 100 = 130%.</summary>
        public static float AdsSpeedFromErgonomics(float ergonomics) => Mathf.Lerp(0.7f, 1.3f, Mathf.Clamp01(ergonomics / 100f));

        private static float PartMass(PartDefinition def)
        {
            foreach (var v in def.Properties.Values)
                if (v.Property != null && v.Property.Id == WeaponStatIds.Mass) return v.Value;
            return 0f;
        }

        private static Vector3 PartCenter(PlacedPart p)
        {
            if (p.Definition.Visuals.Count == 0) return p.Position;
            Vector3 sum = Vector3.zero;
            foreach (var v in p.Definition.Visuals) sum += v.Center;
            return p.TransformPoint(sum / p.Definition.Visuals.Count);
        }

        // ---------- Nakładka ----------

        private readonly StringBuilder _sb = new StringBuilder();

        private void WriteOverlay()
        {
            var assembly = Assembly;
            if (assembly == null || rig == null) return;
            var missing = assembly.MissingRequired();
            DebugOverlay.SetLine("Broń: konfiguracja (F4)",
                $"{PresetName}: {rig.Mass:0.00} kg, {rig.Length:0.00} m, ergonomia {Ergonomics:0}, odrzut {rig.RecoilScale:P0}, niezawodność ×{Reliability:0.00}"
                + (missing.Count > 0 ? $", BRAK: {string.Join(", ", missing)}" : ""));

            _sb.Clear();
            foreach (var p in assembly.Layout())
            {
                var s = p.Item.GetState<PartConditionState>();
                if (s == null) continue;
                if (_sb.Length > 0) _sb.Append("; ");
                _sb.Append(p.Definition.Label).Append(' ').Append($"b{s.Dirt * 100f:0} z{s.Wear * 100f:0}");
            }
            DebugOverlay.SetLine("Broń: brud/zużycie % (F5 czyść, F2 brud, Shift+F2 zużycie)", _sb.ToString());
        }
    }
}
