# Test zrob_rzutnie.py bez interfejsu: sztuczny ZIP jak z rzuty.js (M16A2: 1007 × 275 × 68 mm),
# sprawdza ułożenie rzutów w Blenderze (strona, orientacja, skala).
# Uruchamianie:
#   python_z_bpy tools/rzuty/tests/test_zrob_rzutnie.py        (pip install bpy)
#   blender -b --factory-startup -P tools/rzuty/tests/test_zrob_rzutnie.py
import json
import os
import struct
import sys
import tempfile
import zipfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import zrob_rzutnie  # noqa: E402

WYM_T = (0.068, 0.275, 1.007)  # three.js: x szerokość, y wysokość, z długość (lufa w +Z)
SRODEK_B = (0.01, -0.13, -0.03)
WIDOKI = [("przod", [0, 0, 1], [0, 1, 0]), ("tyl", [0, 0, -1], [0, 1, 0]),
          ("lewy_bok", [1, 0, 0], [0, 1, 0]), ("prawy_bok", [-1, 0, 0], [0, 1, 0]),
          ("gora", [0, 1, 0], [0, 0, -1]), ("dol", [0, -1, 0], [0, 0, 1])]


def png(w, h):
    raw = b"".join(b"\0" + bytes([255, 0, 0, 255]) * w for _ in range(h))

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def zrob_zip(folder):
    cross = lambda a, b: [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]  # noqa: E731
    do_b = lambda v: [v[0], -v[2], v[1]]  # noqa: E731
    marg, ppm = 0.02 * max(WYM_T), 50
    opis = {"nazwa": "Test", "plik": "Test", "wymiary_m": {"x": WYM_T[0], "y": WYM_T[2], "z": WYM_T[1]},
            "srodek_m": dict(zip("xyz", SRODEK_B)), "widoki": {}}
    sciezka = os.path.join(folder, "Test_rzuty.zip")
    with zipfile.ZipFile(sciezka, "w") as z:
        for k, kier, gora in WIDOKI:
            prawo = cross([-c for c in kier], gora)
            sz = abs(sum(a * b for a, b in zip(WYM_T, prawo))) + 2 * marg
            wy = abs(sum(a * b for a, b in zip(WYM_T, gora))) + 2 * marg
            z.writestr(f"Test_rzuty/widoki/{k}.png", png(round(sz * ppm), round(wy * ppm)))
            opis["widoki"][k] = {"plik": f"widoki/{k}.png", "nazwa": k, "szer_m": sz, "wys_m": wy,
                                 "kier_blender": do_b(kier), "gora_blender": do_b(gora)}
        z.writestr("Test_rzuty/rzuty.json", json.dumps(opis))
    return sciezka


def rogi(ob):
    """Świat: lewy górny i prawy dolny róg obrazu, względem środka broni."""
    w, h = ob.data.size
    s = ob.empty_display_size
    ax, ay = (1, h / w) if w > h else (w / h, 1)
    c = Vector(SRODEK_B)
    lg = ob.matrix_world @ Vector((-0.5 * s * ax, 0.5 * s * ay, 0)) - c
    pd = ob.matrix_world @ Vector((0.5 * s * ax, -0.5 * s * ay, 0)) - c
    return lg, pd


def main():
    with tempfile.TemporaryDirectory() as tmp:
        wynik = zrob_rzutnie.zbuduj(zrob_rzutnie.znajdz_rzuty(zrob_zip(tmp)))
        bpy.ops.wm.open_mainfile(filepath=wynik)
        assert bpy.context.scene.unit_settings.length_unit == "MILLIMETERS"
        assert all(i.packed_file for i in bpy.data.images), "obrazy muszą być spakowane w .blend"
        ob = {o.data.name: o for o in bpy.data.collections[zrob_rzutnie.KOLEKCJA].objects if o.empty_display_type == "IMAGE"}
        assert len(ob) == 6
        pol_dl = (1.007 + 2 * 0.02 * 1.007) / 2
        # Numpad 3 (z +X): lewy bok, lufa (-Y) po lewej, góra (+Z) u góry
        lg, pd = rogi(ob["rzut_lewy_bok"])
        assert abs(lg.y + pol_dl) < 1e-3 and lg.z > 0 and pd.y > 0 and pd.z < 0, (lg, pd)
        assert (ob["rzut_lewy_bok"].matrix_world.to_3x3() @ Vector((0, 0, 1))).x > 0.99
        # Ctrl+Numpad 3 (z -X): lufa po prawej
        lg, pd = rogi(ob["rzut_prawy_bok"])
        assert lg.y > 0 and pd.y < 0 and lg.z > 0
        # Numpad 7 (z góry): góra obrazu = +Y, lewo = -X
        lg, pd = rogi(ob["rzut_gora"])
        assert lg.y > 0 and lg.x < 0 and pd.y < 0
        # Ctrl+Numpad 7 (spód): góra obrazu = -Y, lewo = -X
        lg, pd = rogi(ob["rzut_dol"])
        assert lg.y < 0 and lg.x < 0
        # Numpad 1 (z -Y): lewo = -X; Ctrl+Numpad 1 (z +Y): lewo = +X
        assert rogi(ob["rzut_przod"])[0].x < 0 and rogi(ob["rzut_tyl"])[0].x > 0
        # rzuty za bryłą, położenie zablokowane
        assert ob["rzut_przod"].location.y > SRODEK_B[1] and ob["rzut_przod"].empty_image_depth == "BACK"
        assert all(o.lock_location[0] for o in ob.values())
    print("test_zrob_rzutnie: OK")


if __name__ == "__main__":
    main()
