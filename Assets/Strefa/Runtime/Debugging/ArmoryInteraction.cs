using System;
using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Mounting;
using Strefa.Player;
using Strefa.UI;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Debugging
{
    /// <summary>
    /// Gracz przy stanowisku zbrojowni testowej: podchodzisz do stanowiska (strefa, bez celowania), F otwiera menu kołowe (ikony wg kategorii, nazwa
    /// podświetlonej pozycji w środku). Kierunek ruchu myszy wybiera, LPM albo E zatwierdza, PPM albo Esc zamyka.
    /// Menu blokuje cyfry kieszeni (<see cref="PocketInteraction.ExternalBusy"/>), a mysz nie obraca kamery.
    /// </summary>
    public sealed class ArmoryInteraction : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform eye;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private Equipment equipment;
        [SerializeField] private BackpackHandling backpack;
        [SerializeField] private ModularWeapon weapon;
        [Tooltip("Strefa stanowiska: odległość w poziomie od bryły stanowiska (m), w której F je otwiera.")]
        public float ZoneRadius = 1.3f;

        private readonly struct Option
        {
            public readonly string Label;
            public readonly Func<string> Apply;
            public readonly RadialIcon Icon;
            public Option(string label, Func<string> apply, RadialIcon icon = RadialIcon.Other) { Label = label; Apply = apply; Icon = icon; }
        }

        private ArmoryStation _focus, _open;
        private bool _benchWasOpen;
        private readonly List<Option> _options = new List<Option>();
        private readonly RingSession _radial = new RingSession();
        [Tooltip("Pierścień stanowisk (debug): krótki obrót i kółko myszy, żeby wybór nie męczył.")]
        [SerializeField] private float ringStepTime = 0.12f;
        private LookController _look;
        private float _messageTimer;
        private string _message;
        private bool _setBusy;
        private GUIStyle _hintStyle;

        public ArmoryStation Focus => _focus;
        public ArmoryStation Open => _open;
        public RingMenu Menu => _radial.Menu;
        public RingSession Ring => _radial;
        public string Message => _message;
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
            _look = GetComponent<LookController>();
            _bench = GetComponent<MolleBench>();
            _mirror = GetComponent<MirrorView>();
        }

        private MolleBench _bench;
        private MirrorView _mirror;
        private bool _mirrorWasOpen;

        private void OnDisable() => Close();

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            if (input == null || eye == null || equipment == null) return;
            if (_bench != null && _bench.IsOpen) { _focus = null; _benchWasOpen = true; return; }
            if (_benchWasOpen) { _benchWasOpen = false; Show(_bench.LastResult); if (pockets != null) pockets.RefreshHotkeys(); }
            if (_mirror != null && _mirror.IsOpen) { if (_open != null) Close(); _focus = null; _mirrorWasOpen = true; return; }
            if (_mirrorWasOpen) { _mirrorWasOpen = false; Show(_mirror.LastResult); }
            if (_open != null)
            {
                _radial.Tick();
                if (!_radial.IsOpen) Close();
                return;
            }
            bool pocketsMode = pockets != null && (pockets.ModeActive || pockets.Busy);
            _focus = pocketsMode ? null : FindStation();
            if (_focus != null && input.InteractPressedThisFrame && (pockets == null || !pockets.ExternalBusy)) OpenMenu(_focus);
        }

        private readonly List<float> _distances = new List<float>(), _facing = new List<float>();

        /// <summary>Stanowisko, w którego strefie stoi gracz (najbliższe; przy kilku to, w które jest zwrócony).</summary>
        private ArmoryStation FindStation()
        {
            var stations = ArmoryStation.All;
            _distances.Clear(); _facing.Clear();
            Vector3 body = transform.position + Vector3.up;
            Vector3 look = eye.forward; look.y = 0f;
            look = look.sqrMagnitude > 1e-6f ? look.normalized : transform.forward;
            foreach (var s in stations)
            {
                float d = float.MaxValue;
                Vector3 nearest = s.transform.position;
                foreach (var c in s.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled || c.isTrigger) continue;
                    var p = c is MeshCollider m && !m.convex ? c.bounds.ClosestPoint(body) : c.ClosestPoint(body);
                    var flat = p - body; flat.y = 0f;
                    if (flat.magnitude < d) { d = flat.magnitude; nearest = c.bounds.center; }
                }
                var to = nearest - body; to.y = 0f;
                _distances.Add(d);
                _facing.Add(to.sqrMagnitude > 1e-6f ? Vector3.Dot(look, to.normalized) : 1f);
            }
            int i = StationZone.Pick(_distances, _facing, ZoneRadius);
            return i >= 0 ? stations[i] : null;
        }

        private void OpenMenu(ArmoryStation station)
        {
            if (station.Kind == ArmoryStationKind.Mirror)
            {
                var m = station.GetComponentInChildren<ArmoryMirror>();
                if (_mirror == null || m == null || !_mirror.Begin(m)) Show("Lustro niedostępne");
                return;
            }
            _open = station;
            if (pockets != null && !pockets.ExternalBusy) { pockets.ExternalBusy = true; _setBusy = true; }
            Rebuild();
            var entries = new List<RadialEntry>();
            foreach (var o in _options) entries.Add(new RadialEntry(o.Label, o.Icon));
            _radial.StepTime = ringStepTime;
            _radial.Wheel = true;
            _radial.Hint = "E / Q / kółko: obróć   F / LPM: wybierz   R / PPM: zamknij";
            _radial.ModelMaterial = equipment != null ? equipment.GreyboxMaterial : null;
            _radial.Open(input, _look, station.Label, entries, Apply);
            if (!_radial.IsOpen) Close();
        }

        private void Close()
        {
            _radial.Close();
            _open = null;
            _options.Clear();
            if (_setBusy && pockets != null) pockets.ExternalBusy = false;
            _setBusy = false;
        }

        private void Apply(int index)
        {
            if (index < 0 || index >= _options.Count) return;
            string result;
            try { result = _options[index].Apply(); }
            catch (Exception e) { result = $"Błąd: {e.Message}"; Debug.LogException(e); }
            Show(result);
            if (pockets != null) pockets.RefreshHotkeys();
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
                case ArmoryStationKind.MolleTable: MolleOptions(_open); break;
                case ArmoryStationKind.StrapBench: StrapBenchOptions(_open); break;
                case ArmoryStationKind.Deposit: DepositOptions(_open.Deposit, true); break;
                default: SupplyOptions(_open); break;
            }
        }

        private void MolleOptions(ArmoryStation s)
        {
            if (_bench == null) { _options.Add(new Option("(brak stołu MOLLE na postaci)", () => "Brak komponentu MolleBench", RadialIcon.Gear)); return; }
            var palette = PouchesOf(s);
            var items = AttachablesOf(s);
            foreach (var worn in new List<ItemInstance>(equipment.Items))
            {
                if (!MolleBench.CanEdit(WornSet.WearableOf(worn))) continue;
                var w = worn;
                _options.Add(new Option($"Ułóż na sobie: {w.Definition.DisplayName}", () =>
                    _bench.Begin(w, true, s, palette, items) ? $"Stół MOLLE: {w.Definition.DisplayName}" : "Nie da się edytować", RadialIcons.For(w.Definition)));
            }
            foreach (var def in s.Clothing)
            {
                if (!MolleBench.CanEdit(def)) continue;
                var d = def;
                _options.Add(new Option($"Ułóż: {d.DisplayName}", () =>
                {
                    var item = s.Take(d);
                    if (_bench.Begin(item, false, s, palette, items)) return $"Stół MOLLE: {d.DisplayName}";
                    s.Return(item);
                    return "Nie da się edytować";
                }, RadialIcons.For(d)));
            }
            // Bez osobnej skrzyni w scenie zdjęte rzeczy czekają przy samym stole.
            if (ArmoryStation.DepositFor(s) == s.Deposit) DepositOptions(s.Deposit, false);
        }

        /// <summary>
        /// Skrzynia „Zdjęte rzeczy” (przy stole MOLLE): ładownica z zawartością – wyjęcie zawartości na ciało (kieszenie, karabińczyki, troki), plecak na końcu
        /// (co się nie mieści, zostaje w ładownicy; pusta wraca do puli), odpięty przedmiot – weź (kieszeń, ręka, ziemia).
        /// </summary>
        private void DepositOptions(ItemDeposit deposit, bool showEmpty)
        {
            if (deposit == null) return;
            if (deposit.Count == 0)
            {
                if (showEmpty) _options.Add(new Option("(pusto: tu trafiają ładownice z zawartością zdjęte na stole MOLLE)", () => "Skrzynia jest pusta", RadialIcon.Gear));
                return;
            }
            foreach (var stored in new List<ItemInstance>(deposit.Items))
            {
                var it = stored;
                string name = it.Definition.DisplayName;
                var contents = ItemDeposit.ContentsOf(it);
                if (it.Definition is PouchDefinition || contents.Count > 0)
                {
                    var names = new List<string>();
                    foreach (var c in contents) names.Add(c.Definition.DisplayName);
                    _options.Add(new Option($"Wyjmij z: {name} ({BodySchematic.ContentsLine(names)})", () =>
                    {
                        var where = new List<string>();
                        int moved = deposit.Unpack(it, c =>
                        {
                            var pocket = Armory.StoreOnBody(equipment, c, out var line);
                            if (pocket != null) where.Add($"{c.Definition.DisplayName} → {Armory.Describe(pocket, line)}");
                            return pocket != null;
                        });
                        if (moved == 0) return $"{name}: nic się nie mieści na ciele ani w plecaku";
                        bool left = deposit.Contains(it);
                        return $"{string.Join(", ", where)}{(left ? $" (reszta zostaje w: {name})" : "")}";
                    }, RadialIcons.For(it.Definition)));
                }
                else
                    _options.Add(new Option($"Weź: {name}", () => deposit.Take(it, c => GiveInstance(c) != null) ? $"Wzięte: {name}" : $"{name}: zostaje w skrzyni", RadialIcons.For(it.Definition)));
            }
        }

        /// <summary>Przedmioty stołu do przypięcia na karabińczyk albo troki (nie ładownice).</summary>
        private static List<ItemDefinition> AttachablesOf(ArmoryStation s)
        {
            var list = new List<ItemDefinition>();
            foreach (var i in s.Items)
                if (i != null && !(i is PouchDefinition) && (i.Tags.Has("Attach.Carabiner") || i.Tags.Has("Attach.Strap"))) list.Add(i);
            return list;
        }

        private static List<PouchDefinition> PouchesOf(ArmoryStation s)
        {
            var list = new List<PouchDefinition>();
            foreach (var i in s.Items) if (i is PouchDefinition p) list.Add(p);
            return list;
        }

        /// <summary>Presety ze stołu MOLLE w skrzyni ze sprzętem: element i ładownice (puste) z definicji stołów w scenie.</summary>
        private void PresetOptions(ArmoryStation s)
        {
            var tables = new List<ArmoryStation>();
            foreach (var st in FindObjectsByType<ArmoryStation>(FindObjectsSortMode.None))
                if (st.Kind == ArmoryStationKind.MolleTable) tables.Add(st);
            WearableDefinition Wearable(string id)
            {
                foreach (var t in tables) foreach (var d in t.Clothing) if (d != null && d.Id == id) return d;
                return null;
            }
            PouchDefinition Pouch(string id)
            {
                foreach (var t in tables) foreach (var d in t.Items) if (d is PouchDefinition p && p.Id == id) return p;
                return null;
            }
            foreach (var preset in MolleBench.Library.Presets)
            {
                var def = Wearable(preset.WearableId);
                if (def == null) continue;
                var p = preset;
                _options.Add(new Option($"Preset MOLLE: {def.DisplayName}: {p.Name} ({p.Count})", () =>
                {
                    if (BackpackBusy()) return "Najpierw załóż albo odłóż plecak (B)";
                    var item = p.Create(def, Pouch);
                    var removed = new List<ItemInstance>();
                    Armory.TakeOffLine(equipment, InventoryLines.LineOf(def), removed);
                    bool ok = Armory.Wear(equipment, item, removed);
                    foreach (var r in removed) s.Return(r);
                    return ok ? $"Założone: {def.DisplayName}, {p.Name} (ładownice puste){Removed(removed)}" : $"Nie da się założyć: {def.DisplayName}";
                }, RadialIcons.For(def)));
            }
        }

        private void WardrobeOptions(ArmoryStation s)
        {
            var mirror = ArmoryMirror.For(s);
            if (mirror != null && _mirror != null)
                _options.Add(new Option("Lustro: przebierz się", () => _mirror.Begin(mirror) ? "Lustro" : "Lustro niedostępne", RadialIcon.Clothing));
            foreach (var def in s.Clothing)
            {
                if (def == null || IsWorn(def)) continue;
                var d = def;
                _options.Add(new Option($"Załóż: {d.DisplayName}", () => WearFrom(s, s.Take(d)), RadialIcon.Clothing));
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
                }, RadialIcon.Remove));
            }
        }

        private void WeaponOptions()
        {
            if (weapon == null || weapon.Presets.Count == 0)
            {
                _options.Add(new Option("(brak konfiguracji broni)", () => "Broń nie ma konfiguracji z podzespołów", RadialIcon.Weapon));
                return;
            }
            for (int i = 0; i < weapon.Presets.Count; i++)
            {
                int k = i;
                var p = weapon.Presets[i];
                string name = p != null ? p.DisplayName : $"konfiguracja {i + 1}";
                _options.Add(new Option($"{(weapon.PresetName == name ? "● " : "")}Broń: {name}", () =>
                    weapon.BuildPreset(k) ? $"W rękach: {weapon.PresetName}" : $"Nie zbudowano: {string.Join(", ", weapon.LastErrors)}", RadialIcon.Weapon));
            }
        }

        /// <summary>Kąty na łożu do wyboru (0° góra, 90° prawo).</summary>
        private static readonly (float angle, string name)[] StrapAngles =
            { (90f, "prawa strona"), (135f, "prawy dół"), (180f, "spód"), (225f, "lewy dół"), (270f, "lewa strona") };

        /// <summary>
        /// Stół z opaskami: latarka na łożu trzymanej broni. Bez latarki: przypnij (rodzaj opaski). Z latarką: zmień opaski,
        /// stronę, miejsce na łożu, włącznik (z tyłu / pad żelowy) albo zdejmij. Różnice opasek są tylko w wyglądzie.
        /// </summary>
        private void StrapBenchOptions(ArmoryStation s)
        {
            if (weapon == null || !weapon.TryGetStrapHost(out var host, out var zones) || zones.Count == 0)
            {
                _options.Add(new Option("(ta broń nie ma miejsca na opaski)", () => "Brak łoża z miejscem na opaski", RadialIcon.Weapon));
                return;
            }
            var zone = zones[0];
            var mounts = StrapMounts.On(host);
            if (mounts.Count == 0)
            {
                foreach (var def in s.Items)
                {
                    if (StrapMountable.Of(def) == null) continue;
                    foreach (var kind in FastenerSpec.All)
                    {
                        var d = def;
                        var k = kind;
                        _options.Add(new Option($"Przypnij: {d.DisplayName}, {FastenerSpec.For(k).DisplayName}", () =>
                        {
                            var m = StrapMounts.Mount(host, zones, d.CreateItem(), zone.Id, 0.85f, 225f, k, SwitchKind.Tailcap, out string reason);
                            if (m == null) return $"Nie da się: {reason}";
                            weapon.Rebuild();
                            return $"{d.DisplayName} na łożu ({FastenerSpec.For(k).DisplayName}). L – włącz";
                        }, RadialIcon.Tool));
                    }
                }
                return;
            }

            var mount = mounts[0];
            string name = mount.Item.Definition.DisplayName;
            string Done(string what) { weapon.Rebuild(); return $"{name}: {what}"; }
            foreach (var kind in FastenerSpec.All)
            {
                if (kind == mount.Fastener) continue;
                var k = kind;
                _options.Add(new Option($"Opaski: {FastenerSpec.For(k).DisplayName}", () => { mount.Fastener = k; return Done(FastenerSpec.For(k).DisplayName); }, RadialIcon.Tool));
            }
            foreach (var (angle, label) in StrapAngles)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(angle, mount.Angle)) < 1f || !zone.AllowsAngle(angle)) continue;
                float a = angle;
                string l = label;
                _options.Add(new Option($"Przenieś: {l}", () => { mount.Angle = a; return Done(l); }, RadialIcon.Weapon));
            }
            if (mount.Along < 0.75f) _options.Add(new Option("Przesuń: przód łoża", () => { mount.Along = 0.85f; return Done("przód łoża"); }, RadialIcon.Weapon));
            if (mount.Along > 0.25f) _options.Add(new Option("Przesuń: tył łoża", () => { mount.Along = 0.1f; return Done("tył łoża"); }, RadialIcon.Weapon));
            if (mount.Switch == SwitchKind.Tailcap)
                _options.Add(new Option("Włącznik: pad żelowy przy dłoni (szybciej)", () => { mount.Switch = SwitchKind.Pad; return Done("pad żelowy na taśmie"); }, RadialIcon.Tool));
            else
                _options.Add(new Option("Włącznik: z tyłu latarki (bez padu)", () => { mount.Switch = SwitchKind.Tailcap; return Done("włącznik z tyłu"); }, RadialIcon.Tool));
            _options.Add(new Option($"Zdejmij: {name}", () =>
            {
                StrapMounts.Remove(host, mount);
                weapon.Rebuild();
                return $"Zdjęte: {name}";
            }, RadialIcon.Remove));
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
                }, RadialIcons.For(k.Entry.Wearable)));
            }
            PresetOptions(s);
            _options.Add(new Option("Zdejmij oporządzenie", () => TakeOffLine(s, InventoryLine.Combat, "oporządzenia"), RadialIcon.Remove));
            _options.Add(new Option("Zdejmij plecak", () => BackpackBusy() ? "Najpierw załóż albo odłóż plecak (B)" : TakeOffLine(s, InventoryLine.Backpack, "plecaka"), RadialIcon.Remove));
        }

        private void SupplyOptions(ArmoryStation s)
        {
            // Urządzenia na przedramieniu: zdjęcie wraca do skrzynki.
            foreach (var (slot, item) in new List<(int, ItemInstance)>(equipment.Forearm.Worn()))
            {
                int k = slot;
                var it = item;
                _options.Add(new Option($"Zdejmij z przedramienia: {it.Definition.DisplayName}", () =>
                    equipment.Forearm.Remove(k) != null ? $"Zdjęte z przedramienia: {it.Definition.DisplayName} (w skrzynce)" : "Nic do zdjęcia", RadialIcon.Remove));
            }
            foreach (var def in s.Items)
            {
                if (def == null) continue;
                var d = def;
                _options.Add(new Option(d.DisplayName, () => GiveItem(d), RadialIcons.For(d)));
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

        private string GiveItem(ItemDefinition def) => GiveInstance(def.CreateItem(def.MaxStack));

        /// <summary>Daje egzemplarz graczowi: przedramię, kieszeń na ciele, ręka, na końcu ziemia. Zwraca komunikat.</summary>
        private string GiveInstance(ItemInstance item)
        {
            var def = item.Definition;
            if (WristDevice.Of(item) != null)
            {
                int slot = equipment.Forearm.TryEquip(item);
                if (slot >= 0) return $"Na przedramieniu ({equipment.Forearm.Spec(slot).DisplayName}): {def.DisplayName}  (Tab: spójrz)";
            }
            var pocket = Armory.StoreOnBody(equipment, item, out var line);
            if (pocket != null) return $"{def.DisplayName} → {Armory.Describe(pocket, line)}";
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
            _hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            if (_open != null) return; // pierścień jest w 3D
            float y = Screen.height * 0.5f + 24f;
            if (_focus != null) GUI.Label(new Rect(0, y, Screen.width, 24), $"{_focus.Label}: F – otwórz", _hintStyle);
            if (_messageTimer > 0f && _message != null) GUI.Label(new Rect(0, y + 26, Screen.width, 24), _message, _hintStyle);
        }
    }
}
