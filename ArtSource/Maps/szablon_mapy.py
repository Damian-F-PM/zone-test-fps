"""Wspólny opis warstw mapy terenu (szablon QGIS) dla skryptów w ArtSource/Maps.

Ten sam zestaw warstw i pól czyta importer w Unity (Assets/Strefa/TopoMap/Editor, TopoLayers).
"""

# Układ współrzędnych map: PUWG 1992 (metry). Mapy są fikcyjne, układ daje tylko metry w QGIS.
CRS = "EPSG:2180"

# warstwa: (typ geometrii, [(pole, typ)], opis)
WARSTWY = {
    "obszar": ("Polygon", [("nazwa", "str"), ("rozdzielczosc", "float"), ("erozja", "float"), ("wygladzanie", "int"), ("ziarno", "int")],
               "Zasięg terenu (jeden prostokąt). rozdzielczosc: m na piksel (domyślnie 1), erozja: 0..1 (0,6), wygladzanie: przejścia (6), ziarno: losowość"),
    "poziomice": ("LineString", [("wys", "float")], "Poziomice, wys w m n.p.m. Zamknięte albo do krawędzi obszaru"),
    "punkty_wysokosci": ("Point", [("wys", "float"), ("nazwa", "str")], "Szczyty, dna niecek, przełęcze"),
    "rzeki": ("LineString", [("nazwa", "str"), ("szer", "float"), ("gleb", "float")], "Oś rzeki lub strumienia; szer 8 m, gleb 1,5 m; nurt ze spadku"),
    "wody": ("Polygon", [("nazwa", "str"), ("gleb", "float")], "Jeziora i stawy; lustro na najniższym punkcie brzegu"),
    "drogi": ("LineString", [("klasa", "str"), ("szer", "float")], "klasa: glowna (7 m), lokalna (5 m), gruntowa (3,5 m), sciezka (1,5 m); szer nadpisuje"),
    "budynki": ("Polygon", [("pietra", "int"), ("wys_pietra", "float"), ("preset", "str")], "Obrys budynku; pietra (4), wys_pietra (2,8 m); preset dla przyszłego generatora budynków"),
    "las": ("Polygon", [("typ", "str"), ("rozstaw", "float")], "typ: iglasty, lisciasty, mieszany; rozstaw drzew w m (5)"),
    "formy_liniowe": ("LineString", [("typ", "str"), ("szer", "float"), ("gleb", "float"), ("wys", "float")],
                      "typ: wawoz (szer 20, gleb 6), row (2,5 / 1), skarpa (szer pasa 10, wys = wymuszony uskok; niżej strona prawa od kierunku rysowania), "
                      "nasyp (korona 6, wys 3), wal (1,5 / 2), wykop (dno 8, gleb 4)"),
    "formy_obszarowe": ("Polygon", [("typ", "str"), ("sila", "float"), ("wys", "float")],
                        "typ: erozja (sila 1..3: mocniej rozmyty stok), plaskowyz (wys albo średnia), skaly (sila: szorstkość)"),
}
