# Lustro przy szafie

Stan: pierwsza wersja (etap 4). Obok szafy w zbrojowni stoi lustro: F na lustrze (albo „Lustro: przebierz się” w menu szafy) przełącza na widok odbicia, gdzie gracz przebiera się pierścieniem wyboru (`pierscien.md`) i widzi opisy kieszeni na tym, co ma na sobie. Sterowanie: `README.md`.

## Jak to działa
- Stanowisko `ArmoryStationKind.Mirror` z komponentem `ArmoryMirror`: tafla (`Surface`, +Z do gracza), szafa (`Wardrobe`), dane do opisów (`Catalog` – przedmioty bez ubrań i ładownic, `Tags` – rejestr tagów z nazwami), `ViewDistance` 1,7 m.
- `MirrorView` (komponent gracza): ustawia gracza przed lustrem, blokuje ruch, kieszenie i ręce, broń na zawieszenie. Odbicie to osobna kamera rysująca wprost na ekran nad kamerą gracza: stoi w odbitym punkcie oka, patrzy na postać przez taflę, ukośna płaszczyzna bliska leży na tafli (rama i szkło nie zasłaniają), odbicie w poziomie jest w macierzy rzutu (z odwróconymi ściankami, `GL.invertCulling`). Pierścień ubrań jest w stosie tej kamery. Głowa (normalnie tylko cień w FPP) jest pokazywana na czas renderu tej kamery, tabliczki z napisami (`TextMesh`) ukrywane.
- Menu: `WardrobeMenu` (bez MonoBehaviour) – kategorie z `ClothingDefinition.Category` w kolejności szafy, warianty kategorii (założony oznaczony „●” i nieaktywny) plus „Zdejmij: …”. Wybór zakłada (`Armory.Wear`, kolidujące wracają do szafy) i zostaje w wariantach; PPM/Esc: z wariantów do kategorii, z kategorii wyjście. Szafa trzyma egzemplarze, więc zdjęte ubranie wraca z zawartością kieszeni.
- Opisy kieszeni: `PocketDescriptions.Describe` – nazwa i siatka kieszeni (rozmiar słownie: 1 kratka mała, 2 średnia, do 6 duża), rodzaj punktu dla karabińczyka/troków, „tylko …” przy filtrze tagów, oraz co się mieści: przedmioty z katalogu sprawdzone `Pocket.Accepts`, nazwane przez `TagRegistry.Labels` (najbliższy rodzic tagu z nazwą, inaczej krótka nazwa przedmiotu), najwyżej 4. Nic nie jest wpisane w widok.
- Etykiety: dla każdej kieszeni noszonych rzeczy (ubranie, oporządzenie, ładownice, punkty zewnętrzne) punkt na ekranie z kotwicy kieszeni; `MirrorLabels.Layout` układa je w kolumnie lewej/prawej wg strony punktu, w kolejności wysokości, bez nakładania; linia i kropka do punktu.

## Dane
- Kategorie: bojówki i ogrodniczki „Spodnie”, koszula „Góra”, kurtka „Kurtka”.
- Nazwy tagów (`ItemCatalogBuilder`): magazynek, amunicja luzem, woda, leki i opatrunki, granat, dokumenty, zapalniczka/zapałki, konserwa, nóż, wytrychy, łom, lina, rękawice.

## Testy
`MirrorTests`: rozmiar słownie, dziedziczenie nazw tagów, opis kieszeni zwykłej, z filtrem („tylko leki i opatrunki”) i karabińczyka, zależność opisu od danych, limit i pomijanie ubrań, kategorie i warianty menu, układ etykiet (strony, kolejność, brak nakładania, mieszczenie na ekranie). Test gracza w trybie batch: wejście E z lustra i z szafy, kamera, 11 etykiet, zmiana bojówek na ogrodniczki i z powrotem (ten sam egzemplarz, wytrychy dalej w kieszeni), Esc wstecz i wyjście; zrzut kamery lustra (z pierścieniem). Nakładka IMGUI (etykiety, strzałki) nie renderuje się w batch – sprawdzona tylko pozycja punktów na zrzucie.

- Kategoria „Kolejność warstw” (na końcu, gdy założone są co najmniej dwie rzeczy poza plecakiem): wybór przesuwa rzecz o warstwę bliżej ciała, ze spodu na wierzch; napis na dole pokazuje kolejność od ciała. Szczegóły: [warstwy.md](warstwy.md).

## Otwarte kwestie
- Przy wielu ładownicach etykiet jest dużo (11 przy plate carrierze), kolumny bywają ciasne; brak grupowania ani przełączania „tylko ubranie / tylko oporządzenie”.
- Opis „co się mieści” wymienia pierwsze 4 rodzaje z katalogu, nie najbardziej typowe; kolejność zależy od katalogu.
- Kategorie na razie tylko ubrań z szafy; oporządzenie i plecaki dalej przez skrzynię ze sprzętem.
- Lustro to kamera na cały ekran (nie odbicie na tafli w świecie).
