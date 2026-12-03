# Stół do broni i rodzina AR-15

Stan: pierwsza wersja. Broń z modułów AR-15 (modele z Blendera), stół w warsztacie obok zbrojowni: siadasz, broń leży na blacie, klikasz punkt montażu i zakładasz część ze skrzyni. Sterowanie: `README.md`.

## Rodzina AR-15 (`WeaponPartCatalogBuilder.Ar15`)
- Korzeń: komora dolna (`ar15_lower`): gniazdo magazynka, chwyt, kolba, sprężyna (wewnętrzna). Na niej komora górna: z rączką A1 (CAR-15), z rączką A2 (M16A2) albo płaska z szyną (M4A1). W komorze górnej lufa i zamek (wewnętrzny), w płaskiej szyna na celownik.
- Na lufie łoże i urządzenie wylotowe. Złącze łoża: krótkie (`Connector.AR15.Handguard.Carbine`, lufy 11,5" i 14,5") albo długie (`...Rifle`, lufa 20"). To jedyna „twarda” niezgodność rodziny: widać ją na stole słowami („inne mocowanie: część krótkie, tu długie”).
- Części: 3 komory górne, 3 lufy, 4 łoża (okrągłe, trójkątne, długie, RIS z szyną dolną na chwyt przedni), 3 kolby (A2, CAR-15, M4), 2 chwyty, 3 celowniki na szynę (rączka, kolimator, przeziernik składany), tłumik płomieni A2 i długi CAR-15. Pasują też wspólne: hamulec, tłumik, chwyt przedni (hamulec 7,62 nie: inny gwint).
- Konfiguracje: CAR-15, M16A2, M4A1 (w scenie gracz zaczyna z M4A1; stojak w zbrojowni i F4 przełączają też karabinek z klocków).
- Parametry jak w reszcie broni (masa, ergonomia, odrzut, niezawodność). Na stole widać tylko masę i długość broni, a przy części zmianę masy i długości oraz jedno zdanie opisu (`PartDefinition.Description`). Bez ukrytych tabel.

## Stół (`Strefa.Devices.PartBench`, `Strefa.Debugging.WeaponBench`)
- `PartBench` (bez MonoBehaviour, testy `WeaponBenchTests`): punkty montażu = sloty w drzewie bez mechanizmu wewnętrznego (`PartSlotSpec.Internal`: zamek, iglica, sprężyna). `Options` = części ze skrzyni, które pasują, a potem te tego samego rodzaju z niepasującym złączem z powodem. `Install` podmienia część i przenosi na nową wszystko, co na starej siedziało i na nowej ma wolny pasujący slot o tym samym id (lufa zabiera tłumik płomieni, komora górna lufę i zamek); reszta i stara część wracają do skrzyni, każda osobno. `Remove` zdejmuje z poddrzewem do skrzyni. `MissingLabels` dla brakujących wymaganych.
- `WeaponBenchStation` (blat): skrzynia części (`Spares` → egzemplarze przy pierwszym użyciu, zostają między podejściami), `Seat` (gdzie siada gracz), `Top` (środek blatu).
- `WeaponBench` (gracz): spojrzenie + F siada (kucnięcie, kamera w trybie oglądania jak przy plecaku, broń z rąk znika i leży na blacie jako kopia wyglądu tego samego drzewa części). Kółka: zajęty punkt na swojej części od strony kamery, pusty w miejscu slotu; czerwone = brak wymaganej części, żółte = wybrany. LPM na kółku albo na części wybiera punkt; panel po prawej (IMGUI, jak stół MOLLE) z listą punktów, opisem założonej części, „Zdejmij do skrzyni” i częściami ze skrzyni. A / D albo PPM obraca broń. Esc / F wstaje: broń przebudowana w rękach, zmieniona = konfiguracja „własna”.
- Broń bez wymaganej części (lufa, chwyt, komora górna) nie strzela (`WeaponShooter`, `ModularWeapon.IsComplete`).
- `DeviceVisuals`: wspólny wygląd części dla broni w rękach i na stole: model z `ItemModelComponent`, bez modelu klocki.

## Modele
`ArtSource/Tools/make_weapons.py` (Blender): 25 modułów, ok. 3900 trójkątów, FBX w `Assets/Strefa/Art/Gear/Weapons`, podgląd `ArtSource/Gear/Weapons_AR15_Preview*.png`. Pivot modułu = punkt montażu w slocie rodzica, wymiary wspólne z C#. Sloty materiałów: metal, czerń, stal. Magazynek w broni to model STANAG 30 (`WeaponBuilder`); STANAG 20 jest gotowy, ale gra nie ma jeszcze magazynka jako części.

## Scena
Warsztat broni: `WeaponBenchBuilder.Origin` = (9,5; 0; −4,5), między zbrojownią a korytarzami. Zadanie na tablicy: krótka broń do korytarzy 0,8–3 m obok (długa lufa i kolba zahaczają o ściany), długa na strzelnicę.

## Otwarte kwestie
- Panel stołu w IMGUI: w trybie batch go nie widać, sprawdzony przez model i testy; wygląd do oceny w grze.
- Mechanizm wewnętrzny (zamek, iglica, sprężyna) nie ma punktów na stole; czyszczenie i wymiana przy serwisie (`bron-modulowa.md`).
- Magazynek jako część (20 / 30) i wybór magazynka na stole.
- Lewa dłoń na długim łożu M16A2 sięga dalej niż w karabinku: do sprawdzenia, czy ręka dociąga w postawie gotowości.
- Kolba teleskopowa ma jedną pozycję (środkową).
