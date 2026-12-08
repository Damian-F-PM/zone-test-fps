# Assety graficzne

## Stan (main, 2026-12-08)
Większość gry to greybox. Modele z Blendera (placeholdery PSX, szczegóły: [modele-placeholdery.md](modele-placeholdery.md)):

| Model | Plik w Unity | Źródło | Jak powstał |
| --- | --- | --- | --- |
| Ciało gracza | `Assets/Strefa/Art/Characters/BaseBody/BaseBody.fbx` | `ArtSource/Characters/LowPolyBaseBody.blend` (z `ps1Model.zip` Damiana) | `ArtSource/Tools/fit_basebody.py` dopasowuje siatkę do szkieletu manekina; wynik `BaseBody_Fitted.blend` |
| 4 plecaki (Alice Large, Bundeswehr, Assault Pack, Zipperfox 40) | `Assets/Strefa/Art/Gear/Backpacks/Backpack_*.fbx` | `ArtSource/Gear/Backpacks.blend` | skrypt `ArtSource/Tools/make_backpacks.py`, podgląd `preview_gear.py` |
| Ubrania (koszula, kurtka, spodnie bojówki, ogrodniczki), plate carrier, chest rig | `Assets/Strefa/Art/Characters/Wearables/*.fbx` (skórowane na szkielecie `BaseBody`) | `ArtSource/Characters/Wearables.blend` | `make_wearables.py`, podgląd z pozami `preview_wearables.py`; w grze prefaby `Generated/Wearables` (`WearableModelBinder`) |
| AR-15 z części (M16A2, M16A1, M4A1: 27 siatek) | `Assets/Strefa/Art/Weapons/AR15/*.obj` | rzuty broni → Kreator assetów FreeCAD (`C:\claude\freecad_toolbox`) | `ArtSource/Tools/ar15_parts.py` przenosi eksport do układów części ([bron-modulowa.md](bron-modulowa.md)); import bez konwersji osi (Unity odwraca tylko X) |
| Arsenał: 34 bronie z rzutów (bez AR-15), części w układzie broni | `Assets/Strefa/Art/Weapons/Arsenal/<broń>/*.obj` + `arsenal.json` | rzuty → Kreator assetów FreeCAD (przecięcie rzutów z ustawieniami klas części) | `ArtSource/Tools/arsenal_parts.py` ([arsenal.md](arsenal.md)) |
| Szyny na zaciskach, chwyt przedni, latarka na szynę, lasery, kolimator, luneta (placeholdery) | `Assets/Strefa/Generated/WeaponParts/Meshes/*.asset` | kod | `WeaponPartCatalogBuilder` (`MeshData`), [rusznikarz.md](rusznikarz.md) |
| Łom 45 cm | `Assets/Strefa/Art/Gear/Tools/Tool_Crowbar.fbx` | `ArtSource/Gear/Tools.blend` | `make_tools.py` |

Wszystko naraz: `ArtSource/Tools/build_placeholders.sh <python_z_bpy>`.

Reszta jest składana w kodzie edytora z sześcianów i walców: przedmioty na ziemi (poza łomem), narzędzia w dłoni (do podpięcia łomu po scaleniu gałęzi narzędzi), drzwi, pokoje testowe, manekiny i szkielet gracza. Ubrania bez modelu wracają do powłoki z kształtu ciała (`ClothingShell`).

- **Materiały:** tylko generowane `Greybox_*` w jednolitych kolorach, bez tekstur.
- **Shadery:** brak własnych, wszystko na URP Lit. Obraz retro (PR #47) został wycofany w PR #50 i wróci później.
- **Dźwięki, prefaby:** brak. Gracza, broń i przedmioty buduje kod edytora.
- **Scena:** jedna, `TestGym.unity`, generowana (`TestGymBuilder`).

## Zasady
- Modelowanie ręczne w stylu CAD: dodatek Strefa CAD (`tools/blender`, [blender-cad.md](blender-cad.md)).
- Modele sprzętu i postaci robimy sami, skryptami Blendera w `ArtSource/Tools`: wymiary, pivot i dopasowanie do `BaseBody` są powtarzalne, a model odtwarza się jednym przebiegiem.
- Konwencja oporządzenia na plecach (z `make_backpacks.py`): współrzędne w układzie kości Chest (Unity: x prawo, y góra, z przód), pivot = Chest, sloty materiałów 0 tkanina / 1 taśmy / 2 okucia, szelki jako osobny obiekt `<nazwa>_Harness`.
- Ubrania i kamizelki: FBX z pełnym szkieletem `BaseBody` i jedną siatką z wagami z ciała, w `Art/Characters/Wearables`. Narzędzia: pivot = chwyt w dłoni, narzędzie wzdłuż +Z.
- Import: `CharacterModelImport` (foldery `Art/Characters`, `Art/Gear`, `Art/Weapons`). Zmiana modelu w `Art` zmienia odcisk sceny, więc `TestGymBuilder.Build` przebudowuje scenę.
- Otoczenie: gotowe paczki PSX, 2–3 pasujące zamiast wielu różnych. Kandydaci w plikach projektu (`assety/assety_otoczenia_psx.md`), nic z tej listy nie jest jeszcze w repo.

## Otwarte
- Łom w dłoni (po scaleniu gałęzi narzędzi), czapki i buty (gra ich jeszcze nie definiuje).
- Wybór i zakup paczek otoczenia.
