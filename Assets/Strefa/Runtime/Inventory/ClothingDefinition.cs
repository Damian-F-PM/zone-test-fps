using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Ubranie z kieszeniami zintegrowanymi (spodnie, ogrodniczki, kurtka), nakrycie głowy i twarzy, okrycie wierzchnie (płaszcz, rozpięta kurtka).
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Ubranie", fileName = "Clothing")]
    public sealed class ClothingDefinition : WearableDefinition
    {
        public List<PocketSpec> IntegratedPockets = new List<PocketSpec>();
        [Tooltip("Kategoria w lustrze przy szafie (np. „Spodnie”, „Góra”, „Kurtka”): menu kołowe najpierw kategorie, potem warianty.")]
        public string Category = "Ubranie";
        [Tooltip("Okrycie wierzchnie: regiony ciała, które zasłania (kieszenie i ładownice pod nim są dostępne, ale wolniej się w nich szuka).")]
        public List<DrapeRegion> Drapes = new List<DrapeRegion>();
        [Tooltip("Bryły placeholdera na kościach (czapka, maska, płaszcz) zamiast powłoki z kształtu ciała.")]
        public List<WornPart> Parts = new List<WornPart>();

        public override IEnumerable<PocketSpec> BuiltInPockets() => IntegratedPockets;

        /// <summary>Okrycie wierzchnie (ma regiony, które zasłania).</summary>
        public bool IsOvercoat => Drapes != null && Drapes.Count > 0;

        /// <summary>Czy okrycie zasłania punkt (strefa + położenie względem głównej kości strefy, x: minus w lewo).</summary>
        public bool Veils(BodyZone zone, Vector3 offset)
        {
            if (Drapes == null) return false;
            foreach (var d in Drapes) if (d != null && d.Contains(zone, offset)) return true;
            return false;
        }
    }

    /// <summary>Region zasłaniany przez okrycie: strefa ciała, opcjonalnie tylko jej część w poprzek (np. boki rozpiętej kurtki).</summary>
    [Serializable]
    public sealed class DrapeRegion
    {
        public BodyZone Zone;
        [Tooltip("Zakres x (m, względem głównej kości strefy, minus w lewo): np. rozpięta kurtka zasłania boki, środek klatki jest odkryty.")]
        public float MinX = -1f;
        public float MaxX = 1f;

        public DrapeRegion() { }
        public DrapeRegion(BodyZone zone, float minX = -1f, float maxX = 1f) { Zone = zone; MinX = minX; MaxX = maxX; }

        public bool Contains(BodyZone zone, Vector3 offset) => zone == Zone && offset.x >= MinX && offset.x <= MaxX;
    }

    /// <summary>Bryła placeholdera na kości: kształt, położenie, obrót, rozmiar, kolor (alfa 0 = kolor elementu).</summary>
    [Serializable]
    public sealed class WornPart
    {
        public HumanBodyBones Bone = HumanBodyBones.Head;
        public PrimitiveType Shape = PrimitiveType.Cube;
        public Vector3 Offset;
        public Vector3 Euler;
        public Vector3 Size = new Vector3(0.1f, 0.1f, 0.1f);
        public Color Color = new Color(0f, 0f, 0f, 0f);

        public WornPart() { }
        public WornPart(HumanBodyBones bone, PrimitiveType shape, Vector3 offset, Vector3 size, Vector3 euler = default, Color color = default)
        {
            Bone = bone; Shape = shape; Offset = offset; Size = size; Euler = euler; Color = color;
        }

        /// <summary>Na głowie: niewidoczna z oczu (jak głowa postaci), widać ją w lustrze i w cieniu.</summary>
        public bool OnHead => Bone == HumanBodyBones.Head || Bone == HumanBodyBones.Neck || Bone == HumanBodyBones.Jaw
                              || Bone == HumanBodyBones.LeftEye || Bone == HumanBodyBones.RightEye;
    }
}
