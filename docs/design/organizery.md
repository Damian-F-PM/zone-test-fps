# Organizery i warstwy w komorach plecaka

## Stan
- **Warstwy:** kieszeń pamięta kolejność wkładania (`Pocket.ItemsByLayer()`, od spodu); ostatnio włożona rzecz leży na wierzchu. Wyjęta i włożona z powrotem trafia na wierzch.
- **Wejścia:** komora może mieć kilka punktów dostępu (`PocketSpec.Entries`, `PocketEntry`: id, nazwa, strona `EntrySide` Top/Bottom/Side/Front, znak boku). Bez danych jedno wejście z góry. Na plecaku każde wejście to osobna kropka (`WorldItem.Entries`, punkt na ścianie bryły: góra, spód, bok ±X, panel przedni = ściana komory). Do bocznego zamka trzeba obrócić plecak (strzałki w rękach), do dolnego położyć/obejść plecak.
- **Kolejność na pierścieniu** (`PocketLayers.Order`): z góry od wierzchu w dół, z dołu od spodu w górę, z boku i z przodu od środkowej warstwy na zmianę w górę i w dół. Tytuł pierścienia „Komora główna – boczny zamek”. Ręka sięga do wskazanego wejścia. Krótszy obrót do rzeczy blisko wejścia to cała „nagroda” – bez nowych wskaźników.
- **Organizery** (`OrganizerDefinition`: przedmiot z własnymi przegródkami `Pockets` i zawartością startową `StartContents`): na pierścieniu komory jedna pozycja (dopisek „»”). LPM otwiera zagnieżdżony pierścień (wszystkie przegródki razem, jak linia 1) z pozycją „Weź całą: …”; PPM / Esc wraca do pierścienia komory na tej samej pozycji (`RingSession.Open(..., onCancel)`). Ręka sięga do komory, w której leży organizer.
- **Dane testowe:** saszetka na drobiazgi (2 przegródki: zapalniczka, zapałki), kosmetyczka-apteczka (tylko leki/opatrunki: bandaż, leki, gaza, odkażacz), worek na ubrania (rękawice), pokrowiec na dokumenty (paszport, mapa). Wszystkie w skrzynce z przedmiotami; apteczka i saszetka w plecaku zestawu startowego, worek i pokrowiec w zestawie „Plecak Bundeswehry”.
- **Wejścia plecaków:** mały – główna z góry + bok, dolna z przodu + dolny zamek; ALICE – z góry + bok; Bundeswehra – spod klapy + bok; assault – z góry + panel przedni; Zipperfox – z góry + bok + dolny zamek.

## Kluczowe klasy
`PocketLayers`, `PocketEntry`, `EntrySide` (Runtime/Inventory/PocketLayers.cs), `OrganizerDefinition`, `Pocket` (warstwy), `WorldItem.Entries`, `PocketInteraction` (wzrok na wejściach, `OpenRadial` wg strony, `OpenOrganizer`), `RadialIcon.Organizer`. Testy: `PocketLayersTests`.

## Otwarte kwestie
- Organizer na ciele (np. w kieszeni kurtki) działa tą samą drogą, ale nie ma go w zestawach.
- Wkładanie do organizera: schowanie trzymanej rzeczy idzie do komory (na wierzch), nie do przegródek organizera.
- Dolny zamek patrzy w dół: w rękach go nie widać (dolna komora otwiera się wtedy z przodu); po położeniu plecaka na plecach (widok „spód”) powinien być dostępny – nie sprawdzone testem gracza.
