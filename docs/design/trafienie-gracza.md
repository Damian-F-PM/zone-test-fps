# Trafienie gracza i oględziny: notatka techniczna

Stan: pierwsza wersja (etap 3 przeciwników), nieskompilowana w chmurze: do sprawdzenia w Unity. Pomysł z Six Days in Fallujah: po trafieniu nie wiesz, jak źle jest. Klimat, nie hardcore: bez nowych pasków, głównie odczuwalne skutki.

## Zasada
- **Gdzie trafia zależy od sprzętu (ukryte wyrównywanie szans):** bez pancerza kule idą częściej w kończyny (ok. 72%) niż w tułów (24%), głowa (4%) tylko draśnięta. Z płytą na klatce i plecach waga klatki rośnie 5× (ok. 45% trafień), a płyta zatrzymuje kulę: stłuczenie (`bruise`). Od tyłu klatka i brzuch to plecy.
- **Skutek:** zatrzymana → `bruise`; nie → draśnięcie (`scratch`, szansa zależna od miejsca: kończyny ok. 50%, tułów 15–20%) albo postrzał (`gunshot`).
- **Wstrząs:** 3–6 s drżenia rąk (0,6°) i tętna +25 BPM, słabnie w ostatniej sekundzie. Adrenalina tłumi ból nowej rany o 85% do końca wstrząsu, potem ból wraca w ok. 1,5 s. Na ekranie tylko „Coś cię trafiło.” (bez dźwięków: Damian nagra sam).
- **Rana nieobejrzana:** dopóki gracz się nie obejrzy, zwykły interfejs pokazuje tylko blady napis „Coś cię trafiło. Kucnij i obejrzyj się (I).”, a oględziny: część ciała z „Coś tu trafiło. Trzeba obejrzeć.” (kolor pomarańczowy, nie zdradza krwawienia) i bez „Wciąż tracisz krew” od tej rany. Prawdę pokazuje F3 („Rany”, „Trafienie”).
- **Sprawdzenie wymaga kucnięcia (albo leżenia):** oględziny (I) w kucnięciu po 0,8 s otwierają się, po kolejnych 1,5 s świeże rany stają się znane. Na stojąco: „Kucnij (C), żeby sprawdzić…”. Wybrane kucnięcie, a nie bezruch, bo łączy się z osłoną: sprawdzasz się za murkiem, nie na środku korytarza.

## Kod (`Strefa.Vitals`, `Runtime/Vitals/Wounds`)
- `PlayerHitModel` (czysty C#, `System.Random` z ziarnem w testach): `Roll(IArmorQuery, energia, odTyłu)` → `PlayerHit` (miejsce `HitTarget`, `BodyPart`, `BodyZone`, ochrona, zatrzymana, draśnięcie, id rany, czas wstrząsu); `Apply(WoundsStatus, WoundDefinition, hit)` zadaje ranę (`Unchecked`, `PainMask`, `PainMaskSeconds`) i wstrząs. Ustawienia `PlayerHitSettings` (wagi i szanse draśnięcia per miejsce, mnożnik płyty, próg płyty 1000 J, id ran, wstrząs, adrenalina).
- `Ballistics` (`Ballistics.cs`, wspólne z przeciwnikami, `HitResolver`): energia z kalibru (`MuzzleEnergy`, nieznany: 1500 J), `Stops(energia, ochrona)`, strefa pancerza od tyłu (`ArmorZone`), id ran. `IArmorQuery` i `WornArmorQuery`: ochrona strefy w J z właściwości `prop_ballistic` założonych rzeczy (płyta 3000 J na klatce i plecach, brzuch i hełm 800 J); asset podpina `PlayerBuilder` (`catalog.BallisticProtection`).
- `HitShock` (część `WoundsStatus`): czas, drżenie, tętno do `VitalChannels`. `WoundsStatus`: `Shock`, `HasUnchecked`, `MarkChecked`, `KnownBleed`. `Wound.Pain` uwzględnia adrenalinę.
- `WoundInspection`: nieobejrzana rana → `UncheckedLine`, `General` bez krwawienia nieobejrzanych. `WoundInspectionView`: `CanCheck` (`PlayerMotor.Low`), `CheckSeconds`.
- `PlayerHitReceiver` (na graczu, `PlayerBuilder`): `IBulletReceiver` jak ciało przeciwnika (`ReceiveBullet(BulletHit)`: energia z kalibru, potem `TakeBullet(kierunek, energia)`), napis-cień, linia F3 „Trafienie”.
- `TestShooterPost` (Debugging): strzela co 2,5 s, gdy widzi barki albo środek kapsuły gracza (linecast); 0,8 s celowania; trafia czy chybia rozstrzyga dyrektor walki (`CombatDirector`, [przeciwnicy.md](przeciwnicy.md): pierwszy strzał po wypatrzeniu pudłuje, oddech po trafieniu, celność rośnie z odsłonięciem); kaliber `Ammo.762x39` (ok. 2000 J), trafienie przez `ReceiveBullet`. Błysk i ślady: `MuzzleFlash`, `ImpactMarks` (wspólne z żołnierzem).

## Pokój testowy
`HitRoom` (x ≈ 46–54, z ≈ 49–70; `TestGymLayout.HitRoomOrigin`): korytarz 18 m pod ostrzałem strzelca z końca, osłony niskie (1,1 m: kucający schowany) i słup, wyjście we wnęce z prawej przy końcu. Przy wejściu, poza linią strzału: stojak (plate carrier z płytą albo chest rig bez płyty), szafka z opatrunkami, zielone pole. Decyzja: płyta (trafienia w płytę, ciężej) czy lżej bez niej; po trafieniu: biec dalej czy kucnąć za osłoną i sprawdzić, czy to draśnięcie, czy krwawiący postrzał.

## Otwarte
- Żołnierz (etap 2) strzela w gracza tą samą drogą (`IBulletReceiver`, kaliber broni); miejsce trafienia i tak losuje `PlayerHitModel`, punkt trafienia jest pomijany.
- Dźwięki trafienia i wstrząsu (nagrania Damiana), efekty obrazu.
- Trafienie zawsze kończy się raną (brak pudła „w plecak”); hełm (800 J) nie zatrzymuje kul karabinowych, a głowa i tak jest tylko draśnięta.
