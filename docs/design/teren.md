# Teren z mapy topograficznej

## Stan
Pierwsza wersja, osobny moduł `Assets/Strefa/TopoMap` (własne asmdef: `Strefa.TopoMap`, `Strefa.TopoMap.Editor`,
`Strefa.TopoMap.Tests.EditMode`). Nie korzysta z kodu ani zasobów scen testowych i nie wchodzi do odcisku TestGym:
zmiany terenu nie wymagają przebudowy TestGym. Fikcyjną mapę rysuje się w QGIS na warstwach szablonu, eksportuje do GeoJSON, a edytor Unity składa
z niej teren: rzeźbę z poziomic, formy terenu, erozję, drogi, wypłaszczenia pod budynki, wodę i las. Budynki są na razie
bryłami z obrysu i liczby pięter (pole `preset` czeka na generator budynków).

## Przepływ
1. Kopia `ArtSource/Maps/szablon/szablon_mapy.gpkg` (puste warstwy z polami) albo przykład `ArtSource/Maps/przyklad/przyklad.gpkg`.
2. Rysowanie w QGIS (układ EPSG:2180, metry). Warstwy i pola: `ArtSource/Maps/szablon_mapy.py` (opisy są też w GeoPackage).
3. Eksport: konsola Pythona QGIS → `ArtSource/Maps/eksport_do_unity.py` → `Assets/Strefa/TopoMap/Maps/<nazwa>/<warstwa>.geojson`.
4. Unity: **Strefa → Teren → Zbuduj teren z mapy (Przyklad)** albo **…z wybranej mapy…** → scena `TopoMap/Scenes/Teren.unity` z obserwatorem (`TerrainWalker`: chodzenie i lot, F) na pierwszej drodze.
5. Zrzuty bez okna: `-executeMethod Strefa.TopoMap.TopoMapSceneBuilder.CaptureBatch -zrzuty <folder> [-mapa <nazwa>]`.

`TopoMap/Scenes` i `TopoMap/Generated` są w `.gitignore` (pochodna map, kilka MB na przebudowę).

## Warstwy
| Warstwa | Geometria | Pola (domyślne) |
| --- | --- | --- |
| `obszar` | poligon | `rozdzielczosc` m/px (1), `erozja` 0..1 (0,6), `wygladzanie` (6), `ziarno` (1), `nazwa` |
| `poziomice` | linia | `wys` m n.p.m. |
| `punkty_wysokosci` | punkt | `wys` |
| `rzeki` | linia | `szer` (8), `gleb` (1,5); nurt ze spadku |
| `wody` | poligon | `gleb` (2,5); lustro na najniższym punkcie brzegu |
| `drogi` | linia | `klasa`: glowna 7 m, lokalna 5 m, gruntowa 3,5 m, sciezka 1,5 m; `szer` nadpisuje |
| `budynki` | poligon | `pietra` (4), `wys_pietra` (2,8), `preset` |
| `las` | poligon | `typ` iglasty / lisciasty / mieszany, `rozstaw` (5 m) |
| `formy_liniowe` | linia | `typ`: wawoz (szer 20, gleb 6), row (2,5/1), skarpa (pas 10, `wys` = uskok, niżej strona prawa od kierunku rysowania), nasyp (korona 6, wys 3), wal (1,5/2), wykop (dno 8, gleb 4) |
| `formy_obszarowe` | poligon | `typ`: erozja (`sila` 1..3), plaskowyz (`wys` albo średnia), skaly (`sila` = szorstkość) |

## Kolejność składania (`TopoTerrainPlanner`)
Poziomice (Laplace wielosiatkowo + wygładzenie) → płaskowyże i skały → wąwozy, skarpy, rzeki → erozja kroplami
(`HydraulicErosion`, mocniej w obszarach `erozja`, wygaszona przy krawędzi) → jeziora i ponowne pogłębienie rzek → nasypy,
wały, wykopy, rowy → drogi → wypłaszczenia pod budynki → powierzchnia (trawa, ściółka, asfalt, ziemia, skała na stokach > 30°)
i las. Formy naturalne dostają ślady erozji, budowle zostają równe.

## Kluczowe klasy (`Assets/Strefa/TopoMap/Editor`)
`GeoJsonReader` + `MiniJson` (wczytanie), `TopoMapSource` (przesunięcie do rogu obszaru, stopnie → metry), `ContourSolver`,
`TerrainSculptor` (formy), `HydraulicErosion`, `TopoTerrainPlanner` (całość, bez typów Unity, testy `TopoMapTests`),
`TopoMapSceneBuilder` (TerrainData, warstwy, drzewa PSX z jednej siatki, bryły budynków, woda, obserwator, zrzuty).
`TopoMapSceneBuilder.BuildInto(mapa, rodzic, folder)` składa teren, budynki i wodę w otwartej scenie i zwraca `TopoMapBuild`
(mapa źródłowa z drogami, plan z budynkami i startem, `HeightAt`): używa go scena wyprawy (`docs/design/wyprawa.md`).
Przykład: `ArtSource/Maps/generuj_przyklad.py` (1×1 km: wzgórza, dolina ze strugą i stawem, blokowisko, koszary z wałem,
wieś, nasyp i wykop kolejowy, wąwóz, skarpa, skały, obszar erozji).

## Otwarte
- Generator budynków z presetów (rzut, kondygnacje, moduły PSX) zamiast brył.
- Style QGIS (wygląd mapy topograficznej, etykiety poziomic) w szablonie; ta sama mapa jako papierowa mapa w grze.
- Mosty i przepusty: droga przez rzekę lub wąwóz na razie zasypuje koryto.
- Tekstury terenu: jednolite kolory z szumem, do wymiany na tekstury PSX.
- Gracz gry w scenie terenu (świadomie nie: moduł ma być niezależny; wróci przy lokacjach).
