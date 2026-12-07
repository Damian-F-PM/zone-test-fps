# Rzuty referencyjne broni (tarkovbot.eu → arkusz PNG + rzutnia w Blenderze)

Pomoc do ręcznego modelowania broni: z podglądu 3D w [Weapon Builderze tarkovbot.eu](https://tarkovbot.eu/weapon-builder) jednym kliknięciem robi 6 rzutów prostokątnych co 90° (przód, tył, oba boki, góra, spód) w jednej skali i daje trzy wyniki:

1. `<broń>_arkusz.png`: rzuty obok siebie na szarym tle, z wymiarami obrysu i podziałką,
2. `<broń>_arkusz_bez_tla.png`: to samo z przezroczystym tłem,
3. `<broń>_rzutnia.blend`: pusty plik Blendera z rzutami jako obrazami referencyjnymi w swoich widokach (skala 1:1, mm).

Instalacja i obsługa krok po kroku: `instalacja.html` (wynik `build.py`).

## Pliki
- `rzuty.js`: zakładka (bookmarklet) na stronie tarkovbot. Bierze renderer i scenę three.js strony (podmiana `Object3D.prototype.onBeforeRender` na jedną klatkę, bez zmian na stronie), renderuje broń kamerą ortogonalną z 6 stron do przezroczystego płótna, składa arkusze i pobiera ZIP (`widoki/*.png`, `rzuty.json`, arkusze). Siatek nie eksportuje, tylko obrazy.
- `zrob_rzutnie.py`: Blender w tle buduje z ZIP-a plik `.blend`: Empty → Image dla każdego rzutu (tylko w widoku z tej strony, za modelem, krycie 0,6, zablokowane przesuwanie), ramka „Obrys broni”, jednostki mm, widok startowy Numpad 3 ortogonalnie. Obrazy spakowane w pliku.
- `zrob_rzutnie.bat` + `znajdz_blender.ps1`: przeciągnięcie ZIP-a na `.bat` znajduje `blender.exe` (Program Files, Steam, skojarzenie `.blend`; Blender nie musi być w PATH; ręcznie: `blender_sciezka.txt`), uruchamia skrypt i otwiera wynik.
- `build.py`: składa `dist/rzuty/` z `instalacja.html` (przycisk do przeciągnięcia na pasek zakładek).

## Układ osi
Model na stronie: lufa +Z, góra +Y (metry, wymiary zgodne z rzeczywistymi, np. M16A2 1007 mm). W Blenderze: lufa w −Y, góra +Z, czyli `blender = (x, −z, y)`. Numpad 3 (widok z +X) pokazuje więc **lewy** bok broni, Ctrl+Numpad 3 prawy.

## Ograniczenia
- Zależy od budowy strony (three.js przez mapę importów, grupa `weapon_*`). Gdy strona się zmieni, zakładka pokaże błąd.
- Rozdzielczość: dłuższy bok broni 2048 px (`DLUGI_BOK_PX` w `rzuty.js`).
- Modele z gry służą wyłącznie jako referencja do własnego modelowania.

## Testy
`python_z_bpy tools/rzuty/tests/test_zrob_rzutnie.py` (moduł `pip install bpy`) albo `blender -b --factory-startup -P tools/rzuty/tests/test_zrob_rzutnie.py`. Zakładka `rzuty.js` sprawdzona ręcznie na stronie (Makarow PM, M16A2).
