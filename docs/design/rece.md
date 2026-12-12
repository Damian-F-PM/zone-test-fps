# Ręce: kto trzyma broń, kto ma ręce

## Stan
- **Model rąk** (`HandsModel`, Runtime/Player/Hands, bez MonoBehaviour): systemy składają żądania z identyfikatorem właściciela, model rozstrzyga je i wystawia cele broni: pas, prawa dłoń na chwycie, kolba w dołku, lewa dłoń na łożu, oraz narzuconą postawę. `WeaponHandler` trzyma model (`Hands`) i z niego liczy wagi zaczepienia; solver ciała bez zmian.
- **Żądania:**
  - pas (`ClaimSling`): broń na pas, dłonie bez zmian (rusznikarz);
  - obie ręce (`ClaimBothHands` / `ClaimFreeHands`): broń na pas, obie dłonie puszczają (plecak w rękach, pchanie plecaka, przeszkody na dwie ręce, lustro, stół MOLLE, narzędzie w dłoni);
  - jedna ręka (`ClaimHand`, `ClaimAnyHand`; użycie: sięgnięcie albo trzymany przedmiot): lewa zajęta → lewa puszcza łoże, kolba zostaje w dołku; prawa zajęta → broń w lewej za łoże, lufą w dół;
  - postawa (`ClaimStance`): np. low ready przy patrzeniu na kieszenie.
- **Reguły:** ręka ma jednego właściciela, żądanie ręki innego właściciela dostaje odmowę (bez kolejki). `ClaimFreeHands` przy odmowie zostawia pas z wolnymi rękami. Pierwszeństwo celów: obie ręce / obie ręce zajęte > pas > jedna ręka > cele bezpośrednie. Postawa: najpóźniejsze żądanie, potem postawa bezpośrednia. Gdy znika ostatnie żądanie pasu, broń wraca do obu rąk, chyba że zwolnienie przekazuje pas (`keepSlung`: plecak odkładany z narzędziem w dłoni, kieszenie przy otwartym plecaku).
- **Kto składa żądania:** kieszenie (`PocketInteraction`: sięganie, trzymany przedmiot, narzędzie na pas, low ready), plecak, pchanie plecaka, przeszkody, lustro, stół MOLLE, rusznikarz. **Cele bezpośrednie** (`SetSlingTarget`, `SetRightHandTarget`, `SetAnchorTargets`, `StanceOverride`) zostały tylko dla przeładowania (`ReloadController`: sekwencja wag kolby i lewej dłoni); ostatni zapis wygrywa.
- Zachowanie gry jak przed modelem. Wyjątek: dwa systemy dwuręczne naraz (np. stół i plecak) nie zdejmują już broni z pasa, gdy pierwszy skończy, a przedmiot w prawej dłoni nie wraca na chwyt po odłożeniu plecaka.

## Kluczowe klasy
`HandsModel`, `HandState`, `WeaponHold`, `HandUse`, `WeaponAnchorTargets` (Runtime/Player/Hands/HandsModel.cs), `WeaponHandler.Hands`. Testy: `HandsModelTests`.

## Otwarte kwestie (kolejne etapy)
- Domyślnie high ready przy sięganiu jedną ręką; high ready wyżej i bliżej kamery (`WeaponDefinition.HighReadyPose`).
- Sięga prawa → broń w lewej za łoże (jest), sięga lewa → broń w prawej (jest); do dopracowania pozy.
- Sięganie po kolejny przedmiot z zajętą ręką: trzymany wraca z animacją do kieszeni pochodzenia (`HandReturn`), zamiast odmowy.
- Czynności dwuręczne z przedmiotem (łom, wytrych) jako żądanie obu rąk w danych przedmiotu.
- Przeładowanie jako żądanie (dziś cele bezpośrednie).
- Proceduralne sięganie do każdej ładownicy; dwa warianty H (plansza z kamizelką, „dotyk”).
