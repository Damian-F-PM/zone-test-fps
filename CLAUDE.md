# zone-test-fps: wskazówki dla Claude

Moduł FPP gry o Strefie (jednoosobowa gra FPP, Unity 6.6, URP, Input System, Animation Rigging). Repo jest prototypem/greyboxem mechanik przed vertical slice'em. Język projektu: polski (kod w C# z angielskimi nazwami, komentarze, dokumentacja i commity po polsku).

## Gdzie co jest
- **Dokument gry (ustalenia projektowe):** Claude Doc „Strefa: game design document”: https://claude.ai/artifact/G7f29LJU8sjr4Anvv7mDwr (kopia: plik projektu `gdd/Strefa_GDD.md`). Starszy „Strefa: dokument gry” (B4wdCetmJAVkPvnR6ViQLR) jest archiwalny.
- **Priorytety i lista do zrobienia:** plik projektu `Zadania_na_pozniej.md` (`/mnt/project-files/` w sesjach projektu Claude), sekcja „Priorytety: moduł FPP”.
- **Notatki techniczne per system:** `docs/design/` (indeks: `docs/design/README.md`). Czytaj tylko notatkę systemu, nad którym pracujesz.
- **Modele i Blender:** `ArtSource/` (źródła `.blend`, skrypty generujące), wynik w `Assets/Strefa/Art`; zasady w `docs/design/assety.md`.
- **Sterowanie i pierwsze uruchomienie:** `README.md`.
- **Plany etapów (historyczne):** `docs/superpowers/plans/`.

## Architektura w skrócie
- Asemblacje: `Strefa.Runtime` (`Assets/Strefa/Runtime`), `Strefa.Editor` (`Assets/Strefa/Editor`), `Strefa.Tests.EditMode` (`Assets/Strefa/Tests/EditMode`), `Strefa.Tests.PlayMode` (`Assets/Strefa/Tests/PlayMode`: testy w scenie, np. ragdoll i przeszukanie w scenie Przeciwnicy; batch `-runTests -testPlatform PlayMode`).
- **Logika bez MonoBehaviour** (modele testowalne w EditMode), komponent Unity tylko spina model ze sceną. Przykład: `VitalsModel` + `PlayerVitals`.
- **Kompozycja przez komponenty z `[SerializeReference]` + `SubclassPicker`:** statusy gracza (`PlayerStatus`), komponenty przedmiotów (`ItemComponent` + `ItemState` per egzemplarz). Nowa mechanika = nowa podklasa komponentu, nie nowa hierarchia.
- **Kanały statystyk (`StatChannel`, `VitalChannels`):** statusy i modyfikatory czasowe dokładają wkłady (suma / iloczyn / max), systemy (broń, ruch, w przyszłości shader) czytają tylko kanały.
- **Parametry jako dane:** definicje przedmiotów, części broni, właściwości (`PropertyDefinition`) i tagi to assety. Nowy parametr = nowy asset.
- **Urządzenia z podzespołów (`Strefa.Devices`):** wspólne dla broni i detektorów (drzewo slotów, złącza, stan brudu/zużycia).
- **Scena i zasoby testowe są generowane skryptami edytora** (`Editor/Building`, `Editor/Inventory`, `Editor/WeaponParts`): `TestGym.unity` i `Assets/Strefa/Generated/**` nie edytuje się ręcznie; zmienia się generator i przebudowuje.

## Zasady pracy
- Każda mechanika na osobnej gałęzi od aktualnego `main` (`claude/fpp-<nazwa>`), osobny PR. Po zielonych testach (na komputerze Damiana) Claude scala PR zwykłym merge do `main` i zostawia `C:\claude\test_fps` na najnowszym `main`.
- Każda mechanika dostaje **pokój testowy z zadaniem** w scenie testowej (np. zamknięta piwnica: wytrych, łom, lina). Sprawdzian: jaką decyzję podejmuje gracz?
- Strzelanie zostaje w obecnej formie; czas idzie w mechaniki, które odróżniają grę od typowego FPS-a.
- Testy EditMode do każdej logiki modelu. Uruchamianie: Unity Test Runner (EditMode → Run All) albo Unity w trybie batch na komputerze Damiana (`C:\claude\test_fps`). W chmurze nie ma Unity: bez urządzenia PR musi wyraźnie mówić, że nie był kompilowany ani testowany.
- Po zmianie kodu: przebuduj scenę i zasoby (`TestGymBuilder.Build`, menu **Strefa → Zbuduj scenę testową**) i wrzuć to osobnym commitem „Scena TestGym i wygenerowane zasoby przebudowane po <sha>” razem z `Assets/Strefa/Generated/TestGym.fingerprint.txt`. Przebudowa działa tylko, gdy zmienił się odcisk wejść (kod w Runtime/Editor, modele w Art); bez zmian nic nie zapisuje, więc repo zostaje czyste. Wymuszenie: `TestGymBuilder.BuildForced` / menu „od nowa (wymuś)”.
- **Grafika UI to placeholder, oddzielona od mechaniki:** dane i logika ekranu (np. plansza pod H: kontur, prostokąty, trafienia, wybór) w modelu bez MonoBehaviour z testami, rysowanie w wymienialnym widoku za interfejsem (np. `IBoardView`). Wymiana grafiki nie rusza mechaniki.
- **Dokumentacja jest częścią PR-a:** zaktualizuj albo dodaj notatkę systemu w `docs/design/` (stan, kluczowe klasy, dane, otwarte kwestie) i sterowanie w `README.md`, jeśli doszły klawisze. Notatka ma być krótka: opis stanu, nie historia zmian.
- Po scaleniu PR lokalny projekt Damiana `C:\claude\test_fps` ma być na najnowszym `main`.
