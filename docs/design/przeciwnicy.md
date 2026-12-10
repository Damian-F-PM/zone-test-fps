# Przeciwnicy: notatka techniczna

Stan: projekt warstw i etap 1 (manekin) w kodzie, nieskompilowany w chmurze (do sprawdzenia w Unity). Ustalenia projektowe: GDD, sekcje „Przeciwnicy jako oddziały”, „Ukryte wyrównywanie szans”, „Trafienie i oględziny”.

## Zasada
- Przeciwnikiem jest **oddział**, nie seria solówek. Mózg oddziału wybiera plan i rozdaje role; żołnierz wykonuje rolę prostymi akcjami. Bandyci i wojsko to ten sam kod z inną **doktryną** (asset).
- Logika w czystym C# (modele testowane w EditMode), komponenty Unity tylko spinają model ze sceną. Fizykę (raycasty, NavMesh) robią adaptery, testy podstawiają atrapy.
- Sztuczki zamiast symulacji: jedna liczba morale na żołnierza, okrzyki ogłaszają zamiar (F.E.A.R.), ukryty dyrektor walki wyrównuje szanse gracza.

## Warstwy (docelowo)
| Warstwa | Co robi | Częstotliwość |
| --- | --- | --- |
| Oddział (`SquadBrain`) | wspólna wiedza (zakładana pozycja gracza z promieniem), plan, role, dowódca jako źródło koordynacji | 2–4 Hz |
| Żołnierz (`SoldierBrain`) | wybór akcji utility AI (osłona, strzał, tłumienie, przeładowanie, okrzyk, ciągnięcie rannego); bramki (cooldowny) przed oceną, histereza przy zmianie | 4–8 Hz, rozłożone po klatkach |
| Percepcja | wzrok: tani filtr dystansu i stożka, potem jeden `RaycastCommand` na klatkę; słuch: zdarzenia z `NoiseBus` | rozłożone |
| Punkty taktyczne | osłony wypiekane w generatorze sceny (krawędzie NavMesha + promienie), tablica widoczności jak w Killzone | w edytorze |
| Poza bańką | oddział bez animacji i fizyki, starcia z tabeli (jak A-Life online/offline) | 0,2–1 Hz |

## Etapy
1. **Manekin:** segmenty trafień (collidery ragdolla), rany z `WoundsStatus`, płyta w kamizelce, ragdoll po śmierci, ekwipunek przez `Equipment`, przeszukanie ciała (po mrugnięciu ciało na plecach, ręce 45°, plecak obok; tylne ładownice zasłonięte, 3× wolniej).
2. Pojedynczy żołnierz + dyrektor walki (pierwszy strzał pudłuje, celność rośnie z czasem odsłonięcia, żetony ataku, miejsce trafienia zależne od sprzętu gracza).
3. Trafienie gracza i oględziny (niepewność po trafieniu, sprawdzenie za osłoną).
4. Oddział: plany, role, dowódca, doktryny bandyci/wojsko, okrzyki jako napisy, scenariusze walki bez gracza z logiem.
5. Morale: wycofanie, poddanie (jedna poza, dalej plansza tekstowa), ranny woła o pomoc.
6. Frakcje walczą między sobą, oddziały poza bańką.

## Etap 1: manekin (`Strefa.Enemies`)
- **Trafienie:** `WeaponShooter` szuka w rodzicach trafionego collidera `IBulletReceiver` (`Strefa.Weapons`, `BulletHit`: punkt, kierunek, collider, ciało, kaliber); tarcze (`RangeTarget`) działają jak dawniej. Ta sama droga posłuży broni przeciwników.
- **Segmenty:** collider ragdolla na kości = `HitSegment` (część ciała `BodyPart`, strefa pancerza `BodyZone`, strefy krytyczne jako kule w układzie kości; szyja krytyczna w całości). Biodra, brzuch, klatka (serce, dwa płuca), szyja, głowa (mózg), ramiona, przedramiona z dłonią, uda, łydki ze stopą.
- **Rozstrzygnięcie** (`HitResolver`, czysty C#, testy `EnemyTests`): energia kuli u wylotu z kalibru kontra ochrona strefy (od tyłu klatka i brzuch to plecy). Te zasady (energia z kalibru, nieznany: 1500 J; `Stops`, strefa pancerza, `WornArmorQuery` z `prop_ballistic`, id ran) są we wspólnej klasie `Strefa.Vitals.Ballistics` (`Vitals/Wounds/Ballistics.cs`), z której korzysta też trafienie gracza ([trafienie-gracza.md](trafienie-gracza.md)). Energia ≤ ochrona: stłuczenie (`bruise`). Przebite albo bez pancerza: mózg i serce zabijają, płuco i szyja to krwotok (`artery`), reszta postrzał (`gunshot`).
- **Rany** (`EnemyVitals`): ten sam `WoundsStatus` co u gracza (krwawienie, krew, śmierć z wykrwawienia), bez kanałów gracza. Sztuczka: ból ≥ 0,9 (`KnockdownPain`) powala, „padł z bólu” (dwa postrzały w tułów, pięć stłuczeń). „Wstrząs” to tylko chwilowy stan gracza po trafieniu. Na tym etapie upadek = śmierć.
- **Ciało** (`EnemyBody`): ekwipunek przez `Equipment` (bez linii F3), pancerz przez `WornArmorQuery`, tick ran, śmierć: Animator i `RigBuilder` wyłączone, potem ciała ragdolla niekinematyczne i pchnięcie trafionego segmentu. Wpis w nakładce F3 „Przeciwnik: …”.
- **Przeszukanie** (`BodySearch` na graczu, `CorpseSearch` czysty C#): kucnięcie przy martwym + F → mrugnięcie 2 × 0,15 s, w nim `EnemyBody.LayOut` (ragdoll kinematyczny, kości z pozy spoczynkowej, na plecach, ręce 45° od tułowia, biodra tam, gdzie upadły; plecak odpięty i położony obok przez `WorldItem.Spawn`). Potem pierścień (`RingSession`): lista kieszeni ciała, w kieszeni ten sam pierścień co u gracza (warstwy od góry, 1 s na krok). Kieszeń na plecach (pod ciałem) albo zakryta inną warstwą: 3× wolniej (`WornSet.VeiledStepFactor`). Wybrana rzecz idzie do prawej ręki (`PocketInteraction.TryGiveToHand`).
- **Generator** (`Editor/Building/EnemyBuilder`): ciało i szkielet gracza (`MannequinBuilder`, mesh MPFB przez `BodyMeshBinder`, wspólny Avatar), bez `BodyShape` (wymiary domyślne), ręce opuszczone o 75°. Ragdoll kodem: collidery, `Rigidbody` (11 ciał, razem ok. 69 kg), `CharacterJoint` z osiami i limitami jak w kreatorze Unity.

## Dane
- Właściwość `prop_ballistic` „Ochrona balistyczna” (J, max) w strefach `ZoneCoverage`: plate carrier klatka i plecy 3000 J (płyta: zatrzymuje pistolety, 5,45, 5,56, 7,62×39; przebija 7,62×51 i 7,62×54R), brzuch 800 J (wkład miękki: tylko pistolety), hełm 800 J. Stałe w `ItemCatalogBuilder.PlateProtection` / `SoftProtection`.
- Zestawy `loadout_enemy_bandit` (czapka, kurtka, bojówki, drobiazgi), `loadout_enemy_soldier` (hełm, koszula, bojówki, plate carrier z magazynkami, pas `belt_rear_pouch` z ładownicą na plecach: zapałki i klucz `key_shed`), `loadout_enemy_packer` (ogrodniczki, plecak Bundeswehry pełen rzeczy).

## Pokój testowy: podwórko
`Yard` (x ≈ 15–21, z ≈ 47–57; `TestGymLayout.YardOrigin`): bandyta, żołnierz, tragarz w rzędzie, za nimi szopa ze stalowymi drzwiami na klucz (wytrych 60 s, łom i kopniak nic). Decyzja: kogo zastrzelić i przeszukać najpierw (żołnierz w płycie: głowa albo nogi; klucz w jego ładownicy pod ciałem, tragarz: dużo rzeczy w plecaku), albo minuta z wytrychem.

## Gotowce (zwiad 2026-12-10)
- Unity Behavior: nie bierzemy (drzewa w grafach, bez utility, pakiet tylko w utrzymaniu).
- Biblioteki utility AI (ZorPastaman/UtilityAI, MIT): własny scorer, z nich pomysły histerezy i mózgu z assetu.
- Ragdoll: kreator Unity raz, potem generator edytora; przy przejściu w ragdoll wyłączyć Animator i RigBuilder.
- Generatora osłon brak: własny wypiekacz.

## Otwarte
- Etap 1: ranny na ziemi zamiast śmierci po powaleniu bólem; trafienia w kończyny bez złamań; ślady trafień nie idą za ciałem; ciało po ułożeniu nie wraca do ragdolla.
- Hełm: strefa twarzy (`Face`) nie ma osobnego segmentu, głowa liczy się jako `Head`.
- Animacje: na etapy 1–4 manekin z pozami i IK rąk; później klipy z mocapu Damiana + IK rąk do chwytów arsenału.
- Okrzyki bez generowanych dźwięków (Damian nagra sam): na razie napisy.
