# Arsenał: bronie z rzutów (C:\claude\rzuty\arsenal) do gry. Siatki OBJ z Kreatora assetów (FreeCAD, przecięcie rzutów,
# ustawienia z klas części) -> Assets/Strefa/Art/Weapons/Arsenal/<broń>/<część>.obj, dane -> Assets/Strefa/Art/Weapons/Arsenal/arsenal.json
# (części, kaliber, pojemność magazynka, masa, punkty: kolba, wylot, oko, chwyty, magazynek). Czyta je WeaponArsenalCatalog.
#
# Wejście: folder z eksportem <folder_broni>/<NN_część>.obj + bbox.json
# (C:\claude\freecad_toolbox\testy\eksport_arsenal_wszystko.py). AR-15 (M16A1, M16A2, M4A1) ma własny skrypt ar15_parts.py.
#
# Układ broni w grze jak w AR: metry, x prawo, y góra, +Z wylot, oś lufy w x = 0, y = BORE_Y (oś z przodu broni,
# środek przekroju ostatniego centymetra). Wszystkie części jednej broni w tym samym układzie (bez przesunięć),
# magazynek ma początek w środku górnej ściany (przenosi go przeładowanie).
#
#   python ArtSource/Tools/arsenal_parts.py <folder_eksportu>
import json
import os
import re
import sys

TU = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(TU))
WY = os.path.join(REPO, "Assets", "Strefa", "Art", "Weapons", "Arsenal")
DANE = os.path.join(WY, "arsenal.json")
BORE_Y = 0.033

# folder: (klucz, nazwa w grze, masa pustej broni kg, rodzaj, nadpisania)
# rodzaj: "karabin" (kolba w ramieniu), "pistolet" (bez kolby), "bullpup"
BRONIE = {
    "01_rewolwer_MTs-255-12": ("mts255", "MTs-255-12", 3.9, "karabin", {}),
    "02_dubeltowka_MP-43-1C": ("mp43", "MP-43-1C (dubeltówka)", 3.3, "karabin", {"capacity": 2, "caliber": "12ga"}),
    "03_obrzyn_MP-43": ("mp43_sawn", "MP-43 (obrzyn)", 2.2, "pistolet", {"capacity": 2, "caliber": "12ga",
                                                                     "rightGrip": [0.03, -0.02, -0.13], "leftGrip": [-0.05, 0.0, 0.05]}),
    "04_mosin": ("mosin", "Mosin wz. 1891/30", 4.0, "karabin", {"capacity": 5}),
    "05_ak-74": ("ak74", "AK-74", 3.1, "karabin", {}),
    "06_aks-74u": ("aks74u", "AKS-74U", 2.5, "karabin", {}),
    "07_akm": ("akm", "AKM", 3.1, "karabin", {}),
    "11_m1911a1": ("m1911", "M1911A1", 1.1, "pistolet", {}),
    "12_glock17": ("glock17", "Glock 17", 0.63, "pistolet", {}),
    "13_usp45_zamiast_mk23": ("usp45", "HK USP .45", 0.75, "pistolet", {}),
    "14_p90": ("p90", "FN P90", 2.6, "bullpup", {}),
    "15_mp7a1": ("mp7", "HK MP7A1", 1.9, "karabin", {"grip_in_mag": True}),
    "16_mp5": ("mp5", "HK MP5", 2.5, "karabin", {}),
    "17_mp5k": ("mp5k", "HK MP5K", 2.0, "pistolet", {"rightGrip": [0.03, -0.025, -0.045], "leftGrip": [-0.03, -0.03, 0.143]}),
    "18_pompka_remington870": ("r870", "Remington 870", 3.4, "karabin", {}),
    "19_pompka_mossberg590a1": ("m590", "Mossberg 590A1", 3.3, "karabin", {}),
    "20_polautomat_benelli_m3": ("m3", "Benelli M3 Super 90", 3.3, "karabin", {}),
    "21_rpd": ("rpd", "RPD", 7.4, "karabin", {}),
    "22_m60e4": ("m60", "M60E4", 10.0, "karabin", {}),
    "23_m14_m1a": ("m14", "M14 (M1A)", 4.1, "karabin", {}),
    "24_vss": ("vss", "VSS Wintoriez", 2.6, "karabin", {}),
    "25_as_val": ("asval", "AS Wał", 2.5, "karabin", {}),
    "26_aug_a1": ("aug", "Steyr AUG A1", 3.6, "bullpup", {}),
    "27_g36": ("g36", "HK G36", 3.6, "karabin", {}),
    "28_saiga-12k": ("saiga12", "Saiga-12K", 3.5, "karabin", {}),
    "29_vepr_vpo-136": ("vepr", "Vepr VPO-136", 3.4, "karabin", {}),
    "30_ks-23m": ("ks23", "KS-23M", 3.85, "karabin", {}),
    "31_ppsh-41": ("ppsh", "PPSz-41", 3.6, "karabin", {}),
    "33_svds_zamiast_swd": ("svds", "SWDS", 4.7, "karabin", {}),
    "34_tt-33": ("tt33", "TT-33", 0.85, "pistolet", {}),
    "35_makarow_pm": ("pm", "Makarow PM", 0.73, "pistolet", {}),
    "36_pkm": ("pkm", "PKM", 7.5, "karabin", {}),
    "37_five-seven_mk2": ("fiveseven", "FN Five-seveN", 0.62, "pistolet", {}),
    "38_marlin_mxlr": ("marlin", "Marlin MXLR", 3.3, "karabin", {}),
}

# Kalibry: token z nazwy części -> (tag amunicji, nazwa)
KALIBRY = [
    (r"545x39", "Ammo.545x39", "5,45×39"),
    (r"556x45", "Ammo.556x45", "5,56×45"),
    (r"762x39", "Ammo.762x39", "7,62×39"),
    (r"762x51", "Ammo.762x51", "7,62×51"),
    (r"762x54r?", "Ammo.762x54R", "7,62×54R"),
    (r"762x25(tt)?", "Ammo.762x25", "7,62×25 TT"),
    (r"9x19", "Ammo.9x19", "9×19"),
    (r"9x18(pm)?", "Ammo.9x18", "9×18 PM"),
    (r"9x39", "Ammo.9x39", "9×39"),
    (r"1143x23", "Ammo.45ACP", ".45 ACP"),
    (r"57x28", "Ammo.57x28", "5,7×28"),
    (r"46x30", "Ammo.46x30", "4,6×30"),
    (r"784x49", "Ammo.308ME", ".308 Marlin Express"),
    (r"23x75", "Ammo.23x75", "23×75 mm R"),
    (r"12g|12x76|12x70", "Ammo.12ga", "12/70 (śrut)"),
]
KALIBER_TAG = {tag: (tag, nazwa) for _, tag, nazwa in KALIBRY}
KALIBER_TAG["12ga"] = ("Ammo.12ga", "12/70 (śrut)")

# Klasa części z nazwy (pierwsze pasujące) -> (id klasy, nazwa po polsku)
KLASY = [
    ("baza", "body", "Szkielet"), ("reciever", "receiver", "Komora zamkowa"), ("barrel", "barrel", "Lufa"),
    ("muzzle", "muzzle", "Urządzenie wylotowe"), ("silencer", "silencer", "Tłumik"), ("handguard", "handguard", "Łoże"),
    ("stock", "stock", "Kolba"), ("pistolgrip", "grip", "Chwyt"), ("foregrip", "foregrip", "Chwyt przedni"),
    ("sight_rear", "rear_sight", "Celownik"), ("sight_front", "front_sight", "Muszka"), ("scope_base", "sight_mount", "Podstawa celownika"),
    ("scope", "scope", "Celownik optyczny"), ("gas_block", "gas_block", "Blok gazowy"), ("charge", "charge", "Rączka zamka"),
    ("mount", "mount", "Montaż"), ("trigger", "trigger", "Spust"), ("hammer", "hammer", "Kurek"), ("bipod", "bipod", "Dwójnóg"),
    ("catch", "catch", "Zatrzask"), ("tactical", "tactical", "Dodatek"), ("mag", "mag", "Magazynek"),
]


def klasa(nazwa):
    n = re.sub(r"^\d+_", "", nazwa)
    for prefiks, k, pl in KLASY:
        if n.startswith(prefiks):
            return k, pl
    return "other", "Część"


def kaliber_i_pojemnosc(nazwy):
    mag = next((n for n in nazwy if klasa(n)[0] == "mag"), None)
    cal = None
    for n in ([mag] if mag else []) + list(nazwy):
        for wzor, tag, nazwa in KALIBRY:
            if re.search(r"(^|_)(%s)(_|$)" % wzor, n.lower()):
                cal = (tag, nazwa)
                break
        if cal:
            break
    poj = None
    if mag:
        m = re.search(r"_(\d+)$", mag)
        poj = int(m.group(1)) if m else None
    return cal, poj


def wczytaj_obj(p):
    v, f = [], []
    for l in open(p, encoding="utf-8"):
        if l.startswith("v "):
            x, y, z = map(float, l.split()[1:4])
            v.append((-x, y, z))  # Unity: x = -X_obj
        elif l.startswith("f "):
            f.append([int(t.split("/")[0]) - 1 for t in l.split()[1:4]])
    return v, f


def objetosc(v, f):
    s = 0.0
    for a, b, c in f:
        (ax, ay, az), (bx, by, bz), (cx, cy, cz) = v[a], v[b], v[c]
        s += ax * (by * cz - bz * cy) - ay * (bx * cz - bz * cx) + az * (bx * cy - by * cx)
    return abs(s) / 6.0


def przenies_obj(src, dst, d):
    """d: przesunięcie w Unity dodawane do punktów (OBJ ma X_obj = -x)."""
    with open(src, encoding="utf-8") as f, open(dst, "w", encoding="utf-8", newline="\n") as g:
        for l in f:
            if l.startswith("v "):
                x, y, z = map(float, l.split()[1:4])
                l = "v %.5f %.5f %.5f\n" % (x - d[0], y + d[1], z + d[2])
            elif l.startswith("vn "):
                x, y, z = map(float, l.split()[1:4])
                l = "vn %.4f %.4f %.4f\n" % (x, y, z)
            elif l.startswith("#"):
                l = "# Strefa: ArtSource/Tools/arsenal_parts.py (z Kreatora assetów FreeCAD). Metry, Y góra, +Z wylot.\n"
            g.write(l)


def r4(p):
    return [round(float(c), 4) for c in p]


def bron(folder_eksportu, folder, klucz, nazwa, masa, rodzaj, nadp):
    src = os.path.join(folder_eksportu, folder)
    info = json.load(open(os.path.join(src, "bbox.json"), encoding="utf-8"))
    nazwy = sorted(info)
    siatki = {n: wczytaj_obj(os.path.join(src, n + ".obj")) for n in nazwy}

    # Oś lufy: środek przekroju ostatniego centymetra broni (bez dwójnogu i magazynka).
    przod = [n for n in nazwy if klasa(n)[0] not in ("bipod", "mag")]
    zmax = max(info[n]["max"][2] for n in przod)
    pts = [p for n in przod for p in siatki[n][0] if p[2] > zmax - 0.01]
    bx = (min(p[0] for p in pts) + max(p[0] for p in pts)) / 2
    by = (min(p[1] for p in pts) + max(p[1] for p in pts)) / 2
    d = (-bx, BORE_Y - by, 0.0)

    def bb(n):
        mn = [info[n]["min"][i] + d[i] for i in range(3)]
        mx = [info[n]["max"][i] + d[i] for i in range(3)]
        return mn, mx

    cal, poj = kaliber_i_pojemnosc(nazwy)
    if "caliber" in nadp:
        cal = KALIBER_TAG[nadp["caliber"]]
    if "capacity" in nadp:
        poj = nadp["capacity"]
    if cal is None or poj is None:
        raise SystemExit("%s: brak kalibru albo pojemności (%s, %s)" % (folder, cal, poj))

    os.makedirs(os.path.join(WY, klucz), exist_ok=True)
    czesci, ile, mag = [], {}, None
    objetosci = {n: objetosc(*siatki[n]) for n in nazwy}
    v_bez_mag = sum(o for n, o in objetosci.items() if klasa(n)[0] != "mag") or 1.0
    po_klasie = {}
    for n in nazwy:
        k, pl = klasa(n)
        ile[k] = ile.get(k, 0) + 1
        kid = k if ile[k] == 1 else "%s_%d" % (k, ile[k])
        pid = "%s_%s" % (klucz, kid)
        mn, mx = bb(n)
        if k == "mag":
            p0 = [(mn[0] + mx[0]) / 2, mx[1], (mn[2] + mx[2]) / 2]  # środek górnej ściany
            przenies_obj(os.path.join(src, n + ".obj"), os.path.join(WY, klucz, pid + ".obj"),
                         tuple(d[i] - p0[i] for i in range(3)))
            mag = {"mesh": pid, "anchor": r4(p0), "min": r4([mn[i] - p0[i] for i in range(3)]),
                   "max": r4([mx[i] - p0[i] for i in range(3)]), "source": n}
            continue
        przenies_obj(os.path.join(src, n + ".obj"), os.path.join(WY, klucz, pid + ".obj"), d)
        cz = {"id": pid, "slot": kid, "kind": k, "label": pl if ile[k] == 1 else "%s %d" % (pl, ile[k]),
              "mass": round(masa * objetosci[n] / v_bez_mag, 3), "min": r4(mn), "max": r4(mx), "tris": info[n]["tri"], "source": n}
        czesci.append(cz)
        po_klasie.setdefault(k, cz)

    def B(k):
        c = po_klasie.get(k)
        return (c["min"], c["max"]) if c else None

    # ---------- Punkty (w układzie broni) ----------
    bez = [c for c in czesci if c["kind"] not in ("bipod",)]
    zmin = min(c["min"][2] for c in bez)
    zmax = max(c["max"][2] for c in bez)
    stock = B("stock")
    ma_kolbe = stock is not None and "end_cap" not in po_klasie["stock"]["source"] and rodzaj != "pistolet"
    butt = [0.0, 0.0, zmin]
    muzzle = [0.0, BORE_Y, zmax]

    # Oko: nad celownikiem (szczerbinka / przeziernik) albo na osi lunety, za celownikiem.
    tyl_cel = None
    if B("scope"):
        mn, mx = B("scope")
        oko_y, tyl_cel = (mn[1] + mx[1]) / 2 if mx[1] - mn[1] < 0.06 else mx[1] - 0.02, mn[2]
    elif B("rear_sight"):
        mn, mx = B("rear_sight")
        oko_y, tyl_cel = mx[1] - 0.004, mn[2]
    else:
        gora = [c for c in czesci if c["kind"] in ("body", "receiver", "barrel", "front_sight")]
        oko_y = max(c["max"][1] for c in gora) - 0.002
        tyl_cel = min(c["min"][2] for c in gora if c["kind"] in ("body", "receiver"))
    if ma_kolbe or rodzaj == "bullpup":
        oko_z = min(zmin + 0.13, tyl_cel - 0.03)
    else:
        oko_z = tyl_cel - 0.40  # bez kolby: broń w wyciągniętych rękach
    eye = [0.0, oko_y, oko_z]

    # Prawa dłoń (nadgarstek nad tyłem chwytu, jak w AR: góra chwytu -5 mm, tył +26 mm).
    mag_bb = (mag["min"], mag["max"]) if mag else None
    mag_p = mag["anchor"] if mag else None
    if B("grip"):
        mn, mx = B("grip")
        right = [0.03, mx[1] - 0.005, mn[2] + 0.026]
    elif B("trigger"):
        mn, mx = B("trigger")
        right = [0.03, mx[1] + 0.005, mn[2] - 0.03]
    elif (rodzaj == "pistolet" or nadp.get("grip_in_mag")) and mag:
        right = [0.03, mag_p[1] - 0.005, mag_p[2] + mag_bb[0][2] + 0.005]
    elif rodzaj == "bullpup" and mag:
        if mag_p[1] > BORE_Y:  # P90: magazynek na wierzchu, chwyt w połowie długości
            right = [0.03, BORE_Y - 0.06, zmin + 0.45 * (zmax - zmin)]
        else:  # AUG: chwyt przed gniazdem magazynka
            right = [0.03, BORE_Y - 0.05, mag_p[2] + mag_bb[1][2] + 0.06]
    else:  # kolba z szyjką: nadgarstek ok. 25 cm przed stopką (jak w AR)
        right = [0.03, BORE_Y - 0.06, zmin + 0.25]

    # Lewa dłoń: chwyt przedni, łoże (tuż za tylną krawędzią; pompka: w połowie), inaczej przed prawą.
    pompka = klucz in ("r870", "m590", "mts255", "ks23")
    if B("foregrip"):
        mn, mx = B("foregrip")
        left = [mn[0] - 0.02, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2]
    elif B("handguard") and rodzaj != "pistolet":
        mn, mx = B("handguard")
        hz = (mn[2] + mx[2]) / 2 if pompka else mn[2] + min(0.04, 0.3 * (mx[2] - mn[2]))
        left = [mn[0] - 0.025, mn[1] - 0.028, hz]
    elif rodzaj == "pistolet":
        left = [right[0] - 0.08, right[1] - 0.03, right[2] + 0.01]
    else:
        left = [-0.05, BORE_Y - 0.06, min(right[2] + 0.30, zmax - 0.08)]
    right = nadp.get("rightGrip", right)
    left = nadp.get("leftGrip", left)

    if mag:
        mag_grip = [mag_p[0] - 0.035, mag_p[1] - 0.065, mag_p[2]]
        mag_out = [mag_p[0] - 0.035, mag_p[1] - 0.225, mag_p[2]]
        bolt = [-0.03, BORE_Y - 0.003, mag_p[2] - 0.05]
    else:
        mag_grip = mag_out = bolt = None

    return {
        "key": klucz, "name": nazwa, "folder": folder, "kind": rodzaj, "mass": masa,
        "caliber": cal[0], "caliberName": cal[1], "capacity": poj,
        "length": round(zmax - zmin, 4),
        "offset": r4(d),
        "parts": czesci,
        "magazine": mag,
        "anchors": {"butt": r4(butt), "muzzle": r4(muzzle), "eye": r4(eye), "rightGrip": r4(right), "leftGrip": r4(left),
                    "magazineGrip": r4(mag_grip) if mag_grip else [], "magazineOut": r4(mag_out) if mag_out else [],
                    "boltCatch": r4(bolt) if bolt else []},
    }


def main(folder_eksportu):
    wynik = []
    for folder, (klucz, nazwa, masa, rodzaj, nadp) in BRONIE.items():
        w = bron(folder_eksportu, folder, klucz, nazwa, masa, rodzaj, nadp)
        wynik.append(w)
        print("%-10s %-24s %-14s %3d nab. %2d części, %.2f m" % (klucz, nazwa, w["caliberName"], w["capacity"], len(w["parts"]), w["length"]))
    with open(DANE, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"weapons": wynik}, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main(sys.argv[1])
