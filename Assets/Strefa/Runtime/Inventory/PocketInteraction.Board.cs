using System.Collections.Generic;
using Strefa.Body;
using Strefa.Debugging;
using Strefa.Player.Hands;
using Strefa.UI;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wariant „Plansza” pod H: statyczny rzut techniczny postaci z boku ekranu (<see cref="BoardSheet"/>): kontur sylwetki liczony raz
    /// z siatek ciała i ubrania (bez rąk), kieszenie linii 1 i 2 jako prostokąty w ich miejscu i rozmiarze, przeliczane tylko po zmianie
    /// ekwipunku. Mysz przesuwa znacznik dłoni, kieszeń pod nim świeci, nazwa i zawartość są przy dłoni. F/LPM: plansza znika, dłoń
    /// przesuwa się po ciele do kieszeni (jak w dotyku) i sięga. Rysuje wymienialny widok <see cref="IBoardView"/> (grafika to placeholder).
    /// </summary>
    public sealed partial class PocketInteraction
    {
        [Header("H: plansza (rzut techniczny)")]
        [Tooltip("Wysokość planszy (część wysokości ekranu); plansza stoi przy lewej krawędzi, środek ekranu zostaje wolny.")]
        [SerializeField, Range(0.4f, 0.95f)] private float boardHeight = 0.8f;
        [Tooltip("Przesuw dłoni po ciele od zamknięcia planszy do kieszeni: czas = podstawa + droga / prędkość (s, m/s), w granicach.")]
        [SerializeField] private float glideBase = 0.12f, glideSpeed = 1.6f, glideMin = 0.2f, glideMax = 0.55f;

        private readonly BoardSheet _sheet = new BoardSheet();
        /// <summary>Widok planszy: wymienny (grafika), dane i wybór są w <see cref="BoardSheet"/>.</summary>
        public IBoardView BoardView { get; set; } = new BoardSketchView();
        private int _sheetOutlineSig, _sheetItemsSig;
        private bool _boardSpent;
        private readonly List<Pocket> _boardPockets = new List<Pocket>();
        private readonly List<int> _boardMarkers = new List<int>();
        private readonly List<Vector2> _corners = new List<Vector2>(8);
        private Mesh _sheetBake;
        // Przesuw dłoni po wyborze z planszy
        private bool _glideOn;
        private Pocket _glidePocket;
        private SurfacePoint _glideFrom, _glideTo;
        private float _glideT, _glideDuration;

        /// <summary>Plansza jako dane (kontur, kieszenie, dłoń).</summary>
        public BoardSheet Sheet => _sheet;
        /// <summary>Plansza: znacznik dłoni (obraz 0..1, y w górę) i kieszeń pod nim.</summary>
        public Vector2 BoardCursor => _sheet.Cursor;
        public int BoardHover => _sheet.Hover;
        public Pocket BoardPocket => _schematicOpen && _sheet.HoverItem is { } h ? h.Payload as Pocket : null;
        public IReadOnlyList<Pocket> BoardRegionPockets => _boardPockets;
        /// <summary>Dłoń przesuwa się po ciele do kieszeni wybranej na planszy.</summary>
        public bool BoardGliding => _glideOn;
        public float LastGlideDuration => _glideDuration;
        /// <summary>Ile razy kontur i prostokąty kieszeni były liczone (testy: nie co klatkę).</summary>
        public int SheetOutlineBuilds { get; private set; }
        public int SheetItemBuilds { get; private set; }

        private void OpenBoard()
        {
            _sheet.Reset();
            RefreshSheet();
        }

        /// <summary>Klatka planszy: dłoń za myszą, F/LPM wybiera. True: wybór ruszył.</summary>
        private bool TickBoard(bool confirm)
        {
            RefreshSheet();
            float h = BoardScreenHeight;
            _sheet.Move(new Vector2(input.PointerDelta.x / (h * BoardProjection.Aspect), input.PointerDelta.y / h));
            var pocket = BoardPocket;
            DebugOverlay.SetLine("H: plansza", pocket != null ? $"pod dłonią: {pocket.Spec.DisplayName}" : "—");
            if (!confirm) return false;
            if (pocket == null) { _lastMessage = "przesuń dłoń na kieszeń"; return false; }
            return ChooseOnBoard(pocket);
        }

        /// <summary>Wybór z planszy: plansza znika, dłoń rusza po ciele do kieszeni (kieszeń bez miejsca na ciele: od razu jak cyfra).</summary>
        private bool ChooseOnBoard(Pocket pocket)
        {
            _boardSpent = true;
            SetSchematic(false);
            if (!StartGlide(pocket)) { UsePocket(pocket); _schematicRing = _radial.IsOpen; }
            return true;
        }

        private float BoardScreenHeight => Mathf.Max(200f, Screen.height * boardHeight);

        private Rect BoardScreenRect
        {
            get
            {
                float h = BoardScreenHeight, w = h * BoardProjection.Aspect;
                return new Rect(Screen.width * 0.03f, (Screen.height - h) * 0.5f, w, h);
            }
        }

        /// <summary>
        /// Kontur liczony od nowa tylko po zmianie siatek postaci (ubranie, wymiary), prostokąty tylko po zmianie kieszeni na hotkeyach;
        /// co klatkę zmienia się wyłącznie opis zawartości.
        /// </summary>
        private void RefreshSheet()
        {
            int outlineSig = OutlineSignature();
            if (outlineSig != _sheetOutlineSig || _sheet.Outline.Count == 0) { _sheetOutlineSig = outlineSig; BuildSheetOutline(); _sheetItemsSig = 0; }
            int itemsSig = ItemsSignature();
            if (itemsSig != _sheetItemsSig) { _sheetItemsSig = itemsSig; BuildSheetItems(); }
            for (int i = 0; i < _boardMarkers.Count && i < _sheet.Items.Count; i++) _sheet.SetDetail(i, _schematic[_boardMarkers[i]].Contents);
        }

        private int OutlineSignature()
        {
            unchecked
            {
                int h = 17;
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (r.enabled && r.sharedMesh != null) h = h * 31 + r.sharedMesh.GetHashCode();
                return h;
            }
        }

        private int ItemsSignature()
        {
            unchecked
            {
                int h = 19;
                foreach (var m in _schematic)
                {
                    var pocket = PocketOf(m);
                    var anchor = pocket != null && equipment != null ? equipment.AnchorOf(pocket) : null;
                    h = h * 31 + (pocket != null ? pocket.GetHashCode() : 0);
                    h = h * 31 + (anchor != null ? anchor.GetHashCode() : 0);
                }
                return h;
            }
        }

        /// <summary>Kontur: siatki skórowane postaci (ciało, ubranie, kamizelka) bez rąk, w układzie postaci; kadr z wysokości sylwetki.</summary>
        private void BuildSheetOutline()
        {
            SheetOutlineBuilds++;
            var points = new List<Vector3>();
            var tris = new List<int>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                _sheetBake ??= new Mesh();
                smr.BakeMesh(_sheetBake);
                var v = _sheetBake.vertices;
                var t = _sheetBake.triangles;
                var bw = smr.sharedMesh.isReadable ? smr.sharedMesh.boneWeights : null;
                var bones = smr.bones;
                var st = smr.transform;
                int baseIndex = points.Count;
                var keep = new bool[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    keep[i] = bw == null || i >= bw.Length || !IsArmBone(bw[i].boneIndex0 >= 0 && bw[i].boneIndex0 < bones.Length ? bones[bw[i].boneIndex0] : null);
                    points.Add(transform.InverseTransformPoint(st.position + st.rotation * v[i]));
                }
                for (int i = 0; i + 2 < t.Length; i += 3)
                    if (keep[t[i]] && keep[t[i + 1]] && keep[t[i + 2]]) { tris.Add(baseIndex + t[i]); tris.Add(baseIndex + t[i + 1]); tris.Add(baseIndex + t[i + 2]); }
            }
            float top = 0f;
            foreach (int i in tris) top = Mathf.Max(top, points[i].y);
            _sheet.SetFrame(top > 0.5f ? top : Stature);
            _sheet.BuildOutline(points, tris);
        }

        /// <summary>Ręce nie wchodzą do konturu (trzymają broń, zasłaniałyby kieszenie).</summary>
        private static bool IsArmBone(Transform bone)
        {
            if (bone == null) return false;
            string n = bone.name;
            return n.Contains("Shoulder") || n.Contains("Arm") || n.Contains("Hand") || n.Contains("Thumb") || n.Contains("Index")
                || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Little");
        }

        /// <summary>Prostokąty kieszeni z narożników ich klocków (w układzie postaci); po zmianie ekwipunku.</summary>
        private void BuildSheetItems()
        {
            SheetItemBuilds++;
            _boardPockets.Clear();
            _boardMarkers.Clear();
            var items = new List<BoardItem>();
            for (int mi = 0; mi < _schematic.Count; mi++)
            {
                var m = _schematic[mi];
                var pocket = PocketOf(m);
                var anchor = pocket != null && equipment != null ? equipment.AnchorOf(pocket) : null;
                if (anchor == null) continue;
                // Klocek kieszeni: skala kotwicy to jej wymiary (bez wymiarów: mała kostka wokół punktu).
                var size = anchor.lossyScale;
                bool sized = size.x < 0.6f && size.y < 0.6f && size.z < 0.6f;
                _corners.Clear();
                for (int k = 0; k < 8; k++)
                {
                    var c = new Vector3((k & 1) == 0 ? -0.5f : 0.5f, (k & 2) == 0 ? -0.5f : 0.5f, (k & 4) == 0 ? -0.5f : 0.5f);
                    var w = sized ? anchor.TransformPoint(c) : anchor.position + anchor.rotation * (c * 0.08f);
                    _corners.Add(_sheet.ToSheet(transform.InverseTransformPoint(w)));
                }
                var local = transform.InverseTransformPoint(anchor.position);
                var outward = IsBodyAnchor(anchor) ? transform.InverseTransformDirection(anchor.forward) : new Vector3(local.x, 0f, local.z);
                items.Add(new BoardItem
                {
                    Region = new BoardRegion(BoardProjection.RegionOf(_corners), -local.z, BoardProjection.IsBehind(outward)),
                    Key = m.Key, Title = m.Pocket.Name, Detail = m.Contents, Line = m.Pocket.Line, Veiled = m.Pocket.Veiled, Payload = pocket,
                });
                _boardPockets.Add(pocket);
                _boardMarkers.Add(mi);
            }
            _sheet.SetItems(items);
        }

        // --- Przesuw dłoni po ciele po wyborze z planszy ---

        /// <summary>Dłoń kładzie się na ciele po stronie kieszeni (ręka z zegara) i przesuwa po powierzchni do niej; potem sięga jak w dotyku.</summary>
        private bool StartGlide(Pocket pocket)
        {
            var anchor = equipment != null ? equipment.AnchorOf(pocket) : null;
            if (anchor == null || !IsBodyAnchor(anchor) || handler == null) return false;
            float stature = Stature;
            var to = BodyTouch.Step(BodyTouch.ToSurface(transform.InverseTransformPoint(anchor.position)), Vector2.zero, stature, touchSettings);
            var hand = BodyTouch.HandFor(to.Angle, Hand.Left, rightHandFromDegrees, 0f);
            if (!BeginTouch(hand)) return false;
            _glidePocket = pocket;
            _glideFrom = _touchPoint;
            _glideTo = to;
            _glideT = 0f;
            _glideDuration = Mathf.Clamp(glideBase + BodyTouch.SurfaceDistance(_glideFrom, _glideTo, stature) / Mathf.Max(0.1f, glideSpeed), glideMin, glideMax);
            _glideOn = true;
            ApplyTouchPose(stature);
            return true;
        }

        private void TickBoardGlide()
        {
            if (!_glideOn) return;
            if (!_touchOn) { _glideOn = false; return; }
            float stature = Stature;
            _glideT = Mathf.Min(1f, _glideT + Time.deltaTime / Mathf.Max(0.01f, _glideDuration));
            float k = Mathf.SmoothStep(0f, 1f, _glideT);
            _touchPoint = new SurfacePoint(Mathf.Lerp(_glideFrom.Angle, _glideTo.Angle, k), Mathf.Lerp(_glideFrom.Height, _glideTo.Height, k));
            RefreshTouchPockets(stature);
            if (_glideT >= 1f) _touchIndex = _touchPockets.IndexOf(_glidePocket);
            ApplyTouchPose(stature);
            if (_glideT < 1f) return;
            _glideOn = false;
            var pocket = _glidePocket;
            _glidePocket = null;
            ReachFromTouch(pocket);
        }

        private void DestroyBoard()
        {
            if (_sheetBake != null) Destroy(_sheetBake);
            _sheetBake = null;
        }

        // --- Rysowanie: wymienny widok ---

        private void DrawBoard() => BoardView?.Draw(BoardScreenRect, _sheet, "H: kieszenie (rzut, jak w lustrze)   mysz: dłoń   F / LPM: sięgnij   U: dotyk");

        // --- Do testów i zrzutów (bez myszy) ---

        /// <summary>Ustawia znacznik dłoni planszy (obraz 0..1) i odświeża kieszeń pod nim.</summary>
        public void PointBoard(Vector2 uv) => _sheet.Point(uv);

        /// <summary>Wybór kieszeni pod znacznikiem dłoni jak F/LPM (zrzuty, testy).</summary>
        public bool ConfirmBoard()
        {
            var pocket = BoardPocket;
            return pocket != null && ChooseOnBoard(pocket);
        }
    }
}
