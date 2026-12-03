# Przedramię (Tab): urządzenia naręczne

## Stan
- **Tab (przytrzymany)** unosi lewe przedramię poziomo przed oczy (nadgarstek ok. 30 cm przed okiem, grzbiet do oczu, palce w prawo). Broń zostaje w prawej ręce w low ready (kolba w dołku), lewa puszcza łoże jak przy sięganiu do kieszeni. Puszczenie Tab opuszcza rękę i wraca na łoże.
- Przedmiot w lewej dłoni (albo w prawej, gdy broń trzyma tylko lewa) najpierw wraca do kieszeni na ciele (jak przy X), potem ręka idzie w górę. Narzędzie w prawej przy broni na pasie nie przeszkadza (lewa wolna). Bez miejsca w kieszeniach: komunikat „upuść (G)”.
- **Sloty lewego przedramienia** (dane, `ForearmSlots.DefaultSpecs`): nadgarstek (zegarek, kompas), przedramię (kompas, zegarek, panel detektora), przy łokciu (panel detektora). Urządzenie trafia do pierwszego wolnego pasującego slotu.
- **Zegarek** pokazuje czas gry wskazówkami (tarcza z 12 kreskami). **Kompas**: igła wskazuje północ świata (+Z); tarcza poziomo czyta kierunek godziny 12, tarcza pionowo przed oczami (Tab) czyta kierunek patrzenia przez tarczę. Żadnych wskaźników na ekranie: czas i kurs tylko na urządzeniach (F3 ma linię „Czas gry” do debugowania).
- **Zakładanie**: skrzynka z przedmiotami w zbrojowni zakłada zegarek/kompas od razu na przedramię (bez wolnego slotu: do kieszeni). Z kieszeni: domyślna akcja urządzenia to „Załóż na przedramię” (cyfra, pierścień): dłoń wyjmuje je i zakłada przed sobą. **Zdjęcie**: skrzynka z przedmiotami, „Zdejmij z przedramienia”.
- **Panel detektora (HMI)**: tylko rodzaj slotu (`WristDeviceKind.DetectorHmi`) i placeholder modelu; detektora nie ma.

## Kluczowe klasy
- `ForearmSlots`, `ForearmSlotSpec`, `WristDevice` (komponent przedmiotu: rodzaj), `WearOnForearmAction` (akcja z kieszeni) – `Runtime/Inventory/Forearm.cs`, logika bez Unity. Sloty są na `Equipment.Forearm` (zmiana wywołuje `Equipment.Changed`).
- `WristInstruments`: kąty wskazówek i igły; `GameClock` (czas doby, skala 10× czasu rzeczywistego) + `GameTime` (napędza zegar w scenie, na graczu).
- `ForearmView`: modele greybox na grzbiecie przedramienia (ramka liczona po IK z kości przedramienia i dłoni), wskazówki i igła co klatkę.
- `PocketInteraction.ForearmRoutine`: sekwencja ręki (puszczenie łoża, cel dłoni przed oczami, podpowiedź łokcia `FirstPersonBodySolver.LeftElbowHintOverride`), `ForearmRaised`.
- Przedmioty: `wrist_watch`, `wrist_compass` (tag `Device.Wrist.*`), w skrzynce z przedmiotami.

## Otwarte kwestie
- Stół MOLLE nie zakłada urządzeń naręcznych (zakładanie ze skrzynki i z kieszeni wystarcza na test).
- Palce lewej dłoni zostają półzaciśnięte (jak przy trzymaniu magazynka); osobna poza dłoni przy przedramieniu do zrobienia razem z animacjami rąk.
- Rękaw kurtki / rękawice nie zasłaniają urządzeń; zegar gry nie wpływa jeszcze na oświetlenie.
