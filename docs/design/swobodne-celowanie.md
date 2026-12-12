# Swobodne celowanie (jak w Bodycam)

Domyślny sposób obsługi broni (decyzja Damiana, 12.12.2026). Klawisz **O** przełącza w locie na stare celowanie (broń zawsze w środku ekranu) i z powrotem. IK rąk bez zmian: ręce idą za bronią.

## Stan
- **Martwa strefa:** w elipsie ±10° (poziom) × ±6° (pion) mysz obraca samą broń, kamera stoi. Nadmiar ponad strefę obraca kamerę.
- **Bezwładność:** broń dochodzi do położenia myszy sprężyną (`FollowTime` 0,09 s przy 3,5 kg, dłużej dla cięższej broni, wykładnik masy 0,5). Przy szybkim obrocie zostaje za kamerą, najwyżej `MaxLag` 12° ponad strefę. Kołysanie od myszy z `WeaponHandler` jest wtedy wyłączone (byłoby podwójne).
- **Celowanie przez przyrządy:** strefa kurczy się do ±1,5° × ±1°; nadmiar idzie w kamerę, więc obraz dochodzi do broni i punkt celowania zostaje. Przyrządy nie stoją idealnie w środku ekranu.
- **Mysz stoi:** kamera powoli dochodzi do broni (`ViewCatchUp` 0,5/s, punkt celowania zostaje). Alternatywa jak opisują gracze Bodycam: broń wraca na środek ekranu (`WeaponRecenter`, domyślnie 0).
- **Broń opuszczona** (low/high ready, pas, jedna dłoń, w tym sięganie do kieszeni i przedmiot w drugiej ręce, oglądanie przedmiotu): strefa zerowa, broń wraca w oś widoku.
- Tułów (barki i dołek strzelecki) idzie za bronią, głowa i kamera za osią widoku. Strzał leci z lufy wzdłuż przyrządów (`WeaponShooter`), więc trafia tam, gdzie celuje broń. Bez celownika na ekranie.
- Nakładka F3: linia „Swobodne celowanie (O)” z odchyłką broni od środka ekranu.

- **Postawa strzelecka** (`PostureSettings` w `FirstPersonBodySolver`, model `PostureMath`): z bronią w górze tułów pochyla się do przodu o 6° ponad pochylenie z wypoczętego chwytu, a przy patrzeniu w dół jeszcze o 12° (pełne przy 45° w dół), bez limitu pochylenia kręgosłupa (ciężar na przedniej nodze): bliski cel niżej od gracza (2 m przed, 1 m niżej) jest w zasięgu przyrządów. Postawa skośna 30° (lewy bark do przodu), prawy łokieć przy boku (biegun łokcia `TuckedRightElbow`).
- **Patrzenie w dół:** od 35° w dół oko wysuwa się przed klatkę (głowa schyla się do przodu), do 12 cm przy 80° (`PostureMath.EyeForward`; w ADS bez wysunięcia), więc widać przód kamizelki, nogi i stopy, a nie wnętrze modelu nad kołnierzem. Reguła z danych (kąt → wysunięcie), bez ukrywania części ciała. Tułów przy patrzeniu w dół prostuje się, stopy stoją na szerokość barków (zob. `rig-postaci.md`).
- **Broń nie wchodzi w ciało:** poza celowaniem i pasem broń jest odsuwana do przodu tułowia tak, żeby żaden jej punkt nie był w ciele ani oporządzeniu (`TorsoOutline`, `TorsoClearanceSettings` w `FirstPersonBodySolver`). Obrys: trójkąty siatek tułowia (wierzchołki z wagą kości bioder/kręgosłupa/klatki; bez rąk, głowy i nóg), ubrania, kamizelki i ładownic, rzutowane na siatkę 4 cm w płaszczyźnie bok–pion tułowia (przód i tył w każdej komórce), liczony od nowa tylko po zmianie rendererów (zmiana oporządzenia); punkty broni (do 400 wierzchołków) po zmianie broni. Kolba w dołku może dotykać ciała (`StockZone` 12 cm), ale nie wchodzić głębiej niż dołek. Zapas `Clearance` 2,5 cm. Bez strojenia per broń; sprawdzone na M16A2, AK-74, MP5 i Remington 870 (zrzuty `low_ready_*`).
- **PPM ma pierwszeństwo nad postawami** (`ReadyStanceLogic.Effective`): z low/high ready, z postawy narzuconej przez inny system (kieszenie, przedramię) i ze sprintu taktycznego broń od razu idzie do celowania, o ile obie dłonie są na broni; przeszkoda przed lufą dalej wygrywa.
- **Tryby postaw: walka i patrol** (`CombatModeModel`, `CombatModeSettings` w `WeaponHandler`), automatycznie: PPM przełącza w walkę, po 30 s (`PatrolAfter`) bez strzału i bez celowania tryb przechodzi w patrol; start w patrolu. Strzał z biodra w patrolu trybu nie zmienia. Walka = dotychczasowe postawy. Patrol (`WeaponCarry`): low ready → compressed low ready (broń przyciągnięta do klatki obiema rękami, lufą w dół; celowanie ×1,4 szybciej), przed siebie → broń przy biodrze (`WeaponDefinition.HipPose`: strzał z biodra, kołysanie lufy ×2,5, celowanie ×1,8 szybciej – najszybciej, bez obciążenia rąk jak przy broni w górze i bez pochylenia strzeleckiego), high ready wybrane kółkiem → karabin na prawe ramię (żądanie pasa w `HandsModel`, ręce wolne; PPM zdejmuje go do celowania). Czynności na dwie ręce działają jak dotąd (broń na pas). Tryb i noszenie tylko w nakładce F3 („Tryb postaw”), bez HUD-u. Pomiary (batch): celowanie z low/forward/high ready 0,18 s, z compressed 0,13 s, z biodra 0,10 s, z ramienia 0,57 s.

## Kluczowe klasy
- `FreeAimSolver`, `FreeAimSettings`, `FreeAimState` (`Runtime/Player/FreeAim.cs`): model bez MonoBehaviour, testy `FreeAimSolverTests`.
- `LookController`: przepuszcza ruch myszy przez solver (poza freelookiem), parametry w inspektorze gracza. `LookState.WeaponOffset` / `WeaponRotation`: kierunek broni.
- `WeaponHandler`: co klatkę podaje ADS, „broń w górze” (`RaisedWeight`) i masę broni; kolizja lufy liczona w kierunku broni.
- `FirstPersonBodySolver`: poza broni i tułów z `WeaponRotation`.
- `CombatModeModel`, `WeaponCarry` (`Runtime/Weapons/CombatMode.cs`), testy `CombatModeTests`; pozy `WeaponDefinition.CompressedLowReadyPose`, `HipPose`, `PoseFor(WeaponCarry)`.
- `PostureMath`, `PostureSettings` (`Runtime/Body/PostureMath.cs`): pochylenie do przodu i wysunięcie oka przy patrzeniu w dół; `ReadyStanceLogic.Effective`: pierwszeństwo PPM. Testy `PostureMathTests`, `ReadyStanceTests`. Zrzuty kontrolne (batch, poza repo): `C:\claude\zrzuty_postawy` (`przed_*` / `po_*`, `patrol_*`, pomiary w `pomiary_*.txt`).

## Otwarte kwestie
- Strojenie stref i bezwładności na żywo (np. w panelu F1).
- Kołysanie od chodu na broni zamiast na kamerze, odchylenie broni przy zatrzymaniu.
