# Arsenał: bronie z rzutów

Stan: 34 bronie (wszystkie z `C:\claude\rzuty\arsenal` poza trzema AR-15) z modelami z Kreatora assetów FreeCAD, każda jako jedna konfiguracja broni z podzespołów. Różnią się wyglądem, długością, rozkładem masy, kalibrem i pojemnością magazynka. Ergonomia, odrzut, szybkostrzelność, zacięcia i chwyt (pistolety trzymane jak karabin) są na razie wspólne.

## Skąd modele
- FreeCAD: `C:\claude\freecad_toolbox\testy\bron_arsenal.py` (przecięcie rzutów z ustawieniami klas części, `klasy_dobrane.json`: tryb narożników) → `wynik\bron_<folder>.FCStd`, potem `eksport_arsenal_wszystko.py` → `wynik\arsenal\<folder>\*.obj` + `bbox.json`.
- Do gry: `python ArtSource/Tools/arsenal_parts.py <wynik\arsenal>` → `Assets/Strefa/Art/Weapons/Arsenal/<broń>/<broń>_<część>.obj` i `arsenal.json` obok. Skrypt ustawia oś lufy (środek przekroju ostatniego centymetra) w x = 0, y = `BoreY`, liczy kaliber i pojemność z nazwy magazynka (tabela kalibrów; poprawki ręczne: Mosin 5, dubeltówki 2), masę części z objętości siatek (masa pustej broni z tabeli) i punkty: kolba, wylot, oko (nad celownikiem / na osi lunety, 13 cm przed stopką, pistolety 40 cm za celownikiem), prawa dłoń (nad tyłem chwytu; bez chwytu 25 cm przed stopką albo nad magazynkiem w chwycie), lewa (łoże tuż za tylną krawędzią, pompki w połowie, chwyt przedni; inaczej 30 cm przed prawą), magazynek (środek górnej ściany). Wyjątki (MP5K, obrzyn) w tabeli `BRONIE`.
- Podgląd wszystkich broni z punktami: `ArtSource/Weapons/arsenal_podglad.png`.
- Chwyty: `python ArtSource/Tools/arsenal_grips.py --podglad ArtSource/Weapons/arsenal_chwyty.png` (numpy, matplotlib; po `arsenal_parts.py`, który przepisuje `arsenal.json` bez chwytów) liczy walce chwytów z przekrojów siatek i dopisuje je do `arsenal.json` (`grips`): chwyt pistoletowy z przekrojów poziomych (oś przez środki przekrojów, pochylenie, promień = średnia półszerokości i półgłębokości), szyjka kolby (Mosin, M14, strzelby, PPSz, Marlin: oś 45°), łoże od spodu (przekrój w miejscu dłoni), pompka (tylna część czółenka), chwyt przedni (AUG, MP5K), pistolet oburącz i punkt barku broni bez kolby. Gdy przekroje łapią kolbę (P90, VSS, M3), chwyt domyślny przy dawnym punkcie. Podgląd: `ArtSource/Weapons/arsenal_chwyty.png`.
- Import OBJ: `CharacterModelImport` dla `Art/Weapons` bez `bakeAxisConversion` (inaczej obrót o 180°).

## W grze
- `WeaponArsenalCatalog` (Editor) czyta `arsenal.json` i dokłada do `WeaponPartCatalogBuilder`: szkielet broni (korzeń z punktami) i części w slotach ze złączem `Connector.<broń>.<slot>` (części pasują tylko do swojej broni). Wszystkie części leżą w układzie broni bez przesunięć.
- `DevicePreset` ma kaliber (`Caliber`, tag np. `Ammo.545x39`), pojemność (`MagazineCapacity`) i siatkę magazynka. `ModularWeapon` przepisuje je do `WeaponRig` i podmienia siatkę magazynka; `ReloadController` przy zmianie broni dopasowuje amunicję: zgodny magazynek zostaje, niezgodny wraca do kieszeni, a gdy pod ręką nie ma miejsca – gdziekolwiek przy sobie, także do plecaka (`IMagazineSupply.StoreAnywhere`); bez miejsca spada przed stopy (nie w dłoniach nowej broni), a linia stanu mówi, gdzie trafił, broń dostaje pełny magazynek bez przedmiotu.
- Łoże każdej broni arsenału (20 broni z łożem) ma odcinek na szyny jak AR-15: na całej długości łoża (bez 5 mm na krańcach, najmniej 3 cm), powierzchnia z przekroju modelu łoża, trzy szyny na zaciskach i dowolne mocowanie (`WeaponArsenalCatalog.HandguardRails`). Bronie bez osobnego łoża (pistolety, P90, MP7, Mosin, M14, MP-43, PPSz, PKM) szyn nie mają.
- Zgodność magazynka: pojemność i kaliber (`AmmoCaliber.Matches`: tag amunicji pod tagiem kalibru). STANAG 30 nie wejdzie do AK-74.
- Magazynki-przedmioty: `ItemCatalogBuilder` tworzy po jednym na kaliber i pojemność (`mag_545x39_30`, `mag_12ga_8`...) plus STANAG 20 dla M16A1; amunicja `<kaliber>.Std`. Wszystkie leżą w skrzynce z przedmiotami w zbrojowni. Bronie wybiera stojak z bronią albo F4.

## Otwarte
- Statystyki i odczucie: ergonomia, odrzut, szybkostrzelność, rodzaj ognia, zacięcia (części bez stanu brudu i zużycia).
- Chwyty P90, VSS i M3 domyślne (chwyt w otworze kolby); obrzyn MP-43 bez łoża pod lufą.
- Rury strzelb, bęben MTs-255, taśmy RPD/M60/PKM i dubeltówki przeładowują się jak magazynek.
- Wymiana części między bliskimi broniami (AK-74 / AKM / Vepr, MP5 / MP5K) wymaga wspólnych złączy i układów.
