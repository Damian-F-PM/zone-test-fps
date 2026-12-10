"""
Chwyty broni arsenału z geometrii modeli: walce chwytu dla prawej i lewej dłoni oraz punkt barku dla broni bez kolby.
Uruchom (numpy, matplotlib do podglądu):
    python arsenal_grips.py [--podglad <plik.png>]
Czyta Assets/Strefa/Art/Weapons/Arsenal/arsenal.json i siatki części (OBJ), dopisuje do każdej broni klucz "grips"
i zapisuje plik z powrotem. Uruchamiaj po arsenal_parts.py (on przepisuje arsenal.json bez chwytów).

Chwyt = walec (oś, promień) i punkt na osi, w którym ma wypaść knykieć palca wskazującego (WeaponAnchors w grze):
- "pos": punkt na osi chwytu na wysokości knykcia wskazującego (układ broni, metry, x w prawo, y w górę, +z wylot),
- "axis": kierunek osi od palca wskazującego do małego (chwyt pistoletowy: w dół i do tyłu),
- "palm": kierunek od wnętrza dłoni do osi chwytu (prostopadły do osi; dłoń leży po przeciwnej stronie osi),
- "radius": promień walca, do którego zginają się palce (średnia półszerokości i półgłębokości przekroju).
Dłoń w grze sama dobiera nadgarstek tak, żeby jej wnętrze objęło walec (HandGripMath), więc dane nie zależą od rozmiaru dłoni.

Rodzaje chwytu prawej dłoni:
- "pistolet": chwyt pistoletowy (osobna część albo dolna część szkieletu / kolby pod spustem): oś z przekrojów poziomych,
- "szyjka": szyjka kolby bez chwytu pistoletowego (Mosin, M14, strzelby): oś pochylona 45° do tyłu, przekrój pionowy.
Lewa dłoń: łoże od spodu (oś wzdłuż lufy, palce po prawej, kciuk po lewej), pompka (środek czółenka), chwyt przedni
(jak pistoletowy), a w pistoletach druga dłoń na chwycie (oburącz: lewa obejmuje palce prawej).
Broń bez kolby (pistolety, MP5K, obrzyn) dostaje "shoulder": punkt broni, który trafia w dołek strzelecki (wirtualny,
ok. 42 cm za chwytem i 15 cm w prawo), więc broń jest przed oczami w wyciągniętych rękach, a nie przy barku.
"""
import json, math, os, sys
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Strefa", "Art", "Weapons", "Arsenal")
DATA = os.path.join(ART, "arsenal.json")
BORE_Y = 0.033

# Szyjka kolby zamiast chwytu pistoletowego.
WRIST = {"mts255", "mp43", "mosin", "m14", "r870", "m590", "ks23", "ppsh", "marlin"}
# Pompki: lewa dłoń na tylnej części czółenka.
PUMP = {"r870", "m590", "mts255", "ks23"}
# Lewa dłoń na chwycie przednim z części innej niż "foregrip" (MP5K: chwyt w łożu).
FOREGRIP_IN_HANDGUARD = {"mp5k"}

R_MIN, R_MAX = 0.010, 0.030


def load_obj(path):
    v, f = [], []
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            if line.startswith("v "):
                x, y, z = map(float, line.split()[1:4])
                v.append((-x, y, z))  # OBJ → układ Unity (import OBJ odwraca X)
            elif line.startswith("f "):
                idx = [int(t.split("/")[0]) - 1 for t in line.split()[1:]]
                for i in range(1, len(idx) - 1):
                    f.append((idx[0], idx[i], idx[i + 1]))
    return np.array(v, float).reshape(-1, 3), np.array(f, int).reshape(-1, 3)


def section(mesh, axis, value):
    """Punkty przecięcia trójkątów z płaszczyzną współrzędna[axis] = value."""
    v, f = mesh
    if len(f) == 0:
        return np.zeros((0, 3))
    tri = v[f]
    d = tri[:, :, axis] - value
    pts = []
    for a, b in ((0, 1), (1, 2), (2, 0)):
        da, db = d[:, a], d[:, b]
        m = (da * db) < 0
        t = da[m] / (da[m] - db[m])
        pts.append(tri[m, a] + (tri[m, b] - tri[m, a]) * t[:, None])
    return np.concatenate(pts) if pts else np.zeros((0, 3))


def merge(meshes):
    vs, fs, n = [], [], 0
    for v, f in meshes:
        vs.append(v); fs.append(f + n); n += len(v)
    return (np.concatenate(vs), np.concatenate(fs)) if vs else (np.zeros((0, 3)), np.zeros((0, 3), int))


def crop(mesh, lo, hi):
    """Trójkąty, których środek leży w pudełku lo..hi."""
    v, f = mesh
    if len(f) == 0:
        return mesh
    c = v[f].mean(axis=1)
    m = np.all((c >= lo) & (c <= hi), axis=1)
    return v, f[m]


def unit(a):
    a = np.asarray(a, float)
    return a / np.linalg.norm(a)


def perp(v, axis):
    """Część v prostopadła do osi, znormalizowana."""
    return unit(v - np.dot(v, axis) * axis)


# Knykieć wskazującego lewej dłoni tyle za przednią krawędzią łoża, gdy dłoń trzyma przód łoża (m).
FRONT_BACK = 0.03


def frame(pos, axis, palm, radius, kind, note=""):
    axis = unit(axis)
    palm = perp(palm, axis)
    return {"pos": [round(float(x), 4) for x in pos], "axis": [round(float(x), 4) for x in axis],
            "palm": [round(float(x), 4) for x in palm], "radius": round(float(np.clip(radius, R_MIN, R_MAX)), 4),
            "kind": kind, "note": note}


def vertical_grip(mesh, top, depth_max, hand, z_window=None, drop=None):
    """
    Chwyt pionowy (pistoletowy albo przedni) z przekrojów poziomych: środek przekroju na kilku wysokościach pod górą chwytu,
    prosta przez środki = oś. hand = +1 prawa (dłoń z prawej, z tyłu), -1 lewa (chwyt przedni: dłoń z lewej, z tyłu).
    """
    ys, cz, cx, wx, wz = [], [], [], [], []
    for depth in np.arange(0.025, depth_max, 0.005):
        y = top - depth
        p = section(mesh, 1, y)
        if z_window is not None and len(p):
            p = p[(p[:, 2] >= z_window[0]) & (p[:, 2] <= z_window[1])]
        if len(p) < 3:
            continue
        ys.append(y); cz.append((p[:, 2].min() + p[:, 2].max()) / 2); cx.append((p[:, 0].min() + p[:, 0].max()) / 2)
        wx.append(p[:, 0].max() - p[:, 0].min()); wz.append(p[:, 2].max() - p[:, 2].min())
    if len(ys) < 3:
        return None
    ys, cz = np.array(ys), np.array(cz)
    b, a = np.polyfit(ys, cz, 1)  # z = a + b·y
    rake = math.degrees(math.atan(b))
    rake = float(np.clip(rake, -10.0, 35.0)) if hand > 0 else float(np.clip(rake, -25.0, 15.0))
    b = math.tan(math.radians(rake))
    axis = unit([0.0, -1.0, -b])
    x0 = float(np.median(cx))
    # Knykieć wskazującego ok. 3 cm pod górą chwytu (między kciukiem a palcem wskazującym zostaje miejsce na kabłąk / komorę).
    # Chwyt przedni: domyślnie 4 cm (kciuk pod obudową AUG), krótki chwyt w łożu MP5K: 2,5 cm.
    y_s = top - (drop if drop is not None else (0.03 if hand > 0 else 0.04))
    pos = np.array([x0, y_s, a + b * y_s])
    half_w = float(np.median(wx)) / 2
    half_d = float(np.median(wz)) / 2 * math.cos(math.radians(rake))
    fwd = perp(np.array([0, 0, 1.0]), axis)
    palm = np.array([-1.0 * hand, 0, 0]) + 0.35 * fwd  # dłoń z boku i z tyłu, palce obejmują przód
    return frame(pos, axis, palm, (half_w + half_d) / 2, "pistolet" if hand > 0 else "chwyt_przedni",
                 f"pochylenie {rake:.0f} st., przekrój {2 * half_w * 100:.1f} x {2 * half_d * 100:.1f} cm")


def wrist_grip(mesh, z_center, below_y):
    """Szyjka kolby: oś 45° w dół i do tyłu przez środek przekroju pionowego w miejscu dłoni."""
    p = section(mesh, 2, z_center)
    p = p[p[:, 1] < below_y] if len(p) else p
    if len(p) < 3:
        return None
    yc, xc = (p[:, 1].min() + p[:, 1].max()) / 2, (p[:, 0].min() + p[:, 0].max()) / 2
    h, w = p[:, 1].max() - p[:, 1].min(), p[:, 0].max() - p[:, 0].min()
    tilt = math.radians(45.0)
    axis = unit([0.0, -math.cos(tilt), -math.sin(tilt)])
    center = np.array([xc, yc, z_center])
    pos = center - axis * 0.045  # knykieć wskazującego wysoko na szyjce (wskazujący na wysokości kabłąka)
    fwd = perp(np.array([0, 0, 1.0]), axis)
    palm = np.array([-1.0, 0, 0]) + 0.35 * fwd
    r = (w / 2 + h / 2 * math.cos(tilt)) / 2
    return frame(pos, axis, palm, r, "szyjka", f"przekrój szyjki {w * 100:.1f} x {h * 100:.1f} cm")


def handguard_grip(mesh, z_station, kind):
    """Łoże od spodu: oś wzdłuż lufy (wskazujący z przodu), wnętrze dłoni pod spodem z lewej, palce po prawej."""
    p = np.concatenate([section(mesh, 2, z_station + dz) for dz in (-0.015, 0.0, 0.015)])  # trzy przekroje: dziury i krawędzie siatki
    if len(p) < 3:
        return None
    xc, yc = (p[:, 0].min() + p[:, 0].max()) / 2, (p[:, 1].min() + p[:, 1].max()) / 2
    hw, hh = (p[:, 0].max() - p[:, 0].min()) / 2, (p[:, 1].max() - p[:, 1].min()) / 2
    axis = np.array([0.0, 0.0, -1.0])
    palm = np.array([0.1, 1.0, 0.0])  # dłoń pod łożem (jak na zdjęciu referencyjnym), palce w górę po prawej
    return frame([xc, yc, z_station], axis, palm, min(0.026, (hw + hh) / 2), kind, f"przekrój {2 * hw * 100:.1f} x {2 * hh * 100:.1f} cm")


def weapon(w):
    key = w["key"]
    parts = {}
    for p in w["parts"]:
        path = os.path.join(ART, key, p["id"] + ".obj")
        if os.path.exists(path):
            parts[p["id"]] = (p, load_obj(path))
    a = w["anchors"]
    R, L = np.array(a["rightGrip"]), np.array(a["leftGrip"])
    pistol = w["kind"] == "pistolet"
    structural = merge([m for p, m in parts.values() if p["kind"] not in ("barrel", "muzzle", "silencer", "scope", "mount",
                                                                         "sight_mount", "bipod", "front_sight", "rear_sight", "gas_block")])
    out = {}

    # ---- Prawa dłoń.
    # Chwyt pod linią lufy (środek części; M3 ma chwyt z kolbą sięgającą wyżej).
    grips = [(p, m) for p, m in parts.values() if p["kind"] == "grip" and (p["min"][1] + p["max"][1]) / 2 < 0]
    right = None
    if key in WRIST:
        right = wrist_grip(structural, R[2] + 0.01, R[1] + 0.02)
    elif grips:
        p, m = min(grips, key=lambda pm: abs((pm[0]["min"][2] + pm[0]["max"][2]) / 2 - R[2]))
        top = p["max"][1] if p["max"][1] < BORE_Y else BORE_Y - 0.03
        height = top - p["min"][1]
        # Karabin: knykieć wskazującego ok. 0,3 cm pod górą chwytu (palec na ściance komory nad kabłąkiem), pistolet 3 cm.
        right = vertical_grip(m, top, min(0.085, height - 0.008), +1, drop=None if pistol else 0.003)
    if right is None:
        # Chwyt w szyjce szkieletu / kolby: okno pod punktem prawej dłoni z arsenal_parts.py.
        top = R[1] + 0.005
        lo, hi = np.array([-0.2, top - 0.14, R[2] - 0.06]), np.array([0.2, top + 0.002, R[2] + 0.07])
        right = vertical_grip(crop(structural, lo, hi), top, 0.09, +1, z_window=(R[2] - 0.06, R[2] + 0.07))
    if right is not None and right["kind"] == "pistolet" and (right["radius"] > 0.026 or right["axis"][2] > 0.15):
        right = None  # chwyt w otworze kolby (P90, VSS, M3): przekroje łapią kolbę, zostaje chwyt domyślny
    if right is None:
        rake = math.radians(15.0)
        right = frame(R + np.array([-0.03, -0.01, 0.03]), [0, -math.cos(rake), -math.sin(rake)], [-1, 0, 0.35], 0.017,
                      "domyslny", "chwyt domyślny przy punkcie z arsenal_parts.py")
    out["right"] = right

    # ---- Lewa dłoń.
    left = None
    fg = [(p, m) for p, m in parts.values() if p["kind"] == "foregrip"]
    # Łoże sięgające wysoko nad lufę to nie łoże (M3: pionowy klocek w modelu), wtedy chwyt z przekroju pod lufą.
    hg = [(p, m) for p, m in parts.values() if p["kind"] == "handguard" and p["max"][1] < 0.10]
    if fg:
        p, m = fg[0]
        left = vertical_grip(m, p["max"][1], min(0.08, p["max"][1] - p["min"][1] - 0.008), -1)
    elif key in FOREGRIP_IN_HANDGUARD and hg:
        p, m = hg[0]
        top = L[1] + 0.03
        left = vertical_grip(m, top, 0.08, -1, z_window=(L[2] - 0.04, L[2] + 0.04), drop=0.025)
    elif hg and not pistol:
        p, m = hg[0]
        z0, z1 = p["min"][2], p["max"][2]
        # Wskazujący 7–8 cm przed tylną krawędzią: dłoń na tylnej części łoża / czółenka (dalej ręka nie sięga przy długich broniach).
        z = min(z0 + 0.08, (z0 + z1) / 2) if key in PUMP else min(z0 + 0.07, z1 - 0.01)
        left = handguard_grip(m, z, "pompka" if key in PUMP else "loze")
        # Wypoczęta dłoń trzyma przód łoża: knykieć wskazującego FRONT_BACK za przednią krawędzią (pompka trzyma czółenko).
        if left is not None and key not in PUMP and z1 - FRONT_BACK > z:
            left["front"] = [left["pos"][0], left["pos"][1], round(float(z1 - FRONT_BACK), 4)]
    elif pistol:
        r = out["right"]
        axis = np.array(r["axis"])
        fwd = perp(np.array([0, 0, 1.0]), axis)
        pos = np.array(r["pos"]) + axis * 0.012 + fwd * 0.008
        left = frame(pos, axis, np.array([1.0, 0, 0]) - 0.25 * fwd, r["radius"] + 0.012, "pistolet_oburacz",
                     "lewa dłoń obejmuje palce prawej")
    else:
        # Bez łoża (Mosin, M14, PPSz, P90...): przekrój tego, co jest pod lufą przed prawą dłonią.
        z = L[2] + 0.03
        tall = [p for p in w["parts"] if p["kind"] == "handguard" and p["max"][1] >= 0.10]
        if tall:
            z = min(z, min(p["min"][2] for p in tall) - 0.04)
        left = handguard_grip(crop(structural, np.array([-0.2, -0.3, z - 0.03]), np.array([0.2, BORE_Y + 0.02, z + 0.03])), z, "przod")
    if left is None:
        left = frame(L + np.array([0.03, 0.03, 0.05]), [0, 0, -1], [0.1, 1, 0], 0.02, "domyslny", "brak geometrii")
    out["left"] = left

    if pistol:
        rp = np.array(out["right"]["pos"])
        # Lewa dłoń daleko przed prawą (MP5K na chwycie przednim): broń bliżej ciała, żeby lewa ręka sięgnęła.
        lz = out["left"]["pos"][2]
        out["shoulder"] = [round(float(x), 4) for x in (0.15, rp[1], max(rp[2] - 0.42, lz - 0.50))]
    return out


def preview(weapons, path):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    n = len(weapons)
    cols = 4
    rows = math.ceil(n / cols)
    fig, axs = plt.subplots(rows, cols * 2, figsize=(cols * 2 * 3.2, rows * 2.6), gridspec_kw={"width_ratios": [3, 1] * cols})
    for i, w in enumerate(weapons):
        ax, ax2 = axs[i // cols][(i % cols) * 2], axs[i // cols][(i % cols) * 2 + 1]
        for p in w["parts"]:
            path_obj = os.path.join(ART, w["key"], p["id"] + ".obj")
            if not os.path.exists(path_obj):
                continue
            v, f = load_obj(path_obj)
            tri = v[f]
            col = "#9aa" if p["kind"] in ("grip", "handguard", "foregrip", "stock") else "#ccc"
            ax.add_collection(matplotlib.collections.PolyCollection(tri[:, :, [2, 1]], facecolor=col, edgecolor="none", alpha=0.35))
            ax2.add_collection(matplotlib.collections.PolyCollection(tri[:, :, [0, 1]], facecolor=col, edgecolor="none", alpha=0.25))
        for side, col in (("right", "#d22"), ("left", "#22d")):
            g = w["grips"][side]
            p, ax_, r = np.array(g["pos"]), np.array(g["axis"]), g["radius"]
            palm = np.array(g["palm"])
            # oś od knykcia wskazującego do małego (ok. 7 cm)
            q = p + ax_ * 0.07
            ax.plot([p[2], q[2]], [p[1], q[1]], color=col, lw=1.5)
            ax.plot(p[2], p[1], "o", color=col, ms=3)
            c = p + ax_ * 0.035
            ax.add_patch(plt.Circle((c[2], c[1]), r, fill=False, color=col, lw=0.8))
            ax.arrow(c[2] - palm[2] * (r + 0.03), c[1] - palm[1] * (r + 0.03), palm[2] * 0.02, palm[1] * 0.02,
                     color=col, head_width=0.006, lw=0.6)
            ax2.add_patch(plt.Circle((c[0], c[1]), r, fill=False, color=col, lw=0.8))
            ax2.arrow(c[0] - palm[0] * (r + 0.03), c[1] - palm[1] * (r + 0.03), palm[0] * 0.02, palm[1] * 0.02,
                      color=col, head_width=0.006, lw=0.6)
        if "shoulder" in w["grips"]:
            s = w["grips"]["shoulder"]
            ax.annotate("bark ← %.0f cm" % ((w["grips"]["right"]["pos"][2] - s[2]) * 100), (0.02, 0.05), xycoords="axes fraction", fontsize=7)
        ax.set_title("%s  P:%s L:%s" % (w["key"], w["grips"]["right"]["kind"], w["grips"]["left"]["kind"]), fontsize=8)
        for a_ in (ax, ax2):
            a_.set_aspect("equal"); a_.autoscale(); a_.tick_params(labelsize=5)
    for j in range(n, rows * cols):
        axs[j // cols][(j % cols) * 2].axis("off"); axs[j // cols][(j % cols) * 2 + 1].axis("off")
    fig.suptitle("Chwyty arsenału: czerwony = prawa dłoń, niebieski = lewa (kropka = knykieć wskazującego, okrąg = walec chwytu, strzałka = wnętrze dłoni → oś)", fontsize=10)
    fig.tight_layout()
    fig.savefig(path, dpi=110)


def main():
    with open(DATA, encoding="utf-8") as fh:
        data = json.load(fh)
    for w in data["weapons"]:
        w["grips"] = weapon(w)
        g = w["grips"]
        print("%-10s P %-16s r=%.1f mm  L %-16s r=%.1f mm  %s | %s" % (w["key"], g["right"]["kind"], g["right"]["radius"] * 1000,
              g["left"]["kind"], g["left"]["radius"] * 1000, g["right"]["note"], g["left"]["note"]))
    with open(DATA, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=1)
    if "--podglad" in sys.argv:
        preview(data["weapons"], sys.argv[sys.argv.index("--podglad") + 1])


if __name__ == "__main__":
    main()
