# Nakrycia głowy i twarzy, okrycia wierzchnie

## Stan
- **Nakrycia głowy** (kategoria lustra „Głowa”): czapka z daszkiem, czapka zimowa (beanie), kominiarka (głowa + twarz + szyja), hełm (placeholder). **Nakrycia twarzy** („Twarz”): chusta, maska przeciwpyłowa, gogle. Kolizje przez warstwy stref `Head` / `Face`: kominiarka pod hełm, gogle z maską i chustą, czapka z daszkiem nie pod hełm.
- Wybór w lustrze przy szafie (kategorie → warianty) albo w szafie („Załóż”). Wszystkie ubrania z katalogu trafiają do szafy same.
- Widać je na postaci w lustrze i w cieniu; z oczu nie (bryły na kości głowy są jak głowa: tylko cień, lustro włącza je na czas swojego renderu, lista odświeżana co render).
- **Okrycie wierzchnie** (kategoria „Okrycie”, warstwa `WearLayer.Overcoat`): płaszcz z pałatki i kurtka rozpięta, zakładane na oporządzenie (i pod plecak). Okrycie **zasłania, nie blokuje**: kieszenie i ładownice pod nim zostają pod cyframi, ale pierścień wyboru obraca się w nich 3× wolniej (`WornSet.VeiledStepFactor`), a w tytule pierścienia widać „(pod: …)”. Na schemacie H znacznik takiej kieszeni jest kreskowany, w opisie „(pod okryciem)”.
- Które miejsca zasłania – dane `ClothingDefinition.Drapes` (strefa + zakres x względem kości strefy): płaszcz zasłania cały tułów, biodra, ramiona i uda; rozpięta kurtka boki klatki i brzucha (|x| ≥ 7 cm), tył i ramiona, środek z przodu zostaje odkryty.
- **Izolacja**: okrycia mają wartość izolacji per strefa (płaszcz 3 na tułowiu i ramionach, 2 na biodrach; kurtka rozpięta 2). Kanału temperatury jeszcze nie ma: wartość jest w danych i w sumie na F3 („Izolacja”), nic jej nie czyta.

## Kluczowe klasy
- `ClothingDefinition`: `Drapes` (`DrapeRegion`), `Parts` (`WornPart`: bryła na kości), `IsOvercoat`, `Veils`.
- `WornSet.VeiledBy(pocket)`, `IsVeiled`; `IsCovered` pomija warstwę `Overcoat` (okrycie nie zakrywa kieszeni jak kamizelka koszuli).
- `Equipment.BuildVisual`: z `Parts` buduje bryły zamiast powłoki z ciała; bryły na głowie tylko z cieniem.
- `PocketInteraction.OpenRadial` (krok × 3, tytuł), `RefreshSchematic` / `DrawSchematic` (kreskowanie), `SchematicPocket.Veiled`.
- Katalog: `ItemCatalogBuilder.HeadAndFace`, `Overcoats` (id: cap, beanie, balaclava, helmet, bandana, dust_mask, goggles, poncho_cape, jacket_open).

## Otwarte kwestie
- Placeholdery z brył (kule, prostopadłościany) dopasowane na oko do głowy postaci; modele z Blendera później.
- Płaszcz to pudło z paneli: ręce i broń przechodzą przez przód, plecak przez tył.
- Gogle i maska nie zmieniają obrazu ani oddechu (zgodnie z zasadą: bez nowych kar); temperatura/pogoda do zrobienia osobno.
- Pierścień całej linii 1 (V) ma jeden krok dla wszystkich kieszeni (bez spowolnienia pod okryciem).
