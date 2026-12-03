# Pierścień wyboru (3D)

Stan: pierwsza wersja (etap A). Zastąpił płaskie menu kołowe: wybór z kieszeni, ładownic, komór plecaka, punktów zewnętrznych, całej linii 1 (V), stanowisk zbrojowni i ubrań w lustrze. Sterowanie: `README.md`.

## Zasada
- Okrąg 3D przed kamerą, pochylony do gracza: na ekranie spłaszczona elipsa w górnej części (szeroka na ok. 60% ekranu), przód elipsy u dołu to pozycja wybrana (podświetlony wycinek, większa ikona, nazwa pod nią). Tytuł (kieszeń, stanowisko) nad elipsą.
- Obwód podzielony na wycinki: każdy przedmiot zajmuje łuk proporcjonalny do zajętych kratek kieszeni, wycinki na przemian w dwóch odcieniach szarości; wolne miejsce to prawie przezroczysty łuk za ostatnim przedmiotem. Rozmiaru nie pokazujemy liczbą.
- **E** / **Q**: obrót do następnej / poprzedniej pozycji, skokowo z animacją. Kieszenie: 1 s na krok (`PocketInteraction.ringStepTime`), więc im więcej rzeczy, tym dłużej się szuka – bez dodatkowych statystyk. Wciśnięcia w trakcie obrotu czekają w kolejce (najwyżej 3; przeciwne kasuje krok) – naturalniejsze niż gubienie wciśnięć.
- **LPM** zatwierdza (w trakcie obrotu: po jego końcu), **PPM** / **Esc** zamyka. E otwiera pierścień, a w otwartym obraca; zatwierdzenie tylko LPM. Q nie miało innej akcji (brak wychylania), więc nie ma kolizji.
- Stanowiska zbrojowni i lustro: krok 0,12 s i kółko myszy (`Wheel`), żeby debug nie męczył.
- **V**: cała linia 1 (wszystkie kieszenie ubrania) jako jedna połączona ładownica, bez patrzenia w dół (`CombinedPockets`: przedmioty kieszeń po kieszeni, wolne miejsce zsumowane). Cyfry linii 1 dalej dają szybki dostęp do pojedynczych kieszeni.
- Pozycje niewybieralne (np. założone ubranie w lustrze) da się obrócić na przód, ale nie zatwierdzić (dopisek przy nazwie).

## Kod (`Strefa.UI`)
- `RingMenu` (bez MonoBehaviour, testy `RingMenuTests`): `RadialEntry` (napis, ikona, aktywna, waga, egzemplarz przedmiotu), `Layout` (łuki), `StepAngle`, `Step` (z kolejką), `Tick` (animacja; zwraca zatwierdzenie z kolejki), `Confirm`, `Selected`, `FrontIndex`, `Select`.
- `RingSession`: otwarty pierścień po stronie gracza (blokady myszy i rąk, klawisze, `StepTime`, `Wheel`, `Width`, `Height`, `ConfirmSelected`).
- `RingView`: wygląd. Osobna kamera nakładkowa w stosie kamery bazowej (URP), warstwa 31, więc pierścień nie wchodzi w ściany i jest na zrzutach z kamery. Siatka wycinków z kolorami wierzchołków, przedmioty: model z `ItemModels` albo ikona-billboard z `RadialIcons` na ciemnym kółku, napisy `TextMesh`. Perspektywa częściowo wyrównana (przód nie jest olbrzymi).
- `CombinedPockets` (`Strefa.Inventory`): kilka kieszeni jako jedna ładownica.
- Użycie: `PocketInteraction.OpenRadial` i `OpenLineRing`, `ArmoryInteraction`, `MirrorView` (kamera lustra rysuje teraz wprost na ekran z odbiciem w rzucie, więc pierścień jest w jej stosie).

## Dalej
- Modele 3D mają na razie tylko przedmioty z `ItemModelComponent` (łom); reszta to ikony kategorii.
- Dźwięk obrotu i otwarcia.
