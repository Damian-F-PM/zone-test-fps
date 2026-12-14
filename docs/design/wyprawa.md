# Wyprawa (MVP całej gry)

## Stan
Moduł `Assets/Strefa/Wyprawa` (asmdef `Strefa.Wyprawa`, `Strefa.Wyprawa.Editor`, `Strefa.Wyprawa.Tests.EditMode`).
Jedna wyprawa: odprawa w bazie → pakowanie → mapa podróży (odcinki, zdarzenia w drodze) → obóz / lokacja → powrót do bazy → raport.
Całość w jednej scenie: obszary (baza, obóz, lokacje) leżą daleko od siebie, a wybór na mapie przenosi gracza, więc ekwipunek
i stan ciała zostają bez zapisu między scenami. Scena i jej zasoby są generowane (w `.gitignore`, jak teren).

## Kluczowe klasy
- `Expedition`: model wyprawy bez MonoBehaviour (fazy `ExpeditionPhase`, podróż, zdarzenia raz na wyprawę, dziennik, raport,
  `Relocate` po powrocie do noclegu). Liczy godziny i zmęczenie z podróży; świat zmienia komponent sceny.
- Dane (ScriptableObject): `TravelMapDefinition` (punkty `TravelNode`, odcinki `TravelRoute`: droga / las / pole, godziny, zmęczenie,
  szansa i pula zdarzeń), `TravelEventDefinition` (opcje z kosztem, wymaganym i zużywanym przedmiotem, nagrodą, lekką raną),
  `ContractDefinition` (odprawa, cel jako id przedmiotu, termin, teksty raportu). Treść MVP: `MvpContent`.
- `ExpeditionReport`: wynik (wykonany / bez celu / śmierć), spóźnienie wobec terminu, tekst planszy końcowej.
- Scena: `ExpeditionSite` (treść, miejsca wejścia gracza), `BriefingTable` (stół odprawy, potrzebuje kolidera nie-triggera),
  `ExpeditionExit` (obszar wyjścia: promień / prostokąt albo kolider-trigger).
- `ExpeditionDirector` (kolejność 9, po obozie): dodaje się sam do obiektu z `ExpeditionSite` po załadowaniu sceny (także po
  „Jeszcze raz”, które wczytuje scenę od nowa). Start w `BaseSpawn`; F przy stole (wzrok ≤ 3 m) otwiera odprawę; wejście w wyjście
  otwiera mapę (ponownie dopiero po wyjściu z obszaru). Trasa: zegar gry + godziny, niewyspanie + zmęczenie, zaciemnienie,
  zdarzenie (zużycie przedmiotu, przedmiot do kieszeni albo pod nogi, rana z katalogu), przeniesienie do `SpawnFor(punkt)`.
  Cel: co 0,25 s sprawdza, co gracz niesie (ręka, założone z kieszeniami, przedramię, plecak w rękach). Śmierć: najpierw
  poprzednia obsługa `PlayerWounds.DeathHandler` (nocleg zapisany w tej wyprawie), inaczej raport. Przy otwartym ekranie kursor
  wolny, ruch, obrót i kieszenie wyłączone. HUD w lewym górnym rogu: faza, punkt, cel, zegar.
- Ekrany (modele bez MonoBehaviour, testy EditMode): `BriefingScreen`, `TravelMapScreen` (wiersze tras „Las → Polana nad strugą,
  4 h, wolno, cicho”, układ planszy w prostokącie z zachowaniem proporcji, północ u góry), `EventScreen` (opcje z blokadą
  i powodem), `ReportScreen`; reguły w `ExpeditionRules` (godziny → sekundy gry, zmęczenie → niewyspanie, część ciała rany,
  czas od wyjścia, linia HUD). Rysowanie za `IExpeditionView`; placeholder IMGUI `ExpeditionGuiView` (klik, cyfry 1–9, Enter, Esc).

## Zasady
Kary drobne i widoczne (czas, zmęczenie jako niewyspanie, draśnięcie, siniak); każde zdarzenie ma opcję bez warunku.
Przedmioty dawane przez zdarzenia muszą mieć definicję w scenie albo wśród wczytanych assetów (albo w `ExtraItems` komponentu).

## Otwarte
- Generator sceny wyprawy (kolejny PR).
- Zapis ekwipunku przy noclegu (dziś nocleg bez ekwipunku); powrót do noclegu ustawia punkt mapy na pierwszy obóz.
- Zegar gry płynie przy otwartej mapie; przeciwnicy nie są wstrzymywani.
