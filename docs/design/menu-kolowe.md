# Menu kołowe: notatka techniczna

Stan: pierwsza wersja (placeholder wyglądu, IMGUI). Zastępuje tekstowe listy wyboru w kieszeniach, ładownicach, komorach plecaka i na stanowiskach zbrojowni.

## Zasada
- Pozycje w równych odstępach na okręgu, pierwsza na górze, dalej zgodnie z ruchem wskazówek. Ikona (kształt i kolor wg kategorii), nazwa tylko dla podświetlonej pozycji, w środku koła.
- Wybór kierunkiem ruchu myszy: wskaźnik zbiera ruch, ma martwą strefę (nic nie podświetlone) i ograniczoną długość, więc krótki ruch w nową stronę zmienia wybór. Kamera stoi (`LookController.MouseCaptured`), strzał i celowanie wyłączone (`PlayerInputReader.HandsBusy`).
- **LPM** albo **E** zatwierdza, **PPM** albo **Esc** zamyka. Puste pola (wolne miejsce w kieszeni) da się podświetlić, ale nie zatwierdzić.
- Jedno koło dla każdej liczby pozycji: promień rośnie z liczbą (skrzynka zbrojowni: 21 pozycji), bez stron.
- Kieszenie: spojrzenie na kieszeń/ładownicę/komorę plecaka + E otwiera menu (wszystkie 3 linie ekwipunku). Cyfry linii 1/2 działają jak dotąd: jeden przedmiot od razu, kilka – menu. Zatwierdzenie idzie tą samą drogą co dawniej cyfra (przeładowanie, akcja przedmiotu, do ręki).

## Kod (`Strefa.UI`)
- `RadialMenu` (bez MonoBehaviour, testy `RadialMenuTests`): `RadialEntry` (napis, ikona, aktywna), `Move`, `Highlighted`, `CanConfirm`, `Confirm`, `AngleOf`, `DirectionOf`, `IndexAt`.
- `RadialIcons`: kategoria z definicji przedmiotu (`For`), kolor, proceduralna tekstura (placeholder jak `GazeIcons`).
- `RadialMenuView`: rysowanie IMGUI. `RadialSession`: otwarte menu po stronie gracza (mysz, LPM/E, PPM/Esc, blokady).
- Użycie: `PocketInteraction.OpenRadial` (kieszenie i plecak), `ArmoryInteraction` (stanowiska).

## Dalej
- Ikony per przedmiot (z fallbackiem na kategorię), dźwięk i animacja otwarcia.
- Lustro przy szafie: ta sama `RadialSession` z pozycjami ubrań.
