using System;
using System.Collections.Generic;
using System.Text;
using Strefa.Debugging;
using Strefa.Devices;
using Strefa.Inventory;
using Strefa.Mounting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Weapons
{
    /// <summary>
    /// Broń złożona z podzespołów (<see cref="DeviceAssembly"/>). Z drzewa części składa modele,
    /// ustawia punkty <see cref="WeaponRig"/> (wylot, oko, chwyty, magazynek) i przekazuje parametry
    /// (masa i jej rozkład, odrzut, ergonomia). Każdy strzał brudzi i zużywa podzespoły.
    /// Klawisze testowe: F4 następna konfiguracja, F5 czyszczenie, F2 brud +25%, Shift+F2 zużycie +20%.
    /// </summary>
    [RequireComponent(typeof(WeaponRig))]
    public sealed class ModularWeapon : MonoBehaviour
    {
        public const string PartsRootName = WeaponVisuals.PartsRootName;

        [SerializeField] private WeaponRig rig;
        [SerializeField] private List<DevicePreset> presets = new List<DevicePreset>();
        [SerializeField] private int presetIndex;
        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material accentMaterial;
        [SerializeField] private bool debugKeys = true;
        [SerializeReference] private ItemInstance root;

        private DeviceAssembly _assembly;
        private bool _custom;
        private float _dirtRate = 1f;

        /// <summary>Zmiana konfiguracji albo stanu części (dla systemu zacięć: ponowne losowanie).</summary>
        public event Action Changed;

        public DeviceAssembly Assembly => _assembly ??= root != null ? new DeviceAssembly(root) : null;
        public IReadOnlyList<DevicePreset> Presets => presets;
        public string PresetName => _custom ? "własna" : presetIndex >= 0 && presetIndex < presets.Count && presets[presetIndex] != null
            ? presets[presetIndex].DisplayName : "własna";
        public float Ergonomics { get; private set; } = 50f;
        public float Reliability { get; private set; } = 1f;
        public float DirtRate => _dirtRate;
        public IReadOnlyList<string> LastErrors => _errors;
        private readonly List<string> _errors = new List<string>();
        private List<MountedLight> _lights = new List<MountedLight>();

        /// <summary>Lasery, kolimatory i lunety (po ostatniej przebudowie).</summary>
        public WeaponOpticsSet Optics { get; private set; }

        /// <summary>Latarki przypięte opaskami (po ostatniej przebudowie).</summary>
        public IReadOnlyList<MountedLight> Lights => _lights;

        /// <summary>Część, do której można przypinać opaskami (np. łoże), i jej odcinki.</summary>
        public bool TryGetStrapHost(out ItemInstance host, out IReadOnlyList<StrapZone> zones)
        {
            host = null; zones = null;
            if (Assembly == null || !WeaponStrapMounts.TryGetHost(Assembly.Layout(), out var placed)) return false;
            host = placed.Item;
            zones = placed.Definition.StrapZones;
            return true;
        }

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
            _custom = false;
            _errors.Clear();
            var built = presets[presetIndex] != null ? presets[presetIndex].Build(_errors) : null;
            foreach (var e in _errors) Debug.LogWarning($"[Strefa] {e}");
            if (built == null) return false;
            ApplyAmmo(presets[presetIndex]);
            ApplyHandling(presets[presetIndex]);
            SetAssembly(built.Root);
            return true;
        }

        private WeaponDefinition _baseDefinition;

        /// <summary>Wspólna definicja broni (bez osobnego strojenia konfiguracji).</summary>
        public WeaponDefinition BaseDefinition
        {
            get
            {
                if (rig == null) rig = GetComponent<WeaponRig>();
                if (_baseDefinition == null && rig != null) _baseDefinition = rig.Definition;
                return _baseDefinition;
            }
        }

        /// <summary>Osobne strojenie konfiguracji (odrzut, kołysanie, chwyty), jeśli je ma; inaczej wspólne.</summary>
        public void ApplyHandling(DevicePreset preset)
        {
            var baseDef = BaseDefinition;
            if (rig == null || baseDef == null) return;
            rig.Definition = baseDef.HandlingFor(preset != null ? preset.DisplayName : null);
        }

        /// <summary>Bieżąca konfiguracja (null = własna).</summary>
        public DevicePreset CurrentPreset => !_custom && presetIndex >= 0 && presetIndex < presets.Count ? presets[presetIndex] : null;
        public int PresetIndex => presetIndex;

        /// <summary>Kaliber, pojemność i wygląd magazynka z konfiguracji (przeładowanie dopasowuje amunicję, gdy się zmieniły).</summary>
        private void ApplyAmmo(DevicePreset preset)
        {
            if (rig == null) rig = GetComponent<WeaponRig>();
            if (rig == null || preset == null) return;
            rig.Caliber = preset.Caliber ?? "";
            rig.CaliberName = preset.CaliberName ?? "";
            rig.MagazineCapacity = preset.MagazineCapacity;
            rig.FireModes = new List<FireMode>(preset.FireModes ?? new List<FireMode>());
            rig.CyclicRate = preset.CyclicRate;
            rig.BurstLength = preset.BurstLength;
            rig.RefreshFireModes();
            if (rig.Magazine == null || preset.MagazineCapacity <= 0) return;
            var filter = rig.Magazine.GetComponent<MeshFilter>();
            var renderer = rig.Magazine.GetComponent<MeshRenderer>();
            if (filter == null) filter = rig.Magazine.gameObject.AddComponent<MeshFilter>();
            if (renderer == null)
            {
                renderer = rig.Magazine.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = bodyMaterial;
            }
            filter.sharedMesh = preset.MagazineMesh;
            renderer.enabled = preset.MagazineMesh != null;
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

            var offset = ButtOffset(layout);

            BuildVisuals(layout, offset);
            PlacePoints(layout, offset);
            _lights = WeaponStrapMounts.Build(transform, transform.Find(PartsRootName), layout, offset, bodyMaterial);
            _lights.AddRange(RailLights.Build(transform, layout, offset));
            Optics = WeaponOpticsBuilder.Build(transform, layout, offset);
            ApplyStats(assembly.Stats(), layout, offset);
            Changed?.Invoke();
        }

        /// <summary>Przesunięcie układu części tak, żeby stopka kolby była w z = 0.</summary>
        public static Vector3 ButtOffset(List<PlacedPart> layout)
        {
            float buttZ = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Butt, out var butt, out _) ? butt.z : 0f;
            return new Vector3(0f, 0f, -buttZ);
        }

        /// <summary>Wszystkie wymagane części są (bez nich broń nie strzela).</summary>
        public bool IsComplete => Assembly == null || Assembly.MissingRequired().Count == 0;
        public Material BodyMaterial => bodyMaterial;
        public Material AccentMaterial => accentMaterial;

        /// <summary>Broń zmieniona u rusznikarza: nazwa konfiguracji „własna”, F4 nadal przełącza gotowe.</summary>
        public void MarkCustom() => _custom = true;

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

        private void BuildVisuals(List<PlacedPart> layout, Vector3 offset) =>
            WeaponVisuals.Build(transform, layout, offset, bodyMaterial, accentMaterial);

        private void PlacePoints(List<PlacedPart> layout, Vector3 offset)
        {
            if (rig == null) return;
            Place(layout, offset, WeaponAnchors.Muzzle, rig.Muzzle);
            Place(layout, offset, WeaponAnchors.SightEye, rig.SightEye);
            Place(layout, offset, WeaponAnchors.RightGrip, rig.RightGrip);
            if (DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.RightGrip, null, out _, out _, out float rightRadius, out _) && rightRadius > 0f)
                rig.RightGripRadius = rightRadius;
            // Lewa dłoń: chwyt przedni tylko w rozsądnym miejscu (godz. 6–9, w zasięgu), inaczej łoże.
            if (rig.LeftGrip != null && WeaponGrips.TryGetLeftGrip(layout, out var grip, out var gripRot, out float leftRadius))
            {
                rig.LeftGrip.localPosition = grip + offset;
                rig.LeftGrip.localRotation = gripRot;
                // Chwyt przedni: z części na szynie albo pionowy walec chwytu przed prawą dłonią (AUG, MP5K). Pistolet oburącz się nie liczy.
                bool vertical = Mathf.Abs(Vector3.Dot(gripRot * Vector3.up, Vector3.up)) > 0.7f;
                bool ahead = rig.RightGrip == null || grip.z + offset.z - rig.RightGrip.localPosition.z >= SupportGrip.PistolSpan;
                rig.LeftGripIsForegrip = WeaponGrips.HoldsForegrip(layout) || (vertical && ahead && leftRadius > 0f);
                if (leftRadius > 0f) rig.LeftGripRadius = leftRadius;
                // Przód łoża z tej samej części co chwyt (chwyt przedni i dłoń przy gnieździe magazynka nie sięgają dalej).
                rig.LeftGripFrontReach = -1f;
                if (!rig.LeftGripIsForegrip
                    && DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGripFront, null, out var front, out _, out _, out var frontPart)
                    && frontPart.Definition.TryGetAnchor(WeaponAnchors.LeftGrip, out _)
                    && DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.LeftGrip, p => p.Definition == frontPart.Definition, out var own, out _)
                    && (own - grip).sqrMagnitude < 1e-6f)
                    rig.LeftGripFrontReach = Mathf.Max(0f, front.z - grip.z);
            }
            // Broń bez kolby: wirtualny punkt barku (pistolet w wyciągniętych rękach).
            rig.Stockless = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.Shoulder, out var shoulder, out _);
            rig.ShoulderPoint = rig.Stockless ? shoulder + offset : Vector3.zero;
            Place(layout, offset, WeaponAnchors.MagazineGrip, rig.MagazineGrip);
            // Gniazdo magazynka: punkt chwytu z części i magazynek z siatką (broń bez magazynka nie zostawia starego punktu).
            var magRenderer = rig.Magazine != null ? rig.Magazine.GetComponent<MeshRenderer>() : null;
            rig.HasMagazineWell = DeviceAssembly.TryGetAnchor(layout, WeaponAnchors.MagazineGrip, out _, out _)
                                  && magRenderer != null && magRenderer.enabled;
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
                // Rzeczy przypięte opaskami (latarka na łożu) liczą się w środku części, na której wiszą.
                foreach (var mount in StrapMounts.On(p.Item))
                    if (mount.Item != null) m += PartMass(mount.Item.Definition);
                mass += m;
                moment += m * (PartCenter(p) + offset).z;
            }
            rig.MassOverride = mass;
            rig.CenterOfMassOverride = mass > 0f ? moment / mass : 0f;
        }

        /// <summary>Ergonomia 50 = szybkość celowania z definicji broni; 0 = 70%, 100 = 130%.</summary>
        public static float AdsSpeedFromErgonomics(float ergonomics) => Mathf.Lerp(0.7f, 1.3f, Mathf.Clamp01(ergonomics / 100f));

        private static float PartMass(ItemDefinition def)
        {
            foreach (var v in def.Properties.Values)
                if (v.Property != null && v.Property.Id == WeaponStatIds.Mass) return v.Value;
            return 0f;
        }

        private static Vector3 PartCenter(PlacedPart p)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var m in p.Definition.Models)
            {
                if (m.Mesh == null) continue;
                sum += m.Position + m.Rotation * m.Mesh.bounds.center;
                n++;
            }
            return n == 0 ? p.Position : p.TransformPoint(sum / n);
        }

        // ---------- Nakładka ----------

        private readonly StringBuilder _sb = new StringBuilder();

        private void WriteOverlay()
        {
            var assembly = Assembly;
            if (assembly == null || rig == null) return;
            var missing = assembly.MissingRequired();
            DebugOverlay.SetLine("Broń: konfiguracja (F4)",
                $"{PresetName}{(rig.CaliberName.Length > 0 ? $" ({rig.CaliberName}, {rig.EffectiveMagazineCapacity} nab.)" : "")}: {rig.Mass:0.00} kg, {rig.Length:0.00} m, ergonomia {Ergonomics:0}, odrzut {rig.RecoilScale:P0}, niezawodność ×{Reliability:0.00}"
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
