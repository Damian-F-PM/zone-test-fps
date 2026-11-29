# Etap 2 (wersja 2): broń w dłoniach, kolba w dołku, pełne IK — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Funkcja 3 (low/high ready) na docelowym łańcuchu od ciała: szkielet Humanoid z palcami, tułów i głowa skręcane w limitach, kolba w dołku strzeleckim, dłonie przez IK, obrót postaci po wyczerpaniu zakresu.

**Zmiana względem wersji 1 (uwagi Damiana, 29.11):** broń nie jest liczona od kamery. Kolba opiera się o dołek strzelecki przypięty do UpperChest; kamera siedzi w oczach głowy. Broń może przejść do samej prawej dłoni (waga), a lewa dłoń może puścić łoże (waga) — pod przeładowanie i zacięcia.

**Architecture:** `MannequinBuilder` (52 kości Humanoid + `BuildAvatar`), `LookController` (biodra, celowanie, wzrok), `BodyRigController` (nogi, przysiad, bujanie bioder; kolejność 50), `WeaponHandler` (pozy ready, sway, wagi zaczepienia), `FirstPersonBodySolver` (kolejność 100, LateUpdate): tułów → szyja/głowa → broń → `TwoBoneIK` rąk → palce (`FingerRig`, `HandPose`) → kamera.

## Global Constraints
- Limity: kręgosłup ±60° skrętu, +50°/−40° pochylenia (wagi 0,25/0,35/0,40); szyja+głowa ±75°/±60° (szyja 40%).
- Obrót postaci w miejscu po przekroczeniu 60° (= limit skrętu kręgosłupa).
- Szkielet: Unity Humanoid z palcami (52 kości), punkty jako dzieci kości Humanoid.
- Strzał tylko z „przed siebie” i przy pełnej wadze kolby w dołku i lewej dłoni.

## Review Focus
- Obie dłonie sięgają chwytów w każdej pozie (`Hands_CanReachGrips_InAllStances`).
- Celowanie poza zakres kręgosłupa (pitch 85°): broń dalej wskazuje cel, resztę biorą ramiona.
- Freelook (Alt) przy skręconym tułowiu: głowa w limitach, broń nie rusza się.
- Przejście waga kolby 1 → 0 i z powrotem bez skoku broni.
- Stary asset `Carbine_Greybox.asset` (pozy względem oka) usunięty, builder tworzy nowy.
