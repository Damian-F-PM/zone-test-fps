using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Plecak: komory dostępne dopiero po zdjęciu.</summary>
    [CreateAssetMenu(menuName = "Strefa/Ekwipunek/Plecak", fileName = "Backpack")]
    public sealed class BackpackDefinition : WearableDefinition
    {
        public List<PocketSpec> Compartments = new List<PocketSpec>();

        public override IEnumerable<PocketSpec> BuiltInPockets() => Compartments;

        protected override void OnValidate()
        {
            base.OnValidate();
            foreach (var c in Compartments)
                if (c != null) { c.Access = PocketAccess.RequiresRemoval; c.Zone = BodyZone.Back; }
        }
    }

}
