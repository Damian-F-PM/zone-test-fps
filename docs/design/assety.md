# Assety graficzne

## Stan (main, 2026-12-02)
Prawie wszystko w grze to greybox. Poza klockami są tylko dwa źródła modeli:

| Model | Plik w Unity | Źródło | Jak powstał |
| --- | --- | --- | --- |
| Ciało gracza | `Assets/Strefa/Art/Characters/BaseBody/BaseBody.fbx` | `ArtSource/Characters/LowPolyBaseBody.blend` (z `ps1Model.zip` Damiana) | `ArtSource/Tools/fit_basebody.py` dopasowuje siatkę do szkieletu manekina; wynik `BaseBody_Fitted.blend` |
| 4 plecaki (Alice Large, Bundeswehr, Assault Pack, Zipperfox 40) | `Assets/Strefa/Art/Gear/Backpacks/Backpack_*.fbx` | `ArtSource/Gear/Backpacks.blend` | skrypt `ArtSource/Tools/make_backpacks.py`, podgląd `preview_gear.py` |

Reszta jest składana w kodzie edytora z sześcianów i walców: broń i jej części, przedmioty na ziemi, ubrania (z kształtu ciała), narzędzia w dłoni, drzwi, pokoje testowe, manekiny i szkielet gracza.

- **Materiały:** tylko generowane `Greybox_*` w jednolitych kolorach, bez tekstur.
- **Shadery:** brak własnych, wszystko na URP Lit. Shader retro jest w kolejce modułu FPP.
- **Dźwięki, prefaby:** brak. Gracza, broń i przedmioty buduje kod edytora.
- **Scena:** jedna, `TestGym.unity`, generowana (`TestGymBuilder`).

## Zasady
- Modele sprzętu i postaci robimy sami, skryptami Blendera w `ArtSource/Tools`: wymiary, pivot i dopasowanie do `BaseBody` są powtarzalne, a model odtwarza się jednym przebiegiem.
- Konwencja oporządzenia na plecach (z `make_backpacks.py`): współrzędne w układzie kości Chest (Unity: x prawo, y góra, z przód), pivot = Chest, sloty materiałów 0 tkanina / 1 taśmy / 2 okucia, szelki jako osobny obiekt `<nazwa>_Harness`.
- Import: `CharacterModelImport` (foldery `Art/Characters`, `Art/Gear`). Zmiana modelu w `Art` zmienia odcisk sceny, więc `TestGymBuilder.Build` przebudowuje scenę.
- Otoczenie: gotowe paczki PSX, 2–3 pasujące zamiast wielu różnych. Kandydaci w plikach projektu (`assety/assety_otoczenia_psx.md`), nic z tej listy nie jest jeszcze w repo.

## Otwarte
- W toku: placeholdery z Blendera dla 4 poprawionych plecaków, łomu, plate carriera, chest riga i ubrań skinowanych do szkieletu `BaseBody`.
- Wybór i zakup paczek otoczenia.
