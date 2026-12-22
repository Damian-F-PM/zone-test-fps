# Lina: notatka techniczna

Stan: niedokończone. Jest pierwsza wersja (logika, interakcja, pokój testowy). Bez animacji dłoni i bez dźwięków; komunikaty tekstem, lina jako `LineRenderer`.

## Zasada
- **Lina w dłoni**: wyjęta z plecaka (na ziemi albo w rękach) zostaje w dłoni, broń wisi na pasie; B zakłada plecak z liną w dłoni. Do kieszeni na ciele lina 2×2 się nie mieści (X odpowiada komunikatem).
- **Kotwiczenie** tylko w punktach postawionych przez projektanta (kaloryfer, rura, belka, hak). Lina w dłoni, F przytrzymane (~3 s). Punkt wybiera się wzrokiem z tolerancją: wskazany, gdy kierunek do niego odchodzi od wzroku najwyżej o 15° (`AnchorGazeAngle`) i jest w zasięgu ręki; wskazany albo wiązany zostaje do 30° (`AnchorGazeRelease`), więc drobny ruch myszy nie przerywa wiązania. Z liną w dłoni punkt działa też przy patrzeniu w dół. Punkt ma ocenę widoczną dla gracza (pewny / niepewny / słaby), a to, czy puści, losuje się przy kotwiczeniu.
- **Lina w rękach po zawiązaniu**: postać od razu trzyma linę (broń dalej na pasie, lina widoczna od punktu do dłoni). Przy krawędzi (do 1,6 m w poziomie, `HoldEdgeDistance`) F = zjazd; dalej podpowiedź „podejdź do krawędzi”. G puszcza linę (zostaje zawiązana).
- **Szarpnięcie** (krótkie F na punkcie z liną): ujawnia, czy punkt trzyma; trochę hałasu. Niesprawdzony zły punkt puszcza po chwili pod obciążeniem: lina spada na dół, gracz spada.
- **Zjazd** (F przy krawędzi): W hamuje, S puszcza, spacja odbicie od ściany (krótko szybciej i z mniejszym tarciem), broń wyłączona. Za szybko grzeje dłonie (bez rękawic parzy), powyżej prędkości ześlizgu chwyt puszcza. Za wolno męczą się ręce; bez sił nie da się hamować. Obciążenie (`LoadRatio` z `PlayerVitals`) przyspiesza zjazd i szybciej męczy.
- **Wspinanie** (F pod liną, albo LPM/PPM w trakcie zjazdu): na przemian LPM i PPM w rytmie. Minigra ma 10× więcej czasu niż pierwsza wersja: okno rytmu 0,3–10 s (`WindowMax` 1 → 10), utrata sił przy wiszeniu i podciąganiu 10× mniejsza (`HoldDrain` 0,06 → 0,006, `PullGripCost` 0,035 → 0,0035, `MissGripCost` 0,05 → 0,005, `PushGripCost` 0,03 → 0,003). Właściwa ręka w oknie rytmu podciąga, zła ręka albo za szybko zsuwa i zabiera siły; wiszenie męczy, bez sił gracz zjeżdża. Na górze F = wyjście na krawędź.
- **Za krótka lina**: koniec wisi nad ziemią, spacja puszcza; upadek z wysokości powyżej 2,5 m to twarde lądowanie i rana nogi (stłuczenie, od 5 m skręcenie, od 7,5 m złamanie). Tarcie gołymi dłońmi zostawia ranę „Oparzone dłonie”; rany rąk szybciej zabierają siły (`RopeModel.GripCostScale`).
- **Zwijanie** (F przytrzymane na punkcie z liną, tylko z góry): lina wraca do pierwszej kieszeni, która ją pomieści, albo ląduje u stóp. Z dołu linę można tylko zostawić.

## Kod (`Strefa.World`)
- `AnchorSpec` / `AnchorModel` (bez MonoBehaviour): ocena, szansa zerwania, czas kotwiczenia, hałas szarpnięcia; `Tug()`, `WillFail`, `Tested`, `Failed`.
- `RopeSettings` / `RopeModel` (bez MonoBehaviour, testy `RopeTests`): pozycja dłoni poniżej krawędzi, prędkość, gorąco dłoni, siły rąk, czas oparzenia; `StepDescent`, `PushOff`, `StepClimb`, `Pull(left)`, `StartClimb`, `StartDescent`. Kroki zwracają `RopeStep` (upadek?, komunikat).
- `RopeAnchor` (na obiekcie punktu): `Edge` (punkt krawędzi, oś Z na zewnątrz), zawiązana lina (`ItemInstance`), długość zwisu = długość liny minus odległość punktu od krawędzi.
- `RopeGearComponent` (komponent przedmiotu): lina (długość) albo rękawice. Rękawice liczą się na ciele (kieszenie ubrania, kamizelki, dłoń), nie w plecaku.
- `RopeInteraction` (na graczu): kotwiczenie, szarpnięcie, zwijanie, zjazd i wspinanie; steruje pozycją przez `PlayerMotor.ExternalControl` + `Teleport`, wyłącza broń przez `PlayerInputReader.HandsBusy`, zajmuje kieszenie przez `PocketInteraction.ExternalBusy`, dokłada tętno do `PlayerVitals`, hałas do `NoiseBus`.
- `PocketInteraction.TakeHeld()` zabiera przedmiot z dłoni bez upuszczania. `TestTeleportPad` (Debugging): pola przeniesienia w scenie testowej zamiast schodów.

## Dane
- Przedmioty: `rope_15` (Lina statyczna 15 m, 2×2, 1 kg), `rope_30` (30 m, 2×3, 2 kg), oba w plecaku zestawu startowego; `gloves_work` (Rękawice robocze, 1×1) w kieszeni spodni.
- Pokój testowy `RopeRoom` (x ≈ 36–53, z ≈ 15–27; `TestGymLayout.RopeRoomOrigin`): bloki 4 m (pewny kaloryfer), 8 m (niepewna rura) i 15 m (spróchniała belka przy krawędzi albo pewny hak 5,5 m od krawędzi: lina 15 m kończy się ok. 5,5 m nad ziemią, 30 m sięga). Niebieskie pola: na górę i na dół.

## Dalej
- Animacje dłoni i ciała na linie, dźwięki, lepsze wejście i zejście z krawędzi zamiast przeniesienia.
- Lina zostaje w świecie między wyprawami, przeciwnik może ją przeciąć.
- Wspinaczka bez liny (osobna mechanika).
