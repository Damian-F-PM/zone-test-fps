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
  `ExpeditionExit` (obszar wyjścia: promień / prostokąt z `HalfHeight` albo kolider-trigger), `ExpeditionCorpse` (ciało martwe od startu sceny).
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

## Scena (`ExpeditionSceneBuilder`, `Strefa.Wyprawa.Editor`)
Menu **Strefa → Wyprawa (MVP) → Zbuduj scenę wyprawy** → `Wyprawa/Scenes/Wyprawa.unity` (dopisana do Build Settings), zasoby
w `Wyprawa/Generated/` (treść `Content`, teren `Teren`, NavMesh `Navigation`, materiały); obie ścieżki w `.gitignore`, czyszczone przy budowie.
Batch: `-executeMethod Strefa.Wyprawa.ExpeditionSceneBuilder.BuildBatch -quit`; zrzuty: `…ExpeditionSceneBuilder.CaptureBatch -zrzuty <folder> -quit`
(baza, oczy w bazie, obóz, wejście do lokacji, kurier, banda, osiedle z góry; menu „Zrzuty” dla otwartej sceny).
- **Lokacja „osiedle”** (teren w początku układu): mapa `TopoMap/Maps/Przyklad` (1×1 km) przez `TopoMapSceneBuilder.BuildInto`.
  Wejście na drodze 40 m od krawędzi mapy, przodem w głąb (`LocationLayout.EdgeRoadSpawn`: najbliższe osiedlu, ale ≥ 250 m; na przykładzie zachodni
  koniec głównej drogi). Wyjścia: cztery pasy 6 m wzdłuż skraju („Skraj mapy: mapa podróży”, `HalfHeight` obejmuje cały teren).
  Kurier (`ExpeditionCorpse`: ginie na starcie sceny, przeszukanie jak każde ciało) przy ścianie bloku najdalszego od wejścia, od jego strony;
  zestaw `Loadout_Kurier` z notatnikiem `courier_notebook` w kurtce. Banda (4, doktryna bandytów, AKM) patroluje pętlę wokół bloków
  (margines 15 m), startuje w jej punkcie najbliższym wejścia (~380 m, poza zasięgiem wzroku). NavMesh z koliderów (teren z drzewami, budynki)
  w obszarze ≥ 250 × 250 m wokół osiedla, osłony przy budynkach.
- **Baza** (x = −2500, z = 0): plac w murze, stół odprawy (`BriefingTable` na rodzicu, kolider na blacie, „Odprawa: F”), zbrojownia
  (szafa, broń, oporządzenie, skrzynka), brama na północy z ogrodzonym podwórkiem = wyjście; gracz (`TestSceneKit.CreatePlayer`) na `BaseSpawn`.
- **Obóz** (x = −2500, z = 2500): polana 50 × 50 m z obozem z TestGym bez pól testowych (ognisko, namiot, wejście), drzewa,
  pasy wyjścia na skraju („Skraj polany: mapa podróży”).
Obszary 2500 m od siebie: dalej niż zasięg kamery gracza (1000 m) i lunety (1500 m). Logika układu bez edytora: `LocationLayout` (testy).

## Testy
EditMode: model, ekrany, układ lokacji. PlayMode `WyprawaPlaythroughTests` (scena musi być zbudowana, inaczej test pominięty): pełna wyprawa
z raportem „wykonany”, zdarzenie w drodze, śmierć i „Jeszcze raz”; zrzuty z kamery do `Zrzuty/WyprawaGra`.

## Zasady
Kary drobne i widoczne (czas, zmęczenie jako niewyspanie, draśnięcie, siniak); każde zdarzenie ma opcję bez warunku.
Przedmioty dawane przez zdarzenia muszą mieć definicję w scenie albo wśród wczytanych assetów (albo w `ExtraItems` komponentu).

## Otwarte
- Zrzut kuriera w edytorze pokazuje go stojącego (ragdoll pada dopiero w grze, dwie klatki po starcie).
- Napisy w świecie (TextMesh) z bliska duże i rozmyte; ekrany IMGUI nie rysują się w Unity `-batchmode` (zrzuty testów bez planszy, treść ekranów w logu).
- Zapis ekwipunku przy noclegu (dziś nocleg bez ekwipunku); powrót do noclegu ustawia punkt mapy na pierwszy obóz.
- Zegar gry płynie przy otwartej mapie; przeciwnicy nie są wstrzymywani.
