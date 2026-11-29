# Etap 1: chodzenie i wolny obrót głowy — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Funkcje 1 i 2 z projektu: ruch WSAD (bieg, kucanie) oraz trzy niezależne osie: ciało, celowanie, kamera (freelook).

**Architecture:** Czysta logika w `LookSolver` i `MotorMath` (testy EditMode), komponenty `PlayerInputReader` → `LookController` (kolejność -50) → `PlayerMotor` → `BodyRigController`. Kamera sterowana kodem; kręgosłup, szyja i głowa skręcane przez `MultiAimConstraint` do celu przed kamerą.

**Spec:** „Demo FPS — projekt techniczny (greybox)”, wiersze 1 i 2 tabeli funkcji.

## Global Constraints
- Freelook: lewy Alt przytrzymany, limit ±100° poziomo, ±70° pionowo, łączny pitch ≤ 85°.
- Obrót ciała w miejscu po przekroczeniu 60° między ciałem a celowaniem; w ruchu ciało dogania celowanie 360°/s.
- Prędkości: chód 2,5 m/s, bieg 5 m/s (tylko do przodu), kucanie 1,3 m/s; wysokość 1,8 / 1,2 m, oko 1,72 / 1,12 m.
- Bieg: lewy Shift; kucanie: C (przełącznik); nie da się wstać pod niskim stropem.

## Review Focus
- Przejście kąta przez ±180° nie powoduje skoku ciała ani kamery (`Yaw_WrapsAround`).
- Freelook przy celowaniu mocno w górę nie przekracza 85° (`Freelook_TotalPitchNeverExceedsMax`).
- Kucanie pod stropem 1,4 m i próba wstania: postać zostaje w przysiadzie (test ręczny w tunelu).
- Kursor niezablokowany: mysz nie obraca kamery (LPM blokuje, Escape zwalnia).
- Schody 18 cm i rampy do 30°: wejście bez zacinania (test ręczny).

### Task 1: Logika osi — `LookSettings`, `LookState`, `LookSolver.Step(ref LookState, Vector2, bool freelook, bool moving, float dt, LookSettings)`; testy `LookSolverTests` (9).
### Task 2: Ruch — `MotorSettings`, `MotorMath.TargetSpeed(...)`, `PlayerMotor`; testy `MotorMathTests` (5).
### Task 3: Wejście i kamera — `PlayerInputReader`, `LookController`.
### Task 4: Ciało — `BodyRigController`, `PlayerBuilder` (Animator, RigBuilder, 4× MultiAimConstraint); testy `PlayerBuilderTests` (3).
### Task 5: Weryfikacja w Unity 6.6: testy EditMode zielone, scena przebudowana.
