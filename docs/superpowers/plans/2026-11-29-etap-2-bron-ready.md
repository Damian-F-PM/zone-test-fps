# Etap 2: trzymanie broni, low/high ready — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Funkcja 3 z projektu: broń-box w dłoniach, pozycje low ready / przed siebie / high ready przełączane kółkiem myszy, dłonie przez Two Bone IK.

**Architecture:** `WeaponDefinition` (ScriptableObject: długość, pozy, parametry przejść i sway) + `WeaponRig` (punkty na modelu: chwyty, wylot, oko). `WeaponHandler` (kolejność 10) liczy pozę co klatkę: oko + kierunek celowania (nie kamery) + poza + sway + bujanie, i ustawia `WeaponHolder`. Dłonie: dwa `TwoBoneIKConstraint` w `BodyRig` po skręcie kręgosłupa, cele = chwyty broni, podpowiedzi łokci jadą z bronią.

**Spec:** „Demo FPS — projekt techniczny (greybox)”, wiersz 3 tabeli funkcji.

## Global Constraints
- Kółko w górę podnosi (low → przed siebie → high), w dół opuszcza; bez zawijania.
- Strzał tylko z pozycji „przed siebie” (`ReadyStanceLogic.CanFire`).
- Przejście poniżej 0,3 s; dłonie nie odklejają się od broni (zasięg ramienia ≥ odległość barku od chwytu).
- Broń bez colliderów (kolizja lufy to osobny spherecast w etapie 3).

## Review Focus
- Freelook nie porusza broni (broń idzie za celowaniem).
- Lewa ręka sięga łoża w każdej pozie (`Hands_CanReachGrips_InForwardPose`, ręcznie dla low/high).
- Szybkie kręcenie kółkiem nie przeskakuje poza zakres (`ScrollUp_AtHigh_StaysHigh`, `ScrollDown_AtLow_StaysLow`).
- Ponowne zbudowanie sceny nie nadpisuje strojonego assetu `Carbine_Greybox.asset`.
- Kucanie i chód: broń zostaje przy oku (anchor = CameraRoot).
