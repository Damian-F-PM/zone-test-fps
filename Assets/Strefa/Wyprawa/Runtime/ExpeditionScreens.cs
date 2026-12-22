using System;
using System.Collections.Generic;
using System.Linq;

namespace Strefa.Wyprawa
{
    /// <summary>Który ekran wyprawy jest otwarty.</summary>
    public enum ExpeditionScreenKind
    {
        None,
        Briefing,
        Map,
        Event,
        Camp,
        Report,
    }

    /// <summary>Polecenie z widoku (klik albo klawisz) do komponentu prowadzącego wyprawę.</summary>
    public enum ExpeditionCommandKind
    {
        None,
        /// <summary>Przyjęcie kontraktu na odprawie.</summary>
        Accept,
        /// <summary>Zamknięcie ekranu / „Wróć” na mapie.</summary>
        Back,
        /// <summary>Wybór wiersza (trasa na mapie, opcja zdarzenia, czynność w obozie): <see cref="ExpeditionCommand.Index"/>.</summary>
        Choose,
        /// <summary>„Jeszcze raz” na raporcie.</summary>
        Restart,
    }

    public readonly struct ExpeditionCommand
    {
        public readonly ExpeditionCommandKind Kind;
        public readonly int Index;
        public ExpeditionCommand(ExpeditionCommandKind kind, int index = -1) { Kind = kind; Index = index; }
        public static ExpeditionCommand None => default;
        public bool IsNone => Kind == ExpeditionCommandKind.None;
        public static ExpeditionCommand Choose(int index) => new ExpeditionCommand(ExpeditionCommandKind.Choose, index);
    }

    /// <summary>Prostokąt na ekranie (piksele, Y w dół), bez typów Unity: model układu planszy jest testowalny.</summary>
    public readonly struct BoardRect
    {
        public readonly float X, Y, Width, Height;
        public BoardRect(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
        public float XMax => X + Width;
        public float YMax => Y + Height;
        public BoardPoint Center => new BoardPoint(X + Width * 0.5f, Y + Height * 0.5f);
        public bool Contains(BoardPoint p) => p.X >= X - 1e-3f && p.X <= XMax + 1e-3f && p.Y >= Y - 1e-3f && p.Y <= YMax + 1e-3f;
    }

    public readonly struct BoardPoint
    {
        public readonly float X, Y;
        public BoardPoint(float x, float y) { X = x; Y = y; }
    }

    /// <summary>Ekran odprawy: kontrakt, cel, miejsce, termin; przycisk przyjęcia tylko przed przyjęciem.</summary>
    public sealed class BriefingScreen
    {
        public string Title { get; private set; }
        public string Body { get; private set; }
        public IReadOnlyList<string> Facts { get; private set; }
        public bool CanAccept { get; private set; }

        public static BriefingScreen Build(ContractDefinition contract, TravelMapDefinition map, bool accepted)
        {
            var facts = new List<string>();
            if (contract != null)
            {
                if (!string.IsNullOrEmpty(contract.ObjectiveName)) facts.Add($"Cel: {contract.ObjectiveName}");
                var target = map?.Node(contract.TargetNodeId);
                if (target != null) facts.Add($"Miejsce: {target.Name}");
                if (contract.DeadlineHours > 0f) facts.Add($"Termin: {ExpeditionRules.Hours(contract.DeadlineHours)} od wyjścia");
            }
            facts.Add(accepted ? "Kontrakt przyjęty: spakuj się i wyjdź bramą." : "Po przyjęciu: spakuj się, potem brama otwiera mapę.");
            return new BriefingScreen
            {
                Title = "Odprawa: " + (contract?.Title ?? "brak kontraktu"),
                Body = contract?.Briefing ?? "",
                Facts = facts,
                CanAccept = !accepted && contract != null,
            };
        }
    }

    /// <summary>Punkt na planszy mapy podróży.</summary>
    public sealed class MapNodeView
    {
        public string Id;
        public string Name;
        public TravelNodeKind Kind;
        public string KindLabel;
        public string Description;
        public bool Current;
        public bool Visited;
        /// <summary>Osiągalny jednym odcinkiem z bieżącego punktu.</summary>
        public bool Reachable;
    }

    /// <summary>Linia odcinka na planszy; <see cref="Active"/>: wychodzi z bieżącego punktu.</summary>
    public readonly struct MapLine
    {
        public readonly string FromId, ToId;
        public readonly RouteKind Kind;
        public readonly bool Active;
        public MapLine(string from, string to, RouteKind kind, bool active) { FromId = from; ToId = to; Kind = kind; Active = active; }
    }

    /// <summary>Wiersz wyboru trasy z bieżącego punktu.</summary>
    public sealed class MapRouteRow
    {
        public int Index;
        public TravelRoute Route;
        public string TargetId;
        public string Text;
    }

    /// <summary>
    /// Model ekranu mapy podróży: punkty, linie odcinków, trasy z bieżącego punktu jako wiersze i układ planszy w prostokącie
    /// (proporcje zachowane, północ u góry). Rysowanie robi widok.
    /// </summary>
    public sealed class TravelMapScreen
    {
        private readonly TravelMapDefinition _map;
        private readonly List<MapNodeView> _nodes = new List<MapNodeView>();
        private readonly List<MapLine> _lines = new List<MapLine>();
        private readonly List<MapRouteRow> _rows = new List<MapRouteRow>();

        public string Title { get; private set; }
        public string Subtitle { get; private set; }
        public string Clock { get; private set; }
        public bool CanGoBack { get; private set; }
        public string CurrentId { get; private set; }
        public IReadOnlyList<MapNodeView> Nodes => _nodes;
        public IReadOnlyList<MapLine> Lines => _lines;
        public IReadOnlyList<MapRouteRow> Rows => _rows;

        private TravelMapScreen(TravelMapDefinition map) { _map = map; }

        /// <summary>Ekran dla bieżącego stanu wyprawy. „Wróć” tylko poza punktem po drodze.</summary>
        public static TravelMapScreen Build(Expedition x, string clock)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            bool back = x.Phase == ExpeditionPhase.Map && (x.Node?.Kind ?? TravelNodeKind.Waypoint) != TravelNodeKind.Waypoint;
            return Build(x.Map, x.NodeId, x.Visited, back, clock);
        }

        public static TravelMapScreen Build(TravelMapDefinition map, string currentId, IEnumerable<string> visited, bool canGoBack, string clock)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var s = new TravelMapScreen(map) { CurrentId = currentId, CanGoBack = canGoBack, Clock = clock ?? "" };
            var seen = new HashSet<string>(visited ?? Enumerable.Empty<string>());
            var reachable = new HashSet<string>(map.RoutesFrom(currentId).Select(r => r.Other(currentId)));
            foreach (var n in map.Nodes)
            {
                if (n == null) continue;
                s._nodes.Add(new MapNodeView
                {
                    Id = n.Id, Name = n.Name, Kind = n.Kind, KindLabel = ExpeditionRules.NodeKindName(n.Kind), Description = n.Description,
                    Current = n.Id == currentId, Visited = seen.Contains(n.Id), Reachable = reachable.Contains(n.Id),
                });
            }
            foreach (var r in map.Routes)
                if (r != null && map.Node(r.From) != null && map.Node(r.To) != null)
                    s._lines.Add(new MapLine(r.From, r.To, r.Kind, r.Connects(currentId)));
            int i = 0;
            foreach (var r in map.RoutesFrom(currentId))
                s._rows.Add(new MapRouteRow { Index = i++, Route = r, TargetId = r.Other(currentId), Text = RouteText(map, currentId, r) });
            var here = map.Node(currentId);
            s.Title = "Mapa podróży";
            s.Subtitle = here == null ? currentId : $"Jesteś: {here.Name} ({ExpeditionRules.NodeKindName(here.Kind)})";
            return s;
        }

        /// <summary>Opis trasy z punktu <paramref name="from"/>: „Las → Polana nad strugą, 4 h, wolno, cicho”.</summary>
        public static string RouteText(TravelMapDefinition map, string from, TravelRoute r)
        {
            if (r == null) return "";
            string target = r.Other(from);
            string name = map?.Node(target)?.Name ?? target;
            string kind = Capitalize(Expedition.KindName(r.Kind));
            string text = $"{kind} → {name}, {ExpeditionRules.Hours(r.Hours)}";
            if (!string.IsNullOrWhiteSpace(r.Note)) text += ", " + r.Note.Trim();
            return text;
        }

        /// <summary>Trasa pod wierszem o indeksie (0: klawisz 1); null poza zakresem.</summary>
        public TravelRoute RouteAt(int index) => index >= 0 && index < _rows.Count ? _rows[index].Route : null;

        /// <summary>
        /// Środki punktów w prostokącie <paramref name="area"/> pomniejszonym o <paramref name="padding"/>: skala jednakowa w obu osiach
        /// (proporcje mapy zachowane), plansza wyśrodkowana, Y mapy rośnie ku górze ekranu.
        /// </summary>
        public Dictionary<string, BoardPoint> Layout(BoardRect area, float padding)
        {
            var result = new Dictionary<string, BoardPoint>();
            var nodes = _map.Nodes.Where(n => n != null && !string.IsNullOrEmpty(n.Id)).ToList();
            if (nodes.Count == 0) return result;
            float ix = area.X + padding, iy = area.Y + padding;
            float iw = Math.Max(0f, area.Width - 2f * padding), ih = Math.Max(0f, area.Height - 2f * padding);
            float minX = nodes.Min(n => n.MapPosition.x), maxX = nodes.Max(n => n.MapPosition.x);
            float minY = nodes.Min(n => n.MapPosition.y), maxY = nodes.Max(n => n.MapPosition.y);
            float spanX = maxX - minX, spanY = maxY - minY;
            const float eps = 1e-4f;
            float sx = spanX > eps ? iw / spanX : float.PositiveInfinity;
            float sy = spanY > eps ? ih / spanY : float.PositiveInfinity;
            float scale = Math.Min(sx, sy);
            if (float.IsInfinity(scale)) scale = 0f;
            float ox = ix + (iw - spanX * scale) * 0.5f;
            float oy = iy + (ih - spanY * scale) * 0.5f;
            foreach (var n in nodes)
                result[n.Id] = new BoardPoint(ox + (n.MapPosition.x - minX) * scale, oy + (maxY - n.MapPosition.y) * scale);
            return result;
        }

        private static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }

    /// <summary>Wiersz opcji zdarzenia: czy da się wybrać i dlaczego nie.</summary>
    public sealed class EventOptionRow
    {
        public int Index;
        public string Label;
        public bool Enabled;
        /// <summary>Powód blokady (np. „wymaga: Dokumenty”), null gdy dostępna.</summary>
        public string Reason;
        /// <summary>Dopisek o koszcie (np. „+1,5 h”, „zużywa: Bandaż”), pusty gdy brak.</summary>
        public string Cost;
        /// <summary>Tekst przycisku: „1. Ominąć polami (+1,5 h)”.</summary>
        public string Text;
    }

    /// <summary>Model ekranu zdarzenia w drodze: tytuł, opis, opcje z blokadą wymagającą przedmiotu.</summary>
    public sealed class EventScreen
    {
        private readonly List<EventOptionRow> _rows = new List<EventOptionRow>();
        public string Title { get; private set; }
        public string Text { get; private set; }
        public IReadOnlyList<EventOptionRow> Rows => _rows;

        /// <param name="hasItem">Czy gracz ma przy sobie przedmiot o id.</param>
        /// <param name="itemName">Nazwa przedmiotu do wyświetlenia (null albo pusty wynik: id).</param>
        public static EventScreen Build(TravelEventDefinition ev, Func<string, bool> hasItem, Func<string, string> itemName)
        {
            if (ev == null) throw new ArgumentNullException(nameof(ev));
            var s = new EventScreen { Title = ev.Title, Text = ev.Text };
            for (int i = 0; i < ev.Options.Count; i++)
            {
                var o = ev.Options[i];
                if (o == null) continue;
                bool enabled = Expedition.CanChoose(o, hasItem);
                string need = string.IsNullOrEmpty(o.RequiresItemId) ? null : NameOf(o.RequiresItemId, itemName);
                var cost = new List<string>();
                if (o.Hours > 0f) cost.Add("+" + ExpeditionRules.Hours(o.Hours));
                if (need != null && o.ConsumesItem) cost.Add("zużywa: " + need);
                else if (need != null) cost.Add("trzeba mieć: " + need);
                string costText = string.Join(", ", cost);
                s._rows.Add(new EventOptionRow
                {
                    Index = i, Label = o.Label, Enabled = enabled,
                    Reason = enabled ? null : $"wymaga: {need}",
                    Cost = costText,
                    Text = $"{i + 1}. {o.Label}" + (costText.Length > 0 ? $" ({costText})" : ""),
                });
            }
            return s;
        }

        /// <summary>Indeks opcji pod klawiszem (0: klawisz 1), tylko dostępnej; −1 gdy brak.</summary>
        public int OptionForKey(int key)
        {
            foreach (var r in _rows) if (r.Index == key) return r.Enabled ? r.Index : -1;
            return -1;
        }

        private static string NameOf(string id, Func<string, string> itemName)
        {
            string n = itemName?.Invoke(id);
            return string.IsNullOrEmpty(n) ? id : n;
        }
    }

    /// <summary>Model planszy raportu: nagłówek i pełny tekst raportu.</summary>
    public sealed class ReportScreen
    {
        public string Title { get; private set; }
        public string Text { get; private set; }
        public ExpeditionOutcome Outcome { get; private set; }

        public static ReportScreen Build(ExpeditionReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            return new ReportScreen { Title = report.Headline, Text = report.ToText(), Outcome = report.Outcome };
        }
    }
}
