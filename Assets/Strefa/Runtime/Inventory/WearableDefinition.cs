using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Kolory slotów jednej siatki modelu (opis .ubranie.json, sekcja kolory).</summary>
    [Serializable]
    public sealed class PieceColors
    {
        public string Mesh;
        public List<Color> Slots = new List<Color>();
    }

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
        [Tooltip("Panele MOLLE (siatki taśm) na ładownice układane na stole MOLLE w zbrojowni (kamizelki, plecaki).")]
        public List<MolleGridSpec> MolleGrids = new List<MolleGridSpec>();
        [Tooltip("Punkty zewnętrzne: karabińczyki i troki (PocketSpec z Mount = Carabiner / Strap). Na plecaku z dostępem RequiresRemoval (linia 3).")]
        public List<PocketSpec> AttachPoints = new List<PocketSpec>();
        [Tooltip("Obrys na ciele: o ile element wystaje poza sylwetkę (m). Liczy się przy przeciskaniu i czołganiu (GearEnvelope).")]
        public GearBulk Bulk;
        [Tooltip("Miejsce w kolejności ubierania (mniejsze = bliżej ciała; 0 = z warstw pokrycia: ubranie 1,5, wierzchnie 3, " +
                 "pancerz 4, oporządzenie 4,5, okrycie 5). Plecak zawsze ostatni. Gracz może przestawić kolejność w lustrze.")]
        public float LayerRank;
        [Tooltip("Dane warstw z generatora ubrań (mapa wysokości i maska ciała w UV ciała): rzecz wypycha się nad to, co pod nią, " +
                 "i chowa niższe warstwy tam, gdzie leży na nich.")]
        public WearableLayerData LayerData = new WearableLayerData();
        [Tooltip("Blendshape'y korekcyjne rąk (długie okrycia z generatora, sekcja korekty): wagi co klatkę z kierunku ramienia.")]
        public List<CorrectiveSet> Correctives = new List<CorrectiveSet>();
        [Tooltip("Fałdy w ruchu (generator, sekcja normalne): normal mapa, maska stref i mapy zmarszczek pozy; materiał slotu " +
                 "tkaniny z shaderem Strefa/Ubranie, wagi co klatkę z kątów stawów (ClothWrinkles).")]
        public WrinkleMaps Wrinkles = new WrinkleMaps();

        [Tooltip("Kolory slotów materiałów poszczególnych siatek (wtyczka kroju: szwy, brzegi, guziki). Puste: odcienie koloru tkaniny z GearModel.")]
        public List<PieceColors> PieceColors = new List<PieceColors>();
        [Tooltip("Materiał siatek zamiast greyboxu gracza (tkanina: matowa, dwustronna, żeby było widać spód kołnierza i mankietów).")]
        public Material ClothMaterial;
        [Tooltip("Jak wyżej, dla drobnych siatek leżących na tkaninie (kieszenie, łaty): jednostronny, bez własnego cienia, bo prześwitywałyby.")]
        public Material DetailMaterial;

        /// <summary>Kolor slotu <paramref name="slot"/> siatki o nazwie <paramref name="mesh"/>.</summary>
        public Color ColorOf(string mesh, int slot)
        {
            var piece = PieceColors?.Find(p => p.Mesh == mesh);
            return piece != null && slot < piece.Slots.Count ? piece.Slots[slot] : GearModel.SlotColor(GreyboxColor, slot);
        }

        /// <summary>Kieszenie, które element ma od razu (wszyte lub komory). Sloty montażowe osobno.</summary>
        public abstract IEnumerable<PocketSpec> BuiltInPockets();

        /// <summary>Ma punkty mocowania ładownic (panele MOLLE albo sloty): egzemplarz dostaje <see cref="MountState"/>.</summary>
        public virtual bool HasMountPoints => MolleGrids != null && MolleGrids.Count > 0;

        protected override void OnCreateInstance(ItemInstance item)
        {
            var specs = new List<PocketSpec>(BuiltInPockets());
            if (AttachPoints != null) foreach (var a in AttachPoints) if (a != null) specs.Add(a);
            if (specs.Count > 0) item.AddState(new ContainerState(specs));
            if (HasMountPoints) item.AddState(new MountState());
        }

        public override IEnumerable<string> ReferencedTags()
        {
            foreach (var t in base.ReferencedTags()) yield return t;
            foreach (var p in BuiltInPockets())
                if (p != null) foreach (var t in p.ReferencedTags()) yield return t;
            if (AttachPoints != null)
                foreach (var a in AttachPoints)
                    if (a != null) foreach (var t in a.ReferencedTags()) yield return t;
            if (MolleGrids != null)
                foreach (var g in MolleGrids)
                    if (g?.Accepts != null) foreach (var t in g.Accepts.AllTags()) yield return t;
        }
    }

}
