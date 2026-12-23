using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Klucze korekcyjne ubrań z wtyczki kroju (<see cref="GarmentCorrectives"/>): rozpoznawane po nazwach w siatce, więc
    /// rzecz nie potrzebuje żadnych dodatkowych danych. Wagi co klatkę po IK (<see cref="EquipmentCorrectives"/>).
    /// </summary>
    public sealed partial class Equipment
    {
        private sealed class GarmentBinding
        {
            public SkinnedMeshRenderer Renderer;
            public readonly List<(int Index, GarmentShape Shape)> Shapes = new List<(int, GarmentShape)>();
        }

        private Transform[] _bendBones;

        private void BindGarmentShapes(List<SkinnedMeshRenderer> surfaces, List<GarmentBinding> into)
        {
            foreach (var smr in surfaces)
            {
                var mesh = smr != null ? smr.sharedMesh : null;
                if (mesh == null) continue;
                var binding = new GarmentBinding { Renderer = smr };
                for (int i = 0; i < mesh.blendShapeCount; i++)
                    if (GarmentCorrectives.TryParse(mesh.GetBlendShapeName(i), out var shape)) binding.Shapes.Add((i, shape));
                if (binding.Shapes.Count == 0) continue;
                if (!TryGetComponent<EquipmentCorrectives>(out _)) gameObject.AddComponent<EquipmentCorrectives>();
                into.Add(binding);
            }
        }

        private void UpdateGarmentShapes()
        {
            bool any = false;
            foreach (var v in _visuals.Values) any |= v.Garments.Count > 0;
            if (!any) return;
            _bendBones ??= new[]
            {
                Bone(HumanBodyBones.Hips),
                Bone(HumanBodyBones.LeftShoulder), Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand),
                Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot),
                Bone(HumanBodyBones.RightShoulder), Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand),
                Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot),
            };
            foreach (var b in _bendBones) if (b == null) return;
            var left = Bend(1);
            var right = Bend(8);
            foreach (var v in _visuals.Values)
                foreach (var g in v.Garments)
                {
                    if (g.Renderer == null) continue;
                    foreach (var (index, shape) in g.Shapes)
                        g.Renderer.SetBlendShapeWeight(index, 100f * GarmentCorrectives.Weight(shape, left, right));
                }
        }

        private GarmentBend Bend(int first)
        {
            var b = _bendBones;
            Vector3 upper = b[first + 2].position - b[first + 1].position, fore = b[first + 3].position - b[first + 2].position;
            Vector3 thigh = b[first + 5].position - b[first + 4].position, shin = b[first + 6].position - b[first + 5].position;
            return GarmentCorrectives.Measure(b[first].InverseTransformDirection(upper), upper, fore,
                b[0].InverseTransformDirection(thigh), thigh, shin);
        }
    }
}
