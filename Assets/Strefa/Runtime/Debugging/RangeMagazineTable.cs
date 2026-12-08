using System.Collections.Generic;
using System.Linq;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Stół strzelecki na strzelnicy: po każdej zmianie broni (stojak, F4, rusznikarz) wykłada na blat komplet pełnych magazynków
    /// pasujących do niej (pojemność i kaliber, <see cref="MagazineRules.Matching"/>). Magazynki to zwykłe przedmioty w świecie
    /// (<see cref="WorldItem"/>): bierze się je z blatu do ręki albo do ładownic. Niewzięte magazynki poprzedniej broni znikają.
    /// </summary>
    public sealed class RangeMagazineTable : MonoBehaviour
    {
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Wszystkie rodzaje magazynków do wyboru (z katalogu przedmiotów).")]
        [SerializeField] private List<MagazineDefinition> magazines = new List<MagazineDefinition>();
        [Tooltip("Środek blatu (świat: y = wierzch blatu). Magazynki leżą w rzędzie wzdłuż osi X tego punktu.")]
        [SerializeField] private Transform top;
        [SerializeField, Min(1)] private int count = 5;
        [SerializeField] private float spacing = 0.14f;
        [SerializeField] private Material material;

        private readonly List<WorldItem> _laid = new List<WorldItem>();
        private string _key;

        public void Configure(ModularWeapon modularWeapon, IEnumerable<MagazineDefinition> definitions, Transform tableTop, Material greybox, int perWeapon = 5)
        {
            weapon = modularWeapon;
            magazines = new List<MagazineDefinition>(definitions);
            top = tableTop;
            material = greybox;
            count = Mathf.Max(1, perWeapon);
        }

        /// <summary>Magazynki obecnie leżące na stole (jeszcze niewzięte).</summary>
        public int LaidCount { get { _laid.RemoveAll(w => w == null || !w.isActiveAndEnabled); return _laid.Count; } }

        private void OnEnable() { if (weapon != null) weapon.Changed += Refresh; }
        private void OnDisable() { if (weapon != null) weapon.Changed -= Refresh; }
        // Pierwsza broń: po Start broni (konfiguracja zbudowana w jej Awake/Start).
        private void Start() => Refresh();

        /// <summary>Broń zmieniła się (albo jej część): nowy komplet tylko, gdy zmienił się rodzaj magazynka.</summary>
        public void Refresh()
        {
            if (weapon == null || top == null) return;
            var rig = weapon.GetComponent<WeaponRig>();
            if (rig == null) return;
            int capacity = rig.EffectiveMagazineCapacity;
            string caliber = rig.Caliber;
            string key = $"{weapon.PresetName}|{caliber}|{capacity}";
            if (key == _key) return;
            _key = key;

            ClearLaid();
            var matching = MagazineRules.Matching(magazines, capacity, caliber);
            if (matching.Count == 0)
            {
                DebugOverlay.SetLine("Stół strzelecki", $"brak magazynków do {weapon.PresetName} ({caliber}, {capacity} nab.)");
                return;
            }
            var def = matching[0];
            for (int i = 0; i < count; i++)
            {
                var item = def.CreateItem();
                var at = top.TransformPoint(new Vector3((i - (count - 1) / 2f) * spacing, 0f, 0f));
                // Wygląd jak magazynek w broni; bez niego klocek z rozmiaru przedmiotu.
                var template = rig.Magazine != null && rig.Magazine.GetComponentInChildren<Renderer>() != null ? rig.Magazine : null;
                var world = template != null
                    ? WorldItem.Spawn(item, template.position, template.rotation, material, template)
                    : WorldItem.Spawn(item, at, top.rotation, material);
                if (world == null) continue;
                // Stoi na blacie: spód bryły tuż nad wierzchem, przodem jak stół.
                world.transform.rotation = top.rotation;
                world.transform.position = at + Vector3.up * (0.01f - world.LocalBounds.min.y);
                _laid.Add(world);
            }
            DebugOverlay.SetLine("Stół strzelecki", $"{count} × {def.DisplayName} do {weapon.PresetName}");
        }

        private void ClearLaid()
        {
            foreach (var w in _laid)
                if (w != null && w.isActiveAndEnabled && !w.IsHeld && WorldItem.All.Contains(w)) w.Release();
            _laid.Clear();
        }
    }
}
