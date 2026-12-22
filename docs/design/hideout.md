# Hideout: stacje i czyszczenie broni

Stan: pierwsza wersja, testy w Unity zielone, wyczucie ruchów niesprawdzone w grze. Hideout to na razie ekran (placeholder), jak obóz; wersja diegetyczna podmieni widok. Stacje służą do testowania minigier. Pierwsza stacja: czyszczenie broni z rozbieraniem do poziomu field strip. Forma fabularna bazy jest otwarta.

## Jak działa
- Stół w TestGym obok rusznikarza (x ≈ 14, z ≈ −4,5): F otwiera listę stacji. Niedostępny wiersz podaje powód (brak broni, brak instrukcji dla tej broni, broń niekompletna).
- **Mata:** części leżą jako podpisane prostokąty. Rękami zdejmuje się część ruchem myszy, narzędziem szoruje się część odsłoniętą.
- Ruchy (`StripMotion`): wypchnij (przytrzymaj), zsuń, obróć, sprężyna (za szybko: wyskakuje i zaczyna się ruch od nowa).
- Zła kolejność jest odrzucana z podpowiedzią „Najpierw: …”. Łoże z rurką gazową i bufor ze sprężyną można pominąć.
- **Brud schodzi z prawdziwych podzespołów** (`PartConditionState.Dirt`), proporcjonalnie do pociągnięć wszystkich czynności na danym podzespole. Olej to ostatnia czynność, więc bez niego zostaje trochę brudu. Zużycie się nie zmienia.
- Nie trzeba czyścić wszystkiego. Odejście składa resztę samo, błąd nigdy nie psuje broni.
- Szybkie czyszczenie bez minigry wymaga umiejętności (na razie przełącznik testowy na ekranie).

**Zadanie pokoju:** ubrudź broń i daj sobie dwie minuty. Które części wyczyścić najpierw?

## Dane
`FieldStripProcedure` (asset z `FieldStripCatalogBuilder`, `Generated/FieldStrip`): części na macie, kroki z zależnościami, czynności z narzędziem i ścieżką podzespołu. Nowa broń = nowe dane, bez kodu; `Validate()` wyłapuje błędne odwołania. Rodzinę poznaje się po komorze spustowej.

Teraz: rodzina AR-15 (M4A1, M16A1, M16A2), kolejność wg TM 9-1005-319-10 (M16A2 / M4A1). Dla M16A1 przyjęta ta sama, do potwierdzenia.

## Kod
- `Strefa.Weapons` (`Runtime/Weapons/Cleaning`): `FieldStripState` (kolejność, położenia), `StripGesture` (ruch ręki), `CleaningSession` (całość, wejście z myszy w układzie maty).
- `Strefa.World` (`Runtime/World/Hideout`): `HideoutScreen` (wiersze), `IHideoutView` i `HideoutGuiView` (IMGUI), `HideoutSpot`, `HideoutInteraction` (gracz).
- Scena: `HideoutBuilder`. Testy: `CleaningTests`, `HideoutTests`.

## Otwarte kwestie
- Wyczucie ruchów (długości, liczba pociągnięć, prędkość sprężyny) do strojenia w grze.
- Komora spustowa nie zbiera brudu w danych broni, więc nie ma jej czyszczenia, choć instrukcja je podaje.
- Czyszczenie nie zużywa czasu gry ani środków (olej, przecieraki).
- Brak modeli części wewnętrznych (zamek, suwadło, sprężyna): potrzebne dopiero do wersji 3D.
- Podpięcie do bazy w scenie Wyprawa po scaleniu ekranu obozu.
- Następna broń: AKM.
