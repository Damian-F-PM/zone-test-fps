using System;
using System.Collections.Generic;
using System.Linq;

namespace Strefa.Wyprawa
{
    /// <summary>Faza wyprawy: co gracz w danej chwili robi.</summary>
    public enum ExpeditionPhase
    {
        /// <summary>W bazie przed odprawą: stół z kontraktem.</summary>
        Briefing,
        /// <summary>Kontrakt przyjęty, pakowanie w bazie; brama otwiera mapę.</summary>
        Preparing,
        /// <summary>Mapa podróży: wybór trasy z bieżącego punktu.</summary>
        Map,
        /// <summary>Zdarzenie w drodze czeka na wybór.</summary>
        Event,
        /// <summary>Obóz: ekran czynności nocy (bez scenki).</summary>
        Camp,
        /// <summary>Lokacja FPP.</summary>
        Location,
        /// <summary>Koniec: raport (po powrocie do bazy albo po śmierci).</summary>
        Report,
    }

    /// <summary>Wpis dziennika wyprawy (do raportu): godzina od wyjścia i tekst.</summary>
    public readonly struct ExpeditionLogEntry
    {
        public readonly float Hour;
        public readonly string Text;
        public ExpeditionLogEntry(float hour, string text) { Hour = hour; Text = text; }
    }

    /// <summary>Wynik przejścia odcinka: koszt i ewentualne zdarzenie w połowie drogi.</summary>
    public readonly struct TravelStep
    {
        public readonly float Hours;
        public readonly float Fatigue;
        /// <summary>Zdarzenie do rozstrzygnięcia przed dotarciem (null: od razu na miejscu).</summary>
        public readonly TravelEventDefinition Event;
        public TravelStep(float hours, float fatigue, TravelEventDefinition ev) { Hours = hours; Fatigue = fatigue; Event = ev; }
    }

    /// <summary>Skutki wybranej opcji zdarzenia do zastosowania w świecie (przedmioty, rana) przez komponent sceny.</summary>
    public readonly struct EventOutcome
    {
        public readonly TravelEventOption Option;
        public readonly string ConsumeItemId;
        public EventOutcome(TravelEventOption option, string consume) { Option = option; ConsumeItemId = consume; }
        public string GiveItemId => Option?.GiveItemId;
        public string WoundId => Option?.WoundId;
        public string WoundPart => Option?.WoundPart;
        public float Hours => Option?.Hours ?? 0f;
        public float Fatigue => Option?.Fatigue ?? 0f;
    }

    /// <summary>
    /// Model jednej wyprawy (bez MonoBehaviour): odprawa → pakowanie → mapa podróży (odcinki, zdarzenia) → obóz / lokacja → powrót
    /// do bazy → raport. Liczy czas i zmęczenie z podróży i prowadzi dziennik; nie dotyka sceny. Komponent sceny przesuwa zegar gry,
    /// dokłada zmęczenie do statusów, przenosi gracza i daje przedmioty według zwracanych wyników.
    /// </summary>
    public sealed class Expedition
    {
        private readonly TravelMapDefinition _map;
        private readonly Func<string, TravelEventDefinition> _events;
        private readonly Random _rng;
        private readonly List<ExpeditionLogEntry> _log = new List<ExpeditionLogEntry>();
        private readonly HashSet<string> _seenEvents = new HashSet<string>();
        private readonly HashSet<string> _visited = new HashSet<string>();
        private TravelRoute _pendingRoute;

        public ContractDefinition Contract { get; }
        public ExpeditionPhase Phase { get; private set; } = ExpeditionPhase.Briefing;
        public string NodeId { get; private set; }
        public TravelNode Node => _map.Node(NodeId);
        public TravelMapDefinition Map => _map;
        /// <summary>Godziny gry od wyjścia z bazy spędzone w podróży i na zdarzeniach (obóz i lokacja liczą się z zegara gry).</summary>
        public float TravelHours { get; private set; }
        public float FatigueGained { get; private set; }
        public TravelEventDefinition PendingEvent { get; private set; }
        /// <summary>Odcinek w toku (zdarzenie w połowie drogi), null poza zdarzeniem.</summary>
        public TravelRoute PendingRoute => _pendingRoute;
        public bool ObjectiveTaken { get; private set; }
        public bool Died { get; private set; }
        public bool Departed { get; private set; }
        public IReadOnlyList<ExpeditionLogEntry> Log => _log;
        public IReadOnlyCollection<string> Visited => _visited;

        /// <summary>Wywoływane przy każdej zmianie fazy (stara, nowa).</summary>
        public event Action<ExpeditionPhase, ExpeditionPhase> PhaseChanged;

        public Expedition(TravelMapDefinition map, ContractDefinition contract, Func<string, TravelEventDefinition> events, int seed = 0)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            Contract = contract;
            _events = events ?? (_ => null);
            _rng = new Random(seed);
            NodeId = map.StartNodeId;
            _visited.Add(NodeId);
        }

        /// <summary>Przyjęcie kontraktu przy stole odprawy: można się pakować.</summary>
        public void AcceptContract()
        {
            if (Phase != ExpeditionPhase.Briefing) return;
            Write($"Przyjęto kontrakt: {Contract?.Title ?? "bez kontraktu"}.");
            SetPhase(ExpeditionPhase.Preparing);
        }

        /// <summary>Wyjście bramą bazy z lokacji albo „Wróć na mapę” w obozie: otwiera mapę podróży w bieżącym punkcie.</summary>
        public bool OpenMap()
        {
            if (Phase == ExpeditionPhase.Briefing || Phase == ExpeditionPhase.Event || Phase == ExpeditionPhase.Report) return false;
            if (Phase == ExpeditionPhase.Preparing && !Departed) { Departed = true; Write("Wyjście z bazy."); }
            SetPhase(ExpeditionPhase.Map);
            return true;
        }

        /// <summary>Powrót z mapy do sceny bieżącego punktu (rozmyślił się): baza, obóz albo lokacja.</summary>
        public bool CloseMap()
        {
            if (Phase != ExpeditionPhase.Map) return false;
            var kind = Node?.Kind ?? TravelNodeKind.Waypoint;
            if (kind == TravelNodeKind.Waypoint) return false;
            SetPhase(PhaseFor(kind, arriving: false));
            return true;
        }

        public IEnumerable<TravelRoute> Routes() => _map.RoutesFrom(NodeId);

        /// <summary>Wyrusza odcinkiem z bieżącego punktu. Zwraca koszt i ewentualne zdarzenie (faza Event) albo od razu dociera.</summary>
        public TravelStep Travel(TravelRoute route)
        {
            if (Phase != ExpeditionPhase.Map) throw new InvalidOperationException($"Podróż tylko z mapy (faza {Phase}).");
            if (route == null || !route.Connects(NodeId)) throw new ArgumentException("Odcinek nie wychodzi z bieżącego punktu.");
            string target = route.Other(NodeId);
            TravelHours += route.Hours;
            FatigueGained += route.Fatigue;
            Write($"{_map.Node(NodeId)?.Name} → {_map.Node(target)?.Name} ({KindName(route.Kind)}, {route.Hours:0.#} h).");

            var ev = RollEvent(route);
            if (ev != null)
            {
                _seenEvents.Add(ev.Id);
                PendingEvent = ev;
                _pendingRoute = route;
                Write($"Po drodze: {ev.Title}.");
                SetPhase(ExpeditionPhase.Event);
                return new TravelStep(route.Hours, route.Fatigue, ev);
            }
            Arrive(target);
            return new TravelStep(route.Hours, route.Fatigue, null);
        }

        /// <summary>Czy opcję zdarzenia da się wybrać (warunek przedmiotu). <paramref name="hasItem"/>: czy gracz ma przedmiot o id.</summary>
        public static bool CanChoose(TravelEventOption option, Func<string, bool> hasItem) =>
            option != null && (string.IsNullOrEmpty(option.RequiresItemId) || (hasItem != null && hasItem(option.RequiresItemId)));

        /// <summary>Wybór opcji zdarzenia: dolicza koszt, zapisuje w dzienniku i kończy odcinek. Zwraca skutki do zastosowania w świecie.</summary>
        public EventOutcome Choose(int index, Func<string, bool> hasItem)
        {
            if (Phase != ExpeditionPhase.Event || PendingEvent == null) throw new InvalidOperationException("Brak zdarzenia do rozstrzygnięcia.");
            if (index < 0 || index >= PendingEvent.Options.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var option = PendingEvent.Options[index];
            if (!CanChoose(option, hasItem)) throw new InvalidOperationException($"Brak przedmiotu: {option.RequiresItemId}.");
            TravelHours += option.Hours;
            FatigueGained += option.Fatigue;
            Write($"{option.Label}: {option.Result}");
            string consume = option.ConsumesItem ? option.RequiresItemId : null;
            string target = _pendingRoute.Other(NodeId);
            PendingEvent = null;
            _pendingRoute = null;
            Arrive(target);
            return new EventOutcome(option, consume);
        }

        /// <summary>Cel kontraktu podniesiony (albo wyjęty z ciała). Liczy się raz.</summary>
        public void TakeObjective()
        {
            if (ObjectiveTaken) return;
            ObjectiveTaken = true;
            Write($"Zdobyto: {Contract?.ObjectiveName ?? "cel"}.");
        }

        /// <summary>Wpis do dziennika z zewnątrz (np. starcie w lokacji, nocleg).</summary>
        public void Note(string text) => Write(text);

        /// <summary>
        /// Gracz znalazł się w innym punkcie bez podróży (np. śmierć cofnęła go do noclegu): ustawia punkt i fazę jak przy powrocie
        /// z mapy (bez raportu w bazie). Nic nie robi w raporcie albo przy nieznanym punkcie.
        /// </summary>
        public bool Relocate(string nodeId, string note = null)
        {
            var node = _map.Node(nodeId);
            if (node == null || Phase == ExpeditionPhase.Report) return false;
            PendingEvent = null;
            _pendingRoute = null;
            NodeId = nodeId;
            _visited.Add(nodeId);
            if (!string.IsNullOrEmpty(note)) Write(note);
            SetPhase(PhaseFor(node.Kind, arriving: false));
            return true;
        }

        /// <summary>Śmierć: wyprawa kończy się raportem.</summary>
        public void Die(string cause = null)
        {
            if (Phase == ExpeditionPhase.Report) return;
            Died = true;
            Write(string.IsNullOrEmpty(cause) ? "Śmierć." : $"Śmierć: {cause}.");
            SetPhase(ExpeditionPhase.Report);
        }

        /// <summary>Raport na koniec. <paramref name="delivered"/>: czy przedmiot celu jest przy graczu w bazie; reszta do opisu.</summary>
        public ExpeditionReport BuildReport(bool delivered, float totalHours, IEnumerable<string> broughtBack, IEnumerable<string> wounds)
        {
            var outcome = Died ? ExpeditionOutcome.Died : delivered ? ExpeditionOutcome.Success : ExpeditionOutcome.Failure;
            return new ExpeditionReport(Contract, outcome, totalHours, FatigueGained, _log.ToList(),
                broughtBack?.ToList() ?? new List<string>(), wounds?.ToList() ?? new List<string>());
        }

        private void Arrive(string node)
        {
            NodeId = node;
            _visited.Add(node);
            var n = Node;
            Write($"Na miejscu: {n?.Name ?? node}.");
            SetPhase(PhaseFor(n?.Kind ?? TravelNodeKind.Waypoint, arriving: true));
        }

        private ExpeditionPhase PhaseFor(TravelNodeKind kind, bool arriving)
        {
            switch (kind)
            {
                case TravelNodeKind.Base: return Departed && arriving ? ExpeditionPhase.Report : ExpeditionPhase.Preparing;
                case TravelNodeKind.Camp: return ExpeditionPhase.Camp;
                case TravelNodeKind.Location: return ExpeditionPhase.Location;
                default: return ExpeditionPhase.Map;
            }
        }

        private TravelEventDefinition RollEvent(TravelRoute route)
        {
            if (route.Events == null || route.Events.Count == 0) return null;
            if (_rng.NextDouble() >= route.EventChance) return null;
            var pool = route.Events.Where(id => !string.IsNullOrEmpty(id) && !_seenEvents.Contains(id))
                .Select(id => _events(id)).Where(e => e != null && e.Options.Count > 0).ToList();
            return pool.Count == 0 ? null : pool[_rng.Next(pool.Count)];
        }

        private void SetPhase(ExpeditionPhase phase)
        {
            if (Phase == phase) return;
            var old = Phase;
            Phase = phase;
            PhaseChanged?.Invoke(old, phase);
        }

        private void Write(string text) => _log.Add(new ExpeditionLogEntry(TravelHours, text));

        public static string KindName(RouteKind kind) => kind switch
        {
            RouteKind.Road => "droga",
            RouteKind.Forest => "las",
            _ => "pole",
        };
    }
}
