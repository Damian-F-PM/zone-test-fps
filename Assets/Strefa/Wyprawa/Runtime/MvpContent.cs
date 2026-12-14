using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Treść MVP wyprawy w jednym miejscu: kontrakt „Notatnik kuriera”, mapa podróży (baza, rozstaje, polana na obóz, osiedle
    /// przy koszarach) i sześć zdarzeń w drodze. Edytor zapisuje to jako assety (dane do dalszej edycji w Inspectorze); testy
    /// używają tych samych obiektów. Id przedmiotów pochodzą z katalogu przedmiotów (ItemCatalogBuilder), id ran z katalogu ran.
    /// </summary>
    public static class MvpContent
    {
        public const string ObjectiveItemId = "courier_notebook";
        public const string BaseId = "baza", CrossroadsId = "rozstaje", CampId = "polana", LocationId = "osiedle";

        public static ContractDefinition CreateContract()
        {
            var c = ScriptableObject.CreateInstance<ContractDefinition>();
            c.name = "Kontrakt_NotatnikKuriera";
            c.Id = "notatnik_kuriera";
            c.Title = "Notatnik kuriera";
            c.Briefing =
                "Trzy dni temu wysłaliśmy kuriera na osiedle przy starych koszarach. Miał odebrać meldunek od naszego człowieka " +
                "i wrócić przed zmrokiem. Nie wrócił. Ostatni raz odezwał się przez radio z bloków przy drodze, mówił, że ktoś " +
                "kręci się po okolicy.\n\n" +
                "Zadanie: znajdź kuriera i przynieś jego notatnik. Notatnik ważniejszy niż on sam, ale jeśli żyje, przyprowadź go.\n\n" +
                "Droga przez rozstaje jest szybka, ale chodzą tam patrole. Lasem dłużej, za to cicho; na polanie nad strugą można " +
                "przenocować. Spakuj się przy szafie i skrzyniach, potem brama.";
            c.TargetNodeId = LocationId;
            c.ObjectiveItemId = ObjectiveItemId;
            c.ObjectiveName = "notatnik kuriera";
            c.DeadlineHours = 36f;
            c.SuccessText = "Notatnik jest w bazie. Zapiski kuriera wskazują, kto kręcił się przy koszarach: to otwiera kolejny kontrakt.";
            c.FailureText = "Bez notatnika nie wiemy, co się stało z kurierem. Organizacja wyśle kogoś jeszcze raz, ostrożniej.";
            return c;
        }

        public static TravelMapDefinition CreateMap()
        {
            var m = ScriptableObject.CreateInstance<TravelMapDefinition>();
            m.name = "MapaPodrozy_MVP";
            m.StartNodeId = BaseId;
            m.Nodes = new List<TravelNode>
            {
                new TravelNode { Id = BaseId, Name = "Baza organizacji", Kind = TravelNodeKind.Base, MapPosition = new Vector2(120f, 140f),
                    Description = "Punkt wyjścia. Powrót tutaj kończy wyprawę raportem." },
                new TravelNode { Id = CrossroadsId, Name = "Rozstaje przy kapliczce", Kind = TravelNodeKind.Waypoint, MapPosition = new Vector2(420f, 260f),
                    Description = "Skrzyżowanie dróg. Ślady opon." },
                new TravelNode { Id = CampId, Name = "Polana nad strugą", Kind = TravelNodeKind.Camp, MapPosition = new Vector2(400f, 600f),
                    Description = "Osłonięta polana z miejscem na ognisko. Tu można przenocować." },
                new TravelNode { Id = LocationId, Name = "Osiedle przy koszarach", Kind = TravelNodeKind.Location, MapPosition = new Vector2(800f, 760f),
                    Description = "Bloki przy drodze i stare koszary. Tu ostatnio odezwał się kurier." },
            };
            m.Routes = new List<TravelRoute>
            {
                Route(BaseId, CrossroadsId, RouteKind.Road, 1.5f, 0.03f, 0.5f, "szybko, patrole", "patrol_drogowy", "porzucony_woz"),
                Route(BaseId, CampId, RouteKind.Forest, 4f, 0.08f, 0.6f, "wolno, cicho", "mgla_w_lesie", "ranny_wloczega"),
                Route(CrossroadsId, CampId, RouteKind.Field, 2f, 0.05f, 0.4f, "przez łąki", "porzucony_woz", "ranny_wloczega"),
                Route(CrossroadsId, LocationId, RouteKind.Road, 2.5f, 0.05f, 0.6f, "szybko, barykady", "barykada", "patrol_drogowy"),
                Route(CampId, LocationId, RouteKind.Forest, 3f, 0.07f, 0.5f, "wolno, cicho", "mgla_w_lesie", "swieze_slady"),
            };
            return m;
        }

        public static List<TravelEventDefinition> CreateEvents() => new List<TravelEventDefinition>
        {
            Event("patrol_drogowy", "Patrol na drodze",
                "Za zakrętem stoi gazik i trzech żołnierzy. Zatrzymują każdego, kto idzie drogą. Jeszcze cię nie zauważyli.",
                Option("Podejść i pokazać dokumenty", "Żołnierz długo ogląda papiery, w końcu macha ręką. Mówi, że na osiedlu strzelali w nocy.", 0.5f, 0f, requires: "documents"),
                Option("Ominąć polami", "Nadkładasz drogi przez mokre łąki. Buty ciężkie od błota.", 1.5f, 0.04f),
                Option("Przeczekać w rowie", "Po dwóch godzinach gazik odjeżdża. Zimno ciągnie od ziemi.", 2f, 0.02f)),
            Event("porzucony_woz", "Porzucony wóz",
                "Na poboczu stoi furmanka z połamanym kołem. Plandeka rozcięta, ktoś już tu grzebał, ale nie we wszystkim.",
                Option("Przeszukać", "Pod deską znajdujesz konserwę. Zahaczasz dłonią o gwóźdź.", 0.5f, 0f, give: "food_can", wound: "scratch", part: "LeftArm"),
                Option("Iść dalej", "Nie twoja sprawa. Idziesz dalej.", 0f, 0f)),
            Event("ranny_wloczega", "Ranny włóczęga",
                "Pod drzewem siedzi mężczyzna z zakrwawioną nogawką. Prosi o pomoc i patrzy na twoją broń.",
                Option("Opatrzyć go", "Bandaż trzyma. Włóczęga mówi, że w blokach przy koszarach siedzi banda, a jakiś obcy z torbą uciekał w stronę piwnic.", 0.5f, 0f, requires: "bandage", consumes: true),
                Option("Dać mu wodę", "Pije łapczywie i dziękuje. Mówi, żeby trzymać się z dala od dróg przy koszarach.", 0.2f, 0f, requires: "water_bottle", consumes: true),
                Option("Odejść", "Odchodzisz. Długo słychać za tobą jego wołanie.", 0f, 0f)),
            Event("mgla_w_lesie", "Mgła w lesie",
                "Mgła siada między drzewami tak gęsta, że nie widać dalej niż na kilka kroków. Ścieżka się rozwidla.",
                Option("Iść na kompas", "Kompas prowadzi prosto. Wychodzisz z mgły tam, gdzie chciałeś.", 0f, 0f, requires: "wrist_compass"),
                Option("Iść na wyczucie", "Kręcisz się w kółko, w końcu trafiasz na znajomy strumień. Kolce jeżyn podrapały ręce.", 1.5f, 0.05f, wound: "scratch", part: "RightArm"),
                Option("Przeczekać", "Siadasz na pniu i czekasz. Po dwóch godzinach mgła rzednie.", 2f, 0.02f)),
            Event("barykada", "Barykada",
                "Drogę przegradzają beczki i drut. Za nimi ktoś pali papierosa. Obok skarpa porośnięta krzakami.",
                Option("Obejść skarpą", "Zsuwasz się po skarpie i uderzasz kolanem o kamień, ale przechodzisz niezauważony.", 1f, 0.05f, wound: "bruise", part: "RightLeg"),
                Option("Przeczekać zmianę warty", "Przy zmianie warty jest chwila nieuwagi. Przemykasz poboczem.", 2f, 0.02f)),
            Event("swieze_slady", "Świeże ślady",
                "Na błotnistej ścieżce odciski butów, jedne większe, drugie mniejsze, i krople krwi. Prowadzą w bok od drogi.",
                Option("Pójść śladem", "Ślady kończą się przy porzuconym plecaku. W środku opatrunek.", 1f, 0.03f, give: "bandage"),
                Option("Trzymać się drogi", "Zapamiętujesz miejsce i idziesz dalej.", 0f, 0f)),
        };

        private static TravelRoute Route(string from, string to, RouteKind kind, float hours, float fatigue, float chance, string note, params string[] events) =>
            new TravelRoute { From = from, To = to, Kind = kind, Hours = hours, Fatigue = fatigue, EventChance = chance, Note = note, Events = new List<string>(events) };

        private static TravelEventDefinition Event(string id, string title, string text, params TravelEventOption[] options)
        {
            var e = ScriptableObject.CreateInstance<TravelEventDefinition>();
            e.name = $"Zdarzenie_{id}";
            e.Id = id;
            e.Title = title;
            e.Text = text;
            e.Options = new List<TravelEventOption>(options);
            return e;
        }

        private static TravelEventOption Option(string label, string result, float hours, float fatigue, string requires = null, bool consumes = false,
            string give = null, string wound = null, string part = null) => new TravelEventOption
        {
            Label = label, Result = result, Hours = hours, Fatigue = fatigue, RequiresItemId = requires, ConsumesItem = consumes,
            GiveItemId = give, WoundId = wound, WoundPart = part,
        };
    }
}
