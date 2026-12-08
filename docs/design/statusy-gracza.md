# Statusy gracza i kołysanie broni (etap 1)

Pełny projekt z kolejnymi etapami: https://claude.ai/artifact/DfHmVT43DNNacigUcKpAkU

- `Runtime/Vitals`: `PlayerVitals` (komponent), `VitalsModel` (logika bez MonoBehaviour), `PlayerStatus` (abstrakcyjny komponent, `[SerializeReference, SubclassPicker]`), kanały `StatChannel` i modyfikatory z czasem trwania.
- Statusy: `HeartRateStatus`, `BreathHoldStatus`, `LongFatigueStatus`, `ArmFatigueStatus`. Wejście: `ExertionContext` (ruch, sprint taktyczny, masa niesiona / masa komfortowa 20 kg, moment broni, broń w górze, ADS).
- Broń: `WeaponSway` składa warstwy `SwayLayer` (oddech, puls, drżenie, opadanie, dryf) i złą pozycję strzelecką; `WeaponHandler.SetVitalsSway` dokłada odchyłkę do pozy, a mnożniki do szybkości ADS i powrotu po odrzucie.
- Kanały są zdefiniowane w kodzie (`VitalChannels`), nie jako assety: nowy kanał to jedno pole, bez generowania assetów.
- Sprint taktyczny: dwa razy Shift przy ruchu do przodu; broń w high ready, 6,5 m/s, cel tętna 185; kończy się po puszczeniu Shift, kucnięciu, celowaniu albo przy 178 BPM (ponownie od 163).

## Etap 2 (zmieniony): broń na prawym ramieniu

Zamiast symulacji pasa nośnego umownie: przy zdejmowaniu plecaka (B) postać przewiesza karabin na prawe ramię jak na klasycznym pasie dwupunktowym (stopka za barkiem, lufa w dół za prawym ramieniem) i ma obie ręce wolne. Poza: `slungPosition` / `slungEuler` w `FirstPersonBodySolver`. Szybkie sięganie do kieszeni zostaje w low ready jedną ręką.

TODO: poprawić animację zdejmowania plecaka (mało immersyjna).

## Feeling broni (2026-12-08)

- Dwa chwyty zależne od zmęczenia długiego (przejście 0,6–0,8): wypoczęty (lewa dłoń dalej na łożu, pochylenie, większe wzmocnienia PID) i zmęczony (dłoń przy gnieździe magazynka, kolba nad dołkiem, wyprostowany). `SupportGrip`, pola Rested*/Tired* w `WeaponDefinition`.
- Odrzut jako układ dynamiczny (`WeaponRecoil`): wymuszenie strzału `RecoilForcing` (pęd z amunicji `AmmoRecoilTable` albo z definicji, impuls główny i wtórny od zamka), broń jako obiekt (masa, moment bezwładności, ramię osi lufy nad kolbą), trzy regulatory PID strzelca (tył, podrzut, bok). Ciało jeszcze nie reaguje (drugi obiekt PID, później).
- Strzelnica do strojenia: scena `Strzelnica` (`WeaponRangeBuilder`), panel `WeaponTuningPanel` (F1), osobne strojenie broni przez `WeaponDefinition.HandlingOverrides` (kopie w `Assets/Strefa/Tuning/Weapons`).
