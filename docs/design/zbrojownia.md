# Zbrojownia testowa: notatka techniczna

Stan: placeholder do debugowania (bez znaczenia dla rozgrywki). Pozwala szybko zmienić ubranie, broń, oporządzenie, plecak i dobrać przedmioty bez klawiszy F6–F9.

## Zasada
- Pokój za punktem startu (obróć się, `TestGymBuilder.ArmoryOrigin` = (0, 0, −4)): cztery stanowiska z napisami.
- Podejście do stanowiska (strefa: do 1,3 m w poziomie od bryły, `ArmoryInteraction.ZoneRadius`; celować nie trzeba) + **F** otwiera pierścień wyboru (`docs/design/pierscien.md`): **E/Q** albo kółko obraca (krótko, 0,12 s), **F/LPM** zatwierdza, **R/PPM/Esc** zamyka. Otwarte menu blokuje cyfry kieszeni (`PocketInteraction.ExternalBusy`).
- **Szafa**: załóż ubranie (kolidujące zdjęte i odwieszone w szafie, ten sam egzemplarz z zawartością kieszeni wraca przy następnym założeniu) albo zdejmij założone. Pierwsza pozycja „Lustro: przebierz się” otwiera widok w lustrze obok szafy (`lustro.md`).
- **Lustro**: przebieranie pierścieniem (kategorie, warianty) i opisy kieszeni na odbiciu, zob. `lustro.md`.
- **Stojak z bronią**: konfiguracje broni z podzespołów (te same co F4, `ModularWeapon.BuildPreset`).
- **Skrzynia ze sprzętem**: zestawy oporządzenia (plate carrier jak w zestawie startowym, chest rig z 3 magazynkami) i plecaki z zawartością; zestaw zastępuje całą swoją linię (oporządzenie albo plecak). Plus „zdejmij oporządzenie / plecak”. Przy plecaku w rękach albo na ziemi trzeba go najpierw założyć lub odłożyć.
- **Skrzynka z narzędziami i przedmiotami**: wytrych, łom, liny, rękawice, leki (bandaż, staza, szyna, leki przeciwbólowe, stymulant, gaza, odkażacz), dokumenty (dokumenty, paszport, mapa, notatki), przetrwanie (zapalniczka, zapałki, nóż, woda, konserwa), magazynek, granat. Przedmiot trafia najpierw na ciało: kieszenie linii 1 (ubranie) i 2 (oporządzenie), potem wolny karabińczyk albo troki; plecak (linia 3) dopiero na końcu, a komunikat mówi wtedy „→ plecak: <komora>”. Tak samo „Wyjmij z” w skrzyni „Zdjęte rzeczy”; gdy nigdzie się nie mieści, do ręki (`PocketInteraction.TryGiveToHand`, broń na pas), a przy zajętej ręce na ziemię.

## Kod
- `Armory` (`Strefa.Inventory`, testy `ArmoryTests`): `Wear` (z oddaniem kolidujących), `TakeOffLine`, `CreateKit` (`ArmoryKit` = nazwa + `LoadoutDefinition.Entry`), `StoreOnBody`.
- `ArmoryStation` (`Strefa.Debugging`, rejestr `ArmoryStation.All`; testy `StationZoneTests`): rodzaj, dane (ubrania, zestawy, przedmioty), schowek zdjętych egzemplarzy.
- `ArmoryInteraction` (na graczu): wybór stanowiska strefą (`StationZone.Pick`: najbliższe w zasięgu, przy kilku to, w które gracz jest zwrócony; za plecami nie), pierścień (`RingSession`), komunikaty.
- `LoadoutDefinition.CreateItem(Entry)`: wspólne tworzenie elementu z ładownicami i zawartością (zestaw startowy i zbrojownia).
- Nowe przedmioty-placeholdery w `ItemCatalogBuilder` (bez działania): `tourniquet`, `gauze`, `antiseptic`, `passport`, `map_local`, `notes`, `matches`, `food_can`, `knife_folding`.

## Dalej
- Strefa nie ma znacznika na podłodze (do rozważenia, jeśli bez niego nie widać, gdzie działa).
- Modele stanowisk zamiast klocków; leki dostaną działanie w systemie leczenia.
