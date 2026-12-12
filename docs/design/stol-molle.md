# Stół MOLLE (układanie ładownic)

Stan: stół 3D (etap 2b). Siatki MOLLE na kamizelkach i plecakach, ładownice z rozmiarem w kratkach PALS, stół w zbrojowni: postać siada, model kamizelki/plecaka stoi na blacie, ładownice przeciąga się na model 3D; presety układów. Sterowanie: `README.md`.

## Jak to działa
- Wearable ma listę paneli `MolleGrids` (`MolleGridSpec`): id, kolumny × rzędy, strefa (kość), środek panelu w przestrzeni kości, kierunki `Right`/`Up` (kolumny widziane z zewnątrz, rzędy w dół), raster `Pitch` (domyślnie 0,04 × 0,05 m), dozwolone tagi.
- Ładownica (`PouchDefinition`) ma ślad w kratkach (`Footprint`) i grubość (`MountHeight`).
- Adres montażu w `MountState.Mounted.SlotId`: stary slot (`chest_left`) albo MOLLE `panel@kol,rząd` (lewy górny róg). `MountAddress` rozpoznaje rodzaj (`MountKind`: Slot, Molle; Carabiner i Strap zarezerwowane na etap 3).
- `Molle` (statyczne, bez MonoBehaviour): `CanPlace` z powodem („brak panelu”, „poza panelem”, „koliduje z: …”), `TryPlace`, `TryMove`, `Remove`, `Placements` (pozycja, normalna, linia ekwipunku) — z tego korzystają `Equipment`, `GearModel`, `WorldItem` i `WornSet.Pockets`.
- Ładownice na plecaku należą do linii 3 (dostępne dopiero po zdjęciu plecaka), na kamizelce do linii 2 (Alt).
- `MolleEditor`: model przeciągania (z palety, z siatki, upuszczenie → `MolleDrop` Placed/Moved/Removed/Rejected), `MolleBenchLayout`: układ ekranu i trafienia myszy (panele po lewej, paleta po prawej, przyciski, presety).
- **Zdjęte rzeczy:** pusta ładownica wraca do puli palety. Ładownica z zawartością, odpięty przedmiot (lina, kubek) i ładownice wyparte przez preset trafiają od razu do skrzyni „Zdjęte rzeczy” obok stołu (`ItemDeposit`, `MolleEditor.Deposit`, stanowisko `ArmoryStationKind.Deposit`; bez skrzyni w scenie czekają przy samym stole). F przy skrzyni: „Wyjmij z: …” chowa zawartość do kieszeni na ciele (co się nie mieści, zostaje; pusta ładownica wraca do puli), „Weź: …” daje odpięty przedmiot (kieszeń, ręka, ziemia). Skrzynia nie zapisuje się ze sceną.
- `MollePreset` / `MollePresetLibrary`: układ = lista (adres, ładownica) dla danego wearable; zapis JSON w `persistentDataPath/molle_presets.json`; nazwy „Układ N”. Zastosowanie presetu używa ponownie ładownic tego samego typu (z zawartością).
- Stół 3D: F przy stole i wybór sprzętu → krótkie przejście (0,5 s) do pozycji siedzącej przed blatem (ruch zablokowany, kucanie jako „siad”, broń na pasie, wzrok w dół na blat). R / Esc wstaje. `MolleBench3D` (zwykła klasa) buduje na blacie model (`GearModel`) na obrotnicy, półprzezroczyste prostokąty slotów na taśmach paneli, podgląd zielony/czerwony, sześciany przypiętych ładownic i kratownicę (placeholder z prętów) z ładownicami z palety, które pasują do sprzętu (`MolleSurface.Fits`).
- Panel widać tylko od strony, w którą patrzy (`MolleSurface.Facing`); obrót modelu co 90° (Q / E albo strzałki w górnych rogach). Kursor: promień z kamery (`MolleSurface.Raycast` / `Pick` — tylko od frontu, wygrywa najbliższy panel) daje komórkę; ładownice i kratownica trafiane colliderami modelu. Przeciąganie z palety UI, z kratownicy i z modelu idzie tym samym `MolleEditor`; puszczenie poza modelem albo PPM zdejmuje.
- Scena: `MolleBench` (komponent gracza, IMGUI) + stanowisko `ArmoryStation.Kind.MolleTable` w zbrojowni. Menu stołu: „Ułóż na sobie: …” (noszona kamizelka/plecak) i „Ułóż: …” (sprzęt z szafy). Presety są w skrzyni ze sprzętem jako „Preset MOLLE: …” (daje kamizelkę z pustymi ładownicami).

## Dane
- Ładownice: `mag_single` 1×1, `mag_double` 2×1, `mag_triple` 3×1, `small` 1×1, `grenade` 1×1, `ifak` 2×2, `admin` 2×1 (`ItemCatalogBuilder.Pouch`).
- Plate carrier: `front` 6×4 i boczne `side_left` / `side_right` 2×3 (wyrównane do taśm modelu: `CarrierFrontY`, `CarrierSideY`). Plecaki assault i zipperfox: panel przedni i boczne.
- Loadout testowy używa adresów MOLLE (`front@0,0` …).

## Testy
`MolleSurfaceTests` (normalna i kierunek kolumn, promień → komórka, chybienie od tyłu, widoczność paneli od strony, obrócony model, plate carrier, `Fits`, obrót co 90°, układ ekranu przy modelu), `MolleTests` (skrzynia zdjętych rzeczy, adresy, granice, kolizje, przesuwanie, pozycje, linia 3 plecaka, presety, JSON, edytor, trafienia układu) oraz zaktualizowane `EquipmentTests`, `InventoryTests`, `PocketUiTests`.

## Otwarte kwestie
- Paleta, presety i punkty karabińczyków są nadal w IMGUI (placeholder); w trybie batch IMGUI nie widać — model 3D i kratownica są na zrzutach, wygląd UI do sprawdzenia ręcznie.
- Punkty karabińczyków / troków nie są jeszcze rysowane na modelu 3D (kafelki IMGUI).
- Napis stanowiska (TextMesh nad stołem) wpada w kadr przy siedzeniu, odbity i rozmyty; do przeniesienia albo ukrycia na czas siedzenia.
- Kratownica i sześciany ładownic to placeholdery (bez modeli ładownic).
- Pula ładownic na palecie jest na razie nieograniczona (decyzja Damiana 2026-12-12); ograniczenie wróci przy balansowaniu ekonomii.
- Karabińczyki i troki na tym samym stole: [karabinczyki.md](karabinczyki.md). Etap 4: lustro do oglądania siebie.
- Kamizelka chest rig nie ma jeszcze siatki MOLLE (stare sloty).
