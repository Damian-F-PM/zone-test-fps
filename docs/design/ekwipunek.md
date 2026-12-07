# Ekwipunek, kieszenie, plecaki: notatka techniczna

Stan: działające placeholdery (ubrania, oporządzenie, ładownice, plecaki, wybór kieszeni wzrokiem, ciężki plecak na ziemi). Sterowanie: `README.md`.

## Model (`Strefa.Inventory`)
- `ItemDefinition`: wspólna baza przedmiotów. Kategorie z własnym zachowaniem dziedziczą (`WearableDefinition` → ubranie, `GearDefinition` oporządzenie, `BackpackDefinition`, `PouchDefinition`, `MagazineDefinition`), proste przedmioty to `SimpleItemDefinition`. Mechaniki doklejane jako `ItemComponent` (+ `ItemState` per egzemplarz), np. `DurabilityComponent`.
- `ItemInstance`: egzemplarz z własnymi stanami komponentów.
- `PropertyDefinition` + `Properties`: parametry (masa, izolacja...) jako assety, z regułą łączenia (`PropertyAggregation`). Tagi: `Tags`, `TagRegistry`.
- Ciało: `BodyZones` (strefy i warstwy; kolizja tylko w tej samej strefie i warstwie), `WornSet` (reguły zakładania), `BodyZoneMap` (strefy → kości Humanoid).
- Kieszenie: `PocketSpec` (definicja), `ContainerState` (kieszenie egzemplarza, ładownice w slotach i na siatkach MOLLE, zob. [stol-molle.md](stol-molle.md)), `Pocket` (zajęte miejsce, upakowanie kilku egzemplarzy).
- Interakcja: `PocketInteraction`, `GazeIcons` (wybór wzrokiem), `PocketHotkeyMap`, `ItemActions`, `HandPoses` (która ręka wg kierunku), `MagazineSupply` (magazynki do przeładowania), `WorldItem` (przedmiot na ziemi).
- Plecak: `BackpackHandling` (zdejmowanie pod B, broń na ramię, ciężki plecak na ziemię i oglądanie go).
- Trzy linie ekwipunku (`InventoryLines`): **1 ubranie** (małe kieszenie, najwyżej 2 kratki; wyjątek: kieszeń `ifak` na lewym udzie 2×2 tylko na leki; domyślnie dokumenty, woda, wytrych, łom, rękawice, bandaż i leki), **2 oporządzenie** (kamizelka, rig, ładownice: magazynki, granat), **3 plecak** (bez zmian, zdejmowany). Linia wynika z elementu, do którego przypięta jest kieszeń (`LineOf`: plecak / `GearDefinition` / ubranie). Cyfry 1–9/0 to zawsze ładownice linii 2; linia 1 nie ma cyfr – cała jest pod V (płaskie koło 2D, `pierscien.md`). Wskazanie wzrokiem w trybie kieszeni działa na aktywnej linii: linia 2 w trakcie freelooka (lewy Alt przytrzymany, `InventoryLines.LineFor`), poza nim linia 1; sięganie w trakcie zmiany kończy się na swojej linii. Na ekranie: napis aktywnej linii; w trybie kieszeni linia 1 to kropki bez numerów, linia 2 ma numer przy ładownicach w kręgu wokół środka ekranu (`numberCircleRadius` = 0,3 wysokości ekranu) i przy krawędzi dla tych poza kadrem; linia nieaktywna dla wzroku jest przygaszona.
- Narzędzia w dłoni (`ToolRules`: tag `Tool`, np. wytrych, łom, lina): przy wzięciu broń idzie na pas (`PocketInteraction.SlingRoutine`), dłoń trzyma narzędzie przed sobą w kadrze; schowanie albo upuszczenie oddaje broń do rąk. Inny system może ustawić cel dłoni z narzędziem (`SetToolPose`, np. łom przy drzwiach). Wygląd w dłoni: `HeldVisuals` (greybox: pręt z pazurem, etui z wytrychem, zwój liny).
- Szybki dostęp (X): `QuickAccess` pamięta ostatnio wzięte narzędzie i jego kieszeń; X bierze je z kieszeni na ciele albo chowa z powrotem (bez miejsca, np. lina 2×2: komunikat).
- Tryb kieszeni (broń w low ready) włącza się od 45° w dół (`PocketInteraction.enterPitch`), gaśnie poniżej 38° (`exitPitch`); wcześniej 35°/28°, za wcześnie przy zwykłym patrzeniu pod nogi (testy 2026-12-07).
- Patrzenie na kieszenie na ciele: kamera zawsze w oczach (punkt oka na głowie, bez przesunięć i cofania; `PocketInteraction.viewOffset` = 0). Wzrok stabilizują: mały skręt tułowia (`pocketTorsoYawScale`), ciało bez obrotu w miejscu (`LookController.HoldBody`, głowa do `HoldBodyYawLimit` = 100°) i histereza wskazania (`GazePick`: wskazanie od 8°, gaśnie powyżej 14°). Ładownice na bokach klatki da się wskazać (patrzenie stromo w dół i mocno w bok, w kadrze dużo barku); środkowa i biodrowe są pod/za okiem: tylko cyfrą.- `Equipment`: komponent gracza spinający całość, klocki greybox na kościach. `LoadoutDefinition`: zestaw startowy. `EquipmentDebugKeys`: F6–F9.

## Dane
- Przedmioty testowe generowane: **Strefa → Ekwipunek → Wygeneruj przedmioty testowe** → `Assets/Strefa/Generated/Items` (m.in. bandaż, magazynek STANAG, plecaki ALICE/Bundeswehra, chest rig, plate carrier).
- Modele zamiast klocków ([modele-placeholdery.md](modele-placeholdery.md)): ubrania i kamizelki skórowane (`WearableDefinition.Model` = prefab z `WearableModelBinder`; `Equipment` podpina go pod kości gracza zamiast powłok `ClothingShell`, ładownice w slotach przykleja do jego powierzchni), plecaki sztywne na kości Chest (`GearModel`), łom przez `ItemModelComponent` (`ItemModels.Create`, na ziemi w `WorldItem`).

## Dalej
- Leczenie użyje istniejącego sięgania do kieszeni (czas zależny od kieszeni) i komponentów przedmiotów (opatrunek, opaska, leki).
- Modele narzędzi zamiast placeholderów, druga dłoń na narzędziu, wybór narzędzia szybkiego dostępu z listy.
