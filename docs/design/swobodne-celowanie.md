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

## Kluczowe klasy
- `FreeAimSolver`, `FreeAimSettings`, `FreeAimState` (`Runtime/Player/FreeAim.cs`): model bez MonoBehaviour, testy `FreeAimSolverTests`.
- `LookController`: przepuszcza ruch myszy przez solver (poza freelookiem), parametry w inspektorze gracza. `LookState.WeaponOffset` / `WeaponRotation`: kierunek broni.
- `WeaponHandler`: co klatkę podaje ADS, „broń w górze” (`RaisedWeight`) i masę broni; kolizja lufy liczona w kierunku broni.
- `FirstPersonBodySolver`: poza broni i tułów z `WeaponRotation`.

## Otwarte kwestie
- Strojenie stref i bezwładności na żywo (np. w panelu F1).
- Kołysanie od chodu na broni zamiast na kamerze, odchylenie broni przy zatrzymaniu.
