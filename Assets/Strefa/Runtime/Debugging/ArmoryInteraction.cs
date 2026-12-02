using System;
using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Gracz przy stanowisku zbrojowni testowej: patrzysz na stanowisko, E otwiera listę (duży opis pod celownikiem),
    /// cyfry wybierają (przy dłuższej liście 0 = następna strona), E albo odwrócenie wzroku zamyka.
    /// Lista blokuje cyfry kieszeni (<see cref="PocketInteraction.ExternalBusy"/>), więc nic się nie gryzie.
    /// </summary>
    public sealed class ArmoryInteraction : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private BackpackHandling backpack;
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Zasięg wzroku do stanowiska (m).")]
        public float Reach = 2.5f;
        [Tooltip("Po tylu sekundach bez patrzenia na stanowisko lista się zamyka.")]
        public float LookAwayClose = 0.4f;

        private readonly struct Option
        {
            public readonly string Label;
            public readonly Func<string> Apply;
            public Option(string label, Func<string> apply) { Label = label; Apply = apply; }
        }

        private ArmoryStation _focus, _open;
        private readonly List<Option> _options = new List<Option>();
        private int _page;
        private float _lookAway, _messageTimer;
        private string _message;
        private bool _setBusy;
        private GUIStyle _style, _hintStyle;

        public ArmoryStation Focus => _focus;
        public ArmoryStation Open => _open;
        public IReadOnlyList<string> OptionLabels { get { var l = new List<string>(); foreach (var o in _options) l.Add(o.Label); return l; } }

        public void Configure(PlayerInputReader reader, Transform eyePoint, PocketInteraction pocketInteraction, Equipment playerEquipment,
            BackpackHandling backpackHandling, ModularWeapon modularWeapon)
        {
            input = reader; eye = eyePoint; pockets = pocketInteraction; equipment = playerEquipment; backpack = backpackHandling; weapon = modularWeapon;
        }

        private void Start()
        {
            if (backpack == null) backpack = GetComponent<BackpackHandling>();
            if (weapon == null) weapon = GetComponentInChildren<ModularWeapon>(true);
        }

        private void OnDisable() => Close();

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            if (input == null || eye == null || equipment == null) return;
            bool pocketsMode = pockets != null && (pockets.ModeActive || pockets.Busy);
            _focus = pocketsMode && _open == null ? null : FindStation();

            if (_open != null)
            {
                _lookAway = _focus == _open ? 0f : _lookAway + Time.deltaTime;
                if (_lookAway > LookAwayClose || input.InteractPressedThisFrame) { Close(); return; }
                int digit = input.DigitPressedThisFrame;
                if (digit >= 0) Pick(digit);
                return;
            }
            if (_focus != null && input.InteractPressedThisFrame && (pockets == null || !pockets.ExternalBusy)) OpenList(_focus);
        }

        private ArmoryStation FindStation()
        {
            var hits = Physics.RaycastAll(eye.position, eye.forward, Reach, ~0, QueryTriggerInteraction.Ignore);
            ArmoryStation best = null;
            float bestDistance = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= bestDistance) continue;
                bestDistance = h.distance;
                best = h.collider.GetComponentInParent<ArmoryStation>();
            }
            return best;
        }

        private void OpenList(ArmoryStation station)
        {
            _open = station;
            _page = 0;
            _lookAway = 0f;
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
            Rebuild();
        }

        private void Close()
        {
            _open = null;
            _options.Clear();
            if (_setBusy && pockets != null) pockets.ExternalBusy = false;
            _setBusy = false;
        }

        // --- Lista ---

        private const int PerPage = 9;
        private int Pages => _options.Count <= 10 ? 1 : (_options.Count + PerPage - 1) / PerPage;

        /// <summary>Cyfra 0..9 (klawisz 1..0): pozycja na stronie; przy kilku stronach klawisz 0 to następna strona.</summary>
        private void Pick(int digit)
        {
            if (Pages > 1)
            {
                if (digit == 9) { _page = (_page + 1) % Pages; return; }
                int index = _page * PerPage + digit;
                if (index < _options.Count) Apply(index);
                return;
            }
            if (digit < _options.Count) Apply(digit);
        }

        private void Apply(int index)
        {
            string result;
            try { result = _options[index].Apply(); }
            catch (Exception e) { result = $"Błąd: {e.Message}"; Debug.LogException(e); }
            Show(result);
            if (pockets != null) pockets.RefreshHotkeys();
            Rebuild();
            if (_page >= Pages) _page = 0;
        }

        private void Rebuild()
        {
            _options.Clear();
            if (_open == null) return;
            switch (_open.Kind)
            {
                case ArmoryStationKind.Wardrobe: WardrobeOptions(_open); break;
                case ArmoryStationKind.Weapons: WeaponOptions(); break;
                case ArmoryStationKind.Kit: KitOptions(_open); break;
                default: SupplyOptions(_open); break;
            }
        }

        private void WardrobeOptions(ArmoryStation s)
        {
            foreach (var def in s.Clothing)
            {
                if (def == null || IsWorn(def)) continue;
                var d = def;
                _options.Add(new Option($"Załóż: {d.DisplayName}", () => WearFrom(s, s.Take(d))));
            }
            foreach (var worn in new List<ItemInstance>(equipment.Items))
            {
                if (!(worn.Definition is ClothingDefinition)) continue;
                var w = worn;
                _options.Add(new Option($"Zdejmij: {w.Definition.DisplayName}", () =>
                {
                    if (!equipment.TakeOff(w)) return $"Nie da się zdjąć: {w.Definition.DisplayName}";
                    s.Return(w);
                    return $"Zdjęte: {w.Definition.DisplayName} (wisi w szafie)";
                }));
            }
        }

        private void WeaponOptions()
        {
            if (weapon == null || weapon.Presets.Count == 0) { _options.Add(new Option("(brak konfiguracji broni)", () => "Broń nie ma konfiguracji z podzespołów")); return; }
            for (int i = 0; i < weapon.Presets.Count; i++)
            {
                int k = i;
                var p = weapon.Presets[i];
                string name = p != null ? p.DisplayName : $"konfiguracja {i + 1}";
                _options.Add(new Option($"{(weapon.PresetName == name ? "● " : "")}Broń: {name}", () =>
                    weapon.BuildPreset(k) ? $"W rękach: {weapon.PresetName}" : $"Nie zbudowano: {string.Join(", ", weapon.LastErrors)}"));
            }
        }

        private void KitOptions(ArmoryStation s)
        {
            foreach (var kit in s.Kits)
            {
                if (kit?.Entry?.Wearable == null) continue;
                var k = kit;
                _options.Add(new Option($"Załóż: {k.Name}", () =>
                {
                    if (BackpackBusy()) return "Najpierw załóż albo odłóż plecak (B)";
                    var item = Armory.CreateKit(k);
                    var removed = new List<ItemInstance>();
                    // Zestaw zastępuje całą swoją linię: nowe oporządzenie zdejmuje stare (kamizelka i rig naraz się nie noszą), plecak – plecak.
                    Armory.TakeOffLine(equipment, InventoryLines.LineOf(k.Entry.Wearable), removed);
                    bool ok = Armory.Wear(equipment, item, removed);
                    foreach (var r in removed) s.Return(r);
                    return ok ? $"Założone: {k.Name}{Removed(removed)}" : $"Nie da się założyć: {k.Name}";
                }));
            }
            _options.Add(new Option("Zdejmij oporządzenie", () => TakeOffLine(s, InventoryLine.Combat, "oporządzenia")));
            _options.Add(new Option("Zdejmij plecak", () => BackpackBusy() ? "Najpierw załóż albo odłóż plecak (B)" : TakeOffLine(s, InventoryLine.Backpack, "plecaka")));
        }

        private void SupplyOptions(ArmoryStation s)
        {
            foreach (var def in s.Items)
            {
                if (def == null) continue;
                var d = def;
                _options.Add(new Option(d.DisplayName, () => GiveItem(d)));
            }
        }

        // --- Działania ---

        private string WearFrom(ArmoryStation s, ItemInstance item)
        {
            var removed = new List<ItemInstance>();
            bool ok = Armory.Wear(equipment, item, removed);
            foreach (var r in removed) s.Return(r);
            if (!ok) { s.Return(item); return $"Nie da się założyć: {item.Definition.DisplayName}"; }
            return $"Założone: {item.Definition.DisplayName}{Removed(removed)}";
        }

        private string TakeOffLine(ArmoryStation s, InventoryLine line, string what)
        {
            var removed = new List<ItemInstance>();
            Armory.TakeOffLine(equipment, line, removed);
            foreach (var r in removed) s.Return(r);
            if (removed.Count == 0) return $"Brak {what}";
            var names = new List<string>();
            foreach (var r in removed) names.Add(r.Definition.DisplayName);
            return $"Zdjęte: {string.Join(", ", names)} (w skrzyni)";
        }

        private string GiveItem(ItemDefinition def)
        {
            var item = def.CreateItem(def.MaxStack);
            var pocket = Armory.StoreOnBody(equipment, item);
            if (pocket != null) return $"{def.DisplayName} → {pocket.Spec.DisplayName}";
            if (pockets != null && pockets.TryGiveToHand(item)) return $"{def.DisplayName}: nigdzie się nie mieści, w ręce";
            WorldItem.Spawn(item, transform.position + transform.forward * 0.5f + Vector3.up * 0.3f, transform.rotation, equipment.GreyboxMaterial);
            return $"{def.DisplayName}: nie ma miejsca ani wolnej ręki, leży u stóp";
        }

        private bool IsWorn(WearableDefinition def)
        {
            foreach (var w in equipment.Items) if (w.Definition == def) return true;
            return false;
        }

        private bool BackpackBusy() => backpack != null && (backpack.Current != null || backpack.Busy);

        private static string Removed(List<ItemInstance> removed)
        {
            if (removed.Count == 0) return "";
            var names = new List<string>();
            foreach (var r in removed) names.Add(r.Definition.DisplayName);
            return $" (zdjęte: {string.Join(", ", names)})";
        }

        private void Show(string text, float seconds = 3f) { _message = text; _messageTimer = seconds; }

        // --- Ekran ---

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.box) { fontSize = 17, alignment = TextAnchor.UpperLeft, wordWrap = false, padding = new RectOffset(14, 14, 10, 10) };
            _hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            float y = Screen.height * 0.5f + 24f;
            if (_open == null)
            {
                if (_focus != null) GUI.Label(new Rect(0, y, Screen.width, 24), $"{_focus.Label}: E – otwórz", _hintStyle);
                if (_messageTimer > 0f && _message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), _message, _hintStyle);
                return;
            }
            var sb = new System.Text.StringBuilder(_open.Label);
            if (Pages > 1) sb.Append($"   (strona {_page + 1}/{Pages})");
            int start = Pages > 1 ? _page * PerPage : 0;
            int count = Pages > 1 ? Mathf.Min(PerPage, _options.Count - start) : _options.Count;
            for (int i = 0; i < count; i++) sb.Append('\n').Append(PocketHotkeyMap.Label(i)).Append("   ").Append(_options[start + i].Label);
            if (Pages > 1) sb.Append("\n0   dalej…");
            sb.Append("\nE: zamknij");
            if (_messageTimer > 0f && _message != null) sb.Append("\n\n").Append(_message);
            var content = new GUIContent(sb.ToString());
            Vector2 size = _style.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, y, size.x, size.y), content, _style);
        }
    }
}
