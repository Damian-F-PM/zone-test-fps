# Ekwipunek, kieszenie, plecaki: notatka techniczna

Stan: działające placeholdery (ubrania, oporządzenie, ładownice, plecaki, wybór kieszeni wzrokiem, ciężki plecak na ziemi). Sterowanie: `README.md`.

## Model (`Strefa.Inventory`)
- `ItemDefinition`: wspólna baza przedmiotów. Kategorie z własnym zachowaniem dziedziczą (`WearableDefinition` → ubranie, `GearDefinition` oporządzenie, `BackpackDefinition`, `PouchDefinition`, `MagazineDefinition`), proste przedmioty to `SimpleItemDefinition`. Mechaniki doklejane jako `ItemComponent` (+ `ItemState` per egzemplarz), np. `DurabilityComponent`.
- `ItemInstance`: egzemplarz z własnymi stanami komponentów.
- `PropertyDefinition` + `Properties`: parametry (masa, izolacja...) jako assety, z regułą łączenia (`PropertyAggregation`). Tagi: `Tags`, `TagRegistry`.
- Ciało: `BodyZones` (strefy i warstwy; kolizja tylko w tej samej strefie i warstwie), `WornSet` (reguły zakładania), `BodyZoneMap` (strefy → kości Humanoid).
- Kieszenie: `PocketSpec` (definicja), `ContainerState` (kieszenie egzemplarza, ładownice w slotach MOLLE), `Pocket` (zajęte miejsce, upakowanie kilku egzemplarzy).
- Interakcja: `PocketInteraction`, `GazeIcons` (wybór wzrokiem), `PocketHotkeyMap`, `ItemActions`, `HandPoses` (która ręka wg kierunku), `MagazineSupply` (magazynki do przeładowania), `WorldItem` (przedmiot na ziemi).
- Plecak: `BackpackHandling` (zdejmowanie pod B, broń na ramię, ciężki plecak na ziemię i oglądanie go).
- `Equipment`: komponent gracza spinający całość, klocki greybox na kościach. `LoadoutDefinition`: zestaw startowy. `EquipmentDebugKeys`: F6–F9.

## Dane
- Przedmioty testowe generowane: **Strefa → Ekwipunek → Wygeneruj przedmioty testowe** → `Assets/Strefa/Generated/Items` (m.in. bandaż, magazynek STANAG, plecaki ALICE/Bundeswehra, chest rig, plate carrier).
- Modele zamiast klocków ([modele-placeholdery.md](modele-placeholdery.md)): ubrania i kamizelki skórowane (`WearableDefinition.Model` = prefab z `WearableModelBinder`; `Equipment` podpina go pod kości gracza zamiast powłok `ClothingShell`, ładownice w slotach przykleja do jego powierzchni), plecaki sztywne na kości Chest (`GearModel`), łom przez `ItemModelComponent` (`ItemModels.Create`, na ziemi w `WorldItem`).

## Dalej
- Leczenie użyje istniejącego sięgania do kieszeni (czas zależny od kieszeni) i komponentów przedmiotów (opatrunek, opaska, leki).
- Narzędzia do przeszkód (wytrych, łom, lina) jako przedmioty z komponentami, zajmujące kieszenie.
