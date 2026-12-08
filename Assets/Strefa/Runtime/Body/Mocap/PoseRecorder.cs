using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body.Mocap
{
    /// <summary>
    /// Nagrywanie bez MonoBehaviour: co próbkę zapisuje nadgarstek każdej dłoni w układzie jej celu, na koniec
    /// redukuje gęste nagranie do klatek kluczowych (<see cref="KeyframeReducer"/>) i wypełnia <see cref="PoseClip"/>.
    /// </summary>
    public sealed class PoseRecorder
    {
        private readonly IHandSource _source;
        private readonly List<HandKeyframe> _left = new List<HandKeyframe>(), _right = new List<HandKeyframe>();
        private Transform _leftTarget, _rightTarget;
        private string _leftName, _rightName;
        private float _time;

        public bool Recording { get; private set; }
        public int Samples => Mathf.Max(_left.Count, _right.Count);

        public PoseRecorder(IHandSource source) { _source = source; }

        /// <param name="leftTarget">Cel lewej dłoni (null = lewa nienagrywana).</param>
        public void Start(Transform leftTarget, string leftName, Transform rightTarget, string rightName)
        {
            _left.Clear(); _right.Clear();
            _leftTarget = leftTarget; _rightTarget = rightTarget;
            _leftName = leftName ?? ""; _rightName = rightName ?? "";
            _time = 0f;
            Recording = true;
            Sample(0f);
        }

        public void Sample(float dt)
        {
            if (!Recording) return;
            _time += dt;
            Add(false, _leftTarget, _left);
            Add(true, _rightTarget, _right);
        }

        private void Add(bool right, Transform target, List<HandKeyframe> list)
        {
            if (target == null || !_source.TryGetHand(right, out var p, out var r, out var fingers)) return;
            list.Add(new HandKeyframe(_time, target.InverseTransformPoint(p), Quaternion.Inverse(target.rotation) * r, fingers));
        }

        public void Stop(PoseClip into, KeyframeReducer.Tolerance tolerance, string source)
        {
            Recording = false;
            into.Left = new HandTrack { Target = _leftName, Keys = KeyframeReducer.Reduce(_left, tolerance) };
            into.Right = new HandTrack { Target = _rightName, Keys = KeyframeReducer.Reduce(_right, tolerance) };
            into.Source = source;
        }
    }
}
