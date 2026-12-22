using Strefa.Inventory;
using Strefa.Player;
using Strefa.UI;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>
    /// Stół opatrunkowy: spojrzenie + F otwiera leczenie ran (<see cref="TreatmentSession"/>) z zapasami bez limitu
    /// i bez nocnego limitu czasu. Do testów minigier; tak samo może działać stacja w bazie.
    /// </summary>
    public sealed class TreatmentTable : MonoBehaviour
    {
        [Tooltip("Zasięg wzroku (m).")] public float Reach = 2.5f;

        private PlayerInputReader _input;
        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private LookController _look;
        private PocketInteraction _pockets;
        private TreatmentPanel _panel;
        private CampSettings _settings;
        private bool _focus, _locked, _prevHands, _prevPockets, _prevMove, _prevMouse;
        private GUIStyle _hint;

        private void Start()
        {
            _input = FindFirstObjectByType<PlayerInputReader>();
            if (_input == null) { enabled = false; return; }
            var player = _input.transform.root;
            _vitals = player.GetComponentInChildren<PlayerVitals>();
            _motor = player.GetComponentInChildren<PlayerMotor>();
            _look = player.GetComponentInChildren<LookController>();
            _pockets = player.GetComponentInChildren<PocketInteraction>();
            _panel = gameObject.AddComponent<TreatmentPanel>();
            _settings = CampSettings.CreateDefault();
        }

        private void OnDisable() { SetFocus(false); if (_panel != null) _panel.Close(); Lock(false); }
        private void OnDestroy() { if (_settings != null) Destroy(_settings); }

        private void Update()
        {
            if (_panel == null || _vitals == null) return;
            if (_panel.Blocks) return;
            if (_locked) { Lock(false); return; }
            bool busy = _pockets != null && (_pockets.ModeActive || _pockets.Busy || _pockets.ExternalBusy);
            SetFocus(!busy && LookedAt());
            if (!_focus || !_input.InteractPressedThisFrame) return;
            SetFocus(false);
            Lock(true);
            _panel.Open(new TreatmentSession(_settings, _vitals.Model, GameClock.Current, _ => true, _ => true, limitByDawn: false, seed: System.Environment.TickCount));
        }

        private bool LookedAt()
        {
            var eye = Camera.main;
            return eye != null && Physics.Raycast(eye.transform.position, eye.transform.forward, out var hit, Reach, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.transform.IsChildOf(transform);
        }

        private void SetFocus(bool on)
        {
            if (on == _focus) return;
            _focus = on;
            if (_pockets != null) _pockets.ExternalInteractTarget = on;
        }

        private void Lock(bool on)
        {
            if (on == _locked) return;
            _locked = on;
            if (on)
            {
                _prevHands = _input.HandsBusy; _input.UiCursor = true; _input.HandsBusy = true; _input.SetMenu(this, true);
                if (_pockets != null) { _prevPockets = _pockets.ExternalBusy; _pockets.ExternalBusy = true; }
                if (_motor != null) { _prevMove = _motor.MovementLocked; _motor.MovementLocked = true; }
                if (_look != null) { _prevMouse = _look.MouseCaptured; _look.MouseCaptured = true; }
                return;
            }
            _input.UiCursor = false; _input.HandsBusy = _prevHands; _input.SetMenu(this, false);
            if (_pockets != null) { _pockets.ExternalBusy = _prevPockets; _pockets.RefreshHotkeys(); }
            if (_motor != null) _motor.MovementLocked = _prevMove;
            if (_look != null) _look.MouseCaptured = _prevMouse;
        }

        private void OnGUI()
        {
            if (!_focus) return;
            _hint ??= new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            var content = new GUIContent("Stół opatrunkowy   F: lecz rany");
            var size = _hint.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height * 0.5f + 40f, size.x, size.y), content, _hint);
        }
    }
}
