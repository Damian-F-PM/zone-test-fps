# Ręce: kto trzyma broń, kto ma ręce

## Stan
- **Model rąk** (`HandsModel`, Runtime/Player/Hands, bez MonoBehaviour): systemy składają żądania z identyfikatorem właściciela, model rozstrzyga je i wystawia cele broni: pas, prawa dłoń na chwycie, kolba w dołku, lewa dłoń na łożu, oraz narzuconą postawę. `WeaponHandler` trzyma model (`Hands`) i z niego liczy wagi zaczepienia; solver ciała bez zmian.
- **Żądania:**
  - pas (`ClaimSling`): broń na pas, dłonie bez zmian (rusznikarz);
  - obie ręce (`ClaimBothHands` / `ClaimFreeHands`): broń na pas, obie dłonie puszczają (plecak w rękach, pchanie plecaka, przeszkody na dwie ręce, lustro, stół MOLLE, narzędzie w dłoni);
  - jedna ręka (`ClaimHand`, `ClaimAnyHand`; użycie: sięgnięcie albo trzymany przedmiot): lewa zajęta → lewa puszcza łoże, kolba zostaje w dołku; prawa zajęta → broń w lewej za łoże;
  - postawa (`ClaimStance`): np. low ready przy sięganiu do kieszeni.
- **Reguły:** ręka ma jednego właściciela, żądanie ręki innego właściciela dostaje odmowę (bez kolejki). `ClaimFreeHands` przy odmowie zostawia pas z wolnymi rękami. Pierwszeństwo celów: obie ręce / obie ręce zajęte > pas > jedna ręka > cele bezpośrednie. Postawa: najpóźniejsze żądanie, potem postawa bezpośrednia. Gdy znika ostatnie żądanie pasu, broń wraca do obu rąk, chyba że zwolnienie przekazuje pas (`keepSlung`: plecak odkładany z narzędziem w dłoni, kieszenie przy otwartym plecaku).
- **Kto składa żądania:** kieszenie (`PocketInteraction`: sięganie, trzymany przedmiot, przedmiot dwuręczny na pas, postawa sięgania), plecak, pchanie plecaka, przeszkody, lustro, stół MOLLE, rusznikarz. **Cele bezpośrednie** (`SetSlingTarget`, `SetRightHandTarget`, `SetAnchorTargets`, `StanceOverride`) zostały tylko dla przeładowania (`ReloadController`: sekwencja wag kolby i lewej dłoni); ostatni zapis wygrywa.
- **Postawa przy sięganiu:** kieszenie żądają `reachStance` (domyślnie low ready) w trybie kieszeni, w trakcie sięgania i gdy dłoń trzyma przedmiot jednoręczny: broń nie zasłania ładownic (high ready próbowany w PR 75 zasłaniał ekran). High ready wybierany kółkiem i przy sprincie taktycznym jest wyżej i bliżej kamery (`WeaponDefinition.HighReadyPose`: kolba 12 cm niżej, 6 cm przed dołkiem, lufa 50° w górę; najbliższy punkt broni ok. 22 cm od kamery).
- **Broń w jednej ręce:** sięga lewa → broń w prawej, kolba w dołku; sięga prawa → broń w lewej za łoże. Poza w lewej zależy od postawy (`FirstPersonBodySolver`): low ready / przed siebie – lufą w dół przy biodrze (`leftOnlyOffset/Euler`, poza kadrem przy patrzeniu na ładownice), high ready – lufą w górę przed lewym barkiem (`leftOnlyHighOffset/Euler`), przejście płynne.
- **Ile rąk zabiera przedmiot (dane):** tag `Hands.Two` (`HandRules`): wytrychy, łom, liny → broń na pas na plecy. Reszta (klucz, siekierka, butelka, bandaż…) jest w jednej ręce, broń zostaje w drugiej; ręka z przedmiotem ma żądanie `Item` (także po odłożeniu plecaka). Tag `Tool` zostaje dla szybkiego dostępu (Y) i drzwi.
- **Sięgnięcie z zajętą ręką** (`HeldSwapRules`): wybór rzeczy z kieszeni, gdy dłoń coś trzyma → trzymany wraca z animacją do kieszeni pochodzenia (`HandReturn`, potem pierwsza z miejscem), potem sięgnięcie; bez miejsca zostaje w dłoni z komunikatem. Cyfra / F z przedmiotem w dłoni: pusta kieszeń chowa od razu, kieszeń z rzeczami otwiera pierścień z pozycją „Schowaj tutaj”.
- Zrzuty kontrolne (batch, poza repo): `C:\claude\zrzuty_rece` (`koncowe_*` high ready, `low_ready/` patrzenie w dół, `low_ready_prosto/`; pomiary w `pomiary.txt`).

## Kluczowe klasy
`HandsModel`, `HandState`, `WeaponHold`, `HandUse`, `WeaponAnchorTargets` (Runtime/Player/Hands/HandsModel.cs), `WeaponHandler.Hands`; `HandRules`, `HeldSwapRules` (Runtime/Inventory/HandRules.cs); `PocketInteraction.SwapThenPick`, `reachStance`. Testy: `HandsModelTests`, `HandRulesTests`.

## Otwarte kwestie
- Jeden przedmiot w dłoni naraz: druga ręka nie trzyma drugiego przedmiotu (zamiana zawsze odkłada trzymany).
- Przeładowanie jako żądanie (dziś cele bezpośrednie).
- Pozy jednej ręki strojone na AR-15; inne bronie z arsenału bez osobnego strojenia.
- Proceduralne sięganie do każdej ładownicy; dwa warianty H (plansza z kamizelką, „dotyk”).
