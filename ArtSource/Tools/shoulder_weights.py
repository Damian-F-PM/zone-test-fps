"""
Wagi pachy i barku ciała gracza dobrane optymalizacją (wołane z fit_mpfb_body.py, krok 4).

Problem: wagi MPFB przechodzą z tułowia na ramię pod pachą skokowo. W skórowaniu liniowym (LBS, jedyne w Unity)
ręka w przód daje odwrócone trójkąty na przodzie barku i krawędzie rozciągnięte do 2,7×, ręka w górę do 2×.

Metoda: dla wierzchołków bliżej niż REGION od stawu ramienia, których wagi należą tylko do tułowia
(Chest, UpperChest, Neck, obojczyk) i ramienia (UpperArm + UpperArmTwist), zmienną jest udział ramienia a ∈ [0, 1].
Ramię obraca się wokół stawu UpperArm (obojczyk nieruchomy, jak w recenzji pach) na siatce 36 kierunków
(azymut −30…110°, uniesienie −80…55°). Minimalizowane (Adam, ITERS kroków):
  - rozciąganie/ściskanie krawędzi: Σ (L/L0 − 1)², średnio po pozach,
  - odwrócenie ścian: kara, gdy normalna ściany odchodzi od normalnej obróconej o średni udział ramienia
    (iloczyn < MARGIN · pole w T),
  - gładkość udziału po krawędziach (LAM_SMOOTH) i trzymanie wag MPFB przy brzegu regionu (kotwica).
Wynik: tułów dostaje (1 − a) w proporcjach z MPFB, ramię a w proporcjach UpperArm/UpperArmTwist z kroku skrętu.
Liczy się w numpy kilkanaście sekund; wynik jest deterministyczny.
"""
import numpy as np
from mannequin_joints import J

REGION = 0.20        # m od stawu ramienia
LAM_SMOOTH = 1.5
LAM_KEEP = 0.05
LAM_FLIP = 1.0
MARGIN = 0.3
DEBUG = False
SLEEVE_SHARE = 0.5   # kość rękawu: połowa wychylenia ramienia (kontrakt z generatorem ubrań, docs/design/rig-postaci.md)
ITERS = 700
LR = 0.005
AZIMUTHS = (-30, 0, 30, 60, 90, 110)   # 0 = w bok, 90 = w przód, > 90 = do środka
ELEVATIONS = (-80, -55, -30, 0, 30, 55)


def _direction(az, el, sign):
    a, e = np.radians(az), np.radians(el)
    return np.array([sign * np.cos(a) * np.cos(e), np.sin(a) * np.cos(e), np.sin(e)])


def _rotation_between(a, b):
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    v = np.cross(a, b)
    c = float(a @ b)
    if np.linalg.norm(v) < 1e-9:
        return np.eye(3)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


def _slerp_dir(a, b, t):
    """Kierunek obrócony od a do b o ułamek t kąta (wokół osi a×b)."""
    a = a / np.linalg.norm(a)
    b = b / np.linalg.norm(b)
    ang = np.arccos(np.clip(a @ b, -1.0, 1.0))
    if ang < 1e-9:
        return a
    return (np.sin((1 - t) * ang) * a + np.sin(t * ang) * b) / np.sin(ang)


def _arm_bones(side):
    fingers = ('Thumb', 'Index', 'Middle', 'Ring', 'Little')
    return lambda n: n.startswith(side) and (n[len(side):] in ('UpperArm', 'UpperArmTwist', 'LowerArm', 'LowerArmTwist', 'Hand')
                                              or any(f in n for f in fingers))


def optimize_shoulder_weights(me, weights, sleeve=True):
    """me: siatka w T-pozie (układ szkieletu), weights: lista słowników kość → waga (bez obcięcia do 4).
    sleeve: trzecia grupa, kość <Strona>SleeveRoot (obrót o SLEEVE_SHARE wychylenia ramienia wokół stawu).
    Zwraca nową listę słowników (te same klucze plus ewentualnie grupy tułowia), nieznormalizowanych do 4 kości."""
    V0 = np.array([v.co[:] for v in me.vertices])
    E = np.array([e.vertices[:] for e in me.edges])
    F = np.array([(p.vertices[0], p.vertices[i], p.vertices[i + 1]) for p in me.polygons for i in range(1, len(p.vertices) - 1)])
    return optimize_arrays(V0, E, F, weights, sleeve)


def optimize_arrays(V0, E, F, weights, sleeve=True):
    """Jak optimize_shoulder_weights, na tablicach: V0 (n×3), krawędzie E (m×2), trójkąty F (k×3)."""
    n = len(V0)
    out = [dict(w) for w in weights]
    for side, sign in (('Left', -1.0), ('Right', 1.0)):
        joint = np.array(J[side + 'UpperArm'][:])
        torso = ('Chest', 'UpperChest', 'Neck', side + 'Shoulder')
        is_arm = _arm_bones(side)
        tot = np.array([sum(w.values()) or 1.0 for w in weights])
        armw = np.array([sum(x for k, x in w.items() if is_arm(k)) for w in weights]) / tot
        dist = np.linalg.norm(V0 - joint, axis=1)
        on_side = (V0[:, 0] * sign) > 0
        cand = np.where(on_side & (dist < REGION))[0]
        # Ramię = wszystkie kości tej ręki (w pozach uczących łokieć prosty, więc jadą razem z UpperArm).
        free = np.array([i for i in cand
                         if sum(x for k, x in weights[i].items() if k not in torso and not is_arm(k)) / tot[i] < 0.02], int)
        if len(free) == 0:
            continue
        loc = -np.ones(n, int)
        loc[free] = np.arange(len(free))
        a0 = np.array([armw[i] * tot[i] / max(1e-9, armw[i] * tot[i] + sum(weights[i].get(k, 0.0) for k in torso))
                       for i in free])
        anchor = np.clip((dist[free] - 0.75 * REGION) / (0.25 * REGION), 0, 1) ** 2 * 50.0

        fset = np.zeros(n, bool)
        fset[free] = True
        Ef = E[fset[E].any(1)]
        L0 = np.linalg.norm(V0[Ef[:, 0]] - V0[Ef[:, 1]], axis=1)
        Es = E[fset[E].all(1)]
        Ff = F[fset[F].any(1)]
        NT = np.cross(V0[Ff[:, 1]] - V0[Ff[:, 0]], V0[Ff[:, 2]] - V0[Ff[:, 0]])
        AT = np.maximum(np.linalg.norm(NT, axis=1), 1e-12)
        nT = NT / AT[:, None]

        rest_dir = np.array([sign, 0.0, 0.0])
        poses = []
        for az in AZIMUTHS:
            for el in ELEVATIONS:
                d = _direction(az, el, sign)
                R = _rotation_between(rest_dir, d)
                Rh = _rotation_between(rest_dir, _slerp_dir(rest_dir, d, SLEEVE_SHARE))
                movers = [R, Rh] if sleeve else [R]
                poses.append([(Q, (V0 - joint) @ Q.T + joint - V0) for Q in movers])  # przesunięcie przy pełnej wadze kości
        K = len(poses[0])
        A0 = np.zeros((len(free), K))
        A0[:, 0] = a0
        A = A0.copy()
        m1 = np.zeros_like(A)
        m2 = np.zeros_like(A)
        for it in range(ITERS):
            grad = np.zeros_like(A)
            AW = np.zeros((n, K))
            AW[:, 0] = armw
            AW[free] = A
            for movers in poses:
                P = V0 + sum(D * AW[:, k:k + 1] for k, (_, D) in enumerate(movers))
                # krawędzie
                e = P[Ef[:, 0]] - P[Ef[:, 1]]
                L = np.maximum(np.linalg.norm(e, axis=1), 1e-12)
                ge = (2 * (L / L0 - 1) / L0 / L)[:, None] * e
                # odwrócenie ścian: normalna obrócona średnimi udziałami kości
                AB = AW[Ff].mean(1)
                t = (1 - AB.sum(1, keepdims=True)) * nT + sum(AB[:, k:k + 1] * (nT @ Q.T) for k, (Q, _) in enumerate(movers))
                t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12)
                e1 = P[Ff[:, 1]] - P[Ff[:, 0]]
                e2 = P[Ff[:, 2]] - P[Ff[:, 0]]
                f = (np.cross(e1, e2) * t).sum(1) / AT
                dE = -2 * LAM_FLIP * np.maximum(MARGIN - f, 0) / AT
                d1 = np.cross(e2, t)
                d2 = np.cross(t, e1)
                for kk, (_, D) in enumerate(movers):
                    for k, sg in ((0, 1.0), (1, -1.0)):
                        vi = Ef[:, k]
                        m = loc[vi] >= 0
                        np.add.at(grad[:, kk], loc[vi[m]], sg * (ge[m] * D[vi[m]]).sum(1))
                    for k, dk in ((0, -(d1 + d2)), (1, d1), (2, d2)):
                        vi = Ff[:, k]
                        m = loc[vi] >= 0
                        np.add.at(grad[:, kk], loc[vi[m]], dE[m] * (dk[m] * D[vi[m]]).sum(1))
            grad /= len(poses)
            ds = A[loc[Es[:, 0]]] - A[loc[Es[:, 1]]]
            np.add.at(grad, loc[Es[:, 0]], 2 * LAM_SMOOTH * ds)
            np.add.at(grad, loc[Es[:, 1]], -2 * LAM_SMOOTH * ds)
            grad += 2 * (LAM_KEEP + anchor)[:, None] * (A - A0)
            m1 = 0.9 * m1 + 0.1 * grad
            m2 = 0.999 * m2 + 0.001 * grad ** 2
            A = np.clip(A - LR * (m1 / (1 - 0.9 ** (it + 1))) / (np.sqrt(m2 / (1 - 0.999 ** (it + 1))) + 1e-8), 0.0, 1.0)
            over = A.sum(1, keepdims=True)
            A = np.where(over > 1.0, A / np.maximum(over, 1e-12), A)
        a = A[:, 0]
        sl = A[:, 1] if K > 1 else np.zeros(len(free))
        # Kontrola modelu: najgorsze rozciągnięcie krawędzi w pozach uczących.
        AW = np.zeros((n, K))
        AW[:, 0] = armw
        AW[free] = A
        worst = 0.0
        for movers in poses:
            P = V0 + sum(D * AW[:, k:k + 1] for k, (_, D) in enumerate(movers))
            rr = np.linalg.norm(P[Ef[:, 0]] - P[Ef[:, 1]], axis=1) / L0
            if rr.max() > worst:
                worst = float(rr.max()); we = Ef[rr.argmax()]
        print('pacha', side, 'model: maks. rozciągnięcie w pozach uczących', round(worst, 3))
        if DEBUG:
            for v in we:
                print('   ', v, V0[v].round(3), 'free', loc[v] >= 0, AW[v].round(3), 'armw0', round(armw[v], 3))

        changed = 0
        for j, i in enumerate(free):
            w = weights[i]
            arm = [k for k in w if is_arm(k)]
            rest = sum(x for k, x in w.items() if k not in torso and k not in arm)
            core = tot[i] - rest
            tw = [w.get(k, 0.0) for k in torso]
            ts = sum(tw)
            tw = [x / ts for x in tw] if ts > 1e-6 else [0.0, 0.5, 0.0, 0.5]
            aw_ = [w.get(k, 0.0) for k in arm]
            asum = sum(aw_)
            if asum <= 1e-6:
                arm, aw_, asum = [side + 'UpperArm', side + 'UpperArmTwist'], [0.5, 0.5], 1.0
            aw_ = [x / asum for x in aw_]
            nw = {k: x for k, x in w.items() if k not in torso and k not in arm}
            for k, x in zip(torso, tw):
                if x * (1 - a[j] - sl[j]) > 0:
                    nw[k] = core * x * (1 - a[j] - sl[j])
            if sl[j] > 1e-4:
                nw[side + 'SleeveRoot'] = core * sl[j]
            for k, x in zip(arm, aw_):
                if x * a[j] > 0:
                    nw[k] = core * x * a[j]
            out[i] = nw
            changed += abs(a[j] - a0[j]) > 0.01
        print('pacha', side, 'wierzchołki', len(free), 'zmienione', changed, 'średnia |Δ udziału ramienia|',
              round(float(np.abs(a - a0).mean()), 3), 'z kością rękawu > 0,05:', int((sl > 0.05).sum()),
              'maks. udział rękawu', round(float(sl.max()), 3))
    return out
