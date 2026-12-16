using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Fałdy ubrań w ruchu (generator: sekcja <c>normalne</c>, mapy zmarszczek): slot tkaniny głównej siatki rzeczy dostaje
    /// materiał Strefa/Ubranie (<see cref="WrinkleMaps.Material"/>), a co klatkę po IK wagi map pozy z kątów stawów
    /// (<see cref="ClothWrinkles"/>) idą w MaterialPropertyBlock slotu razem z kolorem greybox (blok jest wspólny: kolor
    /// trzeba dokładać przy każdej zmianie wag).
    /// </summary>
    public sealed partial class Equipment
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int[] WrinkleWeightIds =
        {
            Shader.PropertyToID("_WrinkleWeights0"), Shader.PropertyToID("_WrinkleWeights1"), Shader.PropertyToID("_WrinkleWeights2"),
        };

        /// <summary>Jedna siatka z materiałem Strefa/Ubranie: kości stron per wpis i ostatnio wysłane wagi slotów.</summary>
        private sealed class WrinkleBinding
        {
            public SkinnedMeshRenderer Renderer;
            public int MaterialSlot;
            public Color Color;
            public List<WrinkleEntry> Entries;
            public Transform[][] Left, Right;
            public float[] WeightLeft, WeightRight;
            public readonly Vector4[] Slots = new Vector4[ClothWrinkles.Slots];
            public readonly Vector4[] Sent = new Vector4[ClothWrinkles.Slots];
            public bool SentOnce;
        }

        private readonly List<Vector3> _wrinklePositions = new List<Vector3>(3);

        /// <summary>
        /// Materiał slotu tkaniny dla siatki z modelu: materiał zmarszczek rzeczy dla głównej siatki, null dla doszywek
        /// (<c>&lt;nazwa&gt;__&lt;id&gt;</c>: mają własne UV, mapy generatora są w UV głównej siatki) i rzeczy bez map.
        /// </summary>
        private static Material FabricMaterial(WearableDefinition def, SkinnedMeshRenderer source)
        {
            if (def?.Wrinkles == null || !def.Wrinkles.IsSet || source == null) return null;
            var mesh = source.sharedMesh;
            if (source.name.Contains("__") || (mesh != null && mesh.name.Contains("__"))) return null;
            return def.Wrinkles.Material;
        }

        private void BindWrinkles(WearableDefinition def, List<SkinnedMeshRenderer> surfaces, Color color, List<WrinkleBinding> into)
        {
            var maps = def.Wrinkles;
            if (maps == null || !maps.HasEntries) return;
            int n = Mathf.Min(maps.Entries.Count, ClothWrinkles.Slots);
            foreach (var smr in surfaces)
            {
                if (smr == null) continue;
                var mats = smr.sharedMaterials;
                if (mats.Length == 0 || mats[0] != maps.Material) continue;
                var b = new WrinkleBinding
                {
                    Renderer = smr, MaterialSlot = 0, Color = GearModel.SlotColor(color, 0), Entries = maps.Entries,
                    Left = new Transform[n][], Right = new Transform[n][], WeightLeft = new float[n], WeightRight = new float[n],
                };
                for (int i = 0; i < n; i++)
                {
                    var e = maps.Entries[i];
                    if (e == null) continue;
                    b.Left[i] = Bones(e.BonesLeft, e.RequiredBones);
                    b.Right[i] = Bones(e.BonesRight, e.RequiredBones);
                }
                // Wagi po IK rąk (FirstPersonBodySolver, kolejność 100): ten sam komponent co klucze korekcyjne.
                if (!TryGetComponent<EquipmentCorrectives>(out _)) gameObject.AddComponent<EquipmentCorrectives>();
                into.Add(b);
            }
        }

        /// <summary>Kości strony z mapowania Humanoid; null, gdy jest ich za mało albo którejś brak w szkielecie.</summary>
        private Transform[] Bones(HumanBodyBones[] bones, int required)
        {
            if (bones == null || bones.Length < required) return null;
            var result = new Transform[required];
            for (int i = 0; i < required; i++)
            {
                result[i] = Bone(bones[i]);
                if (result[i] == null) return null;
            }
            return result;
        }

        private float SideWeight(WrinkleEntry entry, Transform[] bones, Vector3 up)
        {
            if (entry == null || bones == null) return 0f;
            _wrinklePositions.Clear();
            foreach (var t in bones) _wrinklePositions.Add(t.position);
            return ClothWrinkles.Weight(entry, ClothWrinkles.Angle(entry.Kind, _wrinklePositions, up));
        }

        /// <summary>Ustawia wagi map zmarszczek na wszystkich założonych rzeczach (też z testów i edytora).</summary>
        public void UpdateWrinkles()
        {
            if (animator == null) return;
            var up = animator.transform.up;
            foreach (var v in _visuals.Values)
                foreach (var b in v.Wrinkles)
                {
                    if (b.Renderer == null) continue;
                    for (int i = 0; i < b.WeightLeft.Length; i++)
                    {
                        var e = b.Entries[i];
                        b.WeightLeft[i] = SideWeight(e, b.Left[i], up);
                        b.WeightRight[i] = SideWeight(e, b.Right[i], up);
                    }
                    ClothWrinkles.SlotWeights(b.Entries, b.WeightLeft, b.WeightRight, b.Slots);
                    if (b.SentOnce && Same(b.Slots, b.Sent)) continue;
                    _block ??= new MaterialPropertyBlock();
                    _block.Clear();
                    _block.SetColor(BaseColorId, b.Color);
                    _block.SetColor(ColorId, b.Color);
                    for (int s = 0; s < ClothWrinkles.Slots; s++)
                    {
                        _block.SetVector(WrinkleWeightIds[s], b.Slots[s]);
                        b.Sent[s] = b.Slots[s];
                    }
                    b.Renderer.SetPropertyBlock(_block, b.MaterialSlot);
                    b.SentOnce = true;
                }
        }

        private static bool Same(Vector4[] a, Vector4[] b)
        {
            for (int i = 0; i < a.Length; i++)
                if ((a[i] - b[i]).sqrMagnitude > 1e-8f) return false;
            return true;
        }
    }
}
