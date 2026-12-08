# Pierścień wyboru (3D)

Stan: druga wersja (sterowanie F/E/Q/R, rozmiar wg pojemności). Wybór z kieszeni, ładownic, komór plecaka, punktów zewnętrznych, stanowisk zbrojowni i ubrań w lustrze. Linia 1 pod V ma osobne płaskie koło 2D (niżej). Sterowanie: `README.md`.

## Zasada
- Okrąg 3D przed kamerą, pochylony do gracza: na ekranie spłaszczona elipsa w górnej części, przód elipsy u dołu to pozycja wybrana (podświetlony wycinek, większa ikona, nazwa pod nią). Tytuł (kieszeń, stanowisko) nad elipsą.
- Obwód podzielony na wycinki: każdy przedmiot zajmuje łuk proporcjonalny do zajętych kratek kieszeni, wycinki na przemian w dwóch odcieniach szarości; wolne miejsce to prawie przezroczysty łuk za ostatnim przedmiotem. Rozmiaru nie pokazujemy liczbą.
- **Rozmiar pierścienia = pojemność kieszeni** (`RingSizing.WidthFor`): szerokość rośnie z pierwiastkiem liczby kratek (jak bok kieszeni), od 0,3 ekranu (kieszonka 1 kratka) do 0,72 (komora plecaka i większe; przycięte, żeby się mieściło). Gracz od razu widzi, ile się zmieści; organizer liczy sumę swoich przegródek. Zbrojownia i lustro mają stałą szerokość.
- **E** / **Q**: obrót do następnej / poprzedniej pozycji, skokowo z animacją. Kieszenie: 1 s na krok (`PocketInteraction.ringStepTime`), więc im więcej rzeczy, tym dłużej się szuka – bez dodatkowych statystyk. Wciśnięcia w trakcie obrotu czekają w kolejce (najwyżej 3; przeciwne kasuje krok) – naturalniejsze niż gubienie wciśnięć.
- **F** (albo LPM) zatwierdza (w trakcie obrotu: po jego końcu). **R** (albo PPM / Esc) cofa: w organizerze poziom wyżej, w lustrze do kategorii, inaczej zamyka. F otwiera pierścień (interakcja w całej grze), E obraca tylko w otwartym.
- Otwarty pierścień trzyma menu (`PlayerInputReader.SetMenu`, `ControlScheme`): F, R i K nie trafiają do świata (bez przeładowania, drzwi, kopniaka). Mysz dalej obraca kamerę (grzebanie w ekwipunku nie zatrzymuje rozglądania się; pierścień jest przypięty do kamery), a przy spojrzeniu w górę tryb kieszeni i pierścień kieszeni się zamykają.
- Stanowiska zbrojowni i lustro: krok 0,12 s i kółko myszy (`Wheel`), żeby debug nie męczył.
- **V: koło linii 1** (`FlatWheel`, rysowane w `PocketInteraction.DrawWheel`): wszystkie kieszenie ubrania jako jedna kieszeń (`CombinedPockets`), przedmioty równo wokół środka ekranu (0 = góra, zgodnie z ruchem wskazówek). Bez obrotu i opóźnienia: mysz przesuwa wirtualny kursor, kierunek wskazuje przedmiot (martwa strefa przy środku), nazwa wskazanego w środku. Wyjątek od zasady „mysz obraca kamerę”: na krótką chwilę otwartego koła kamera stoi (`PlayerInputReader.BlockLook`), bo wybór kierunkiem tego wymaga. F / LPM bierze, R / PPM / Esc / V zamyka. Z przedmiotem w ręce V nie otwiera koła, tylko chowa przedmiot: `PocketInteraction` pamięta kieszeń, z której go wzięto (`HeldFrom`), a `HandReturn.Target` wybiera ją albo, gdy się tam nie mieści lub jest poza zasięgiem, pierwszą kieszeń na ciele z miejscem (bez miejsca przedmiot zostaje w ręce, G upuszcza). Wzięcie z ubrania nie wymaga przeszukiwania, więc to szybki wybór, a linia 2 i plecak zostają na pierścieniu 3D. Linia 1 nie ma cyfr.
- Pozycje niewybieralne (np. założone ubranie w lustrze) da się obrócić na przód, ale nie zatwierdzić (dopisek przy nazwie).

## Kod (`Strefa.UI`)
- `RingMenu` (bez MonoBehaviour, testy `RingMenuTests`): `RadialEntry` (napis, ikona, aktywna, waga, egzemplarz przedmiotu), `Layout` (łuki), `StepAngle`, `Step` (z kolejką), `Tick` (animacja; zwraca zatwierdzenie z kolejki), `Confirm`, `Selected`, `FrontIndex`, `Select`.
- `RingSession`: otwarty pierścień po stronie gracza (blokady myszy, rąk i menu, klawisze, `StepTime`, `Wheel`, `Width`, `Height`, `ConfirmSelected`).
- `RingSizing` (szerokość z pojemności), `FlatWheel` (koło 2D: `Pick`, `Move`, `AngleOf`); `Strefa.Player.ControlScheme` (rozdział klawiszy świat / menu) i `MenuLocks`. Testy: `RingControlsTests`.
- `RingView`: wygląd. Osobna kamera nakładkowa w stosie kamery bazowej (URP), warstwa 31, więc pierścień nie wchodzi w ściany i jest na zrzutach z kamery. Siatka wycinków z kolorami wierzchołków, przedmioty: model z `ItemModels` albo ikona-billboard z `RadialIcons` na ciemnym kółku, napisy `TextMesh`. Perspektywa częściowo wyrównana (przód nie jest olbrzymi).
- `CombinedPockets` (`Strefa.Inventory`): kilka kieszeni jako jedna ładownica.
- Użycie: `PocketInteraction.OpenRadial`, `OpenOrganizer` i `OpenLineWheel` (koło), `ArmoryInteraction`, `MirrorView` (kamera lustra rysuje teraz wprost na ekran z odbiciem w rzucie, więc pierścień jest w jej stosie).

## Dalej
- Modele 3D mają na razie tylko przedmioty z `ItemModelComponent` (łom); reszta to ikony kategorii.
- Dźwięk obrotu i otwarcia.
