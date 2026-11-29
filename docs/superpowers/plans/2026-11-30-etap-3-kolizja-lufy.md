# Etap 3: długość broni przy ścianach — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Funkcja 4: lufa nie przenika geometrii; przy przeszkodzie broń się cofa, a przy większym wnikaniu przechodzi w low/high ready; z tłumikiem reaguje wcześniej.

**Architecture:** `WeaponCollision.Measure` (spherecast od dołka strzeleckiego wzdłuż kierunku celowania na długość broni, z cofniętym startem i pominięciem własnych colliderów) + `WeaponCollision.Decide` (czysta logika z histerezą). `WeaponHandler.UpdateCollision` co klatkę: wnikanie → cofnięcie (do 10 cm) albo wymuszona pozycja (low ready, jeśli jego droga wolna, inaczej high ready, inaczej low z pełnym cofnięciem); strzał zablokowany przy cofnięciu lub wymuszonej pozycji. `WeaponRig.Length` = odległość kolba → wylot, tłumik +15 cm (przełącznik w Inspectorze).

## Global Constraints
- Broń bez colliderów; kolizja wyłącznie przez sprawdzanie sferą (promień 4 cm).
- Wymuszona pozycja puszcza poniżej 50% MaxRetract; raz wybrana nie przeskakuje low ↔ high.
- Gracz może dalej sam wybrać low/high kółkiem; wymuszenie ma pierwszeństwo.

## Review Focus
- Wejście w korytarz 0,8 m bokiem: broń cofa się / opuszcza, nie przenika ścian.
- Framuga drzwi i róg: brak migotania pozycji (histereza).
- Tłumik włączony w trakcie gry: reakcja zaczyna się ~15 cm wcześniej.
- Ściana tuż przy klatce (start sfery w przeszkodzie): pełne wnikanie, nie „wolna droga”.
- Okno na wysokości parapetu 1,0 m: wybór low/high zależnie od tego, która droga jest wolna.
