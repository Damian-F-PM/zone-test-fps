# Broń z podzespołów: notatka projektowa

Stan: rdzeń i AR-15 z części (modele z rzutów, 3 konfiguracje: M16A2, M4A1, M16A1), za nimi 34 bronie arsenału ([arsenal.md](arsenal.md)). Wymiana części u rusznikarza ([rusznikarz.md](rusznikarz.md)); bez serwisu.

## Rdzeń wspólny dla broni i detektorów (`Strefa.Devices`)
- `PartDefinition` (przedmiot ekwipunku): **złącze** (`Connector`, tag np. `Connector.Thread.556`), **sloty** na kolejne części, **punkty** (`Anchors`: wylot, oko, chwyty...), **modele** (`Models`: siatka + położenie i obrót w układzie części, akcent).
- `PartSlotSpec`: złącze slotu, mechanizm wewnętrzny (`Internal`, bez punktu u rusznikarza), szyna (`RailLength`, ząbki co `RailPitch`), miejsce na odcinku montażowym (`Zone`: szyna ustawiana wzdłuż i wokół osi, `RailZone`), (twarda kompatybilność: złącze części musi leżeć pod złączem slotu), filtr rodzaju części (`Accepts`, np. szyna górna tylko na celowniki), `Required`, położenie zamontowanej części.
- Drzewo żyje w egzemplarzach (`PartSlotsState`): zdjęte łoże zabiera swój chwyt przedni.
- `DeviceAssembly`: montaż z kontrolą (`CanInstall` z powodem odmowy), demontaż z poddrzewem, `MissingRequired`, `Stats()` (właściwości części łączone wg `PropertyAggregation`: masa i ergonomia suma, odrzut/niezawodność/brudzenie iloczyn), punkty (najgłębsza część wygrywa: tłumik nadpisuje wylot lufy), brud i zużycie.
- `DevicePreset`: gotowa konfiguracja (korzeń + części pod ścieżkami slotów, np. `handguard/rail_bottom`).
- `ConditionComponent` + `PartConditionState`: brud i zużycie per część. Użycie najpierw brudzi; zużycie rośnie wolniej i szybciej przy brudzie (`DirtWearBoost`). Czyszczenie zeruje brud, zużycie zostaje (naprawa/wymiana).

Detektor użyje tego samego: inna kategoria części, inne punkty i komponenty (zasilanie, czujniki), to samo drzewo, stan i UI warsztatu.

## Broń (`Strefa.Weapons`)
- `ModularWeapon` na obiekcie broni: buduje siatki części z drzewa (bez koliderów), ustawia punkty `WeaponRig` (wylot, oko, chwyty, magazynek, zaczep zamka), przesuwa broń tak, żeby stopka kolby była w początku układu, liczy masę i środek masy (moment przy trzymaniu), odrzut (`RecoilScale`) i szybkość celowania z ergonomii (`AdsSpeedScale`). Każdy strzał brudzi i zużywa części (tłumik: brud ×2).
- `FirearmPartComponent`: jak brud i zużycie części przekładają się na szansę i typ zacięcia (np. zamek: brud → łuska w komorze; iglica: zużycie → niewypał; sprężyna: brud → brak dosłania, zużycie → łuska w oknie). Poniżej progów (brud 15%, zużycie 35%) nic, potem kwadratowo.
- `FirearmReliability`: szansa na strzał = bazowa (1/4000, amunicja) + udziały części, dzielona przez niezawodność; wybór przyczyny proporcjonalnie do udziału; losowanie z góry (rozkład geometryczny).
- Tryby ognia (X): `DevicePreset.FireModes` (kolejność przełącznika), `CyclicRate` (strz./min; broń powtarzalna, pompka, dźwignia: tempo przeładowania zamiast animacji), `BurstLength`. `ModularWeapon` przenosi je do `WeaponRig`, który trzyma pozycję przełącznika (`FireSelector`, zostaje przy broni). `WeaponShooter` przez `TriggerLogic`: pojedynczy (kliknięcie, czeka na odstęp), seria (zawsze cała), ciągły (trzymany LPM); pusta komora, zacięcie albo zablokowana broń przerywa i wymaga puszczenia spustu. Tabela arsenału: `WeaponArsenalCatalog.Fire` (cywilne Saiga i Vepr tylko pojedynczy, PKM / RPD / M60 tylko ciągły); AR: M16A2 pojedynczy / seria 3, M4A1 i M16A1 pojedynczy / ciągły. Bez przełącznika na „zabezpieczony” i bez progresywnego spustu AUG (pomysł na później).
- `MalfunctionSystem`: losuje strzał z awarią, losuje ponownie przy zmianie szansy (brud, części, czyszczenie), blokuje odpowiedni etap strzału. Usuwanie na razie placeholder: T (przeładowanie zamka) albo pełne przeładowanie.

## Części AR-15 (Strefa → Broń → Wygeneruj części broni)
- Siatki: `Assets/Strefa/Art/Weapons/AR15/*.obj` z Kreatora assetów FreeCAD (przecięcie rzutów, `C:\claude\freecad_toolbox`), przeniesione do układów części skryptem `ArtSource/Tools/ar15_parts.py <folder_eksportu>` (wypisuje też położenia slotów do `ArtSource/Weapons/ar15_parts.json`). Wspólny układ AR = układ M16A2 (środek komory spustowej); muszka ma początek w środku, urządzenia wylotowe w tylnej ścianie, magazynki w środku górnej ściany.
- Drzewo: komora spustowa (korzeń; sloty: komora zamkowa, chwyt, rura kolby) → komora zamkowa M16A2 / M16A1 / M4A1 (lufa, zamek z iglicą, rączka przeładowania; M4 ma szynę górną na rączkę transportową) → lufa 508 / 370 mm (muszka z blokiem gazowym, łoże o długości lufy, urządzenie wylotowe z gwintem 5,56). Rura karabinowa / karabinkowa (kolba danego typu, sprężyna buforu).
- Części: chwyty A1/A2, kolby A1/A2/M4, łoża A1 / A2 (dwie połówki) / M4, rączki przeładowania, rączka transportowa, odpowiedniki płomienia A1/A2 i hamulec AK-74 (gwint 5,45, nie pasuje: test złączy). Magazynek gracza ma siatkę `ar_mag_30`.
- Szyny na łożu i lufie (dowolne miejsce, godzina, mocowanie) z chwytem przednim, latarką i laserami, szyna górna M4 z kolimatorem albo lunetą oraz wymiana części: [rusznikarz.md](rusznikarz.md).
- Chwyty dłoni to walce (`PartAnchor.Grip`): chwyty A1/A2 z przekrojów modelu (pochylenie 33°, przekrój 2,8 × 4,3 cm), łoża od spodu z knykciem wskazującego 6 cm przed pierścieniem (promień 28 mm), bez łoża dłoń na gnieździe magazynka, chwyt przedni wzdłuż bryły (13 mm). Ręczne poprawki: `grip_calibration.json` ([rig-postaci.md](rig-postaci.md)).

## Dalej
- Części z ekwipunku gracza u rusznikarza (teraz tylko skrzynia stołu).
- Serwis: przegląd w dłoniach, wycieranie w terenie, rozkładanie na stole (zob. Zadania_na_pozniej.md).
- Sekwencje usuwania zacięć zamiast T.
- Materiały części (na razie dwa kolory).
- Magazynek jako część z gniazdem (`Connector.Magwell...`) zamiast osobnego obiektu.
