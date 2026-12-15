# Modele placeholderów z Blendera: notatka techniczna

Stan: plecaki (4), ubrania (koszula, kurtka, spodnie bojówki, ogrodniczki), plate carrier, chest rig i łom jako low-poly w stylu PSX (płaskie kolory, bez tekstur, 3 sloty materiałów), generowane skryptami z `ArtSource/Tools`. Gra barwi sloty sama (greybox + `MaterialPropertyBlock`).

## Skrypty (`ArtSource/Tools`)
- `psx_common.py`: wspólny moduł (konwersja Unity → Blender `(x, y, z) → (x, z, y)`, budowniczy siatki `Part`: klocki z wypchnięciem i zwężeniem, rury, wyciągnięcia profilu, taśmy, MOLLE, suwaki; eksport FBX sztywny i skórowany; render podglądów Cycles na CPU sklejany w planszę PNG).
- `fit_mpfb_body.py`: ciało gracza z postaci MPFB 2 (`ArtSource/Characters/MPFB_Body.blend`, rig „game_engine”): wypala kształt z suwaków, usuwa siatkę pomocniczą (zostają oczy), obraca do +Y, skaluje do 1,87 m, ustawia kości kończyn na odcinki manekina (staw tam, gdzie zaniósł go rodzic, więc siatka się nie rwie; tułów, szyja i głowa bez zmian), przemianowuje wagi na HumanBodyBones dzieli wagi ramienia i przedramienia z kośćmi skrętu, a wagi pachy i barku dobiera optymalizacją (`shoulder_weights.py`; sprawdzian `measure_armpit_skin.py`). Stawy manekina w `mannequin_joints.py` (zgodne z `SkeletonLayout`). Nową postać z MPFB podmienia się, zapisując ją jako `MPFB_Body.blend` (obiekty `Human` i `Human.rig`).
- `make_backpacks.py`: plecaki ALICE duży (stelaż LC-1, nerkowiec, klapa, 3 duże + 3 małe kieszenie, boczne, troki), Bundeswehry (top-loader z klapą, dwie wysokie kieszenie boczne, przednia), assault pack (zaokrąglona góra, suwak dookoła, kieszeń admin, MOLLE), Zipperfox 40 (przód z suwakiem dookoła, MOLLE przód i boki, pas biodrowy). Szelki (`<nazwa>_Harness`) prowadzone promieniami po ciele: przez bark nad szelkami kamizelki, z przodu na plate carrierze (z ≈ 0,22).
- `make_wearables.py`: ubrania jako powłoka z siatki BaseBody (kopia trójkątów stref, przycięcie płaszczyznami, odsunięcie wzdłuż normalnej o grubość warstwy) z detalami (kołnierz, mankiety, listwa z guzikami, kieszenie z klapami, pas z klamrą, szelki ogrodniczek); kamizelki modelowane wokół tułowia (pomiary promieniami do ciała), plate carrier bez ładownic (te dokłada gra w slotach), chest rig z 3 ładownicami na magazynki i 2 kieszonkami. Wagi: wierzchołki powłoki z ciała (interpolacja z trójkąta ciała przed odsunięciem), detale z najbliższego punktu ciała (jak Data Transfer); kamizelki tylko z kości tułowia i obojczyków; max 4 kości.
- `make_tools.py`: łom 45 cm (pręt sześciokątny, dłuto, gęsia szyjka z rozwidlonym pazurem).
- `preview_wearables.py`: ubrania na ciele w T-pozie i w 3 pozach kontrolnych (z bronią, przysiad, skłon) z liczbą wierzchołków pod skórą; `preview_gear.py`: plecaki na postaci w koszuli, spodniach i plate carrierze oraz plecak sam.
- `build_placeholders.sh [python_z_bpy]`: wszystko naraz (FBX do `Assets/Strefa/Art`, `.blend` i PNG do `ArtSource`). Moduł `bpy` z PyPI wymaga Pythona 3.11 (`uv venv -p 3.11 && uv pip install bpy matplotlib`); można też `BLENDER=/ścieżka/blender`.

## Konwencje
- Sloty materiałów: 0 tkanina/farba (kolor z definicji), 1 ciemniej (taśmy, szwy, mankiety), 2 okucia/stal.
- Plecaki: pivot = kość Chest, przód postaci +Z, panel przy z = −0,17 (`BACK`, tył plate carriera ok. −0,16); FBX w `Art/Gear/Backpacks`.
- Ubrania i kamizelki: FBX z pełnym szkieletem BaseBody + jedna skórowana siatka, w `Art/Characters/Wearables` (import jak ciało: Read/Write, Generic). `WearableModelBinder` (Editor) przepina je na szkielet manekina tą samą konwersją osi co ciało (`BodyMeshBinder.FitOrientation`; dopasowanie po wagach nie odróżnia przodu od tyłu dla chest riga) i zapisuje prefab w `Generated/Wearables` (mesh w `Generated/Characters/*_Bound`). `ItemCatalogBuilder` ustawia go w `WearableDefinition.Model`; `Equipment` podpina mesh (kopię) pod kości gracza po nazwach zamiast powłok `ClothingShell`, ładownice w slotach przykleja do powierzchni modelu. Na ziemi skórowane modele są klockiem.
- Narzędzia: pivot = chwyt w dłoni, narzędzie wzdłuż +Z, góra +Y (jak `HeldVisuals` z gałęzi narzędzi); FBX w `Art/Gear/Tools`. `ItemModelComponent` (model + kolory slotów + obrót na ziemi) na definicji przedmiotu; `ItemModels.Create` robi kopię; `WorldItem` używa jej na ziemi.

## Przebudowa
1. `ArtSource/Tools/build_placeholders.sh <python_z_bpy>`, obejrzeć PNG w `ArtSource/Characters` i `ArtSource/Gear`.
2. W Unity: **Strefa → Zbuduj scenę testową** (zmiana w `Art` zmienia odcisk; prefaby ubrań i przedmioty przebudowują się z katalogiem).

## Otwarte kwestie
- Łom w dłoni: po scaleniu gałęzi `claude/fpp-narzedzia` w `HeldVisuals.Build` na początku `var model = ItemModels.Create(item.Definition, root.transform, greybox); if (model != null) return root;` (konwencja osi ta sama).
- Bez modelu (brak FBX albo prefabu, np. katalog w pamięci przed pierwszą przebudową) zostaje ścieżka z kodu: powłoka `ClothingShell`, klocki.
- Przenikanie: w T-pozie powłoki są nad skórą; w pozach zostaje kilka–kilkadziesiąt wierzchołków pod skórą w pachach i na barkach (tam ciało samo się zgniata) i tam, gdzie ręka przechodzi przez tułów.
- Brak czapek i butów (gra ich nie definiuje). Plecak w rękach i na ziemi bez szelek; szelki są sztywne (nie idą za obojczykami).
