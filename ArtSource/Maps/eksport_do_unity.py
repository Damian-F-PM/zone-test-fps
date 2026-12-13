"""Eksport mapy z QGIS do importera terenu w Unity.

Jak użyć: w QGIS otwórz mapę (GeoPackage z warstwami szablonu), potem Wtyczki → Konsola Pythona → Pokaż edytor,
otwórz ten plik i uruchom (zielona strzałka). Skrypt zapisze każdą warstwę szablonu jako <warstwa>.geojson
w folderze Assets/Strefa/TopoMap/Maps/<NazwaMapy> repo gry. Nazwa mapy: pole „nazwa” w warstwie obszar
(bez niej nazwa pliku GeoPackage). Potem w Unity: Strefa → Teren → Zbuduj teren z wybranej mapy… i wskaż ten folder.

Współrzędne zostają w układzie warstwy (metry), bez przeliczania na stopnie.
"""
import os

from qgis.core import QgsCoordinateTransformContext, QgsProject, QgsVectorFileWriter, QgsVectorLayer

WARSTWY = ["obszar", "poziomice", "punkty_wysokosci", "rzeki", "wody", "drogi", "budynki", "las",
           "formy_liniowe", "formy_obszarowe"]

# Repo gry: zmienna STREFA_REPO, inaczej dwa foldery wyżej niż ten plik, a gdy konsola QGIS nie zna ścieżki pliku,
# lokalny projekt C:\claude\test_fps.
def _repo():
    if os.environ.get("STREFA_REPO"):
        return os.environ["STREFA_REPO"]
    try:
        return os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    except NameError:
        return r"C:\claude\test_fps"


REPO = _repo()


def nazwa_mapy(warstwy):
    obszar = warstwy.get("obszar")
    if obszar is not None:
        for f in obszar.getFeatures():
            if "nazwa" in f.fields().names() and f["nazwa"]:
                return str(f["nazwa"]).strip()
    for lyr in warstwy.values():
        src = lyr.source().split("|")[0]
        if src.lower().endswith(".gpkg"):
            return os.path.splitext(os.path.basename(src))[0].capitalize()
    return "Mapa"


def main():
    warstwy = {}
    for lyr in QgsProject.instance().mapLayers().values():
        if isinstance(lyr, QgsVectorLayer) and lyr.name() in WARSTWY:
            warstwy[lyr.name()] = lyr
    if not warstwy:
        raise RuntimeError("Brak warstw szablonu w projekcie (obszar, poziomice, drogi…).")
    folder = os.path.join(REPO, "Assets", "Strefa", "TopoMap", "Maps", nazwa_mapy(warstwy))
    os.makedirs(folder, exist_ok=True)
    for name in WARSTWY:
        path = os.path.join(folder, name + ".geojson")
        lyr = warstwy.get(name)
        if lyr is None or lyr.featureCount() == 0:
            if os.path.exists(path):
                os.remove(path)
            continue
        opts = QgsVectorFileWriter.SaveVectorOptions()
        opts.driverName = "GeoJSON"
        opts.fileEncoding = "UTF-8"
        opts.layerOptions = ["COORDINATE_PRECISION=2", "RFC7946=NO", "WRITE_NAME=YES"]
        err = QgsVectorFileWriter.writeAsVectorFormatV3(lyr, path, QgsCoordinateTransformContext(), opts)
        if err[0] != QgsVectorFileWriter.NoError:
            raise RuntimeError(f"{name}: {err[1]}")
        print(f"{name}: {lyr.featureCount()} obiektów → {path}")
    print("Gotowe:", folder)


main()
