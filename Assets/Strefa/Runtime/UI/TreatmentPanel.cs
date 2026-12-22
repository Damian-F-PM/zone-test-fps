using Strefa.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Strefa.UI
{
    /// <summary>
    /// Spina sesję leczenia z widokiem i wejściem. Otwiera go ekran obozu i stół opatrunkowy; blokadę ruchu i kursor
    /// ustawia ten, kto otwiera. Zamyka się sam po Esc albo śmierci.
    /// </summary>
    public sealed class TreatmentPanel : MonoBehaviour
    {
        private int _closedFrame = -1, _choice = -1;
        private bool _back, _pressed, _held;
        private Vector2 _cursor;

        public ITreatmentView View = new TreatmentGuiView();
        public TreatmentSession Session { get; private set; }
        public bool IsOpen => Session != null;
        /// <summary>Otwarty albo zamknięty w tej klatce (ten sam Esc nie zamyka ekranu pod spodem).</summary>
        public bool Blocks => IsOpen || _closedFrame == UnityEngine.Time.frameCount;

        public void Open(TreatmentSession session) { Session = session; ResetInput(); }

        public void Close()
        {
            if (Session == null) return;
            Session = null;
            _closedFrame = UnityEngine.Time.frameCount;
        }

        private void ResetInput() { _choice = -1; _back = _pressed = _held = false; }

        private void Update()
        {
            if (Session == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) _back = true;
            bool dead = Session.Status == null || Session.Status.Dead;
            if (dead || (_back && Session.Active == null)) { Close(); ResetInput(); return; }
            if (_back) { Session.Cancel(); ResetInput(); return; }
            if (_choice >= 0) Session.Choose(_choice);
            else Session.Tick(_cursor, _pressed, _held, UnityEngine.Time.deltaTime);
            _choice = -1;
            _pressed = false;
        }

        private void OnGUI()
        {
            if (Session == null) return;
            GUI.depth = -20;
            var input = View.Draw(Session);
            // OnGUI bywa wołane kilka razy na klatkę: kliknięcia zapamiętuje do Update.
            if (input.Choice >= 0) _choice = input.Choice;
            _back |= input.Back;
            _pressed |= input.Pressed;
            _held = input.Held;
            _cursor = input.Cursor;
        }
    }
}
