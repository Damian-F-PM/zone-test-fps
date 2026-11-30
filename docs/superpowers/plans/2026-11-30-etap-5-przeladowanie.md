# Etap 5: przeładowanie (R)

## Cel
R przeładowuje broń ruchem całego ciała: kolba schodzi z ramienia (broń w prawej dłoni), lewa dłoń puszcza łoże i robi swoją robotę na magazynku, ładownicy i zamku, potem broń wraca do dołka.

## Amunicja (`WeaponAmmo`)
Naboje w magazynku + nabój w komorze (30+1). Strzał zużywa nabój z komory i dosyła kolejny. Pusta komora = „klik”, strzał się nie odbywa. Na razie bez limitu magazynków w ładownicy.

## Sekwencje (`ReloadPlan`)
- **Z zatrzymaniem** (w magazynku są naboje): kolba z ramienia i dłoń do magazynka → wyjęcie → do ładownicy → wymiana w ładownicy → do broni → wpięcie → kolba do ramienia. Ok. 2,1 s.
- **Z pustego**: kolba z ramienia, magazynek wypada (fizyka, znika po 20 s), dłoń prosto do ładownicy → nowy magazynek → do broni → wpięcie → zwolnienie zamka → kolba do ramienia. Ok. 2,0 s.
- Zwolnienie zamka jest zawsze, gdy komora była pusta.
- `WeaponDefinition.ReloadTimeScale` skaluje wszystkie fazy.

## Jak to działa
- `ReloadController` (kolejność 20) przechodzi przez fazy, ustawia `WeaponHandler.SetAnchorTargets` (kolba / lewa dłoń) i przenosi obiekt magazynka: broń → lewa dłoń → ładownica (ukryty) → dłoń → broń.
- Lewa dłoń w fazie płynie (SmoothStep) między punktami: `MagazineGrip`, `MagazineOut` (16 cm niżej), `BoltCatch` na broni oraz `MagazinePouch` na kości Spine. Punkty broni ruszają się razem z bronią, bo solver pyta o cel (`ILeftHandGoal`) dopiero po ustawieniu broni w klatce.
- W trakcie przeładowania celowanie i strzał są zablokowane (kolba nie jest w dołku).

## Testy
`ReloadTests` (amunicja, kolejność faz, ciągłość drogi dłoni, czasy), `PlayerBuilderTests.LeftHand_CanReachReloadPoints`, `WeaponBuilderTests.ReloadPoints_AreDirectChildrenOfWeapon`.

## Poza zakresem
Liczenie magazynków w ładownicy, przerwanie przeładowania, dźwięki, zacięcia (etap 6 użyje tej samej maszyny faz).
