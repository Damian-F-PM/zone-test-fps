# Rany: notatka techniczna

Stan: pierwsza wersja (model, wpływ na inne mechaniki, pokój testowy). Leczenie w terenie i oględziny (I): [leczenie.md](leczenie.md). Bez efektów obrazu; szczegóły liczbowe w nakładce F3 („Rany”), nowa rana daje krótki komunikat.

## Zasada
- Rana = rodzaj (dane) + część ciała (głowa, tułów, lewa/prawa ręka, lewa/prawa noga) + wiek. Rany się nakładają: mnożniki mnożą się, sumy dodają.
- **Krwawienie** obniża krew (1 = pełna). Draśnięcie i rana cięta same przestają krwawić; postrzał i krwotok krwawią do opatrzenia (`Wound.Bandaged`, opaska uciskowa; patrz [leczenie.md](leczenie.md)). Bez krwawienia krew wolno wraca. Przy krwi ≤ 55% postać umiera (na razie: wszystko się leczy z komunikatem; później powrót do stanu sprzed wyprawy).
- **Ból** każdej rany spada z czasem do części stałej. Ból łączny daje drżenie i tętno; utrata krwi ponad 10% daje drżenie, tętno i wolniejszy ruch.
- **Efekty zależne od miejsca** (dane w `WoundDefinition.Effects`): ranna noga spowalnia, kroki są głośniejsze, kopniak słabszy (złamana noga: brak kopniaka); ranna ręka trzęsie się (broń, wytrych), szybciej męczy na linie, wolniej celuje.
- **Źródła ran w świecie:** szkło pod butami (marsz tnie stopy, ostrożne kucanie nie), upadek z wysokości (stłuczenie od 2,5 m, skręcenie od 5 m, złamanie od 7,5 m), oparzenie dłoni na linie, pola testowe.

## Kod (`Strefa.Vitals`)
- `WoundDefinition` (asset): krwawienie na minutę, czas samoistnego ustania, ból (początkowy, stały, połowiczny zanik), dozwolone obszary, efekty `WoundEffect` (obszar, rodzaj, wartość). `WoundCatalog` (asset): lista, wyszukiwanie po `Id`.
- `WoundChannels`: `MoveSpeedScale`, `FootstepNoiseScale`, `KickPowerScale`, `RopeGripDrainScale`, `Pain`, `BloodLoss` (ostatnie dwa dla przyszłego shadera). Drżenie, tętno i szybkość ADS idą do istniejących `VitalChannels`.
- `WoundsStatus` (`PlayerStatus`, pierwszy w `PlayerVitals.DefaultStatuses`, testy `WoundTests`): lista `Wound`, krew, `Inflict`, `Clear`, `Dead`.
- `PlayerWounds` (na graczu): `Inflict(id, część)`, `HealAll`, komunikaty, śmierć.
- Odbiorcy kanałów: `PlayerMotor.ConditionSpeedScale` (ustawia `PlayerVitals`), `FootstepNoise` (kroki do `NoiseBus`), `DoorInteraction` (siła kopniaka), `RopeModel.GripCostScale` (`RopeInteraction`), broń przez drżenie i ADS.
- `GlassHazard` + `GlassHazardMath` (`Strefa.World`): pole ze szkłem. `WoundTestPad` (Debugging): pole zadające ranę albo leczące.
- Generator: `Editor/Wounds/WoundCatalogBuilder` → `Assets/Strefa/Generated/Wounds`.

## Dane (rodzaje ran)
`scratch` (draśnięcie), `laceration` (rana cięta), `gunshot` (postrzał), `bruise` (stłuczenie), `sprain` (skręcenie), `fracture` (złamanie, tylko kończyny), `burn_hands` (oparzone dłonie, tylko ręce), `artery` (krwotok, kilka minut do śmierci).

## Pokój testowy
`WoundRoom` (x ≈ 34–48, z ≈ 33–42; `TestGymLayout.WoundRoomOrigin`): korytarz ze szkłem (8 m) do pokoiku ze skrzynką; marszem szybko, ale z ryzykiem skaleczenia i głośno, w kucaniu wolno i cicho, albo dookoła tylnym wejściem. Obok rząd czerwonych pól z ranami i zielone „wylecz wszystko”.

## Dalej
- Efekty obrazu z kanałów `Pain` i `BloodLoss` (obraz retro; pierwsza wersja wycofana w PR #50, wróci później).
- Trafienia gracza z broni przeciwników (wejście gotowe: [trafienie-gracza.md](trafienie-gracza.md)), zakażenie, wychłodzenie. (Rany przeciwników z trafień i płyta zamieniająca postrzał w stłuczenie: [przeciwnicy.md](przeciwnicy.md).)
