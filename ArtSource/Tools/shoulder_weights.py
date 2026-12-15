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


def _arm_bones(side):
    fingers = ('Thumb', 'Index', 'Middle', 'Ring', 'Little')
    return lambda n: n.startswith(side) and (n[len(side):] in ('UpperArm', 'UpperArmTwist', 'LowerArm', 'LowerArmTwist', 'Hand')
                                              or any(f in n for f in fingers))


def optimize_shoulder_weights(me, weights):
    """me: siatka w T-pozie (układ szkieletu), weights: lista słowników kość → waga (bez obcięcia do 4).
    Zwraca nową listę słowników (te same klucze plus ewentualnie grupy tułowia), nieznormalizowanych do 4 kości."""
    n = len(me.vertices)
    V0 = np.array([v.co[:] for v in me.vertices])
    E = np.array([e.vertices[:] for e in me.edges])
    F = np.array([(p.vertices[0], p.vertices[i], p.vertices[i + 1]) for p in me.polygons for i in range(1, len(p.vertices) - 1)])
    out = [dict(w) for w in weights]
    for side, sign in (('Left', -1.0), ('Right', 1.0)):
        joint = np.array(J[side + 'UpperArm'][:])
        torso = ('Chest', 'UpperChest', 'Neck', side + 'Shoulder')
        arm = (side + 'UpperArm', side + 'UpperArmTwist')
        is_arm = _arm_bones(side)
        tot = np.array([sum(w.values()) or 1.0 for w in weights])
        armw = np.array([sum(x for k, x in w.items() if is_arm(k)) for w in weights]) / tot
        dist = np.linalg.norm(V0 - joint, axis=1)
        on_side = (V0[:, 0] * sign) > 0
        cand = np.where(on_side & (dist < REGION))[0]
        free = np.array([i for i in cand
                         if sum(x for k, x in weights[i].items() if k not in torso and k not in arm) / tot[i] < 0.02], int)
        if len(free) == 0:
            continue
        loc = -np.ones(n, int)
        loc[free] = np.arange(len(free))
        a0 = np.array([sum(weights[i].get(k, 0.0) for k in arm) / max(1e-9, sum(weights[i].get(k, 0.0) for k in torso + arm))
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
        Rs = [_rotation_between(rest_dir, _direction(az, el, sign)) for az in AZIMUTHS for el in ELEVATIONS]
        Ds = [(V0 - joint) @ R.T + joint - V0 for R in Rs]  # przesunięcie przy pełnej wadze ramienia

        a = a0.copy()
        m1 = np.zeros_like(a)
        m2 = np.zeros_like(a)
        for it in range(ITERS):
            grad = np.zeros_like(a)
            aw = armw.copy()
            aw[free] = a
            for R, D in zip(Rs, Ds):
                P = V0 + D * aw[:, None]
                # krawędzie
                e = P[Ef[:, 0]] - P[Ef[:, 1]]
                L = np.maximum(np.linalg.norm(e, axis=1), 1e-12)
                ge = (2 * (L / L0 - 1) / L0 / L)[:, None] * e
                for k, sg in ((0, 1.0), (1, -1.0)):
                    vi = Ef[:, k]
                    m = loc[vi] >= 0
                    np.add.at(grad, loc[vi[m]], sg * (ge[m] * D[vi[m]]).sum(1))
                # odwrócenie ścian
                ab = aw[Ff].mean(1)[:, None]
                t = (1 - ab) * nT + ab * (nT @ R.T)
                t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12)
                e1 = P[Ff[:, 1]] - P[Ff[:, 0]]
                e2 = P[Ff[:, 2]] - P[Ff[:, 0]]
                f = (np.cross(e1, e2) * t).sum(1) / AT
                dE = -2 * LAM_FLIP * np.maximum(MARGIN - f, 0) / AT
                d1 = np.cross(e2, t)
                d2 = np.cross(t, e1)
                for k, dk in ((0, -(d1 + d2)), (1, d1), (2, d2)):
                    vi = Ff[:, k]
                    m = loc[vi] >= 0
                    np.add.at(grad, loc[vi[m]], dE[m] * (dk[m] * D[vi[m]]).sum(1))
            grad /= len(Rs)
            ds = a[loc[Es[:, 0]]] - a[loc[Es[:, 1]]]
            np.add.at(grad, loc[Es[:, 0]], 2 * LAM_SMOOTH * ds)
            np.add.at(grad, loc[Es[:, 1]], -2 * LAM_SMOOTH * ds)
            grad += 2 * (LAM_KEEP + anchor) * (a - a0)
            m1 = 0.9 * m1 + 0.1 * grad
            m2 = 0.999 * m2 + 0.001 * grad ** 2
            a = np.clip(a - LR * (m1 / (1 - 0.9 ** (it + 1))) / (np.sqrt(m2 / (1 - 0.999 ** (it + 1))) + 1e-8), 0.0, 1.0)

        changed = 0
        for j, i in enumerate(free):
            w = weights[i]
            rest = sum(x for k, x in w.items() if k not in torso and k not in arm)
            core = tot[i] - rest
            tw = [w.get(k, 0.0) for k in torso]
            ts = sum(tw)
            tw = [x / ts for x in tw] if ts > 1e-6 else [0.0, 0.5, 0.0, 0.5]
            aw_ = [w.get(k, 0.0) for k in arm]
            asum = sum(aw_)
            aw_ = [x / asum for x in aw_] if asum > 1e-6 else [0.5, 0.5]
            nw = {k: x for k, x in w.items() if k not in torso and k not in arm}
            for k, x in zip(torso, tw):
                if x * (1 - a[j]) > 0:
                    nw[k] = core * x * (1 - a[j])
            for k, x in zip(arm, aw_):
                if x * a[j] > 0:
                    nw[k] = core * x * a[j]
            out[i] = nw
            changed += abs(a[j] - a0[j]) > 0.01
        print('pacha', side, 'wierzchołki', len(free), 'zmienione', changed, 'średnia |Δ udziału ramienia|',
              round(float(np.abs(a - a0).mean()), 3))
    return out
