# Drzwi i zamki: notatka techniczna

Stan: pierwsza wersja (logika, interakcja, pokój testowy). Placeholder animacji dłoni z narzędziem (łom jak dźwignia w szczelinie, wytrych z drganiami przy zamku), bez dźwięków; komunikaty tekstem.

## Zasada
Te same drzwi przechodzi się kilkoma sposobami, które różnią się czasem, hałasem i sprzętem:
- narzędzie trzeba najpierw wziąć do ręki (X: szybki dostęp albo cyfrą z kieszeni); bez niego podpowiedź mówi, czego brakuje; z narzędziem w dłoni broń wisi na pasie;
- **wytrych** (przedmiot w dłoni, E przytrzymane): cicho, wolno, bez śladów; drżenie rąk (kanał `Tremor`, np. po sprincie) spowalnia; puszczenie E zeruje postęp;
- **łom** (dłoń, E przytrzymane): szybciej, hałas przez cały czas, zamek zostaje wyłamany i widać ślad; postęp zostaje po przerwaniu;
- **kopniak** (F, na stojąco): natychmiast, bardzo głośno, kilka prób przy zwykłych drzwiach, czasem od razu; skok tętna; stalowe drzwi nie ustąpią.

## Kod (`Strefa.World`)
- `DoorSpec` (dane w Inspectorze i w generatorze sceny): czasy, hałasy, `CanPry`, `KickStrength`, uszkodzenie framugi na kopniak, szansa na szczęśliwy kopniak.
- `DoorModel` (bez MonoBehaviour, testy `DoorTests`): `Lock` (Locked / Unlocked / Broken), `Pick`, `Pry`, `Kick(power, roll)`, `InterruptPick`, `ToggleOpen`, `Marked`. Każdy krok zwraca `DoorStep` (otwarte?, zasięg hałasu, komunikat).
- `Door` (oś na zawiasie, skrzydło z kolizją jako dziecko): obrót do `OpenAngle`; `LockPoint` (szczelina przy klamce od strony gracza) to cel dłoni z narzędziem.
- `DoorToolComponent` (komponent przedmiotu): rodzaj narzędzia i jakość (mnożnik tempa).
- `DoorInteraction` (na graczu): promień z oka, podpowiedź na ekranie, czynność blokuje ruch, kopniak dokłada modyfikator tętna do `PlayerVitals`. Przy pracy ustawia cel dłoni z narzędziem (`PocketInteraction.SetToolPose`): podejście do zamka (`ToolApproachTime`, bez postępu), potem łom kołysze się jak dźwignia (`PryLeverDegrees`, `PryLeverPeriod`), wytrych drga. Z narzędziem w dłoni drzwi działają też przy patrzeniu w dół (zamek z bliska jest nisko).
- `NoiseBus` + `NoiseEvent`: wspólny kanał hałasu (pozycja, zasięg w m, źródło). Dziś tylko nakładka F3 („Hałas”), później wejście dla przeciwników z „zakładaną pozycją” gracza.

## Dane
- Przedmioty: `lockpick_set` (Wytrychy w etui, 1×1, tag `Tool.Lockpick`), `crowbar_short` (Łom krótki 45 cm, 2×1, 1,1 kg, `Tool.Crowbar`). W zestawie startowym w kieszeniach spodni.
- Pokój testowy `DoorRoom` (x ≈ 32–46, z ≈ 2–5; `TestGymLayout.DoorRoomOrigin`): Pakamera (niezamknięte), Schowek (słaby zamek), Biuro (dobry zamek, solidne), Magazyn (stalowe: tylko wytrych, 20 s). Zadanie: dostać się do magazynu.

## Dalej
- Prawdziwe animacje i modele (obie dłonie na łomie, noga przy kopniaku) i dźwięki.
- Kopniak może skręcić kostkę. (Siłę kopniaka obniżają już rany nóg przez `WoundChannels.KickPowerScale`, złamana noga nie kopie; drżenie od ran rąk spowalnia wytrych.)
- Barykadowanie drzwi za sobą, nasłuchiwanie, uchylanie, lusterko pod drzwiami.
- Klucze i zamykanie za sobą; przeciwnicy reagujący na `NoiseBus`.
