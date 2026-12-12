# Statusy gracza i kołysanie broni (etap 1)

Pełny projekt z kolejnymi etapami: https://claude.ai/artifact/DfHmVT43DNNacigUcKpAkU

- `Runtime/Vitals`: `PlayerVitals` (komponent), `VitalsModel` (logika bez MonoBehaviour), `PlayerStatus` (abstrakcyjny komponent, `[SerializeReference, SubclassPicker]`), kanały `StatChannel` i modyfikatory z czasem trwania.
- Statusy: `HeartRateStatus`, `BreathHoldStatus`, `LongFatigueStatus`, `ArmFatigueStatus`. Wejście: `ExertionContext` (ruch, sprint taktyczny, masa niesiona / masa komfortowa 20 kg, moment broni, broń w górze, ADS).
- Broń: `WeaponSway` składa warstwy `SwayLayer` (oddech, puls, drżenie, opadanie, dryf) i złą pozycję strzelecką; `WeaponHandler.SetVitalsSway` dokłada odchyłkę do pozy, a mnożniki do szybkości ADS i powrotu po odrzucie.
- Kanały są zdefiniowane w kodzie (`VitalChannels`), nie jako assety: nowy kanał to jedno pole, bez generowania assetów.
- Sprint taktyczny: dwa razy Shift przy ruchu do przodu; broń w high ready, 6,5 m/s, cel tętna 185; kończy się po puszczeniu Shift, kucnięciu, celowaniu albo przy 178 BPM (ponownie od 163).

## Etap 2 (zmieniony): broń na prawym ramieniu

Zamiast symulacji pasa nośnego umownie: przy zdejmowaniu plecaka (B) postać przewiesza karabin na prawe ramię jak na klasycznym pasie dwupunktowym (kolba za barkiem, broń pionowo przy prawym boku tuż za ręką, lufą w dół; widać ją z przodu i z tyłu) i ma obie ręce wolne. Poza: `slungPosition` / `slungEuler` w `FirstPersonBodySolver`. Szybkie sięganie do kieszeni zostaje w low ready jedną ręką.

TODO: poprawić animację zdejmowania plecaka (mało immersyjna).

## Feeling broni (2026-12-08)

- Dwa chwyty zależne od zmęczenia długiego (przejście 0,6–0,8): wypoczęty (lewa dłoń dalej na łożu, pochylenie, większe wzmocnienia PID) i zmęczony (dłoń przy gnieździe magazynka, kolba nad dołkiem, wyprostowany). `SupportGrip`, pola Rested*/Tired* w `WeaponDefinition`.
- Odrzut jako układ dynamiczny (`WeaponRecoil`): wymuszenie strzału `RecoilForcing` (pęd z amunicji `AmmoRecoilTable` albo z definicji, impuls główny i wtórny od zamka), broń jako obiekt (masa, moment bezwładności, ramię osi lufy nad kolbą), trzy regulatory PID strzelca (tył, podrzut, bok). Ciało jeszcze nie reaguje (drugi obiekt PID, później).
- Strzelnica do strojenia: scena `Strzelnica` (`WeaponRangeBuilder`), panel `WeaponTuningPanel` (F1), osobne strojenie broni przez `WeaponDefinition.HandlingOverrides` (kopie w `Assets/Strefa/Tuning/Weapons`).
- Strojenie domyślne odrzutu (wspólne dla arsenału): `BoreHeight` 0,12 m (ramię razem z dźwignią strzelca, żeby pistolet miał ok. 1°, a strzelba ok. 5°), `GyrationRadius` 0,32 m, PID podrzutu (80, 0, 12), boku (67, 0, 10), tyłu (3000, 0, 200). Ki = 0: po strzale nie ma stałej siły, a całka dawała przeregulowanie do 60% i powrót > 1 s. Po strzale lufa wraca w ok. 0,45 s bez wahań, zmęczony chwyt (wzmocnienia ×0,5) podrzuca ok. 2,2× wyżej. Wyjątek: PKM zmęczony 13% przeregulowania i 0,9 s (ciężki). Test: `RecoilModelTests.DefinitionDefaults_ReturnWithoutOscillation`.

### Chwyt wypoczęty i zmęczony: położenie dłoni

`LongFatigueStatus` daje kanał `GripFatigue` (przejście przy zmęczeniu 0,6–0,8, `TiredGripRange`); `WeaponHandler.GripFatigue` dochodzi do niego w ok. 0,6 s. Pola w `WeaponDefinition` (jedna definicja dla AR-15 i całego arsenału, więc wartości są względne do punktów broni):

- **Wypoczęty:** lewa dłoń sięga do `RestedHandReach` (0,10 m) dalej po łożu, ale `SupportGrip.WorldPosition` skraca sięgnięcie do 99% długości ręki (solver podaje bark i długość ręki), więc dłoń nie zawisa w powietrzu. W praktyce: M16A2 +5,7 cm w ADS / +2,1 cm przed sobą, AK +1,2 cm w ADS (dłuższa kolba). Tułów pochylony o `RestedLean` (7°) przy broni w górze; mniejsze kołysanie, mocniejszy chwyt (`RestedGripGain`, wzmocnienia PID odrzutu), ADS ×1,1.
- **Zmęczony:** lewa dłoń przed gniazdem magazynka: `MagazineGrip` (środek magazynka) + `TiredHandOffset` (0, 0, 0,035), tuż przed magazynkiem, na wysokości chwytu na łożu (`SupportGrip.MaxTiredDrop/Rise`). Gniazdo liczy się tylko, gdy jest pod bronią między chwytami (`WeaponRig.HasMagazineWell`, ustawia `ModularWeapon`); inaczej (magazynek rurowy strzelby, dubeltówka, skrzynka z boku RPD/M60) dłoń cofa się o `TiredHandBack` (0,35) drogi do chwytu pistoletowego. Kolba `TiredStockOffset` nad dołkiem i bliżej ciała, tułów prosto.
- **Pistolety** (lewa dłoń < 12 cm przed prawą, `SupportGrip.PistolSpan`) i chwyt przedni: lewa dłoń bez zmian.
- Otwarte: przy strzelbach z pompką (R870, M590, M3, KS-23) i części długiej broni (SWD, PKM, Mosin, MP43) zwykły punkt chwytu na łożu jest poza zasięgiem ręki już bez tej zmiany (nakładka „Lewa dłoń: brak do chwytu” 4–26 cm); do poprawy w punktach chwytu arsenału albo w długości kolby.
