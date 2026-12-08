# Rig postaci

## Stan
- **Szkielet** (`Strefa.Body.SkeletonLayout`): 52 kości Unity Humanoid (4 kręgi, obojczyki, ręce, nogi, palce po 3 człony), T-poza, przód = +Z. Ten sam układ dla edytora (`MannequinBuilder`) i gry.
- **Kinematyka:** drzewo łańcuchów z osobnym celem dla każdego efektora, nie jeden łańcuch z jednym TCP. Ręka ma 7 osi (bark 3, łokieć 1, nadgarstek 3); nadmiarowy obrót łokcia rozstrzyga biegun (`TwoBoneIK`, punkty `*ElbowHint`). Kręgosłup ma wagi i limity (`BodyLimits`, `SpineSolver`). Dwie ręce na broni: prawa trzyma broń, lewa dostaje cel na łożu, więc pętla zamknięta nie powstaje.
- **Wymiary postaci** (`BodyProportions`, metry jak w CAD): długość tułowia, szerokość i głębokość klatki, rozstaw bioder i barków, szyja, głowa, ramię, przedramię, udo, podudzie, grubość rąk i nóg (×), dłoń i stopa (×). Domyślne = manekin 1:1 (wzrost 1,85 m).
- **Kości kształtu:** każda kość ma dziecko `<Kość>_Shape` z osią Y wzdłuż odcinka (X = szerokość, Z = głębokość). Siatki (ciało, ubrania, kamizelki, powłoki warstw) są skórowane na kształtach, z bindpose z T-pozy 1:1. Skala kształtu rozciąga odcinek siatki, a nie przechodzi na kości potomne. Stawy dzieci przesuwają się tym samym przekształceniem, więc siatka i szkielet zawsze się zgadzają. Stopy zostają na podłodze (biodra przesuwane o różnicę).
- **W grze:** `BodyShape` na graczu nakłada wymiary z presetu `Assets/Strefa/Settings/Body/BodyProportions_Player.asset` (`BodyProportionsPreset`). Zmiana w inspektorze presetu albo komponentu przelicza postać od razu, także w trakcie gry, a zmiany w presecie zostają po wyjściu z trybu gry i przeżywają przebudowę sceny.
- **Dłonie** (`HandPose`, `FingerRig`): zgięcie 3 członów, rozstaw palców (odwiedzenie w knykciu, + od palca środkowego) i skręt kciuka (opozycja). Pozy są assetami (`HandPosePreset`) w `Assets/Strefa/Settings/Body/Hands/`: `Right_PistolGrip`, `Left_Handguard`, `Left_Foregrip` (gdy `WeaponRig.LeftGripIsForegrip`). Edytowalne w inspektorze także w trakcie gry; puste pola solvera = pozy z kodu.
- **Owijanie chwytu:** palce z flagą `Wrap` zginają się do walca chwytu przyłożonego do wnętrza dłoni (oś wzdłuż knykci). Zgięcie z pozy jest kształtem, a jego skalę dobiera bisekcja do kontaktu opuszki lub członu z powierzchnią (promień opuszki 9 mm). Promienie chwytów są w `WeaponRig` (`RightGripRadius` 16 mm, `HandguardRadius` 21 mm, `ForegripRadius` 15 mm). Wskazujący prawej dłoni (spust) i kciuk lewej (wzdłuż boku łoża) nie owijają. Przełącznik `wrapGrips` w solverze.
- **Nogi** (`GaitModel` bez MonoBehaviour, `FootPlacement` na graczu, kolejność 60: po `BodyRigController`, przed solverem góry): stopa stoi na ziemi, dopóki ciało nie odjedzie od jej miejsca dalej niż próg (albo nie obróci się o 40°), wtedy przenosi się łukiem przed ciało z wyprzedzeniem prędkości (prędkość mierzona z przesunięcia ciała). Naraz w powietrzu najwyżej jedna stopa, kroki naprzemienne, po zatrzymaniu stopy dostawiają się do rozstawu. Ziemia z raycastu w dół (bez własnych zderzaczy), stopa ustawiona do normalnej. IK nóg (`TwoBoneIK`, kolano do przodu); miednica schodzi (do 0,25 m), gdy niższa stopa nie sięga (stopnie, zbocza), więc kamera idzie z nią. Przysiad: obniżenie bioder z `BodyRigController`, kolana zgina IK. W leżeniu i w powietrzu waga IK spada do zera. Ustawienia kroku w `FootPlacement.gait`.
- **Kości skrętu** (`ArmTwist`, kolejność 150, po solverach): `<Ramię>Twist` i `<Przedramię>Twist` są dziećmi kształtu ramienia i przedramienia (poza szkieletem Humanoid). Przedramię przy nadgarstku dostaje 60% skrętu dłoni (bez tego skręca się jak papierek od cukierka), ramię przy barku kontruje 50% skrętu ramienia względem obojczyka. Skręt liczy rozkład swing–twist (`ArmTwist.TwistAngle`). Wagi skrętu robi `fit_mpfb_body.py` (przedramię: płynnie od 20% długości do nadgarstka, ramię: od barku do 60% długości), ubrania dziedziczą je z ciała.
- **Ciało** (placeholder): MPFB 2, mężczyzna 1,85 m, ok. 18 tys. trójkątów + głowa ok. 9 tys. ([assety.md](assety.md)).
- **Drzewko „rig → ubrania → szpej”:** ubrania i kamizelki idą za wymiarami same (te same kształty). Szpej sztywny (ładownice, plecak) jest przypięty do stawów, więc przesuwa się ze stawem, ale nie rośnie z grubością.

## Kluczowe klasy
`SkeletonLayout`, `BodyProportions`, `BodyProportionsPreset`, `BodyShape`, `ArmTwist` (Runtime/Body); `MannequinBuilder.ShapeBones` / `SkinBone` / `AddArmTwist`, `BodyMeshBinder` (wiąże na kształty), `PlayerBuilder.GetOrCreateProportionsPreset`.

## Otwarte kwestie
- Tułów, szyja i głowa ciała MPFB nie są wciśnięte w odcinki manekina: szyja siatki zaczyna się ok. 6 cm wyżej niż staw `Neck` (1,61 vs 1,55 m), głowa podobnie. Głowa obraca się więc wokół nieco za niskiego punktu. Docelowo stawy `SkeletonLayout` z wymiarów ciała MPFB.
- Kości skrętu tylko w rękach; uda i podudzia bez skrętu.
- Avatar Humanoid w scenie testowej jest z wymiarów domyślnych (tylko mapowanie kości; klipów jeszcze nie ma).
- `BodyRigController` zapamiętuje biodra przy starcie: zmiana długości nóg w trakcie gry nie przelicza leżenia do restartu.
- Rozmieszczenie ładownic nie idzie za grubością tułowia.
- Walec chwytu jest liczony od dłoni, nie od siatki broni: promienie trzeba ustawić per broń (arsenał ma na razie domyślne).
- Krok nie gra jeszcze dźwięku (`FootstepNoise` liczy kroki osobno); `GaitModel.Steps` może go zasilić.
- Dalej: nagrania póz z Questa 3.
