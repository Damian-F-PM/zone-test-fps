using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Nakłada wymiary (<see cref="BodyProportions"/>) na szkielet postaci: pozycje stawów i skale dzieci kształtu
    /// (<see cref="SkeletonLayout.ShapeSuffix"/>). Siatki skórowane na kształtach (ciało, ubrania, kamizelki,
    /// powłoki warstw) rozciągają się same, bo ich bindpose są z T-pozy manekina 1:1.
    /// Z presetem bierze wymiary z assetu; bez niego z pola <see cref="Local"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BodyShape : MonoBehaviour
    {
        [SerializeField] private BodyProportionsPreset preset;
        [SerializeField] private BodyProportions local = new BodyProportions();
        [Tooltip("Stawy w kolejności SkeletonLayout.Bones.")]
        [SerializeField] private Transform[] joints;
        [Tooltip("Dzieci kształtu w kolejności SkeletonLayout.Bones.")]
        [SerializeField] private Transform[] shapes;

        public BodyProportionsPreset Preset => preset;
        public BodyProportions Local => local;
        public BodyProportions Proportions => preset != null ? preset.Proportions : local;
        /// <summary>Ostatnio nałożony szkielet (pozycje stawów w T-pozie).</summary>
        public SkeletonLayout.Pose Pose { get; private set; }

        public void Configure(Transform[] jointBones, Transform[] shapeBones, BodyProportionsPreset proportionsPreset = null, BodyProportions proportions = null)
        {
            joints = jointBones;
            shapes = shapeBones;
            preset = proportionsPreset;
            if (proportions != null) local = proportions.Clone();
            Apply();
        }

        /// <summary>Przelicza szkielet z bieżących wymiarów.</summary>
        public void Apply()
        {
            if (joints == null || shapes == null || joints.Length != SkeletonLayout.Bones.Count) return;
            Pose = SkeletonLayout.Evaluate(Proportions);
            for (int i = 0; i < joints.Length; i++)
            {
                if (joints[i] != null) joints[i].localPosition = Pose.Positions[i];
                if (shapes[i] != null) shapes[i].localScale = Pose.Scales[i];
            }
            if (TryGetComponent<FirstPersonBodySolver>(out var solver)) solver.RefreshRestPosition();
        }

        private void OnEnable() => BodyProportionsPreset.Changed += OnPresetChanged;
        private void OnDisable() => BodyProportionsPreset.Changed -= OnPresetChanged;
        private void OnPresetChanged(BodyProportionsPreset changed) { if (changed == preset) Apply(); }
        private void OnValidate() => Apply();
    }
}
