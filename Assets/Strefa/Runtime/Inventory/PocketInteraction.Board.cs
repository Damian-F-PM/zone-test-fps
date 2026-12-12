using System.Collections.Generic;
using Strefa.Debugging;
using Strefa.Player.Hands;
using Strefa.UI;
using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wariant „Plansza” pod H: półprzezroczysty rzut prawdziwej postaci gracza z jej oporządzeniem (osobna kamera ortograficzna od przodu,
    /// tylko renderery gracza na chwilę przeniesione na warstwę <see cref="BoardLayer"/>, obraz odbity jak w lustrze), z boku ekranu.
    /// Kieszenie linii 1 i 2 to prostokąty z rzutów ich klocków (<see cref="BoardProjection"/>); mysz przesuwa znacznik dłoni, kieszeń pod nim
    /// świeci, nazwa i zawartość są przy dłoni. F/LPM: plansza znika, dłoń przesuwa się po ciele do kieszeni (jak w dotyku) i sięga.
    /// </summary>
    public sealed partial class PocketInteraction
    {
        /// <summary>Warstwa, na którą renderery gracza trafiają tylko na czas renderu planszy (pierścień 3D ma 31).</summary>
        public const int BoardLayer = 30;

        [Header("H: plansza (rzut postaci)")]
        [Tooltip("Wysokość planszy (część wysokości ekranu); plansza stoi przy lewej krawędzi, środek ekranu zostaje wolny.")]
        [SerializeField, Range(0.4f, 0.95f)] private float boardHeight = 0.8f;
        [Tooltip("Co ile sekund rzut postaci jest odświeżany, gdy plansza jest otwarta.")]
        [SerializeField] private float boardRefresh = 0.2f;
        [Tooltip("Przesuw dłoni po ciele od zamknięcia planszy do kieszeni: czas = podstawa + droga / prędkość (s, m/s), w granicach.")]
        [SerializeField] private float glideBase = 0.12f, glideSpeed = 1.6f, glideMin = 0.2f, glideMax = 0.55f;

        private Camera _boardCam;
        private RenderTexture _boardTex;
        private float _boardRenderedAt = -1f;
        private Vector2 _boardCursor = BoardProjection.CursorStart;
        private int _boardHover = -1;
        private bool _boardSpent;
        private readonly List<BoardRegion> _boardRegions = new List<BoardRegion>();
        private readonly List<Pocket> _boardPockets = new List<Pocket>();
        private readonly List<int> _boardMarkers = new List<int>();
        private readonly List<Renderer> _boardRenderers = new List<Renderer>();
        private readonly List<(int layer, ShadowCastingMode shadows)> _boardSaved = new List<(int, ShadowCastingMode)>();
        private readonly Vector3[] _corners = new Vector3[8];
        // Przesuw dłoni po wyborze z planszy
        private bool _glideOn;
        private Pocket _glidePocket;
        private SurfacePoint _glideFrom, _glideTo;
        private float _glideT, _glideDuration;

        /// <summary>Plansza: znacznik dłoni (obraz 0..1, y w górę) i kieszeń pod nim.</summary>
        public Vector2 BoardCursor => _boardCursor;
        public int BoardHover => _boardHover;
        public Pocket BoardPocket => _schematicOpen && _boardHover >= 0 && _boardHover < _boardPockets.Count ? _boardPockets[_boardHover] : null;
        public IReadOnlyList<BoardRegion> BoardRegions => _boardRegions;
        public IReadOnlyList<Pocket> BoardRegionPockets => _boardPockets;
        /// <summary>Rzut postaci (do zrzutów i testów).</summary>
        public RenderTexture BoardTexture => _boardTex;
        /// <summary>Dłoń przesuwa się po ciele do kieszeni wybranej na planszy.</summary>
        public bool BoardGliding => _glideOn;
        public float LastGlideDuration => _glideDuration;

        private void OpenBoard()
        {
            _boardCursor = BoardProjection.CursorStart;
            _boardHover = -1;
            _boardRenderedAt = -1f;
            RenderBoard();
        }

        /// <summary>Klatka planszy: rzut co <see cref="boardRefresh"/>, dłoń za myszą, F/LPM wybiera. True: wybór ruszył.</summary>
        private bool TickBoard(bool confirm)
        {
            if (Time.unscaledTime - _boardRenderedAt >= boardRefresh) RenderBoard();
            float h = BoardScreenHeight;
            _boardCursor = BoardProjection.MoveCursor(_boardCursor, new Vector2(input.PointerDelta.x / (h * BoardProjection.Aspect), input.PointerDelta.y / h));
            _boardHover = BoardProjection.RegionAt(_boardRegions, _boardCursor, _boardHover);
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

        /// <summary>Render rzutu postaci i prostokąty kieszeni w nim.</summary>
        private void RenderBoard()
        {
            _boardRenderedAt = Time.unscaledTime;
            if (_boardCam == null)
            {
                var go = new GameObject("BoardCamera") { hideFlags = HideFlags.HideAndDontSave };
                _boardCam = go.AddComponent<Camera>();
                _boardCam.enabled = false;
                _boardCam.orthographic = true;
                _boardCam.clearFlags = CameraClearFlags.SolidColor;
                _boardCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _boardCam.cullingMask = 1 << BoardLayer;
                _boardCam.nearClipPlane = 0.05f;
                _boardCam.farClipPlane = 8f;
            }
            if (_boardTex == null)
            {
                _boardTex = new RenderTexture(Mathf.RoundToInt(640 * BoardProjection.Aspect), 640, 24, RenderTextureFormat.ARGB32) { name = "BoardProjection" };
                _boardCam.targetTexture = _boardTex;
            }
            float stature = Stature;
            var (ortho, center) = BoardProjection.Frame(stature);
            _boardCam.orthographicSize = ortho;
            _boardCam.aspect = BoardProjection.Aspect;
            _boardCam.transform.SetPositionAndRotation(transform.position + Vector3.up * center + transform.forward * 3f,
                Quaternion.LookRotation(-transform.forward, Vector3.up));

            // Tylko renderery gracza, na chwilę na warstwie planszy; ukryte przed kamerą oczu (głowa) w rzucie widać.
            _boardRenderers.Clear();
            _boardSaved.Clear();
            GetComponentsInChildren(false, _boardRenderers);
            for (int i = _boardRenderers.Count - 1; i >= 0; i--)
                if (!_boardRenderers[i].enabled || _boardRenderers[i].gameObject.layer == RingView.Layer) _boardRenderers.RemoveAt(i);
            foreach (var r in _boardRenderers)
            {
                _boardSaved.Add((r.gameObject.layer, r.shadowCastingMode));
                r.gameObject.layer = BoardLayer;
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) r.shadowCastingMode = ShadowCastingMode.On;
            }
            try { _boardCam.Render(); }
            finally
            {
                for (int i = 0; i < _boardRenderers.Count; i++)
                {
                    if (_boardRenderers[i] == null) continue;
                    _boardRenderers[i].gameObject.layer = _boardSaved[i].layer;
                    _boardRenderers[i].shadowCastingMode = _boardSaved[i].shadows;
                }
            }
            RefreshBoardRegions();
        }

        private void RefreshBoardRegions()
        {
            var keep = BoardPocket;
            _boardRegions.Clear();
            _boardPockets.Clear();
            _boardMarkers.Clear();
            for (int mi = 0; mi < _schematic.Count; mi++)
            {
                var pocket = PocketOf(_schematic[mi]);
                var anchor = pocket != null && equipment != null ? equipment.AnchorOf(pocket) : null;
                if (anchor == null) continue;
                // Klocek kieszeni: skala kotwicy to jej wymiary (bez wymiarów: mała kostka wokół punktu).
                var size = anchor.lossyScale;
                bool sized = size.x < 0.6f && size.y < 0.6f && size.z < 0.6f;
                for (int k = 0; k < 8; k++)
                {
                    var c = new Vector3((k & 1) == 0 ? -0.5f : 0.5f, (k & 2) == 0 ? -0.5f : 0.5f, (k & 4) == 0 ? -0.5f : 0.5f);
                    _corners[k] = sized ? anchor.TransformPoint(c) : anchor.position + anchor.rotation * (c * 0.08f);
                }
                for (int k = 0; k < 8; k++) _corners[k] = _boardCam.WorldToViewportPoint(_corners[k]);
                float depth = _boardCam.WorldToViewportPoint(anchor.position).z;
                var radial = Vector3.ProjectOnPlane(anchor.position - transform.position, Vector3.up);
                bool behind = BoardProjection.IsBehind(IsBodyAnchor(anchor) ? anchor.forward : radial, _boardCam.transform.forward);
                _boardRegions.Add(new BoardRegion(BoardProjection.RegionOf(_corners), depth, behind));
                _boardPockets.Add(pocket);
                _boardMarkers.Add(mi);
            }
            _boardHover = keep != null ? _boardPockets.IndexOf(keep) : -1;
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
            if (_boardCam != null) Destroy(_boardCam.gameObject);
            if (_boardTex != null) { _boardTex.Release(); Destroy(_boardTex); }
            _boardCam = null;
            _boardTex = null;
        }

        // --- Rysowanie (IMGUI) ---

        private Vector2 BoardGui(Rect board, Vector2 uv) => new Vector2(board.x + uv.x * board.width, board.y + (1f - uv.y) * board.height);

        /// <summary>Plansza: tło, rzut postaci (lustro), obrysy kieszeni, znacznik dłoni, opis kieszeni pod dłonią przy dłoni.</summary>
        private void DrawBoard()
        {
            _schematicStyle ??= new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft, wordWrap = false, padding = new RectOffset(8, 8, 4, 4), richText = true };
            _schematicKeyStyle ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(fontSize * 0.85f), alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
            var board = BoardScreenRect;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.3f);
            GUI.DrawTexture(board, Texture2D.whiteTexture);
            if (_boardTex != null)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.9f);
                GUI.DrawTextureWithTexCoords(board, _boardTex, new Rect(1f, 0f, -1f, 1f)); // lustro: lewa strona ciała po lewej
            }
            GUI.color = old;

            for (int i = 0; i < _boardRegions.Count; i++)
            {
                var region = _boardRegions[i];
                var m = _schematic[_boardMarkers[i]];
                bool line2 = m.Pocket.Line == 2, hover = i == _boardHover;
                var a = BoardGui(board, new Vector2(region.Rect.xMin, region.Rect.yMax));
                var r = new Rect(a.x, a.y, region.Rect.width * board.width, region.Rect.height * board.height);
                var color = line2 ? new Color(1f, 0.84f, 0.1f, 0.75f) : new Color(0.9f, 0.15f, 0.1f, 0.75f);
                if (region.Behind) color.a = 0.35f; // z tyłu ciała: blady obrys
                if (hover)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.18f);
                    GUI.DrawTexture(r, Texture2D.whiteTexture);
                    GUI.color = old;
                    color = Color.white;
                }
                float w = hover ? 3f : 1.5f;
                DrawLine(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), color, w);
                DrawLine(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), color, w);
                DrawLine(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), color, w);
                DrawLine(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), color, w);
                if (line2)
                {
                    _schematicKeyStyle.normal.textColor = color;
                    GUI.Label(new Rect(r.xMin + 2f, r.yMin, 24f, 20f), m.Key, _schematicKeyStyle);
                }
            }

            var title = new GUIContent("H: kieszenie (rzut, jak w lustrze)   mysz: dłoń   F / LPM: sięgnij   U: dotyk");
            Vector2 ts = _iconStyle.CalcSize(title);
            GUI.Box(new Rect(board.x, board.y - ts.y - 4f, ts.x, ts.y), title, _iconStyle);

            var hand = BoardGui(board, _boardCursor);
            float marker = Mathf.Max(18f, board.height * 0.03f);
            DrawIcon(GazeIcons.Dot, hand, marker * 1.3f, new Color(0.93f, 0.8f, 0.66f, 0.95f));
            DrawIcon(GazeIcons.Dot, hand, marker * 0.45f, new Color(0.25f, 0.18f, 0.12f, 0.95f));

            if (_boardHover >= 0 && _boardHover < _boardMarkers.Count)
            {
                var m = _schematic[_boardMarkers[_boardHover]];
                string where = _boardRegions[_boardHover].Behind ? "  <i>(z tyłu)</i>" : "";
                var text = new GUIContent($"<b>{m.Key}</b>  {m.Pocket.Name}{(m.Pocket.Veiled ? "  <i>(pod okryciem)</i>" : "")}{where}\n{m.Contents}");
                Vector2 ls = _schematicStyle.CalcSize(text);
                var rect = new Rect(hand.x + marker, hand.y - ls.y * 0.5f, ls.x, ls.y);
                rect.x = Mathf.Min(rect.x, Screen.width - ls.x - 4f);
                GUI.color = new Color(0.07f, 0.07f, 0.07f, 0.85f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = old;
                GUI.Box(rect, text, _schematicStyle);
            }
        }

        // --- Do testów i zrzutów (bez myszy) ---

        /// <summary>Ustawia znacznik dłoni planszy (obraz 0..1) i odświeża kieszeń pod nim.</summary>
        public void PointBoard(Vector2 uv)
        {
            _boardCursor = BoardProjection.MoveCursor(uv, Vector2.zero);
            _boardHover = BoardProjection.RegionAt(_boardRegions, _boardCursor, _boardHover);
        }

        /// <summary>Wybór kieszeni pod znacznikiem dłoni jak F/LPM (zrzuty, testy).</summary>
        public bool ConfirmBoard()
        {
            var pocket = BoardPocket;
            return pocket != null && ChooseOnBoard(pocket);
        }
    }
}
