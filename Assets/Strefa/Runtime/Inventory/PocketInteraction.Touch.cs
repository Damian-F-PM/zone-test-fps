using System.Collections;
using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Player.Hands;
using Strefa.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.Inventory
{
    /// <summary>
    /// Dwa równoległe warianty pod H (przełącza U):
    /// <list type="bullet">
    /// <item>„Plansza”: półprzezroczysta plansza z sylwetką i kieszeniami linii 1 i 2 (<see cref="BodySchematic"/>); mysz przesuwa znacznik
    /// dłoni, kieszeń pod dłonią świeci (nazwa i zawartość), F/LPM sięga do niej (pierścień, gdy rzeczy jest kilka).</item>
    /// <item>„Dotyk”: bez planszy, kamera stoi; mysz przesuwa dłoń w 3D po powierzchni tułowia (<see cref="BodyTouch"/>; ręka z zegara),
    /// kieszeń pod palcami: sygnał (<see cref="PocketTouched"/>, dźwięk do podpięcia) i jedna linijka; F/LPM sięga z miejsca, gdzie jest dłoń.</item>
    /// </list>
    /// Cyfry działają w obu wariantach jak dotąd.
    /// </summary>
    public sealed partial class PocketInteraction
    {
        [Header("H: plansza / dotyk")]
        [Tooltip("Wariant pod H: plansza 2D z sylwetką albo dotyk (dłoń po ciele w 3D). Przełącza klawisz U.")]
        [SerializeField] private TouchVariant touchVariant = TouchVariant.Board;
        [SerializeField] private Key touchVariantKey = Key.U;
        [SerializeField] private BodyTouchSettings touchSettings = new BodyTouchSettings();
        [Tooltip("Dźwięk, gdy dłoń trafia na kieszeń (dotyk). Pusty: bez dźwięku; hak do podpięcia nagrania.")]
        [SerializeField] private AudioClip touchSound;

        /// <summary>Dłoń (dotyk) trafiła na kieszeń: hak na dźwięk i inne sygnały.</summary>
        public event System.Action<Pocket> PocketTouched;

        private bool _schematicHandsBusy;
        // Plansza
        private Vector2 _boardCursor = BodySchematic.CursorStart;
        private int _boardHover = -1;
        // Dotyk
        private bool _touchOn, _touchFrozen;
        private SurfacePoint _touchPoint;
        private Hand _touchHand = Hand.Left;
        private int _touchIndex = -1;
        private float _touchSnap;
        private (Vector3, Quaternion) _snapPose;
        private readonly List<Pocket> _touchPockets = new List<Pocket>();
        private readonly List<SurfacePoint> _touchPoints = new List<SurfacePoint>();
        /// <summary>Ręka z dotyku, która sięga po wybraną kieszeń (zamiast ręki z zegara).</summary>
        private Hand? _touchHandoff;

        public TouchVariant Variant { get => touchVariant; set { if (value != touchVariant) { EndTouch(); touchVariant = value; } } }
        /// <summary>Plansza: znacznik dłoni (układ schematu) i indeks kieszeni pod nim (−1 żadna).</summary>
        public Vector2 BoardCursor => _boardCursor;
        public int BoardHover => _boardHover;
        /// <summary>Dotyk: dłoń na ciele, ręka i kieszeń pod palcami (null żadna).</summary>
        public bool Touching => _touchOn;
        public SurfacePoint TouchPoint => _touchPoint;
        public Hand TouchHand => _touchHand;
        public Pocket TouchedPocket => _touchOn && _touchIndex >= 0 && _touchIndex < _touchPockets.Count ? _touchPockets[_touchIndex] : null;
        public Pocket BoardPocket => _schematicOpen && _boardHover >= 0 && _boardHover < _schematic.Count ? PocketOf(_schematic[_boardHover]) : null;

        /// <summary>Wzrost postaci z wysokości oczu (oczy ok. 93% wzrostu).</summary>
        private float Stature => (viewCamera != null ? transform.InverseTransformPoint(viewCamera.transform.position).y : 1.65f) / 0.93f;

        private Pocket PocketOf(SchematicMarker m) => HotkeysOf(m.Pocket.Line == 2 ? InventoryLine.Combat : InventoryLine.Clothing)[m.Pocket.Digit];

        private void TickVariantKey()
        {
            var k = Keyboard.current;
            if (k == null || _schematicOpen || !k[touchVariantKey].wasPressedThisFrame) return;
            Variant = touchVariant == TouchVariant.Board ? TouchVariant.Touch : TouchVariant.Board;
            _lastMessage = touchVariant == TouchVariant.Board ? "H: plansza (U: dotyk)" : "H: dotyk (U: plansza)";
        }

        /// <summary>H przytrzymane: mysz należy do planszy / dłoni (kamera stoi, LPM nie strzela).</summary>
        private void SetSchematic(bool open)
        {
            if (_schematicOpen == open) return;
            _schematicOpen = open;
            if (input != null)
            {
                input.SetMenu(_schematicMenu, open);
                input.BlockLook(_schematicMenu, open);
                if (open && !input.HandsBusy) { input.HandsBusy = true; _schematicHandsBusy = true; }
                if (!open && _schematicHandsBusy) { input.HandsBusy = false; _schematicHandsBusy = false; }
            }
            if (open)
            {
                _boardCursor = BodySchematic.CursorStart;
                _boardHover = -1;
                if (touchVariant == TouchVariant.Touch) BeginTouch();
            }
            else if (_touchOn && !_touchFrozen) EndTouch();
        }

        /// <summary>Klatka przy otwartym H (po odświeżeniu schematu). True: wybór sięgnął albo otworzył pierścień (reszta Update pominięta).</summary>
        private bool TickSchematicVariant()
        {
            if (!_schematicOpen) return false;
            bool confirm = input.MenuConfirmPressedThisFrame || input.LeftClickPressedThisFrame;
            if (touchVariant == TouchVariant.Board)
            {
                float size = Mathf.Max(100f, Screen.height * 0.78f);
                _boardCursor = BodySchematic.MoveCursor(_boardCursor, input.PointerDelta / size);
                _boardHover = BodySchematic.MarkerAt(_schematic, _boardCursor, _boardHover);
                var pocket = BoardPocket;
                DebugOverlay.SetLine("H: plansza", pocket != null ? $"pod dłonią: {pocket.Spec.DisplayName}" : "—");
                if (!confirm) return false;
                if (pocket == null) { _lastMessage = "przesuń dłoń na kieszeń"; return false; }
                UsePocket(pocket);
                _schematicRing = _radial.IsOpen;
                return true;
            }
            if (!_touchOn) return false;
            TickTouch();
            if (!confirm) return false;
            var touched = TouchedPocket;
            if (touched == null) { _lastMessage = "pod palcami nic – przesuń dłoń na ładownicę"; return false; }
            _touchFrozen = true;
            _touchHandoff = _touchHand;
            UsePocket(touched);
            _schematicRing = _radial.IsOpen;
            // Sięgnięcie ruszyło (albo pierścień czeka z dłonią na ładownicy); bez nich dłoń wraca na broń.
            if (!_busy && !_radial.IsOpen) { _touchFrozen = false; _touchHandoff = null; EndTouch(); }
            return true;
        }

        /// <summary>Dłoń zostaje na ładownicy, dopóki pierścień (otwarty z dotyku) czeka na wybór; potem sięgnięcie albo powrót na broń.</summary>
        private void TickTouchFrozen()
        {
            if (!_touchFrozen || _radial.IsOpen) return;
            _touchFrozen = false;
            if (_busy) { _touchOn = false; return; } // sięgnięcie przejęło dłoń
            _touchHandoff = null;
            EndTouch();
        }

        private void ClearTouchHandoff()
        {
            if (!_touchHandoff.HasValue) return;
            _touchHandoff = null;
            if (_touchOn || _touchFrozen) { _touchFrozen = false; EndTouch(); }
        }

        private void BeginTouch()
        {
            if (handler == null) return;
            float stature = Stature;
            _touchHand = Hand.Left;
            _touchPoint = new SurfacePoint(-25f, Mathf.Clamp(0.64f * stature, touchSettings.MinHeight * stature, touchSettings.MaxHeight * stature));
            _touchIndex = -1;
            _touchOn = true;
            if (_held != null && _heldHand == Hand.Left) _touchHand = Hand.Right;
            if (!handler.Hands.ClaimHand(this, _touchHand, HandUse.Reach)) { _touchOn = false; _lastMessage = "ręka zajęta"; return; }
            _hand = _touchHand;
            RefreshTouchPockets(stature);
        }

        private void RefreshTouchPockets(float stature)
        {
            _touchPockets.Clear();
            _touchPoints.Clear();
            foreach (var line in new[] { InventoryLine.Clothing, InventoryLine.Combat })
            {
                var map = HotkeysOf(line);
                for (int i = 0; i < PocketHotkeyMap.SlotCount; i++)
                {
                    var pocket = map[i];
                    var anchor = pocket != null && equipment != null ? equipment.AnchorOf(pocket) : null;
                    if (anchor == null) continue;
                    _touchPockets.Add(pocket);
                    _touchPoints.Add(BodyTouch.ToSurface(transform.InverseTransformPoint(anchor.position)));
                }
            }
        }

        private void TickTouch()
        {
            float stature = Stature;
            _touchPoint = BodyTouch.Step(_touchPoint, input.PointerDelta, stature, touchSettings);
            // Ręka z zegara (z histerezą); ręka z przedmiotem nie dotyka.
            var hand = BodyTouch.HandFor(_touchPoint.Angle, _touchHand, rightHandFromDegrees, touchSettings.HandHysteresis);
            if (_held != null && hand == _heldHand) hand = _touchHand;
            if (hand != _touchHand && handler.Hands.ClaimHand(this, hand, HandUse.Reach))
            {
                handler.Hands.ReleaseHand(this, _touchHand);
                _hand = _touchHand;
                ClearGoal();
                _touchHand = hand;
            }
            _hand = _touchHand;
            RefreshTouchPockets(stature);
            var (point, normal) = BodyTouch.PointOf(_touchPoint, stature, touchSettings.GearThickness);
            var o = new PocketOpening(point, normal, Vector3.up);
            var goal = (transform.TransformPoint(ReachPath.WristAt(o, reachSettings)), transform.rotation * ReachPath.HandRotation(o, HandPoses.Palm(_touchHand)));
            // Dłoń na ładownicy „przykleja się” do jej klapy (wyczuwalny kształt), poza nią leży na mapie tułowia.
            var touchedAnchor = TouchedPocket != null ? AnchorOf(TouchedPocket) : null;
            _touchSnap = Mathf.MoveTowards(_touchSnap, touchedAnchor != null ? 0.6f : 0f, Time.deltaTime * 4f);
            if (touchedAnchor != null) _snapPose = PocketPose(touchedAnchor);
            if (_touchSnap > 0f) goal = (Vector3.Lerp(goal.Item1, _snapPose.Item1, _touchSnap), Quaternion.Slerp(goal.Item2, _snapPose.Item2, _touchSnap));
            SetGoal(goal);
            _curl[(int)_touchHand] = 0.15f;
            var (shoulder, _) = ArmOf(_touchHand);
            var (hint, weight) = ReachPath.ElbowHint(transform.InverseTransformPoint(shoulder), point, _touchHand, reachSettings);
            _reachElbow[(int)_touchHand] = weight;
            _reachElbowHint[(int)_touchHand] = transform.TransformPoint(hint);

            int index = BodyTouch.PocketUnder(_touchPoint, _touchPoints, _touchIndex, stature, touchSettings);
            if (index != _touchIndex)
            {
                _touchIndex = index;
                var pocket = TouchedPocket;
                if (pocket != null)
                {
                    PocketTouched?.Invoke(pocket);
                    if (touchSound != null) AudioSource.PlayClipAtPoint(touchSound, transform.TransformPoint(point), 0.5f);
                }
            }
            DebugOverlay.SetLine("H: dotyk", $"{(_touchHand == Hand.Right ? "prawa" : "lewa")} dłoń, kąt {_touchPoint.Angle:0}°, wysokość {_touchPoint.Height:0.00} m" +
                $"{(TouchedPocket != null ? $", pod palcami: {TouchedPocket.Spec.DisplayName}" : "")}");
        }

        /// <summary>Koniec dotyku bez sięgnięcia: dłoń wraca na broń.</summary>
        private void EndTouch()
        {
            if (!_touchOn) return;
            _touchOn = false;
            _touchIndex = -1;
            if (handler == null) return;
            _hand = _touchHand;
            if (_goalActive[(int)_touchHand] && isActiveAndEnabled) StartCoroutine(TouchReturn(_touchHand, (_goalPos[(int)_touchHand], _goalRot[(int)_touchHand])));
            else { handler.Hands.ReleaseHand(this, _touchHand); ClearGoal(); }
        }

        private IEnumerator TouchReturn(Hand hand, (Vector3, Quaternion) from)
        {
            _busy = true;
            _hand = hand;
            var local = (transform.InverseTransformPoint(from.Item1), Quaternion.Inverse(transform.rotation) * from.Item2);
            yield return BackToWeapon(() => (transform.TransformPoint(local.Item1), transform.rotation * local.Item2));
            _busy = false;
        }

        /// <summary>Kieszeń wybrana (cyfra, plansza, dotyk): schowaj trzymany, sięgnij po jedyną rzecz albo pierścień.</summary>
        private void UsePocket(Pocket target)
        {
            if (target == null || AnchorOf(target) == null) return;
            if (HeldSwapRules.StoreDirectly(_held, target)) { StartCoroutine(StoreRoutine(target)); return; }
            int count = target.ItemCount;
            if (count == 0) { _lastMessage = $"{target.Spec.DisplayName}: pusta"; return; }
            // Z przedmiotem w dłoni zawsze pierścień: wybór rzeczy = zamiana, „Schowaj tutaj” = schowanie.
            if (count == 1 && _held == null) { foreach (var item in target.Items) { Choose(target, item, null); break; } return; }
            OpenRadial(target, target.Spec.DisplayName);
        }

        /// <summary>Dotyk: jedna linijka „pod palcami” przy dole ekranu i podpowiedź klawiszy.</summary>
        private void DrawTouch()
        {
            var pocket = TouchedPocket;
            string line = pocket != null
                ? $"pod palcami: {pocket.Spec.DisplayName}, {BodySchematic.ContentsLine(ShortNames(pocket), 2)}"
                : "pod palcami: —";
            var content = new GUIContent($"{line}\nH (dotyk): mysz przesuwa dłoń po ciele, F / LPM sięga, U: plansza");
            Vector2 size = _iconStyle.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.72f, size.x, size.y), content, _iconStyle);
        }

        private static List<string> ShortNames(Pocket pocket)
        {
            var names = new List<string>();
            foreach (var item in pocket.Items)
                names.Add(string.IsNullOrEmpty(item.Definition.ShortName) ? item.Definition.DisplayName : item.Definition.ShortName);
            return names;
        }

        // --- Do testów i zrzutów (bez myszy) ---

        /// <summary>Przesuwa znacznik dłoni planszy (układ schematu) albo dłoń dotyku (piksele myszy).</summary>
        public void PointBoard(Vector2 schematicPoint)
        {
            _boardCursor = BodySchematic.MoveCursor(schematicPoint, Vector2.zero);
            _boardHover = BodySchematic.MarkerAt(_schematic, _boardCursor, _boardHover);
        }

        /// <summary>Ustawia dłoń dotyku w punkcie powierzchni (kąt, wysokość) i odświeża kieszeń pod palcami.</summary>
        public void PointTouch(SurfacePoint point)
        {
            if (!_touchOn) return;
            _touchPoint = point;
            _touchPoint = BodyTouch.Step(_touchPoint, Vector2.zero, Stature, touchSettings);
        }

        /// <summary>Wymusza H (plansza / dotyk) bez klawisza (zrzuty, testy).</summary>
        public bool ForceSchematic { get; set; }
    }
}
