# Montaż na opaski (trytytki, taśma, opaski ślimakowe)

Stan: pierwszy etap. Latarka przypinana do łoża AR-15 czterema rodzajami opasek, opaski generowane proceduralnie po otoczce przekroju, włącznik z tyłu latarki albo pad żelowy z kablem, ręka sięga do włącznika. Pokój testowy: ciemna piwnica ze stołem z opaskami.

## Ustalenia (dyskusja z 2026-12-08)
- Klimat lat 90.: dedykowanych szyn prawie nie było, latarki i szyny przypinało się trytytkami i opaskami (MP5 z szynami na stalowych opaskach).
- Montaż szpeju i dodatków broni to **jedna wspólna mechanika** (`Strefa.Mounting`); przeróbki rusznikarskie (trwałe, narzędziami) to osobny system.
- Różnica między opaskami jest **czysto wizualna**: nic nie puszcza, zero się nie rozjeżdża.
- Jedyna cena: **czas sięgnięcia do włącznika**. Z tyłu latarki lewa ręka puszcza łoże (0,67 s), pad żelowy naciska kciuk (0,2 s).

## Jak to działa
- Ciasna opaska układa się w otoczkę wypukłą tego, co obejmuje. W miejscu opaski bierzemy cienki plasterek (szerokość opaski + 2 mm) wierzchołków modeli broni i przedmiotu, liczymy otoczkę wypukłą 2D (`Hull2D.Compute`), powiększamy ją o 0,4 mm z zaokrąglonymi narożnikami (`Hull2D.Inflate`) i po tym obrysie budujemy pasek (`StrapMeshBuilder`).
- Opaski: trytytka (pasek, zamek, ucięta końcówka o losowej długości), stalowa trytytka, opaska ślimakowa (obudowa ze śrubą), taśma (3–4 zwoje po spirali, każdy o grubość dalej, lekki dryf wzdłuż osi, poszarpany koniec). Zamek i obudowa wypadają z boku przedmiotu. Wymiary w `FastenerSpec`.
- Przedmiot dosuwa się do otoczki części w wybranym kierunku (`StrapMounts.RestDistance`: kilka przekrojów wzdłuż przedmiotu, najdalszy zasięg + promień). Krótki przedmiot ma jedną opaskę, dłuższy dwie (ćwierć od końców); opaski nie wychodzą poza odcinek.
- Siatki liczone raz przy przebudowie broni (`ModularWeapon.Rebuild` → `WeaponStrapMounts.Build`), w grze nic nie kosztują. Materiały opasek rysowane z obu stron.

## Kod i dane
- `Strefa.Mounting` (bez MonoBehaviour): `Hull2D`, `SectionFrame` (kąt 0° góra, 90° prawo, 180° dół, 270° lewo), `StrapSection`, `StrapMeshBuilder` (+ bryła obrotowa i rurka), `FastenerKind` / `FastenerSpec`, `StrapZone`, `StrapMount`, `StrapMountsState`, `StrapMounts` (montaż z powodem odmowy, położenie), `StrapMountable` (profil bryły), `FlashlightComponent` + `FlashlightState`, `LightSwitchTimeline`.
- `PartDefinition.StrapZones`: odcinki na opaski. Łoża AR-15 mają odcinek „Łoże” wzdłuż osi lufy, bez górnych 90° (przyrządy).
- Stan montażu siedzi na egzemplarzu części (łoża): zdjęte łoże zabiera latarkę. Masa latarki doliczona do broni.
- `light_tac90` „Latarka taktyczna (lata 90.)” w `WeaponPartCatalogBuilder`: bryła z profilu (zatyczka, korpus, głowica), wiązka (spot 25 m, 32°).
- `WeaponStrapMounts` (broń): bryła przedmiotu, opaski, przy padzie pad na taśmie pod kciukiem lewej dłoni i kabel po powierzchni łoża do zatyczki, z trytytką w połowie.
- `WeaponLight` (na broni): **L** zaczyna naciśnięcie, lewy nadgarstek (`WeaponRig.LeftGrip`) jedzie do włącznika (pad: 30% drogi, resztę robi kciuk), światło przełącza się w połowie nacisku. W trakcie przeładowania nie działa.
- `ArmoryStationKind.StrapBench` (`ArmoryInteraction`): przypnij (rodzaj opasek), zmień opaski, stronę (prawa, prawy dół, spód, lewy dół, lewa), przód / tył łoża, włącznik, zdejmij.
- `DarkZone` (`Strefa.World`): w środku piwnicy światło otoczenia płynnie gaśnie (placeholder do czasu nocy w oświetleniu).

## Pokój testowy
Ciemna piwnica (`TestGymLayout.DarkRoomOrigin` = (−18, 0, 34)): przed wejściem stół z opaskami, w środku dwie ścianki (zakręt w prawo, potem w lewo) i trzy tarcze. Zadanie: trafić tarcze w ciemności. Decyzja: gdzie włącznik (szybki pad czy włącznik z tyłu bez padu) i z której strony latarka, skoro światło trzeba zapalać i gasić między zakrętami.

## Testy
`StrapMountTests`: otoczka (kolejność, duplikaty, powiększenie, odcinek), funkcja podparcia, przekrój i kąty, opaska obejmuje broń i latarkę, każda opaska poza bryłą, zwoje taśmy, położenie na odcinku i dosunięcie, odcinki łoży, odmowa na górze łoża, latarka jedzie z łożem, budowa na `ModularWeapon` (latarka, pad, kabel), czasy włącznika, `DarkZone.Step`.

## Otwarte kwestie
- Szpej (troki na plecaku, rzeczy na szelkach) ma użyć tego samego `Strefa.Mounting`; na razie tylko broń.
- Zmiana konfiguracji broni (F4, stojak) buduje nowe części, więc latarka znika.
- Przypinanie tylko na stole (menu); docelowo w terenie z trytytkami z kieszeni.
- Przekrój liczony z trójkątów siatek (`MeshSoup`: przecięcia krawędzi z płaszczyzną), nie z samych wierzchołków, więc opaska obejmuje też długie ścianki bez wierzchołków w jej miejscu.
- Ta sama technika rysuje mocowania szyn na łożu i lufie (obejmy, trytytki, taśma; `WeaponVisuals`, [rusznikarz.md](rusznikarz.md)).
- Kolejne dodatki na tej samej technologii: owijki chwytu i łoża, podkładka pod policzek, gumka z nabojami, sklejone magazynki, kolorowa taśma na magazynkach, owijka maskująca.
