# Etap 0: fundament — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Projekt Unity 6.6 (URP, Input System, Animation Rigging), który jednym poleceniem z menu buduje scenę testową z manekinem i nakładką debugową.

**Architecture:** Scena i manekin są generowane skryptami edytora z danych (stałe w `TestGymLayout`, definicje kości w `MannequinBuilder`), więc da się je odtworzyć i testować. Kod runtime w asemblacji `Strefa.Runtime`, edytor w `Strefa.Editor`, testy EditMode w `Strefa.Tests.EditMode`.

**Tech Stack:** Unity 6.6, URP, Input System, Animation Rigging, Unity Test Framework (NUnit).

**Spec:** dokument „Demo FPS — projekt techniczny (greybox)” (Claude Docs), sekcje „Architektura” i „Scena testowa i etapy dema”.

## Global Constraints

- Jedna postać, jedna kamera; kamera NIE jest dzieckiem kości głowy (sterowana kodem od etapu 1).
- Broń renderowana w świecie, bez kamery nakładkowej.
- Scena testowa: korytarze 0,8–3 m, drzwi i framugi, narożniki pod różnymi kątami, okna na różnych wysokościach, schody, rampy, niski strop, strzelnica z tarczami co 10 m.
- Sterowanie (ustalone): WSAD, kółko myszy = low ready / przed siebie / high ready, PPM = ADS, LPM = strzał, R = przeładowanie, lewy Alt = freelook (propozycja).

## Review Focus

- Projekt otwarty w Unity 6.6 bez URP przypisanego w Graphics: materiały mają spaść na shader zastępczy, nie różowy.
- Ponowne uruchomienie budowania sceny nadpisuje scenę i materiały bez duplikatów.
- Otwór w ścianie przy krawędzi ściany (x = 0 lub x = długość) nie tworzy kawałków o zerowej lub ujemnej szerokości.
- Nakładka debugowa bez klawiatury (Keyboard.current == null) nie rzuca wyjątków.
- Usunięcie nieistniejącej linii z nakładki nie rzuca wyjątku.

---

### Task 1: Szkielet projektu
**Files:** `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`, asmdef-y w `Assets/Strefa/{Runtime,Editor,Tests/EditMode}`.
- [ ] Manifest z URP, Input System, Animation Rigging, Test Framework.
- [ ] Weryfikacja: projekt otwiera się w Unity 6.6 w trybie batch bez błędów kompilacji.

### Task 2: Nakładka debugowa
**Files:** `Runtime/Debugging/DebugLineStore.cs`, `Runtime/Debugging/DebugOverlay.cs`, `Tests/EditMode/DebugLineStoreTests.cs`.
**Produces:** `DebugOverlay.SetLine(string key, string value)`, `DebugOverlay.RemoveLine(string key)`; `DebugLineStore.Set/Remove/Lines` (kolejność wstawiania, aktualizacja w miejscu).
- [ ] Testy: `Set_NewKey_AppendsInOrder`, `Set_ExistingKey_UpdatesInPlace`, `Remove_MissingKey_DoesNotThrow`.
- [ ] F3 przełącza widoczność; FPS zawsze w pierwszej linii.

### Task 3: Ściany z otworami
**Files:** `Editor/Building/WallBuilder.cs`, `Tests/EditMode/WallBuilderTests.cs`.
**Produces:** `WallBuilder.Pieces(float length, float height, IReadOnlyList<Opening> openings) -> List<Rect>` (prostokąty w płaszczyźnie X-Y ściany).
- [ ] Testy: `NoOpenings_SinglePiece`, `Door_ProducesLeftRightAndLintel`, `Window_ProducesSillPiece`, `OpeningAtEdge_NoZeroWidthPieces`, `PiecesNeverOverlapOpenings`.

### Task 4: Manekin
**Files:** `Editor/Building/MannequinBuilder.cs`, `Tests/EditMode/MannequinBuilderTests.cs`.
**Produces:** `MannequinBuilder.Build(Material mat) -> GameObject` z kośćmi o nazwach `HumanBodyBones` i dzieckiem `CameraRoot` na wysokości oka 1,72 m.
- [ ] Testy: `AllRequiredBonesExist`, `HeadHeight_InHumanRange` (1,55–1,75 m), `CameraRoot_AtEyeHeight_NotUnderHead`, `Arms_AreSymmetric`.

### Task 5: Scena testowa
**Files:** `Editor/Building/TestGymLayout.cs`, `Editor/Building/TestGymBuilder.cs`, `Editor/ProjectSetup.cs`, `Tests/EditMode/TestGymLayoutTests.cs`.
**Produces:** menu `Strefa/Zbuduj scenę testową` → `Assets/Strefa/Scenes/TestGym.unity`; menu `Strefa/Konfiguruj projekt`.
- [ ] Testy: `CorridorWidths_Span08To3m`, `RangeTargets_Every10m`, `CornerAngles_IncludeAcuteRightObtuse`.
- [ ] Weryfikacja na urządzeniu: wszystkie testy EditMode zielone w batch mode.
