# Przeciwnicy: notatka techniczna

Stan: projekt i etap 1 (manekin). Ustalenia projektowe: GDD, sekcje „Przeciwnicy jako oddziały”, „Ukryte wyrównywanie szans”, „Trafienie i oględziny”.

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

## Gotowce (zwiad 2026-12-10)
- Unity Behavior: nie bierzemy (drzewa w grafach, bez utility, pakiet tylko w utrzymaniu).
- Biblioteki utility AI (ZorPastaman/UtilityAI, MIT): własny scorer, z nich pomysły histerezy i mózgu z assetu.
- Ragdoll: kreator Unity raz, potem generator edytora; przy przejściu w ragdoll wyłączyć Animator i RigBuilder.
- Generatora osłon brak: własny wypiekacz.

## Otwarte
- Animacje: na etapy 1–4 manekin z pozami i IK rąk; później klipy z mocapu Damiana + IK rąk do chwytów arsenału.
- Okrzyki bez generowanych dźwięków (Damian nagra sam): na razie napisy.
