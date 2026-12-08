# Części AR-15 (M16A2, M16A1, M4A1) do gry: siatki OBJ z Kreatora assetów (FreeCAD, przecięcie rzutów)
# -> Assets/Strefa/Art/Weapons/AR15/<część>.obj w układach lokalnych części + punkty do WeaponPartCatalogBuilder.
#
# Wejście: folder z eksportem `<broń>__<NN_część>.obj` + bbox.json (C:\claude\freecad_toolbox\testy\eksport_czesci.py).
# Układ OBJ z Kreatora: metry, Y góra, +Z wylot, X_obj = lewy bok (Unity przy imporcie OBJ odwraca X, więc x Unity = prawy).
# Wspólny układ AR (tu i w grze): układ M16A2 z gry, w nim leżą bez przesunięcia komora spustowa, komory zamkowe, chwyty,
# rury kolby, kolby, lufy, łoża i rączki. M4A1 jest w swoim pliku przesunięty o ok. 3 cm (ten sam chwyt A2 = wyrównanie).
# Części zależne od lufy (muszka z blokiem gazowym, urządzenie wylotowe) i magazynki mają własny początek (niżej).
#
#   python ArtSource/Tools/ar15_parts.py <folder_eksportu>
import json
import os
import sys

TU = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(TU))
WY = os.path.join(REPO, "Assets", "Strefa", "Art", "Weapons", "AR15")

# id w grze: (plik źródłowy bez .obj, początek: "ar" = wspólny układ, "tyl" = środek tylnej ściany, "gora" = środek
# górnej ściany, "srodek" = środek bboxa)
CZESCI = {
    "ar_lower": ("m16a2__01_baza", "ar"),
    "ar_upper_m16a2": ("m16a2__05_reciever_ar15_colt_m16a2_std", "ar"),
    "ar_upper_m16a1": ("m16a1__05_reciever_ar15_colt_m16a1e1_std", "ar"),
    "ar_upper_m4a1": ("m4a1__05_reciever_ar15_colt_m4a1_std", "ar"),
    "ar_charge_early": ("m16a2__02_charge_ar15_colt_charging_handle_early", "ar"),
    "ar_charge_m4": ("m4a1__02_charge_ar15_colt_charging_handle", "ar"),
    "ar_grip_a2": ("m16a2__04_pistolgrip_ar15_colt_a2", "ar"),
    "ar_grip_a1": ("m16a1__04_pistolgrip_ar15_colt_a1", "ar"),
    "ar_tube_rifle": ("m16a2__11_stock_ar15_colt_a2_tube", "ar"),
    "ar_tube_carbine": ("m4a1__12_stock_ar15_colt_stock_tube_std", "ar"),
    "ar_stock_a2": ("m16a2__12_stock_ar15_colt_a2_std", "ar"),
    "ar_stock_a1": ("m16a1__11_stock_ar15_colt_m16a1_type_7", "ar"),
    "ar_stock_m4": ("m4a1__13_stock_ar15_colt_n1", "ar"),
    "ar_barrel_508": ("m16a2__06_barrel_ar15_colt_m16_std_508mm", "ar"),
    "ar_barrel_370": ("m4a1__06_barrel_ar15_370mm", "ar"),
    "ar_hg_a2_top": ("m16a2__09_handguard_ar15_colt_m16a2_std", "ar"),
    "ar_hg_a2_bottom": ("m16a2__10_handguard_ar15_colt_m16a2_std_lower", "ar"),
    "ar_hg_a1": ("m16a1__09_handguard_ar15_colt_m16a1_std", "ar"),
    "ar_hg_m4_top": ("m4a1__09_handguard_ar15_colt_m4_length_std", "ar"),
    "ar_hg_m4_bottom": ("m4a1__10_handguard_ar15_colt_m4_length_std_lower", "ar"),
    "ar_carry_handle": ("m4a1__11_sight_rear_ar15_colt_carry_hande_std", "ar"),
    "ar_front_sight": ("m16a2__07_gas_block_ar15_colt_m4_front_sight_gas_block_std", "srodek"),
    "ar_muzzle_a2": ("m16a2__08_muzzle_ar15_colt_usgi_a2_556x45", "tyl"),
    "ar_muzzle_a1": ("m16a1__08_muzzle_ar15_colt_usgi_a1_3_prong_flash_hider_556x45", "tyl"),
    "ak74_muzzle": ("ak74__05_muzzle_ak74_izhmash_std_545x39", "tyl"),
    "ar_mag_30": ("m16a2__03_mag_stanag_colt_ar15_std_556x45_30", "gora"),
    "ar_mag_20": ("m16a1__03_mag_stanag_colt_ar15_std_556x45_20", "gora"),
}
WYROWNANIE = "pistolgrip_ar15_colt_a2"  # ten sam model w M16A2 i M4A1


def bbox_unity(info, nazwa):
    return info[nazwa]["min"], info[nazwa]["max"]


def przesuniecie(info, bron):
    """Przesunięcie (Unity) z układu broni do wspólnego układu AR (M16A2)."""
    if bron in ("m16a2", "m16a1"):
        return (0.0, 0.0, 0.0)
    a = next(k for k in info if k.startswith("m16a2__") and WYROWNANIE in k)
    b = next(k for k in info if k.startswith(bron + "__") and WYROWNANIE in k)
    return tuple(info[a]["min"][i] - info[b]["min"][i] for i in range(3))


def poczatek(mn, mx, regula):
    c = [(mn[i] + mx[i]) / 2 for i in range(3)]
    if regula == "tyl":
        return (c[0], c[1], mn[2])
    if regula == "gora":
        return (c[0], mx[1], c[2])
    return tuple(c)


def przenies_obj(src, dst, d):
    """d: przesunięcie w Unity, dodawane do punktów. OBJ ma X_obj = -x."""
    with open(src, encoding="utf-8") as f, open(dst, "w", encoding="utf-8", newline="\n") as g:
        for l in f:
            if l.startswith("v "):
                x, y, z = map(float, l.split()[1:4])
                l = "v %.5f %.5f %.5f\n" % (x - d[0], y + d[1], z + d[2])
            elif l.startswith("vn "):
                x, y, z = map(float, l.split()[1:4])
                l = "vn %.4f %.4f %.4f\n" % (x, y, z)
            elif l.startswith("#"):
                l = "# Strefa: ArtSource/Tools/ar15_parts.py (z Kreatora assetów FreeCAD). Metry, Y góra, +Z wylot.\n"
            g.write(l)


def main(folder):
    info = json.load(open(os.path.join(folder, "bbox.json"), encoding="utf-8"))
    os.makedirs(WY, exist_ok=True)
    punkty = {}
    for gid, (src, regula) in CZESCI.items():
        bron = src.split("__")[0]
        s = przesuniecie(info, bron) if bron != "ak74" else (0.0, 0.0, 0.0)
        mn, mx = bbox_unity(info, src)
        mn = [mn[i] + s[i] for i in range(3)]
        mx = [mx[i] + s[i] for i in range(3)]
        p0 = (0.0, 0.0, 0.0) if regula == "ar" else poczatek(mn, mx, regula)
        d = tuple(s[i] - p0[i] for i in range(3))
        przenies_obj(os.path.join(folder, src + ".obj"), os.path.join(WY, gid + ".obj"), d)
        punkty[gid] = {"poczatek_w_ar": [round(v, 4) for v in p0],
                       "bbox_lokalny": [[round(mn[i] - p0[i], 4) for i in range(3)],
                                        [round(mx[i] - p0[i], 4) for i in range(3)]],
                       "trojkaty": info[src]["tri"]}
    # Położenia części zależnych od lufy w układzie AR, z broni, z której pochodzi lufa.
    for bron, gid in (("m16a2", "barrel_508"), ("m4a1", "barrel_370")):
        s = przesuniecie(info, bron)
        for co, regula in (("gas_block", "srodek"), ("muzzle", "tyl")):
            k = next(k for k in info if k.startswith(bron + "__") and co in k)
            mn, mx = bbox_unity(info, k)
            p = poczatek([mn[i] + s[i] for i in range(3)], [mx[i] + s[i] for i in range(3)], regula)
            punkty.setdefault("_sloty", {})[f"{gid}/{co}"] = [round(v, 4) for v in p]
    json.dump(punkty, open(os.path.join(TU, "..", "Weapons", "ar15_parts.json"), "w", encoding="utf-8"), indent=1)
    for k, v in punkty.items():
        print(k, v)


if __name__ == "__main__":
    main(sys.argv[1])
