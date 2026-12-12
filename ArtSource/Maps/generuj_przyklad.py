"""Generuje szablon mapy i przykładową fikcyjną mapę terenu.

Uruchomienie (Python z geopandas, scikit-image):
    python ArtSource/Maps/generuj_przyklad.py

Wynik:
    ArtSource/Maps/szablon/szablon_mapy.gpkg   puste warstwy z polami, do kopiowania pod nową mapę
    ArtSource/Maps/przyklad/przyklad.gpkg      przykładowa mapa 1 x 1 km do otwarcia w QGIS
    Assets/Strefa/TopoMap/Maps/Przyklad/*.geojson  eksport dla importera w Unity (jak z eksport_do_unity.py)

Rzeźba przykładu: wzgórza z funkcji, z której wyciągnięte są poziomice co 5 m. W Unity rzeźba powstaje
z powrotem z samych poziomic, tak jak z mapy narysowanej ręcznie.
"""
import json
import math
import os
import sys

import geopandas as gpd
import numpy as np
from shapely.geometry import LineString, Point, Polygon, box
from shapely import affinity
from skimage import measure

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from szablon_mapy import CRS, WARSTWY  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OX, OY = 470000.0, 610000.0  # fikcyjny lewy dolny róg w PUWG 1992
SIZE = 1024.0


def P(x, y):
    return (OX + x, OY + y)


def line(*pts):
    return LineString([P(x, y) for x, y in pts])


def poly(*pts):
    return Polygon([P(x, y) for x, y in pts])


def rect(x0, y0, x1, y1, angle=0.0):
    r = box(OX + x0, OY + y0, OX + x1, OY + y1)
    return affinity.rotate(r, angle, origin="centroid") if angle else r


def gauss(x, y, cx, cy, sx, sy=None):
    sy = sy or sx
    return np.exp(-(((x - cx) / sx) ** 2 + ((y - cy) / sy) ** 2) / 2)


VALLEY = [(0, 430), (180, 445), (360, 420), (540, 395), (720, 385), (860, 370), (1024, 360)]


def relief(x, y):
    """Fikcyjna rzeźba: wzgórza na północy, dolina rzeki ze wschodu na zachód, grzbiet na południu."""
    z = 70 + 75 * gauss(x, y, 240, 800, 230) + 55 * gauss(x, y, 830, 860, 150) + 22 * gauss(x, y, 560, 130, 300, 90)
    z = z - 0.012 * x
    valley = LineString(VALLEY)
    d = np.vectorize(lambda a, b: valley.distance(Point(a, b)))(x, y)
    z = z - 22 * np.exp(-(d / 110.0) ** 2)
    z = z + 1.5 * np.sin(x / 37.0) * np.cos(y / 53.0)
    return z


def contours(step=5.0, grid=4.0):
    n = int(SIZE / grid) + 1
    xs = np.linspace(0, SIZE, n)
    X, Y = np.meshgrid(xs, xs)
    Z = relief(X, Y)
    rows = []
    for level in np.arange(math.ceil(Z.min() / step) * step, Z.max(), step):
        for c in measure.find_contours(Z, level):
            if len(c) < 4:
                continue
            pts = [(OX + col * grid, OY + row * grid) for row, col in c]
            ls = LineString(pts).simplify(0.8)
            rows.append({"wys": float(level), "geometry": ls})
    return rows, Z


def frame(name, rows):
    geom, fields, _ = WARSTWY[name]
    cols = [f for f, _ in fields]
    data = {c: [r.get(c) for r in rows] for c in cols}
    data["geometry"] = [r["geometry"] for r in rows]
    gdf = gpd.GeoDataFrame(data, geometry="geometry", crs=CRS)
    for f, t in fields:
        if t == "float":
            gdf[f] = gdf[f].astype("float64")
        elif t == "int":
            gdf[f] = gdf[f].astype("Int64")
        else:
            gdf[f] = gdf[f].astype("object")
    return gdf


def empty(name):
    return frame(name, [])


def write_gpkg(path, layers):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if os.path.exists(path):
        os.remove(path)
    for name, gdf in layers.items():
        gdf.to_file(path, layer=name, driver="GPKG", engine="pyogrio",
                    geometry_type=WARSTWY[name][0], layer_options={"DESCRIPTION": WARSTWY[name][2]})


def write_geojson(folder, layers):
    os.makedirs(folder, exist_ok=True)
    for f in os.listdir(folder):
        if f.endswith(".geojson"):  # .meta zostają (stałe GUID-y w Unity)
            os.remove(os.path.join(folder, f))
    for name, gdf in layers.items():
        if len(gdf) == 0:
            continue
        features = []
        for _, row in gdf.iterrows():
            props = {}
            for f, _ in WARSTWY[name][1]:
                v = row[f]
                if v is None or (isinstance(v, float) and math.isnan(v)) or v is getattr(__import__("pandas"), "NA"):
                    continue
                props[f] = v.item() if hasattr(v, "item") else v
            features.append({"type": "Feature", "properties": props, "geometry": json.loads(gpd.GeoSeries([row.geometry]).to_json())["features"][0]["geometry"]})
        doc = {"type": "FeatureCollection", "name": name, "crs": {"type": "name", "properties": {"name": "urn:ogc:def:crs:EPSG::2180"}}, "features": features}
        text = json.dumps(doc, ensure_ascii=False, separators=(",", ":"))
        # Współrzędne do centymetra (mniejsze pliki, stabilne diffy).
        import re
        text = re.sub(r"(\d+\.\d{2})\d+", r"\1", text)
        with open(os.path.join(folder, name + ".geojson"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write(text + "\n")


def example():
    contour_rows, _ = contours()
    L = {}
    L["obszar"] = frame("obszar", [{"nazwa": "Przyklad", "rozdzielczosc": 1.0, "erozja": 0.6, "wygladzanie": 6, "ziarno": 1,
                                     "geometry": rect(0, 0, SIZE, SIZE)}])
    L["poziomice"] = frame("poziomice", contour_rows)
    L["punkty_wysokosci"] = frame("punkty_wysokosci", [
        {"wys": float(relief(np.array(240.0), np.array(800.0))), "nazwa": "Wzgorze Zachodnie", "geometry": Point(*P(240, 800))},
        {"wys": float(relief(np.array(830.0), np.array(860.0))), "nazwa": "Kopiec", "geometry": Point(*P(830, 860))},
    ])
    L["rzeki"] = frame("rzeki", [{"nazwa": "Struga", "szer": 9.0, "gleb": 1.6, "geometry": line(*VALLEY[:-1], (880, 368))}])
    L["wody"] = frame("wody", [{"nazwa": "Staw", "gleb": 3.0,
                                "geometry": affinity.scale(Point(*P(935, 360)).buffer(55, 24), 1.0, 0.7)}])
    L["drogi"] = frame("drogi", [
        {"klasa": "glowna", "geometry": line((0, 540), (200, 548), (380, 530), (520, 512), (700, 500), (860, 470), (1024, 470))},
        {"klasa": "lokalna", "geometry": line((470, 517), (480, 600), (500, 660), (560, 690))},
        {"klasa": "lokalna", "geometry": line((690, 500), (700, 420), (705, 330), (700, 250))},
        {"klasa": "gruntowa", "geometry": line((560, 690), (500, 760), (380, 820), (300, 860))},
        {"klasa": "sciezka", "geometry": line((300, 860), (260, 820), (240, 800))},
        {"klasa": "lokalna", "geometry": line((90, 545), (110, 450), (150, 330), (190, 280))},
    ])
    blocks = [
        rect(510, 610, 570, 622, 8), rect(520, 640, 580, 652, 8), rect(600, 640, 612, 700, 8),
        rect(430, 680, 490, 692, -4), rect(440, 710, 500, 722, -4),
    ]
    floors = [5, 5, 11, 10, 10]
    budynki = [{"pietra": f, "wys_pietra": 2.8, "preset": "blok_wielka_plyta", "geometry": g} for f, g in zip(floors, blocks)]
    budynki += [{"pietra": 3, "wys_pietra": 3.2, "preset": "koszary", "geometry": rect(650, 170, 700, 184)},
                {"pietra": 3, "wys_pietra": 3.2, "preset": "koszary", "geometry": rect(650, 205, 700, 219)},
                {"pietra": 1, "wys_pietra": 5.0, "preset": "magazyn", "geometry": rect(725, 160, 760, 200)}]
    for i, (x, y) in enumerate([(130, 240), (150, 262), (175, 240), (205, 250), (120, 300), (160, 310), (215, 290), (240, 268)]):
        budynki.append({"pietra": 2, "wys_pietra": 2.8, "preset": "dom", "geometry": rect(x, y, x + 10, y + 12, (i * 17) % 30 - 15)})
    L["budynki"] = frame("budynki", budynki)
    L["las"] = frame("las", [
        {"typ": "mieszany", "rozstaw": 5.0, "geometry": poly((30, 590), (380, 600), (420, 760), (700, 780), (720, 1010), (30, 1010))},
        {"typ": "iglasty", "rozstaw": 4.5, "geometry": poly((760, 900), (900, 660), (1010, 650), (1010, 1010), (760, 1010))},
        {"typ": "lisciasty", "rozstaw": 6.0, "geometry": poly((300, 60), (480, 40), (520, 150), (360, 190))},
    ])
    L["formy_liniowe"] = frame("formy_liniowe", [
        {"typ": "wawoz", "szer": 24.0, "gleb": 7.0, "geometry": line((300, 900), (320, 780), (345, 680), (365, 600))},
        {"typ": "skarpa", "szer": 12.0, "wys": 4.0, "geometry": line((120, 482), (260, 478), (400, 458))},
        {"typ": "nasyp", "szer": 6.0, "wys": 3.0, "geometry": line((0, 300), (250, 300))},
        {"typ": "wykop", "szer": 8.0, "gleb": 5.0, "geometry": line((250, 300), (480, 290))},
        {"typ": "nasyp", "szer": 6.0, "wys": 3.0, "geometry": line((480, 290), (1024, 270))},
        {"typ": "wal", "szer": 1.5, "wys": 2.0, "geometry": line((630, 150), (780, 150), (780, 240), (715, 240))},
        {"typ": "wal", "szer": 1.5, "wys": 2.0, "geometry": line((685, 240), (630, 240), (630, 150))},
        {"typ": "row", "szer": 2.5, "gleb": 1.0, "geometry": line((200, 538), (380, 520))},
    ])
    L["formy_obszarowe"] = frame("formy_obszarowe", [
        {"typ": "erozja", "sila": 2.5, "geometry": poly((760, 600), (900, 610), (880, 760), (770, 740))},
        {"typ": "skaly", "sila": 1.2, "geometry": Point(*P(830, 860)).buffer(35, 12)},
        {"typ": "plaskowyz", "geometry": rect(620, 140, 790, 250)},
    ])
    return L


def main():
    write_gpkg(os.path.join(ROOT, "ArtSource", "Maps", "szablon", "szablon_mapy.gpkg"), {n: empty(n) for n in WARSTWY})
    layers = example()
    write_gpkg(os.path.join(ROOT, "ArtSource", "Maps", "przyklad", "przyklad.gpkg"), layers)
    write_geojson(os.path.join(ROOT, "Assets", "Strefa", "TopoMap", "Maps", "Przyklad"), layers)
    print("poziomic:", len(layers["poziomice"]), "budynkow:", len(layers["budynki"]))


if __name__ == "__main__":
    main()
