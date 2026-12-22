using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Które kroki rozbierania są zrobione i gdzie przez to leżą części. Pilnuje kolejności w obie strony.</summary>
    public sealed class FieldStripState
    {
        private readonly FieldStripProcedure _p;
        private readonly HashSet<string> _done = new HashSet<string>();

        public FieldStripState(FieldStripProcedure procedure) { _p = procedure; }

        public bool IsAssembled => _done.Count == 0;
        public bool IsDone(string step) => _done.Contains(step);
        public void AssembleAll() => _done.Clear();

        public bool CanDo(StripStep step, out string reason)
        {
            reason = "";
            if (step == null || _done.Contains(step.Id)) { reason = "Już zrobione"; return false; }
            foreach (var a in step.After)
                if (!_done.Contains(a)) { reason = $"Najpierw: {_p.Step(a).Label}"; return false; }
            return true;
        }

        public bool TryDo(string id, out string reason)
        {
            if (!CanDo(_p.Step(id), out reason)) return false;
            _done.Add(id);
            return true;
        }

        public bool CanUndo(StripStep step, out string reason)
        {
            reason = "";
            if (step == null || !_done.Contains(step.Id)) { reason = "Ta część jest na miejscu"; return false; }
            foreach (var s in _p.Steps)
            {
                if (!_done.Contains(s.Id) || !s.After.Contains(step.Id)) continue;
                if (s.CheckOnly && CanUndo(s, out reason)) continue;
                if (!s.CheckOnly) reason = $"Najpierw załóż: {_p.Part(s.PartId).Name}";
                return false;
            }
            return true;
        }

        public bool TryUndo(string id, out string reason)
        {
            var step = _p.Step(id);
            if (!CanUndo(step, out reason)) return false;
            Undo(step);
            return true;
        }

        private void Undo(StripStep step)
        {
            foreach (var s in _p.Steps)
                if (s.CheckOnly && _done.Contains(s.Id) && s.After.Contains(step.Id)) Undo(s);
            _done.Remove(step.Id);
        }

        /// <summary>Następny krok dla tej części. Gdy nic nie da się zrobić, null i powód (pusty, gdy część już nie ma kroków).</summary>
        public StripStep Next(string partId, bool assembling, out string reason)
        {
            reason = "";
            string blocked = "";
            for (int i = 0; i < _p.Steps.Count; i++)
            {
                var s = _p.Steps[assembling ? _p.Steps.Count - 1 - i : i];
                if (s.PartId != partId || _done.Contains(s.Id) != assembling || (assembling && s.CheckOnly)) continue;
                if (assembling ? CanUndo(s, out var why) : CanDo(s, out why)) return s;
                if (blocked == "") blocked = why;
            }
            reason = blocked;
            return null;
        }

        public bool IsVisible(string partId)
        {
            var part = _p.Part(partId);
            return part != null && (string.IsNullOrEmpty(part.ShownAfter) || _done.Contains(part.ShownAfter));
        }

        public Rect RectOf(string partId)
        {
            var part = _p.Part(partId);
            foreach (var s in _p.Steps)
                if (s.Moves && s.PartId == partId && _done.Contains(s.Id)) return new Rect(s.To, part.Home.size);
            if (string.IsNullOrEmpty(part.Parent)) return part.Home;
            Vector2 shift = RectOf(part.Parent).position - _p.Part(part.Parent).Home.position;
            return new Rect(part.Home.position + shift, part.Home.size);
        }
    }
}
