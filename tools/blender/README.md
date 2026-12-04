# Strefa CAD: wstążka w stylu Fusion 360 dla Blendera

Dodatek do Blendera 4.2+ (sprawdzony na 5.2) dla osób znających CAD: parametry użytkownika, wymiary sterowane wyrażeniami, bryły parametryczne z historią operacji, relacje złożeniowe między częściami (współosiowość, przyleganie itd.) i eksport do Unity. Szkice z więzami daje darmowy dodatek CAD Sketcher, a wstążka pokazuje jego narzędzia po polsku.

## Instalacja

1. Spakuj dodatek: `python tools/blender/build_zip.py` (wynik: `tools/blender/dist/strefa_cad-<wersja>.zip`).
2. Blender: **Edit → Preferences → Get Extensions**, strzałka ▾ w prawym górnym rogu → **Install from Disk…**, wskaż zip. Dodatek włącza się sam.
3. Szkice z więzami (zalecane): w **Get Extensions** wyszukaj **CAD Sketcher**, zainstaluj, potem w jego ustawieniach kliknij instalację solvera (pakiet `py-slvs`, potrzebny internet).
4. Na nowej scenie: **Kontrola → Jednostki CAD (mm)**.

Aktualizacja: zainstaluj nowy zip tak samo (zastępuje poprzednią wersję).

## Gdzie co jest

- **Wstążka** w nagłówku widoku 3D, za menu Object: **Utwórz, Szkic, Modyfikuj, Złożenie, Kontrola, fx**. Wyłączenie: Preferencje → Add-ons → Strefa CAD.
- **Panel boczny N → zakładka CAD:** Parametry (fx), Wymiary z parametrów, Historia części, Złożenie, Szkic.

## Odpowiedniki z Fusion 360

| Fusion 360 | Strefa CAD |
| --- | --- |
| Change Parameters (User Parameters) | **fx** / panel **Parametry**: nazwa, wyrażenie (`dlugosc/2 + 3`), jednostka, komentarz. Długości w mm, kąty w stopniach. Funkcje: `sqrt, abs, min, max, round, floor, ceil, sin, cos, tan` (stopnie), `pi` |
| Wpisanie parametru w wymiar | **Prawy klik na dowolnym polu z liczbą → Wymiar z parametru (fx)**. Działa na wymiarach brył, modyfikatorach, położeniu, obrocie, odstępach relacji. Lista: panel **Wymiary z parametrów** |
| Create: Box, Cylinder, Pipe | **Utwórz:** Prostopadłościan, Walec, Rura. Wymiary w panelu **Historia części** albo w modyfikatorze. Walec i rura mają liczbę boków (PSX: 6–16) |
| Sketch + constraints | **Szkic** (CAD Sketcher): nowy szkic, linia, prostokąt, okrąg, łuk, wymiary, zbieżność, poziomo/pionowo, równoległość, styczność, równość… |
| Extrude | **Utwórz → Wyciągnięcie**: płaski szkic (krzywa albo płaskie ściany) wzdłuż lokalnej osi Z, opcjonalnie symetrycznie |
| Modify: Chamfer, Fillet, Shell, Pattern, Mirror, Combine | **Modyfikuj:** Faza, Zaokrąglenie, Skorupa, Szyk liniowy, Szyk kołowy, Lustro, Wytnij / Połącz / Część wspólna |
| Timeline | **Historia części**: operacje w kolejności, wyłączanie (oko), przestawianie, usuwanie. **Zamień na siatkę** zatwierdza historię do ręcznej edycji |
| Joints / Assembly constraints | **Złożenie:** Przyleganie, Wyrównanie, Współosiowość, Punkt na punkcie, Równoległość, Prostopadłość, Odległość, Kąt |
| Ground | **Zablokuj / odblokuj część** |
| Inspect → Measure | **Kontrola → Zmierz** |
| Export | **Kontrola → Eksport do Unity (FBX)**: te same ustawienia co skrypty `ArtSource/Tools` |

## Relacje złożeniowe: jak wskazać elementy

**Aktywna część (zaznaczona ostatnia) stoi, druga się do niej dopasowuje.** Część zablokowana nigdy się nie rusza.

- **Szybko, w trybie obiektowym:** zaznacz dwie części i wybierz relację. Używa początków i osi lokalnych (domyślnie Z; w panelu operacji po lewej na dole można zmienić oś, odstęp, kąt, odwrócenie).
- **Dokładnie, w trybie edycji:** zaznacz obie części, **Tab** (edycja obu naraz), zaznacz element na każdej i wybierz relację:
  - ściana (albo kilka) → płaszczyzna; do osi: oś przez środek ściany wzdłuż normalnej,
  - jedna krawędź albo dwa wierzchołki → oś wzdłuż krawędzi,
  - pętla krawędzi otworu albo 3+ wierzchołki na okręgu → oś przez środek okręgu (współosiowość otworu i wałka),
  - jeden wierzchołek → punkt.

Relacje działają na żywo: przesuwasz część odniesienia, reszta idzie za nią; przesuwasz część dopasowywaną, porusza się tylko w swoich wolnych kierunkach (np. po przyleganiu ślizga się po płaszczyźnie, po współosiowości obraca i przesuwa wzdłuż osi). Lista w panelu **Złożenie** pokazuje stan każdej relacji (✓ albo błąd z odchyłką). Odstęp i kąt relacji też można powiązać z parametrem.

## Ograniczenia (MVP)

- Relacje zapamiętują element w układzie części: po przebudowie bryły (inne wymiary) element zostaje w tym samym miejscu lokalnym, nie „idzie” za ścianą. Wtedy dodaj relację od nowa.
- Solver rozwiązuje relacje kolejno, bez ograniczeń ruchu (limity jak w Fusion: na później). Sprzeczne relacje kończą się błędem na liście.
- Wymiar może używać parametrów i działań `+ - * /`; funkcje (sin, sqrt…) wpisz w parametr i powiąż wymiar z tym parametrem.
- Zmiana nazwy parametru tylko przyciskiem ✎ (poprawia wszystkie odwołania).

## Testy

`python_z_bpy tools/blender/tests/test_strefa_cad.py` (moduł `pip install bpy`) albo `blender -b --factory-startup -P tools/blender/tests/test_strefa_cad.py`.
