# Broń z podzespołów: notatka projektowa

Stan: rdzeń, karabinek z klocków (3 konfiguracje) i rodzina AR-15 z podzespołów, każdy z własnym modelem (CAR-15, M16A2, M4A1). Stół do broni: [stacja-broni.md](stacja-broni.md). Bez serwisu.

## Rdzeń wspólny dla broni i detektorów (`Strefa.Devices`)
- `PartDefinition` (przedmiot ekwipunku): **złącze** (`Connector`, tag np. `Connector.Thread.556`), **sloty** na kolejne części, **punkty** (`Anchors`: wylot, oko, chwyty...), klocki placeholdera.
- `PartSlotSpec`: złącze slotu (twarda kompatybilność: złącze części musi leżeć pod złączem slotu), filtr rodzaju części (`Accepts`, np. szyna górna tylko na celowniki), `Required`, położenie zamontowanej części.
- Drzewo żyje w egzemplarzach (`PartSlotsState`): zdjęte łoże zabiera swój chwyt przedni.
- `DeviceAssembly`: montaż z kontrolą (`CanInstall` z powodem odmowy), demontaż z poddrzewem, `MissingRequired`, `Stats()` (właściwości części łączone wg `PropertyAggregation`: masa i ergonomia suma, odrzut/niezawodność/brudzenie iloczyn), punkty (najgłębsza część wygrywa: tłumik nadpisuje wylot lufy), brud i zużycie.
- `DevicePreset`: gotowa konfiguracja (korzeń + części pod ścieżkami slotów, np. `handguard/rail_bottom`).
- `ConditionComponent` + `PartConditionState`: brud i zużycie per część. Użycie najpierw brudzi; zużycie rośnie wolniej i szybciej przy brudzie (`DirtWearBoost`). Czyszczenie zeruje brud, zużycie zostaje (naprawa/wymiana).

Detektor użyje tego samego: inna kategoria części, inne punkty i komponenty (zasilanie, czujniki), to samo drzewo, stan i UI warsztatu.

## Broń (`Strefa.Weapons`)
- `ModularWeapon` na obiekcie broni: buduje wygląd z drzewa (model części z Blendera albo klocki, `DeviceVisuals`), ustawia punkty `WeaponRig` (wylot, oko, chwyty, magazynek, zaczep zamka), przesuwa broń tak, żeby stopka kolby była w początku układu, liczy masę i środek masy (moment przy trzymaniu), odrzut (`RecoilScale`) i szybkość celowania z ergonomii (`AdsSpeedScale`). Każdy strzał brudzi i zużywa części (tłumik: brud ×2).
- `FirearmPartComponent`: jak brud i zużycie części przekładają się na szansę i typ zacięcia (np. zamek: brud → łuska w komorze; iglica: zużycie → niewypał; sprężyna: brud → brak dosłania, zużycie → łuska w oknie). Poniżej progów (brud 15%, zużycie 35%) nic, potem kwadratowo.
- `FirearmReliability`: szansa na strzał = bazowa (1/4000, amunicja) + udziały części, dzielona przez niezawodność; wybór przyczyny proporcjonalnie do udziału; losowanie z góry (rozkład geometryczny).
- `MalfunctionSystem`: losuje strzał z awarią, losuje ponownie przy zmianie szansy (brud, części, czyszczenie), blokuje odpowiedni etap strzału. Usuwanie na razie placeholder: T (przeładowanie zamka) albo pełne przeładowanie.

## Części testowe (Strefa → Broń → Wygeneruj części testowe)
Komora zamkowa (korzeń, sloty: kolba, chwyt, lufa, łoże, szyna górna, zamek, sprężyna), zamek z wyciągiem (slot: iglica), iglica, sprężyna, kolba stała/krótka, chwyt pistoletowy/ergonomiczny, lufa 370/260 mm (gwint 5,56), łoże krótkie/długie (szyna dolna), chwyt przedni, przeziernik, kolimator, hamulec wylotowy, tłumik, hamulec 7,62 (nie pasuje: test złączy).

## Dalej
- Stół do broni: części z ekwipunku gracza zamiast skrzyni stołu.
- Serwis: przegląd w dłoniach, wycieranie w terenie, rozkładanie na stole (zob. Zadania_na_pozniej.md).
- Sekwencje usuwania zacięć zamiast T.
- Magazynek jako część z gniazdem (`Connector.Magwell...`) zamiast osobnego obiektu.
