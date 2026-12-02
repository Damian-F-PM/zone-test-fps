# Stół MOLLE (układanie ładownic)

Stan: pierwsza wersja (etap 2). Siatki MOLLE na kamizelkach i plecakach, ładownice z rozmiarem w kratkach PALS, stół w zbrojowni z ekranem przeciągania, presety układów. Sterowanie: `README.md`.

## Jak to działa
- Wearable ma listę paneli `MolleGrids` (`MolleGridSpec`): id, kolumny × rzędy, strefa (kość), środek panelu w przestrzeni kości, kierunki `Right`/`Up` (kolumny widziane z zewnątrz, rzędy w dół), raster `Pitch` (domyślnie 0,04 × 0,05 m), dozwolone tagi.
- Ładownica (`PouchDefinition`) ma ślad w kratkach (`Footprint`) i grubość (`MountHeight`).
- Adres montażu w `MountState.Mounted.SlotId`: stary slot (`chest_left`) albo MOLLE `panel@kol,rząd` (lewy górny róg). `MountAddress` rozpoznaje rodzaj (`MountKind`: Slot, Molle; Carabiner i Strap zarezerwowane na etap 3).
- `Molle` (statyczne, bez MonoBehaviour): `CanPlace` z powodem („brak panelu”, „poza panelem”, „koliduje z: …”), `TryPlace`, `TryMove`, `Remove`, `Placements` (pozycja, normalna, linia ekwipunku) — z tego korzystają `Equipment`, `GearModel`, `WorldItem` i `WornSet.Pockets`.
- Ładownice na plecaku należą do linii 3 (dostępne dopiero po zdjęciu plecaka), na kamizelce do linii 2 (Alt).
- `MolleEditor`: model przeciągania (z palety, z siatki, upuszczenie → `MolleDrop` Placed/Moved/Removed/Rejected), `MolleBenchLayout`: układ ekranu i trafienia myszy (panele po lewej, paleta po prawej, przyciski, presety).
- `MollePreset` / `MollePresetLibrary`: układ = lista (adres, ładownica) dla danego wearable; zapis JSON w `persistentDataPath/molle_presets.json`; nazwy „Układ N”. Zastosowanie presetu używa ponownie ładownic tego samego typu (z zawartością).
- Scena: `MolleBench` (komponent gracza, IMGUI) + stanowisko `ArmoryStation.Kind.MolleTable` w zbrojowni. Menu stołu: „Ułóż na sobie: …” (noszona kamizelka/plecak) i „Ułóż: …” (sprzęt z szafy). Presety są w skrzyni ze sprzętem jako „Preset MOLLE: …” (daje kamizelkę z pustymi ładownicami).

## Dane
- Ładownice: `mag_single` 1×1, `mag_double` 2×1, `mag_triple` 3×1, `small` 1×1, `grenade` 1×1, `ifak` 2×2, `admin` 2×1 (`ItemCatalogBuilder.Pouch`).
- Plate carrier: `front` 6×4 i boczne `side_left` / `side_right` 2×3 (wyrównane do taśm modelu: `CarrierFrontY`, `CarrierSideY`). Plecaki assault i zipperfox: panel przedni i boczne.
- Loadout testowy używa adresów MOLLE (`front@0,0` …).

## Testy
`MolleTests` (adresy, granice, kolizje, przesuwanie, pozycje, linia 3 plecaka, presety, JSON, edytor, trafienia układu) oraz zaktualizowane `EquipmentTests`, `InventoryTests`, `PocketUiTests`.

## Otwarte kwestie
- Ekran stołu jest w IMGUI (placeholder); w trybie batch go nie widać, więc sprawdzony był tylko przez model i wynik w świecie.
- Zdjęcie ładownicy z noszonej kamizelki na stole oddaje ją bez zawartości do puli stołu (zawartość nie przechodzi do plecaka).
- Karabińczyki i troki na tym samym stole: [karabinczyki.md](karabinczyki.md). Etap 4: lustro do oglądania siebie.
- Kamizelka chest rig nie ma jeszcze siatki MOLLE (stare sloty).
