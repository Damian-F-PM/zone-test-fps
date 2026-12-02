using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Element zakładany na rig: zajmuje strefy na warstwach i może mieć kieszenie.</summary>
    public abstract class WearableDefinition : ItemDefinition
    {
        public List<ZoneCoverage> Coverage = new List<ZoneCoverage>();
        [Tooltip("Kolor klocków greybox na postaci (do czasu prawdziwych modeli).")]
        public Color GreyboxColor = new Color(0.35f, 0.40f, 0.30f);
        [Tooltip("Model zamiast klocków. Sztywny (plecak): pivot = kość Chest gracza, przód postaci = +Z, plecak za plecami (−Z). " +
                 "Skórowany (ubranie, kamizelka; prefab z WearableModelBinder): podpinany pod kości postaci. " +
                 "Sloty materiałów: 0 tkanina (GreyboxColor), 1 taśmy, 2 okucia.")]
        public GameObject Model;

        /// <summary>Kieszenie, które element ma od razu (wszyte lub komory). Sloty montażowe osobno.</summary>
        public abstract IEnumerable<PocketSpec> BuiltInPockets();

        protected override void OnCreateInstance(ItemInstance item)
        {
            var specs = new List<PocketSpec>(BuiltInPockets());
            if (specs.Count > 0) item.AddState(new ContainerState(specs));
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            foreach (var p in BuiltInPockets())
                if (p != null) foreach (var t in p.ReferencedTags()) yield return t;
        }
    }

}
