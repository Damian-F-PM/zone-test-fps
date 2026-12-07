# Pusty plik Blendera z rzutami referencyjnymi z rzuty.js (ZIP z tarkovbot.eu).
# Każdy rzut to obraz referencyjny (Empty → Image) w swoim widoku: widać go tylko w widoku
# prostokątnym z tej strony (Numpad 1/3/7 i z Ctrl), zawsze za modelem, w skali 1:1 w metrach,
# z zablokowanym położeniem (jak płótno w Fusion 360).
#
# Uruchamianie (robi to zrob_rzutnie.bat po przeciągnięciu ZIP-a):
#   blender -b --factory-startup -P zrob_rzutnie.py -- <plik.zip | folder | rzuty.json> [--otworz]
# Wynik: <folder rzutów>/<nazwa>_rzutnia.blend (obrazy spakowane w pliku).
import json
import math
import os
import subprocess
import sys
import zipfile

import bpy
from mathutils import Matrix, Quaternion, Vector

KOLEKCJA = "Rzuty referencyjne"
KRYCIE = 0.6  # przezroczystość obrazów (1 = pełne)

# Widok startowy: lewy bok broni (Numpad 3), rzut prostokątny
WIDOK_STARTOWY = Quaternion((0.5, 0.5, 0.5, 0.5))  # Euler(90°, 0, 90°)


def znajdz_rzuty(sciezka):
    """Zwraca ścieżkę do rzuty.json; ZIP rozpakowuje obok siebie."""
    sciezka = os.path.abspath(sciezka)
    if sciezka.lower().endswith(".zip"):
        cel = os.path.dirname(sciezka)
        with zipfile.ZipFile(sciezka) as z:
            nazwy = [n for n in z.namelist() if n.endswith("rzuty.json")]
            if not nazwy:
                raise SystemExit(f"W {sciezka} nie ma rzuty.json: to nie jest ZIP z rzutami.")
            for n in z.namelist():  # tylko ścieżki wewnątrz folderu docelowego
                docel = os.path.abspath(os.path.join(cel, n))
                if not docel.startswith(cel + os.sep):
                    raise SystemExit(f"Podejrzana ścieżka w ZIP-ie: {n}")
            z.extractall(cel)
        return os.path.join(cel, nazwy[0])
    if os.path.isdir(sciezka):
        sciezka = os.path.join(sciezka, "rzuty.json")
    if not os.path.isfile(sciezka):
        raise SystemExit(f"Nie znalazłem rzuty.json: {sciezka}")
    return sciezka


def macierz_widoku(kier, gora):
    """Lokalne osie obrazu: X w prawo na obrazie, Y w górę, Z do patrzącego."""
    n = Vector(kier).normalized()
    u = Vector(gora).normalized()
    r = (-n).cross(u)
    return Matrix((r, u, n)).transposed().to_4x4()


def zablokuj(ob):
    """Da się kliknąć (np. by zmienić krycie), ale nie da się przesunąć, obrócić ani przeskalować."""
    ob.lock_location = ob.lock_rotation = ob.lock_scale = (True, True, True)


def zbuduj(json_path):
    folder = os.path.dirname(json_path)
    with open(json_path, encoding="utf-8") as f:
        opis = json.load(f)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    us = sc.unit_settings  # jak „Jednostki CAD (mm)” w Strefa CAD: metry w środku, wyświetlanie w mm
    us.system = "METRIC"
    us.scale_length = 1.0
    us.length_unit = "MILLIMETERS"

    kol = bpy.data.collections.new(KOLEKCJA)
    sc.collection.children.link(kol)
    w = opis["wymiary_m"]
    wym = Vector((w["x"], w["y"], w["z"]))
    s = opis["srodek_m"]
    srodek = Vector((s["x"], s["y"], s["z"]))

    for klucz, v in opis["widoki"].items():
        img = bpy.data.images.load(os.path.join(folder, v["plik"]), check_existing=False)
        img.name = f"rzut_{klucz}"
        img.pack()
        ob = bpy.data.objects.new(f"Rzut: {v['nazwa']}", None)
        ob.empty_display_type = "IMAGE"
        ob.data = img
        ob.empty_display_size = max(v["szer_m"], v["wys_m"])  # dłuższy bok obrazu w metrach
        ob.empty_image_offset = (-0.5, -0.5)
        ob.empty_image_depth = "BACK"
        ob.empty_image_side = "FRONT"
        ob.show_empty_image_orthographic = True
        ob.show_empty_image_perspective = False
        ob.show_empty_image_only_axis_aligned = True
        ob.use_empty_image_alpha = True
        ob.color[3] = KRYCIE
        n = Vector(v["kier_blender"])
        glebokosc = abs(wym.dot(n))
        ob.matrix_world = Matrix.Translation(srodek - n * (glebokosc / 2 + 0.002)) @ macierz_widoku(n, v["gora_blender"])
        zablokuj(ob)
        kol.objects.link(ob)

    # Obrys broni: prostopadłościan z linii (jak szkic obrysu w Fusion)
    obrys = bpy.data.objects.new("Obrys broni", None)
    obrys.empty_display_type = "CUBE"
    obrys.empty_display_size = 1.0
    obrys.location = srodek
    obrys.scale = wym / 2
    zablokuj(obrys)
    kol.objects.link(obrys)

    # Widok 3D: rzut prostokątny z lewego boku, kadr na broń
    for ekran in bpy.data.screens:
        for obszar in ekran.areas:
            if obszar.type != "VIEW_3D":
                continue
            for sp in obszar.spaces:
                if sp.type == "VIEW_3D":
                    sp.clip_start = 0.0005
                    sp.clip_end = 100.0
                    r3d = sp.region_3d
                    r3d.view_perspective = "ORTHO"
                    r3d.view_rotation = WIDOK_STARTOWY
                    r3d.view_location = srodek
                    r3d.view_distance = max(wym) * 1.3

    wynik = os.path.join(folder, f"{opis.get('plik') or 'bron'}_rzutnia.blend")
    bpy.ops.wm.save_as_mainfile(filepath=wynik, compress=True)
    print(f"RZUTNIA: {wynik}")
    return wynik


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    pliki = [a for a in argv if not a.startswith("--")]
    if not pliki:
        raise SystemExit("Podaj ZIP z rzutami, folder albo rzuty.json.")
    wynik = zbuduj(znajdz_rzuty(pliki[0]))
    if "--otworz" in argv:
        subprocess.Popen([bpy.app.binary_path, wynik], close_fds=True)


if __name__ == "__main__":
    main()
