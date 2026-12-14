# Wyprawa (MVP całej gry)

## Stan
Rdzeń w module `Assets/Strefa/Wyprawa` (asmdef `Strefa.Wyprawa`, `Strefa.Wyprawa.Editor`, `Strefa.Wyprawa.Tests.EditMode`).
Jedna wyprawa: odprawa w bazie → pakowanie → mapa podróży (odcinki, zdarzenia w drodze) → obóz / lokacja → powrót do bazy → raport.
Całość w jednej scenie: obszary (baza, obóz, lokacje) leżą daleko od siebie, a wybór na mapie przenosi gracza, więc ekwipunek
i stan ciała zostają bez zapisu między scenami. Scena i jej zasoby są generowane (w `.gitignore`, jak teren).

## Kluczowe klasy
- `Expedition`: model wyprawy bez MonoBehaviour (fazy `ExpeditionPhase`, podróż, zdarzenia raz na wyprawę, dziennik, raport).
  Liczy godziny i zmęczenie z podróży; zegar gry, statusy, przedmioty i przenoszenie gracza robi komponent sceny.
- Dane (ScriptableObject): `TravelMapDefinition` (punkty `TravelNode`: baza, punkt po drodze, obóz, lokacja; odcinki `TravelRoute`:
  droga / las / pole, godziny, zmęczenie, szansa i pula zdarzeń), `TravelEventDefinition` (opcje z kosztem, wymaganym i zużywanym
  przedmiotem, nagrodą, lekką raną), `ContractDefinition` (odprawa, cel jako id przedmiotu, termin, teksty raportu).
- `ExpeditionReport`: wynik (wykonany / bez celu / śmierć), spóźnienie wobec terminu, tekst planszy końcowej.
- `MvpContent`: treść MVP (kontrakt „Notatnik kuriera”, mapa: baza, rozstaje, polana na obóz, osiedle przy koszarach; sześć zdarzeń).
- Scena: `ExpeditionSite` (treść i miejsca wejścia gracza), `BriefingTable` (stół odprawy), `ExpeditionExit` (obszar wyjścia na mapę:
  koło albo prostokąt, `HalfHeight` w pionie), `ExpeditionCorpse` (ciało martwe od startu sceny).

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

## Zasady
Kary drobne i widoczne (czas, zmęczenie jako niewyspanie, draśnięcie, siniak); każde zdarzenie ma opcję bez warunku.

## Otwarte
- Komponent prowadzący wyprawę i ekrany (odprawa, mapa, zdarzenie, raport): osobny PR.
- Zrzut kuriera w edytorze pokazuje go stojącego (ragdoll pada dopiero w grze).
- Zapis ekwipunku przy noclegu (dziś zapis noclegu bez ekwipunku), śmierć cofa do noclegu albo kończy wyprawę raportem.
