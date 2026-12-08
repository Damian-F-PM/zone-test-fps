# Rig postaci

## Stan
- **Szkielet** (`Strefa.Body.SkeletonLayout`): 52 kości Unity Humanoid (4 kręgi, obojczyki, ręce, nogi, palce po 3 człony), T-poza, przód = +Z. Ten sam układ dla edytora (`MannequinBuilder`) i gry.
- **Kinematyka:** drzewo łańcuchów z osobnym celem dla każdego efektora, nie jeden łańcuch z jednym TCP. Ręka ma 7 osi (bark 3, łokieć 1, nadgarstek 3); nadmiarowy obrót łokcia rozstrzyga biegun (`TwoBoneIK`, punkty `*ElbowHint`). Kręgosłup ma wagi i limity (`BodyLimits`, `SpineSolver`). Dwie ręce na broni: prawa trzyma broń, lewa dostaje cel na łożu, więc pętla zamknięta nie powstaje.
- **Wymiary postaci** (`BodyProportions`, metry jak w CAD): długość tułowia, szerokość i głębokość klatki, rozstaw bioder i barków, szyja, głowa, ramię, przedramię, udo, podudzie, grubość rąk i nóg (×), dłoń i stopa (×). Domyślne = manekin 1:1 (wzrost 1,85 m).
- **Kości kształtu:** każda kość ma dziecko `<Kość>_Shape` z osią Y wzdłuż odcinka (X = szerokość, Z = głębokość). Siatki (ciało, ubrania, kamizelki, powłoki warstw) są skórowane na kształtach, z bindpose z T-pozy 1:1. Skala kształtu rozciąga odcinek siatki, a nie przechodzi na kości potomne. Stawy dzieci przesuwają się tym samym przekształceniem, więc siatka i szkielet zawsze się zgadzają. Stopy zostają na podłodze (biodra przesuwane o różnicę).
- **W grze:** `BodyShape` na graczu nakłada wymiary z presetu `Assets/Strefa/Settings/Body/BodyProportions_Player.asset` (`BodyProportionsPreset`). Zmiana w inspektorze presetu albo komponentu przelicza postać od razu, także w trakcie gry, a zmiany w presecie zostają po wyjściu z trybu gry i przeżywają przebudowę sceny.
- **Dłonie** (`HandPose`, `FingerRig`): zgięcie 3 członów, rozstaw palców (odwiedzenie w knykciu, + od palca środkowego) i skręt kciuka (opozycja). Pozy są assetami (`HandPosePreset`) w `Assets/Strefa/Settings/Body/Hands/`: `Right_PistolGrip`, `Left_Handguard`, `Left_Foregrip` (gdy `WeaponRig.LeftGripIsForegrip`). Edytowalne w inspektorze także w trakcie gry; puste pola solvera = pozy z kodu.
- **Owijanie chwytu:** palce z flagą `Wrap` zginają się do walca chwytu przyłożonego do wnętrza dłoni (oś wzdłuż knykci). Zgięcie z pozy jest kształtem, a jego skalę dobiera bisekcja do kontaktu opuszki lub członu z powierzchnią (promień opuszki 9 mm). Promienie chwytów są w `WeaponRig` (`RightGripRadius` 16 mm, `HandguardRadius` 21 mm, `ForegripRadius` 15 mm). Wskazujący prawej dłoni (spust) i kciuk lewej (wzdłuż boku łoża) nie owijają. Przełącznik `wrapGrips` w solverze.
- **Drzewko „rig → ubrania → szpej”:** ubrania i kamizelki idą za wymiarami same (te same kształty). Szpej sztywny (ładownice, plecak) jest przypięty do stawów, więc przesuwa się ze stawem, ale nie rośnie z grubością.

## Kluczowe klasy
`SkeletonLayout`, `BodyProportions`, `BodyProportionsPreset`, `BodyShape` (Runtime/Body); `MannequinBuilder.ShapeBones` / `SkinBone`, `BodyMeshBinder` (wiąże na kształty), `PlayerBuilder.GetOrCreateProportionsPreset`.

## Otwarte kwestie
- Avatar Humanoid w scenie testowej jest z wymiarów domyślnych (tylko mapowanie kości; klipów jeszcze nie ma).
- `BodyRigController` zapamiętuje biodra przy starcie: zmiana długości nóg w trakcie gry nie przelicza leżenia do restartu.
- Rozmieszczenie ładownic nie idzie za grubością tułowia.
- Walec chwytu jest liczony od dłoni, nie od siatki broni: promienie trzeba ustawić per broń (arsenał ma na razie domyślne).
- Dalej: ruch nóg (IK do podłoża, krok), nagrania póz z Questa 3.
