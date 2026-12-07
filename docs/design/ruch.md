# Ruch postaci: notatka techniczna

Stan: pierwsza wersja (logika, testy EditMode, tor przeszkód). Bez animacji przeskoków i czołgania (ciało przesuwa się po torze, szkielet leży płasko), bez dźwięków; komunikaty tekstem.

## Zasada
- **Inercja**: prędkość pozioma goni docelową z osobnym rozpędzaniem (10 m/s²) i hamowaniem (14 m/s²); ostry skręt w biegu najpierw wytraca starą prędkość. Obciążenie (`LoadRatio` z `PlayerVitals`, 1 = 20 kg) dzieli oba przez `1 + 0,6 · obciążenie`. Kary są drobne: bieg traci najwyżej 15% powyżej połowy masy komfortowej, skok niższy. W powietrzu 15% sterowania.
- **Postawa**: stoi / kuca (C) / leży (Z). Leżenie: kapsuła 0,34 m i promień 0,17 m, czołganie 0,6 m/s, bez biegu i wychylania, ciche kroki. Wstanie tylko, gdy jest miejsce. Szkielet leży twarzą w dół (biodra 0,45 m za środkiem kapsuły), tułów unosi się na łokciach o 32°, kamera zostaje w oczach.
- **Spacja**: z leżenia na kucanie; przeszkoda przed sobą → przeskok albo wspięcie; z kucania wstanie; inaczej skok (0,45 m).
- **Przeszkody** (promienie przed sobą: wysokość, grubość, ziemia za nią):
  - do 0,35 m: krawężnik, zwykły skok;
  - do 1,15 m: cienka → przeskok (broń w rękach), gruba → wejście;
  - do 2,1 m: cienka (płot) → przejście górą, gruba (mur) → podciągnięcie; obie ręce, broń na pas, tętno +12, hałas;
  - wyżej albo ściana nad zasięgiem rąk: „za wysoko”.
  - Wysokie przeszkody nie z dużym plecakiem (`BackpackDefinition.Large`) ani powyżej 1,1 masy komfortowej.
  - **Przerzucenie plecaka**: B przodem do cienkiej przeszkody od 0,9 m (`ThrowMinHeight`) do 2,1 m (płot, barierka) przerzuca plecak na drugą stronę, także bez wcześniejszej spacji (`ObstacleMath.CanThrowPackOver`); leci z fizyką, podnosi się go zwykłym B. `TraversalController` działa przed `BackpackHandling` i trzyma je wstrzymane do następnej klatki, żeby to samo B nie podniosło rzuconego plecaka z powrotem.
  - Czas rośnie z obciążeniem (+60% przy pełnym).
- **Upadki**: każdy spadek z wysokości (poza liną, którą liczy `RopeInteraction`): od 1 m słychać lądowanie, od 2,5 m rana nogi jak przy linie (stłuczenie, ×2 skręcenie, ×3 złamanie); próg spada z obciążeniem (`2,5 / (1 + 0,3 · obciążenie)`).
- **Obrys postaci ze sprzętem** (`GearEnvelope`). **Zahaczanie sprzętem jest wyłączone** (`EnvelopeSettings.GearCatches` = false, decyzja z testów 2026-12-07: na teraz za dużo, wróci, jeśli mapy dadzą mu sens, np. przeciskanie między ciasno zaparkowanymi autami). Wyłączone: obrys to samo ciało w postawie (zostają podpowiedzi „za nisko: kucnij / połóż się”), bez „plecak nie przejdzie” i „sprzęt zahacza”. Opis poniżej dotyczy stanu z flagą włączoną: prostopadłościan sylwetki w obecnej postawie plus to, co wystaje (`WearableDefinition.Bulk`: plecy, przód, boki, ponad barki). Plecy i przód się sumują (kamizelka pod plecakiem), boki i góra to maksimum. W leżeniu wysokość = przód + 0,28 m ciała + plecy (min. 0,4 m na uniesioną głowę), głowa 0,55 m przed i nogi 1,45 m za kapsułą. Przed każdym krokiem obrys sprawdza się w nowym miejscu (`IMoveFilter` w `PlayerMotor`); bryły, w których już tkwi, nie blokują (rampa pod nogami). Z wyprzedzeniem 0,3 m pojawia się podpowiedź: plecak nie przejdzie / za nisko na stojąco (C) / za nisko (Z) / tylko leżąc i bez plecaka.
- **Plecak przed sobą** (`PackDrag`): leżąc albo po podpowiedzi o plecaku B zdejmuje plecak i kładzie go płasko przed głową; jedzie razem z postacią, jego obrys też musi się zmieścić. Ruch ×0,5, szorowanie słychać (4 m co 0,75 m), broń na pasie. B zakłada (gdy obrys z plecakiem się mieści), G zostawia.

## Kod
- `Runtime/Player/MotorSettings.cs`: `Stance`, `MotorSettings`, `MotorMath` (inercja, kary od obciążenia, skok, postawy).
- `Runtime/Player/PlayerMotor.cs`: postawa, kapsuła, skok, filtr ruchu.
- `Runtime/Player/BodyRigController.cs` (`ProneArmature`) i `Runtime/Body/FirstPersonBodySolver.cs` (uniesienie tułowia): poza w leżeniu.
- `Runtime/Player/Movement/GearEnvelope.cs`: `EnvelopeSettings`, `EnvelopeMath`, `GearEnvelope`.
- `Runtime/Player/Movement/PackDrag.cs`, `Runtime/Player/Movement/TraversalController.cs` (`ObstacleMath`, `TraversalSettings`).
- `Runtime/Inventory/GearBulk.cs`; wartości w `ItemCatalogBuilder` (plate carrier 0,06/0,12, chest rig 0/0,10, plecak mały 0,22, assault 0,24, Zipperfox 0,29, Bundeswehra 0,30 i 0,2 ponad barki, ALICE 0,36 i 0,35 ponad barki).
- Testy: `Tests/EditMode/MovementTests.cs`.

## Pokój testowy
Tor przeszkód (`TestGymLayout.ObstacleCourseOrigin`, niebieskie pole przy starcie po lewej): murek 0,6 m, barierka 1 m, skrzynia 1 m i mur 1,9 m, płot 2 m przez cały tor, ściana 2,4 m z przepustem 0,55 m i dziurą 0,8 m (obie tylko leżąc; z `GearCatches` przepust bez plecaka, a dziurą mały plecak przejdzie, ALICE nie), uskoki 2 m i 3,2 m. Zadanie: przejść z plecakiem do końca. Decyzja: zdjąć i pchać, przerzucić, zostawić czy obejść.

## Otwarte kwestie
- Brak animacji: przeskok to przesunięcie po torze, leżenie to obrót szkieletu; ręce przy czołganiu trzymają broń, przy pchaniu plecaka wiszą w pozie spoczynkowej (do zrobienia: dłonie na plecaku).
- Obrys to jedno pudełko: leżąc nie wejdzie się na rampę stromszą niż ok. 10° ani na schody.
- Długi karabin nie jest w obrysie (zahaczanie lufą w przepuście) – do decyzji.
- Wartości obrysu plecaków szacowane z modeli; do sprawdzenia w grze (nakładka debug, linia „Obrys”).
- Drabiny, ciche skradanie, teren (stok, błoto), drut kolczasty: propozycje, nie zrobione.
