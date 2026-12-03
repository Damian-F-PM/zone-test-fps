# Stół do broni i rodzina AR-15

Stan: druga wersja. Broń z podzespołów AR-15 (modele z Blendera), stół w warsztacie obok zbrojowni: siadasz, broń leży na blacie, klikasz punkt montażu i zakładasz część ze skrzyni. Sterowanie: `README.md`.

## Rodzina AR-15 (`WeaponPartCatalogBuilder.Ar15`)
Broń rozłożona na prawdziwe podzespoły (jak w grach z rozbudowanym rusznikarzem): każdy jest osobną częścią na stole, osobnym modelem i osobnym plikiem.
- Korzeń: komora dolna (`ar15_lower`). Na niej: komora górna (wymagana), chwyt pistoletowy (wymagany), rura bufora (wymagana), sprężyna (wewnętrzna).
- Komora górna: z rączką A1 (CAR-15), z rączką A2 (M16A2) albo płaska z szyną (M4A1). W niej: lufa (wymagana), rączka przeładowania (wymagana: zwykła albo powiększona), zamek (wewnętrzny), w płaskiej szyna na celownik.
- Lufa 11,5", 14,5" albo 20". Na niej: blok gazowy z muszką (wymagany), łoże, urządzenie wylotowe. Złącze łoża: krótkie (`Connector.AR15.Handguard.Carbine`) albo długie (`...Rifle`).
- Rura bufora: karabinka (krótka) albo karabinu (długa), na niej kolba. Kolba A2 siedzi tylko na długiej rurze, CAR-15 i M4 tylko na krótkiej (`Connector.AR15.Stock.*`).
- Niezgodności „krótkie / długie” widać na stole słowami („inne mocowanie: część długie (karabin), tu krótkie (karabinek)”). Wymiana lufy przenosi blok gazowy i tłumik płomieni, wymiana rury bufora przenosi kolbę, jeśli pasuje.
- Części: komora dolna, 3 komory górne, 2 rączki przeładowania, 3 lufy, blok gazowy, 4 łoża (okrągłe, trójkątne, długie, RIS z szyną dolną na chwyt przedni), 2 rury bufora, 3 kolby, 2 chwyty, 3 celowniki na szynę, tłumik płomieni A2 i długi CAR-15. Pasują też wspólne: hamulec, tłumik, chwyt przedni (hamulec 7,62 nie: inny gwint).
- Konfiguracje: CAR-15, M16A2, M4A1 (w scenie gracz zaczyna z M4A1; stojak w zbrojowni i F4 przełączają też karabinek z klocków).
- Parametry jak w reszcie broni (masa, ergonomia, odrzut, niezawodność). Na stole widać tylko masę i długość broni, a przy części zmianę masy i długości oraz jedno zdanie opisu (`PartDefinition.Description`). Bez ukrytych tabel.

## Stół (`Strefa.Devices.PartBench`, `Strefa.Debugging.WeaponBench`)
- `PartBench` (bez MonoBehaviour, testy `WeaponBenchTests`): punkty montażu = sloty w drzewie bez mechanizmu wewnętrznego (`PartSlotSpec.Internal`: zamek, iglica, sprężyna). `Options` = części ze skrzyni, które pasują, a potem te tego samego rodzaju z niepasującym złączem z powodem. `Install` podmienia część i przenosi na nową wszystko, co na starej siedziało i na nowej ma wolny pasujący slot o tym samym id (lufa zabiera blok gazowy i tłumik płomieni, komora górna lufę, rączkę i zamek); reszta i stara część wracają do skrzyni, każda osobno. `Remove` zdejmuje z poddrzewem do skrzyni. `MissingLabels` dla brakujących wymaganych.
- `WeaponBenchStation` (blat): skrzynia części (`Spares` → egzemplarze przy pierwszym użyciu, zostają między podejściami), `Seat` (gdzie siada gracz), `Top` (środek blatu).
- `WeaponBench` (gracz): spojrzenie + F siada (kucnięcie, kamera w trybie oglądania jak przy plecaku, broń z rąk znika i leży na blacie jako kopia wyglądu tego samego drzewa części). Kółka: zajęty punkt na swojej części od strony kamery, pusty w miejscu slotu; czerwone = brak wymaganej części, żółte = wybrany. LPM na kółku albo na części wybiera punkt; panel po prawej (IMGUI, jak stół MOLLE) z listą punktów, opisem założonej części, „Zdejmij do skrzyni” i częściami ze skrzyni. A / D albo PPM obraca broń. Esc / F wstaje: broń przebudowana w rękach, zmieniona = konfiguracja „własna”.
- Broń bez wymaganej części (komora górna, lufa, blok gazowy, rączka przeładowania, rura bufora, chwyt) nie strzela (`WeaponShooter`, `ModularWeapon.IsComplete`).
- `DeviceVisuals`: wspólny wygląd części dla broni w rękach i na stole: model z `ItemModelComponent`, bez modelu klocki.

## Modele
`ArtSource/Tools/make_weapons.py` (Blender): 31 komponentów, ok. 7200 trójkątów, PSX low-poly w prawdziwych proporcjach. Każdy komponent osobno: FBX w `Assets/Strefa/Art/Gear/Weapons`, własny `.blend` i podgląd w `ArtSource/Gear/AR15/`. Złożone konfiguracje: `ArtSource/Gear/Weapons_AR15.blend`, podgląd `Weapons_AR15_Preview*.png`, arkusz wszystkich części `Weapons_AR15_Parts.png` (`sheet_ar15.py`, zwykły Python z PIL). Pivot komponentu = punkt montażu w slocie rodzica, wymiary wspólne z C#. Sloty materiałów: metal, czerń, stal; `AR15_Slots.txt` mówi, których używa model (Unity pomija nieużyte). Magazynek w broni to model STANAG 30 (`WeaponBuilder`); STANAG 20 jest gotowy, ale gra nie ma jeszcze magazynka jako części.

## Scena
Warsztat broni: `WeaponBenchBuilder.Origin` = (9,5; 0; −4,5), między zbrojownią a korytarzami. Zadanie na tablicy: krótka broń do korytarzy 0,8–3 m obok (długa lufa i kolba zahaczają o ściany), długa na strzelnicę.

## Otwarte kwestie
- Panel stołu w IMGUI: w trybie batch go nie widać, sprawdzony przez model i testy; wygląd do oceny w grze.
- Mechanizm wewnętrzny (zamek, iglica, sprężyna) nie ma punktów na stole; czyszczenie i wymiana przy serwisie (`bron-modulowa.md`).
- Magazynek jako część (20 / 30) i wybór magazynka na stole.
- Lewa dłoń na długim łożu M16A2 sięga dalej niż w karabinku: do sprawdzenia, czy ręka dociąga w postawie gotowości.
- Kolba teleskopowa ma jedną pozycję (środkową).
