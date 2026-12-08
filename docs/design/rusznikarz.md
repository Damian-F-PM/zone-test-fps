# Rusznikarz: wymiana części, szyny na zaciskach

Stan: pierwsza wersja. Stół rusznikarza w warsztacie obok zbrojowni (`TestGymLayout.GunsmithOrigin` = (9,5; 0; −4,5)): siadasz, broń leży na podstawce, wybierasz punkt montażu i przeglądasz warianty, które od razu zakładają się na broni (wzór: stół z wymianą komponentów). Sterowanie: `README.md`.

## Jak działa
- Punkty montażu = sloty w drzewie części bez mechanizmu wewnętrznego (`PartSlotSpec.Internal`: zamek, iglica, sprężyna). Przy broni podpisy w dwóch kolumnach z linią do kółka (nazwa punktu i założona część; brak wymaganej na czerwono).
- Wybrany punkt: wzrok przesuwa się do niego, na dole pasek wariantów: założona, części ze skrzyni, które pasują, „nic” (gdy część nie jest wymagana) i na końcu niepasujące z powodem („inne mocowanie: część gwint 5,45, tu gwint 5,56”). Pasujący wariant zakłada się od razu; niepasujący tylko się pokazuje.
- Słupki parametrów (masa, długość, ergonomia, odrzut, niezawodność) ze zmianą względem stanu przed wejściem w punkt: zielona lepiej, czerwona gorzej. Opis części słowami (`PartDefinition.Description`).
- F / Enter zostawia wariant, Esc wraca do tego, co było. Wstanie od stołu (Esc w widoku broni) przebudowuje broń w rękach; zmieniona ma nazwę konfiguracji „własna”. Broń bez wymaganej części nie strzela (`ModularWeapon.IsComplete`).
- Wymiana przenosi na nową część to, co na starej siedziało i pasuje (lufa zabiera muszkę i tłumik płomienia, łoże szyny z dodatkami). Co nie pasuje, idzie do skrzyni, a przy dalszym przeglądaniu wraca samo w ten sam slot nowej części (krótka lufa zrzuca długie łoże, powrót do długiej je zakłada), na ten sam ząbek szyny. Zdjęte celowo („nic”) nie wraca.

## Szyny
- **Szyna jako interfejs montażowy** (placeholder Picatinny): slot z `RailLength` i `RailPitch` (10 mm). Część na szynie zajmuje `PartDefinition.RailFootprint`, stoi na ząbku (`PartSlotsState.Mounted.Notch`), `DeviceAssembly.SetNotch` przesuwa ją wzdłuż +Z slotu (przycięte do długości szyny). U rusznikarza W / S.
- **Szyny na zaciskach**: `rail_clamp_50` (5 cm), `rail_clamp_100` (10 cm), złącze `Connector.Clamp`. Miejsca (`PartSlotSpec.Clamped`): pod łożem, z lewej i z prawej (wszystkie łoża), pod lufą przed muszką (obie lufy). Położenie z modelu: szyna dosunięta do najdalszego wierzchołka części w danym kierunku na długości 10 cm (`WeaponPartCatalogBuilder.ClampSlot`).
- Obejmy rysuje `WeaponVisuals` tą samą techniką co opaski (`Strefa.Mounting`): otoczka przekroju części-gospodarza i podstawy szyny, pasek `FastenerKind.ScrewClamp` z uchami i śrubą z boku; dwie obejmy na szynie (ćwierć od końców), jedna na krótkiej.
- Dodatki na szynę: chwyt przedni pionowy (lewa dłoń przechodzi na chwyt, mniejszy odrzut) i latarka na szynę (`RailLights`: wiązka z punktu `LightEmitter`, włącznik `LightSwitch`, L jak latarka na opaskach).
- Modele szyn, chwytu i latarki są generowane w kodzie (`MeshData`, assety w `Generated/WeaponParts/Meshes`).

## Kod
- `PartBench` (`Strefa.Devices`): punkty, warianty ze skrzyni (pasujące i z tej samej rodziny złączy z powodem), `Install` z przeniesieniem dzieci, `Remove`, `Refill`.
- `GunsmithSession` (`Strefa.Weapons`, bez MonoBehaviour): otwarty punkt, warianty, `Cycle` / `Select` (podgląd), `Confirm` / `Cancel`, `MoveOnRail`, `Measure` (parametry).
- `GunsmithBench` (gracz, IMGUI) i `GunsmithStation` (blat, skrzynia, miejsce do siedzenia); scena: `GunsmithBuilder`.
- `WeaponVisuals`: siatki części i obejmy, wspólne dla broni w rękach i na stole.
- Testy: `GunsmithTests`.

## Otwarte kwestie
- Panel w IMGUI: w trybie batch go nie widać, sprawdzony testami logiki; wygląd i czytelność podpisów do oceny w grze.
- Latarka na opaskach i szyna z boku mogą zająć to samo miejsce na łożu (nic tego nie sprawdza).
- Chwyt przedni na szynie pod lufą jest za daleko na rękę manekina (ręka nie dociągnie); na razie bez blokady.
- Celowniki na szynę, magazynek jako część, warianty lufy i szyny z prawdziwymi modelami.
- Stara gałąź `claude/fpp-stacja-broni` (stół do broni z własnymi modelami z Blendera) jest zastąpiona: logika stołu przeniesiona tutaj.
