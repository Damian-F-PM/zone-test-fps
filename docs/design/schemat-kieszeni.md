# Schemat kieszeni (H)

## Stan
- **Przytrzymanie H** pokazuje półprzezroczysty schemat 2D: sylwetka w pozie T na ciemnym tle, czerwone znaczniki kieszeni linii 1 (ubranie) i żółte linii 2 (oporządzenie) (linia 1 bez numeru: cała jest pod V; linia 2 z numerem cyfry), kreska do opisu w kolumnie obok sylwetki: klawisz („V” albo „3”), nazwa kieszeni, krótka zawartość („STANAG ×2”, „+2” za resztę). Puszczenie H chowa schemat. Tab zostaje wolny (przedramię). Póki schemat jest otwarty, klawisze idą do menu (`PlayerInputReader.SetMenu`), a mysz dalej obraca kamerę.
- **Widok od tyłu** (jak gracz widzi siebie): lewa strona ciała po lewej. Kieszeń za osią ciała (np. tylna kieszeń spodni) ma znacznik z ciemnym środkiem.
- **Cyfra przy schemacie** działa jak w trybie kieszeni, bez patrzenia w dół: zawsze ładownica linii 2 (Alt nie jest potrzebny). Linia 1 bierze się kołem V. Kieszeń z kilkoma rzeczami otwiera pierścień, z jedną – ręka sięga od razu (magazynek z ładownicy: przeładowanie taktyczne). Pierścień i sięganie trwają po puszczeniu H.
- Plecak (linia 3) nie jest na schemacie; przy oglądanym plecaku H nic nie pokazuje.

## Kluczowe klasy
- `BodySchematic` (Runtime/UI): model bez MonoBehaviour. `PointOf` (punkt kieszeni w układzie postaci → schemat, wysokość postaci = 1), `Layout` (rozsunięcie znaczników bliżej niż `MinMarkerGap`, kolumny opisów po stronie znacznika, kolejność od góry, odstęp `LabelGap`, podniesienie kolumny, gdy za nisko), `ContentsLine`, kształt sylwetki `Body`/`Head`.
- `PocketInteraction.RefreshSchematic` (punkty z rzeczywistych punktów kieszeni na ciele względem postaci, wzrost z wysokości oczu), `DrawSchematic` (IMGUI, placeholder wyglądu). `PlayerInputReader.SchematicHeld` (H).
- Testy: `BodySchematicTests`.

## Otwarte kwestie
- Punkty idą z bieżącej pozy: w kucki schemat się zgniata (wzrost liczony z wysokości oczu, nogi zgięte).
- Wygląd to placeholder IMGUI (prostokąty, kropki); docelowo rysunek sylwetki w stylu gry.
