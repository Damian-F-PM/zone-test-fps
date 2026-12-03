using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Strefy ciała → kości Humanoid. Działa z każdym modelem humanoidalnym (manekin, docelowe modele),
    /// bo korzysta tylko z mapowania Animatora.
    /// </summary>
    public static class BodyZoneMap
    {
        /// <summary>Odcinek ciała od kości do kości z grubością (do klocków greybox na postaci).</summary>
        public readonly struct Segment
        {
            public readonly HumanBodyBones From;
            public readonly HumanBodyBones To;
            public readonly float Thickness;
            /// <summary>Głębokość przód–tył (tułów jest płytszy niż szeroki).</summary>
            public readonly float Depth;
            public Segment(HumanBodyBones from, HumanBodyBones to, float thickness, float depth = -1f)
            {
                From = from; To = to; Thickness = thickness; Depth = depth > 0f ? depth : thickness;
            }
        }

        /// <summary>Kość, do której przypina się kieszenie i sloty strefy (ich LocalOffset jest w jej układzie).</summary>
        public static HumanBodyBones PrimaryBone(BodyZone zone) => zone switch
        {
            BodyZone.Head => HumanBodyBones.Head,
            BodyZone.Face => HumanBodyBones.Head,
            BodyZone.Neck => HumanBodyBones.Neck,
            BodyZone.Chest => HumanBodyBones.Chest,
            BodyZone.Abdomen => HumanBodyBones.Spine,
            BodyZone.Back => HumanBodyBones.Chest,
            BodyZone.Hips => HumanBodyBones.Hips,
            BodyZone.LeftArm => HumanBodyBones.LeftUpperArm,
            BodyZone.RightArm => HumanBodyBones.RightUpperArm,
            BodyZone.Hands => HumanBodyBones.RightHand,
            BodyZone.LeftThigh => HumanBodyBones.LeftUpperLeg,
            BodyZone.RightThigh => HumanBodyBones.RightUpperLeg,
            BodyZone.LeftShin => HumanBodyBones.LeftLowerLeg,
            BodyZone.RightShin => HumanBodyBones.RightLowerLeg,
            BodyZone.Feet => HumanBodyBones.RightFoot,
            _ => HumanBodyBones.Hips,
        };

        /// <summary>Odcinki ciała w strefie. Głowa, twarz i plecy nie mają własnych odcinków (plecy: osobna bryła plecaka).</summary>
        public static IEnumerable<Segment> Segments(BodyZone zone)
        {
            switch (zone)
            {
                case BodyZone.Neck: yield return new Segment(HumanBodyBones.Neck, HumanBodyBones.Head, 0.12f); break;
                case BodyZone.Chest: yield return new Segment(HumanBodyBones.Chest, HumanBodyBones.Neck, 0.34f, 0.22f); break;
                case BodyZone.Abdomen: yield return new Segment(HumanBodyBones.Spine, HumanBodyBones.Chest, 0.27f, 0.18f); break;
                case BodyZone.Hips: yield return new Segment(HumanBodyBones.Hips, HumanBodyBones.Spine, 0.31f, 0.20f); break;
                case BodyZone.LeftArm:
                    yield return new Segment(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.10f);
                    yield return new Segment(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.09f);
                    break;
                case BodyZone.RightArm:
                    yield return new Segment(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.10f);
                    yield return new Segment(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.09f);
                    break;
                case BodyZone.Hands:
                    yield return new Segment(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, 0.08f);
                    yield return new Segment(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, 0.08f);
                    break;
                case BodyZone.LeftThigh: yield return new Segment(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.15f); break;
                case BodyZone.RightThigh: yield return new Segment(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.15f); break;
                case BodyZone.LeftShin: yield return new Segment(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.12f); break;
                case BodyZone.RightShin: yield return new Segment(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.12f); break;
                case BodyZone.Feet:
                    yield return new Segment(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, 0.11f);
                    yield return new Segment(HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 0.11f);
                    break;
            }
        }

        public static string DisplayName(BodyZone zone) => zone switch
        {
            BodyZone.Head => "głowa", BodyZone.Face => "twarz", BodyZone.Neck => "szyja",
            BodyZone.Chest => "klatka", BodyZone.Abdomen => "brzuch", BodyZone.Back => "plecy", BodyZone.Hips => "biodra",
            BodyZone.LeftArm => "lewe ramię", BodyZone.RightArm => "prawe ramię", BodyZone.Hands => "dłonie",
            BodyZone.LeftThigh => "lewe udo", BodyZone.RightThigh => "prawe udo",
            BodyZone.LeftShin => "lewa łydka", BodyZone.RightShin => "prawa łydka", BodyZone.Feet => "stopy",
            _ => zone.ToString(),
        };

        public static string DisplayName(WearLayer layer) => layer switch
        {
            WearLayer.Underwear => "bielizna", WearLayer.Clothing => "ubranie", WearLayer.Outer => "wierzchnie",
            WearLayer.Armor => "pancerz", WearLayer.Gear => "oporządzenie", WearLayer.Back => "plecy", WearLayer.Overcoat => "okrycie wierzchnie",
            _ => layer.ToString(),
        };
    }
}
