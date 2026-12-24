# Sceny testowe

Pięć scen generowanych skryptami edytora (`Assets/Strefa/Editor/Building`), budowane razem jednym poleceniem
(**Strefa → Zbuduj scenę testową**, `TestGymBuilder.Build`; wymuszenie: `BuildForced`). Wspólny odcisk wejść
(`Generated/TestGym.fingerprint.txt`) dotyczy wszystkich pięciu: gdy brakuje którejkolwiek sceny albo zmienił się kod lub modele,
budują się wszystkie. Każdą można też zbudować osobno z menu Strefa (bez odcisku).

| Scena | Builder | Do czego | Co w niej jest |
| --- | --- | --- | --- |
| `TestGym` | `TestGymBuilder` | środowisko zintegrowane: wszystko naraz | wszystkie pokoje testowe, pełna zbrojownia, przebieralnia warstw (szafa z rzeczami z generatora ubrań i lustro, na lewo od zbrojowni), rusznikarz, piwnica ze stołem z opaskami, tor przeszkód, tor strzelecki 10–50 m i panel strojenia F1 (schowany, rozrzut na 20 m) |
| `Strzelnica` | `WeaponRangeBuilder` | pełna obsługa broni | tor 10 / 25 / 50 / 100 m ze śladami trafień, panel F1 otwarty (rozrzut na 25 m); stół strzelecki przed startem wykłada 5 pełnych magazynków do broni w rękach po każdej zmianie broni (`RangeMagazineTable`, niewzięte magazynki poprzedniej broni znikają); za plecami stojak ze wszystkimi broniami, skrzynia z oporządzeniem, skrzynka z amunicją i magazynkami do każdej broni, rusznikarz (prawo), stół z opaskami (lewo) |
| `TorPrzeszkod` | `ObstacleCourseSceneBuilder` | ruch ze sprzętem | tor przeszkód zaczyna się od startu gracza; za plecami szafa i lustro, skrzynia z kamizelkami i plecakami, stół MOLLE, skrzynka z magazynkami do M16 i rzeczami na troki; jedna broń: M16A2 |
| `Przeciwnicy` | `EnemySceneBuilder` | mechaniki z przeciwnikami | pokoje z przeciwnikami z TestGym blisko startu: od lewej pole starcia (dwa oddziały, morale), podwórko (trzy manekiny, szopa na klucz), korytarz pod ostrzałem (trafienie gracza, oględziny), plac (wartownik, dyrektor walki); na wprost, od z ≈ 90, pustkowie (oddziały poza bańką, na starcie wszystkie dalej niż 80 m); za plecami szafa, stojak z bronią, skrzynia z oporządzeniem i skrzynka (wytrych, opatrunki, magazynki) |
| `Ubrania` | `ClothingSceneBuilder` | ubrania z wtyczki kroju na różnych sylwetkach | trzy manekiny z ciałem gracza (wysoka szczupła, przeciętna, niższa krępa) w trzech kompletach, przechodzące przez siedem póz (`OutfitPoses`); wymiary sylwetek do zmiany w `Settings/Body/BodyProportions_*.asset`; za plecami szafa, lustro (kategoria „Nowy krój”) i skrzynia z oporządzeniem |

## Wspólne klocki

`TestSceneKit` trzyma wszystko, co występuje w więcej niż jednej scenie, żeby sceny się nie rozjeżdżały:
`NewScene` (światło, materiały greyboxu), `SaveScene` (nakładka debugowa, Build Settings), `BuildRangeLane` (tor strzelecki),
`BuildObstacleCourse` (tor przeszkód, pola przeniesienia), `BuildArmory` (stanowiska zbrojowni wybierane flagami `ArmoryParts`,
każde ma stałe miejsce), `BuildStrapBench` (stół z opaskami), `CreatePlayer` (gracz z ranami), `AddTuningPanel` (F1).
Rusznikarz to nadal `GunsmithBuilder`. Pokoje z przeciwnikami budują funkcje `TestGymBuilder` (`BuildYard`, `BuildHitRoom`, `BuildSquare`, `BuildSkirmish`, `BuildWasteland`) z wejściem pokoju jako parametrem; scena `Przeciwnicy` stawia je w swoich miejscach (`EnemySceneBuilder`), a NavMesh zapisuje z przedrostkiem `Przeciwnicy_`, żeby nie nadpisać assetów TestGym. Wspólne są klocki budujące, a nie prefaby: sceny powstają wyłącznie z generatora,
więc ten sam kod daje ten sam wynik, a gracz (składany kodem z kilkudziesięciu komponentów) nie musi być prefabem.

Broń toru przeszkód (`Generated/Weapons/Rifle_M16_TorPrzeszkod.asset`) to kopia strojenia `Rifle_AR15.asset` z jedną
konfiguracją `preset_m16a2`, odświeżana przy każdej budowie (strojenie AR-15 przechodzi na M16 toru).

## Cienie

`Settings/URP_Pipeline.asset`, wspólne dla wszystkich scen: słońce rzuca cień do 50 m w czterech strefach (kaskadach), mapa 4096, miękkie krawędzie.
Jedna strefa z mapą 2048 dawała z bliska poszarpane plamki, np. pod dołem kurtki. Gdy zabraknie wydajności: najpierw mapa 2048, potem miękkie cienie.

## Otwarte kwestie

- Skróty szybkiego dostępu przejdą w osobnym PR (tryb ognia); sceny i napisy celowo ich nie wymieniają.
- Panel F1 w TestGym jest schowany, żeby nie zasłaniał innych pokoi.
