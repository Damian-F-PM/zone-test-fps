# Karabińczyki i troki

Stan: pierwsza wersja (etap 3). Kamizelki i plecaki mają zewnętrzne punkty mocowania: karabińczyk (małe rzeczy) i troki (długie, duże). Przypięta rzecz wisi widocznie na zewnątrz, kołysze się (dźwięku brzęku na razie brak); odpaść może tylko przy upadku z obrażeniami. Zasada: klimat, nie hardkor – kary widać i słychać, bez liczb na ekranie. Sterowanie: `README.md`.

## Jak to działa
- Punkt zewnętrzny to zwykła kieszeń (`PocketSpec`) z `Mount` = `Carabiner` albo `Strap` (`MountKind` z etapu 2) i `MaxSlots` = 1 (jeden przedmiot). Dzięki temu dostęp działa jak przy ładownicach: kropka i numer w linii elementu (kamizelka = linia 2, plecak = linia 3 po zdjęciu), wzrok + F, cyfra, schowanie trzymanego przedmiotu tą samą cyfrą.
- Definicja: `WearableDefinition.AttachPoints` (lista `PocketSpec`, fabryki `PocketSpec.Carabiner` / `PocketSpec.Strap`). Pola punktu: `Outward` (kierunek na zewnątrz w układzie kości), `AttachNoise`, `AttachDropChance`.
- Co pasuje: tag przedmiotu (`Attach.Carabiner`, `Attach.Strap`, `Attach.Bottle`) i rozmiar (karabińczyk do 2×2, troki do 2×3, kieszeń na butelkę 1×2).
- Kieszeń boczna na butelkę/termos: `PocketSpec.BottleHolder` (troki z `AttachUpright`: przedmiot stoi pionowo, okucie to opaska i dno z gumy/siatki).
- `Attachments` (bez MonoBehaviour): `PointsOf`, `CanAttach` (powód po polsku: „za duże”, „zajęte”, „na karabińczyk nie da się tego przypiąć”), `TryAttach`, `NoiseScale`, `DropChance`, `Shake` (losowanie odpadnięcia z podanym `System.Random`, deterministyczne dla ziarna).
- Chowanie: `InventoryQuery.TryStore` pomija punkty zewnętrzne; `Armory.StoreOnBody` najpierw kieszenie linii 1–3, potem `Armory.AttachOnBody` (wolny punkt oporządzenia, potem plecaka), na końcu ręka. Tak działa skrzynka z przedmiotami i zwijanie liny.
- Wygląd: `AttachVisual` na punkcie (na postaci w `Equipment`, na zdjętym plecaku w `WorldItem`): okucie (karabińczyk albo dwie taśmy) i model przedmiotu z `HeldVisuals` (na karabińczyku zwisa w dół, w trokach leży w poprzek). Zawartość sprawdzana co klatkę.
- Brzęk: `AttachSway` (bez MonoBehaviour) – wahadło tłumione pobudzane przyspieszeniem punktu; `AttachVisual` obraca wiszący model wokół punktu i przy zawróceniu z większego wychylenia gra brzęk (`AudioSource` 3D, cicho). Placeholderowy, generowany dźwięk usunięty: brzęk jest liczony, ale cichy, dopóki nie ma nagrania. Punkt podpięcia: plik w `Assets/Strefa/Resources/Strefa/Audio/AttachClink` (wav/ogg) albo `AttachVisual.ClinkClip` z kodu. Karabińczyk buja się i „brzęczy”, troki i kieszeń na butelkę ledwo drgną i nie brzęczą.
- Hałas dla AI: `AttachmentHazards` dokłada do kanału `AttachmentHazards.RattleChannel` drobny wkład (karabińczyk +3%, troki +1% promienia kroków, razem najwyżej ×1,08 – `Attachments.MaxNoiseScale`), czytany przez `FootstepNoise`. Nakładka debug pokazuje tylko liczbę przypiętych rzeczy.
- Odpadanie: tylko przy upadku, który zadał obrażenia (`RopeInteraction.DamagingFall`, dziś: twarde lądowanie po spadnięciu z liny, ≥ 2,5 m). Zjazd na linie, skoki i ostre lądowania niczego nie zrywają. Szansa z punktu (`AttachDropChance`) jest tylko w danych, bez procentów na ekranie. Odpadnięta rzecz spada na ziemię jako `WorldItem`, komunikat „Odpadło: …” i hałas.
- Stół MOLLE: rząd punktów pod panelami i paleta „Przedmioty (na karabińczyk / troki)” pod ładownicami (przedmioty stołu z tagami `Attach.*`). Przeciągnij przedmiot na punkt (zielony/czerwony), przeciągnij poza punkt albo PPM: odpięcie. Stół otwiera też elementy bez MOLLE, ale z punktami (chest rig, plecaki bez MOLLE).

## Dane
- Karabińczyk: hałas +3% kroków, szansa odpadnięcia przy upadku z obrażeniami 35%. Troki i kieszeń na butelkę: +1%, 6%.
- Plate carrier: karabińczyk pod przednim panelem (prawa strona), troki na lewym boku. Chest rig: karabińczyk.
- Plecaki (każdy inny zestaw, zgodny z taśmami modelu): mały – karabińczyk, troki pod spodem, kieszeń na butelkę z lewej; ALICE – dwa D-ringi, troki pod klapą, troki pod spodem; Bundeswehra – pętla na dole, troki pod spodem, pod klapą i z przodu (narzędzie); assault – karabińczyk, troki pod spodem, dwie kieszenie na butelkę; Zipperfox – dwie pętle, troki pod spodem i na górze, dwie kieszenie na butelkę.
- Przedmioty: rękawice, butelka wody, lina 15 m, kubek (karabińczyk); łom, liny, siekierka, termos, karimata, śpiwór (troki); butelka, termos (kieszeń na butelkę). Biwak to placeholdery bez działania, z prostymi bryłami (`HeldVisuals`: rulon karimaty, worek śpiwora, siekierka, termos, kubek).
- Zestawy w skrzyni ze sprzętem (zbrojownia): assault, Zipperfox, Bundeswehra i ALICE z przypiętym biwakiem (`LoadoutDefinition.Entry.Attached`: id punktu + przedmiot).

## Testy
`BackpackMountTests`: różne zestawy punktów plecaków (≥ 4, bez nakładania), dopasowanie biwaku, przypinanie z zestawu wg id punktu, hałas pełnego plecaka. `AttachmentTests`: dane punktów, dopasowanie i jeden przedmiot na punkt, przypięcie i odpięcie, dostęp w liniach, kolejność chowania, hałas, odpadanie z ziarnem (powtarzalność, troki pewniejsze, jedyne zdarzenie to upadek z obrażeniami), mały hałas z górną granicą. `AttachSwayTests`: spoczynek, bezwładność i brzęk przy ruszeniu, wygaszanie, granica wychylenia, troki prawie bez ruchu, edytor stołu, układ ekranu.

## Otwarte kwestie
- Brak dźwięku brzęku: Damian nagra własny (wrzucić pod ścieżkę wyżej, bez zmian w kodzie).
- Przedmioty bez modelu (rękawice) wiszą jako szary klocek; modele do zrobienia.
- Odpięte na stole trafiają do skrzyni „Zdjęte rzeczy” obok stołu ([stol-molle.md](stol-molle.md)); presety MOLLE nie zapisują przypiętych przedmiotów.
- Brak dokładania własnego karabińczyka na dowolną pętlę/MOLLE: punkty są stałe dla modelu.
- Śpiwór pod klapą Bundeswehry wystaje nad plecak (punkt rzutowany na ścianę bryły modelu, nie wciśnięty pod klapę).
