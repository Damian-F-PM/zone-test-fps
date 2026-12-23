using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Blendshape'y korekcyjne rąk długich okryć (generator: <c>korekta_reka_&lt;L|P&gt;_&lt;bok|przod|gora&gt;</c>, opis <c>korekty</c>):
    /// co klatkę po animacji waga każdego klucza z kierunku ramienia (<see cref="ArmCorrectives.Weights"/>), na siatce rzeczy
    /// i jej doszywkach (<c>&lt;nazwa&gt;__&lt;id&gt;</c>, ten sam klucz).
    /// </summary>
    public sealed partial class Equipment
    {
        /// <summary>Jedna siatka i jeden zestaw kluczy: indeksy blendshape'ów punktów (−1 = punkt bez klucza albo brak w siatce).</summary>
        private sealed class CorrectiveBinding
        {
            public SkinnedMeshRenderer Renderer;
            public CorrectiveSet Set;
            public int[] Shapes;
            public float[] Weights;
            public Transform Upper, Lower;
        }

        private void BindCorrectives(WearableDefinition def, List<SkinnedMeshRenderer> surfaces, List<CorrectiveBinding> into)
        {
            if (def.Correctives == null || def.Correctives.Count == 0) return;
            foreach (var set in def.Correctives)
            {
                if (set?.Points == null || set.Points.Count == 0) continue;
                var upper = Bone(set.Bone);
                var lower = Bone(ChildOf(set.Bone));
                if (upper == null || lower == null) continue;
                foreach (var smr in surfaces)
                {
                    var mesh = smr != null ? smr.sharedMesh : null;
                    if (mesh == null || mesh.blendShapeCount == 0) continue;
                    var idx = new int[set.Points.Count];
                    bool any = false;
                    for (int i = 0; i < idx.Length; i++)
                    {
                        var shape = set.Points[i].Shape;
                        idx[i] = string.IsNullOrEmpty(shape) ? -1 : mesh.GetBlendShapeIndex(shape);
                        any |= idx[i] >= 0;
                    }
                    if (!any) continue;
                    // Wagi po IK rąk (FirstPersonBodySolver, kolejność 100): osobny komponent z późniejszą kolejnością.
                    if (!TryGetComponent<EquipmentCorrectives>(out _)) gameObject.AddComponent<EquipmentCorrectives>();
                    into.Add(new CorrectiveBinding { Renderer = smr, Set = set, Shapes = idx, Weights = new float[idx.Length], Upper = upper, Lower = lower });
                }
            }
        }

        private static HumanBodyBones ChildOf(HumanBodyBones bone) => bone switch
        {
            HumanBodyBones.LeftUpperArm => HumanBodyBones.LeftLowerArm,
            HumanBodyBones.RightUpperArm => HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftLowerArm => HumanBodyBones.LeftHand,
            HumanBodyBones.RightLowerArm => HumanBodyBones.RightHand,
            _ => bone,
        };


        /// <summary>Ustawia wagi kluczy korekcyjnych na wszystkich założonych rzeczach (też z testów i edytora).</summary>
        public void UpdateCorrectives()
        {
            if (animator == null) return;
            UpdateGarmentShapes();
            var root = animator.transform;
            foreach (var v in _visuals.Values)
                foreach (var b in v.Correctives)
                {
                    if (b.Renderer == null || b.Upper == null || b.Lower == null) continue;
                    var dir = root.InverseTransformDirection(b.Lower.position - b.Upper.position);
                    if (dir.sqrMagnitude < 1e-10f) continue;
                    ArmCorrectives.Weights(ArmCorrectives.ToLimb(dir, b.Set.Left), b.Set.Points, b.Set.Exponent, b.Weights);
                    for (int i = 0; i < b.Shapes.Length; i++)
                        if (b.Shapes[i] >= 0) b.Renderer.SetBlendShapeWeight(b.Shapes[i], b.Weights[i] * 100f);
                }
        }
    }
}
