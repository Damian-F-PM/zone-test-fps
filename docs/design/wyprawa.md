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
- Scena: `ExpeditionSite` (treść i miejsca wejścia gracza), `BriefingTable` (stół odprawy), `ExpeditionExit` (obszar wyjścia na mapę).

## Zasady
Kary drobne i widoczne (czas, zmęczenie jako niewyspanie, draśnięcie, siniak); każde zdarzenie ma opcję bez warunku.

## Otwarte
- Komponent prowadzący wyprawę i ekrany (odprawa, mapa, zdarzenie, raport), generator sceny: kolejne PR-y.
- Zapis ekwipunku przy noclegu (dziś zapis noclegu bez ekwipunku), śmierć cofa do noclegu albo kończy wyprawę raportem.
