# Strefa CAD (dodatek Blendera)

## Stan
Pierwsza wersja (MVP) dodatku `tools/blender/strefa_cad`: wstążka w stylu Fusion 360 w nagłówku widoku 3D i zakładka CAD w panelu N. Instalacja i obsługa: [tools/blender/README.md](../../tools/blender/README.md). Testy bez interfejsu: `tools/blender/tests/test_strefa_cad.py` (bpy 5.2: 15/15).

## Kluczowe moduły
- `expr.py`: bezpieczne wyrażenia parametrów (ast, kolejność zależności, cykle). Bez bpy.
- `params.py`: parametry na scenie (`scene.strefa_cad.params`), wiązanie pól sterownikami (driver: zmienne = parametry, wyrażenie × 0,001 dla długości / × π/180 dla kątów). Prawy klik na polu → „Wymiar z parametru”.
- `features.py`: bryły jako grupy Geometry Nodes („CAD Prostopadłościan”, „CAD Walec”, „CAD Rura”, „CAD Wyciągnięcie”), operacje jako modyfikatory (historia = stos modyfikatorów), jednostki, eksport FBX jak `psx_common.py`. Wejścia modyfikatora: Blender 5 `mod.properties.inputs.Socket_N.value`, Blender 4 `mod["Socket_N"]` (`input_path`, `set_input`).
- `geom.py` + `assembly.py`: relacje złożeniowe. Element odniesienia (płaszczyzna / oś / punkt) w układzie lokalnym części; solver ruchem sztywnym z minimalnym ruchem, Gauss-Seidel po relacjach, na żywo przez `depsgraph_update_post`. Aktywna część = odniesienie, zablokowana nie rusza się nigdy.
- `sketch.py`: most do CAD Sketcher (operatory `slvs_*` wykrywane w działającym Blenderze).

## Otwarte
- Relacje nie śledzą topologii (element zostaje w miejscu lokalnym po przebudowie bryły).
- Limity ruchu, relacje styczności, animacja złożenia.
- Wyciągnięcie z „Wytnij” (extrude cut) i operacje na szkicu CAD Sketcher wprost (bez konwersji do krzywej).
