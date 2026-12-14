using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>Rodzaj punktu na mapie podróży: od niego zależy, co się dzieje po dotarciu.</summary>
    public enum TravelNodeKind
    {
        /// <summary>Baza organizacji: start wyprawy, powrót kończy ją raportem.</summary>
        Base,
        /// <summary>Punkt po drodze: tylko wybór dalszej trasy.</summary>
        Waypoint,
        /// <summary>Miejsce na obóz: scenka obozu (ognisko, namiot, sen z zapisem).</summary>
        Camp,
        /// <summary>Lokacja FPP: wejście ładuje teren z mapy.</summary>
        Location,
    }

    /// <summary>Rodzaj trasy: droga szybka i widoczna, las wolny i cichy, pole pomiędzy.</summary>
    public enum RouteKind
    {
        Road,
        Forest,
        Field,
    }

    /// <summary>Punkt mapy podróży. Położenie w metrach mapy (0..1000 dla planszy 1×1 km), tylko do rysowania.</summary>
    [Serializable]
    public sealed class TravelNode
    {
        public string Id;
        public string Name;
        public TravelNodeKind Kind;
        public Vector2 MapPosition;
        [TextArea] public string Description;
    }

    /// <summary>Odcinek między dwoma punktami, w obie strony. Koszt: godziny i zmęczenie; szansa na zdarzenie z puli.</summary>
    [Serializable]
    public sealed class TravelRoute
    {
        public string From;
        public string To;
        public RouteKind Kind;
        [Min(0f)] public float Hours = 2f;
        [Tooltip("Przyrost niewyspania/zmęczenia (0..1) za przejście odcinka.")]
        [Range(0f, 1f)] public float Fatigue = 0.05f;
        [Range(0f, 1f)] public float EventChance = 0.5f;
        [Tooltip("Id zdarzeń, które mogą się tu zdarzyć (każde najwyżej raz na wyprawę).")]
        public List<string> Events = new List<string>();
        [Tooltip("Krótki opis na mapie, np. „szybko, patrole”.")]
        public string Note;

        public bool Connects(string node) => From == node || To == node;
        public string Other(string node) => From == node ? To : From;
    }

    /// <summary>Mapa podróży wyprawy: punkty i odcinki. Dane, nie logika.</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Mapa podróży", fileName = "TravelMap")]
    public sealed class TravelMapDefinition : ScriptableObject
    {
        public string StartNodeId = "baza";
        public List<TravelNode> Nodes = new List<TravelNode>();
        public List<TravelRoute> Routes = new List<TravelRoute>();

        public TravelNode Node(string id)
        {
            foreach (var n in Nodes) if (n != null && n.Id == id) return n;
            return null;
        }

        public IEnumerable<TravelRoute> RoutesFrom(string node)
        {
            foreach (var r in Routes) if (r != null && r.Connects(node)) yield return r;
        }
    }

    /// <summary>
    /// Jedna opcja zdarzenia w drodze. Skutki są drobne i widoczne (czas, zmęczenie, przedmiot, lekka rana): gra klimatyczna,
    /// nie hardkorowa. Opcja może wymagać przedmiotu (np. woda na wymianę) i go zużyć.
    /// </summary>
    [Serializable]
    public sealed class TravelEventOption
    {
        public string Label;
        [TextArea] public string Result;
        [Min(0f)] public float Hours;
        [Range(0f, 1f)] public float Fatigue;
        [Tooltip("Id przedmiotu, który trzeba mieć przy sobie, żeby wybrać tę opcję (puste: bez warunku).")]
        public string RequiresItemId;
        [Tooltip("Wymagany przedmiot przepada.")]
        public bool ConsumesItem;
        [Tooltip("Id przedmiotu, który gracz dostaje (ląduje w kieszeni albo pod nogami).")]
        public string GiveItemId;
        [Tooltip("Id rany z katalogu ran (np. scratch, bruise, sprain); puste: bez rany.")]
        public string WoundId;
        [Tooltip("Część ciała rany (nazwa z BodyPart, np. LeftLeg); puste: losowa kończyna.")]
        public string WoundPart;
    }

    /// <summary>Zdarzenie tekstowe w drodze: opis sytuacji i 2–3 wybory (podejść, ominąć, przeczekać).</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Zdarzenie w drodze", fileName = "TravelEvent")]
    public sealed class TravelEventDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        [TextArea(3, 8)] public string Text;
        public List<TravelEventOption> Options = new List<TravelEventOption>();
    }

    /// <summary>Kontrakt z odprawy: cel w lokacji (przedmiot do przyniesienia) i teksty raportu.</summary>
    [CreateAssetMenu(menuName = "Strefa/Wyprawa/Kontrakt", fileName = "Contract")]
    public sealed class ContractDefinition : ScriptableObject
    {
        public string Id;
        public string Title;
        [TextArea(4, 12)] public string Briefing;
        [Tooltip("Punkt mapy z lokacją celu.")]
        public string TargetNodeId;
        [Tooltip("Id przedmiotu, który trzeba przynieść do bazy.")]
        public string ObjectiveItemId;
        public string ObjectiveName;
        [Tooltip("Czas na wykonanie (h): po nim raport mówi o spóźnieniu, bez kary w grze.")]
        public float DeadlineHours = 48f;
        [TextArea] public string SuccessText;
        [TextArea] public string FailureText;
    }
}
