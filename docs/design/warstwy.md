# Warstwy dynamiczne ubioru

Ustalenie Damiana (15.12): przydział warstw jest dynamiczny (koszula, na nią kurtka itd.), szelki dopasowują się do tego,
co pod nimi, plecak jest zawsze na ostatniej warstwie, oporządzenie może być pod rozpiętą kurtką albo płaszczem.
Metoda: **wypychanie wyższych warstw** nad niższe (nie ściskanie niższych). Dane daje generator ubrań (repo
generator-ubran, `docs/moduly/warstwy.md`, sekcje „Wypychanie w grze” i „Maska warstw”).

![Przed i po: LBV-88 pod rozpiętą kurtką, LBV-88 na samej koszuli, zestaw jak przy eksporcie](img/warstwy_przed_po.jpg)

Render z Blendera na siatkach z generatora (wierzchołki rozcięte na szwach UV jak w Unity, ładownice jako osobne
obiekty, tylne ściany niewidoczne jak w Unity), przesunięcia i maski policzone tym samym kodem C# (`LayerStack`,
`LayerFit`) poza Unity.

## Stan
- **Kolejność ubierania** (`WornSet.Layered`, `LayerOrder`): każda założona rzecz ma klucz; nowa wchodzi za ostatnią
  o randze nie wyższej niż jej (rangi jak `rdzen/kolejnosc.py` generatora: bielizna 0,5, ubranie 1,5, wierzchnie 3,
  pancerz 4, oporządzenie 4,5, okrycie wierzchnie 5; `WearableDefinition.LayerRank` nadpisuje). Koszula założona
  po kurtce i tak jest pod nią. Plecak (`BackpackDefinition`) zawsze ostatni, nie da się go przestawić ani nic za niego wsunąć.
- **Przestawianie**: lustro, kategoria „Kolejność warstw” (gdy założone są co najmniej dwie rzeczy poza plecakiem):
  wybór rzeczy = o warstwę bliżej ciała, ze spodu wraca na wierzch (`Equipment.CycleLayerInward`, `WornSet.MoveLayer`).
- **Kieszenie po przestawieniu**: dla przestawionych par liczy się kolejność (kamizelka pod zapiętą kurtką ma zakryte
  ładownice). Okrycie wierzchnie (rozpięta kurtka, płaszcz) dalej tylko zasłania (szukanie 3× wolniej). Pary nieruszone
  liczą się jak dotąd z warstw pokrycia (`WornSet.IsCovered`).
- **Nakładanie** (domyślne, Damian 15.12: „ubrania robią overlapping i przykrywają się nawzajem… nie zwiększać rozmiar,
  taśmy od szpeju bezpośrednio na ubraniach”; `LayerFitMode.Overlap`): ubrania i okrycia zostają w kształcie z eksportu,
  tylko maska chowa to, co pod nimi. Dopasowuje się sam szpej (pancerz, oporządzenie, plecak: `LayerVariants.Conforms`):
  schodzi o tyle, o ile pod nim ubyło od eksportu (E − G, nie niżej niż do kontaktu), a wychodzi tylko do kontaktu
  (`LayerStack.Offset`); klamry i taśmy na panelu idą razem z panelem (sam kontakt wciskał je w panele).
  G szpeju liczy się nie niżej niż R − 2 cm (`GearOwnMax`: klamry poza podkładem miały G = 0 i wisiały), a wierzchołki
  bez wartości w mapie idą za sąsiadami po siatce (`LayerFit.SmoothDisplacement`, wypełnienie).
  Szpej pod nieruchomym ubraniem wyżej (poła rozpiętej kurtki) chowa się wierzchołkami tam, gdzie poła leży w mapie
  (`LayerStack.UnderFixedAbove`): nic nie przebija pół, w rozpięciu widać ładownice, przecięte brzegiem poły. Rozpięta kurtka nad szpejem
  nie rośnie, tylko się rozwiera (niżej). Wypychanie i spłaszczanie zostają w lustrze do porównania.

![Nakładanie: LBV pod rozwartą kurtką, LBV na kurtce, LBV na koszuli](img/warstwy_nakladanie.jpg)

- **Wypychanie** (do porównania; `LayerStack`): przy każdym przebraniu, w siatce UV ciała 512², warstwa po warstwie od ciała
  (`Build`). E = wierzch tego, co już leży pod rzeczą (po ich przesunięciu). Rzecz przesuwa się wzdłuż normalnej ciała
  (`LayerStack.Offset`): na zewnątrz dokładnie tyle, żeby jej spód (R − 3 mm) nie wszedł w to, co pod nią (+ 2 mm luzu);
  gdy ma miejsce, schodzi o E − G (pod spodem mniej niż przy eksporcie: kamizelka z eksportu na kurtce schodzi na samą
  koszulę), ale nie niżej niż do kontaktu. Przesunięcie wygładzone w UV (średnia w promieniu 3 tekseli), przycięte
  do −6…+12 cm, a potem jeszcze po siatce rzeczy (8 przebiegów Laplace'a, szwy zszyte po położeniu): na granicy wysp UV
  ciała (pacha, bok) poła się nie strzępi. Trójkąt, który po przesunięciu się odwrócił (w grze znika przez culling
  i wygląda jak dziura), dostaje mniejsze przesunięcie wierzchołków, aż się nie odwraca (`LayerFit.Untangle`).
- **Prawdziwa wysokość** (`BodyNormalAtlas` z położeniami ciała): wysokość wierzchołka nad skórą = odległość od punktu
  skóry pod jego UV ciała wzdłuż normalnej. Po wypchnięciu rzeczy jej widoczne sztywne kawałki podnoszą E
  (`LayerStack.Raise`: trójkąty w UV ciała, stok 5 mm na teksel dookoła): R z generatora to najbliższa powierzchnia nad
  skórą, a ładownice odstają o kilka cm więcej. Kawałki, które i tak schowają się pod wyższą rzeczą (jest nad nimi
  w mapie, `LayerStack.PresentAbove`), wierzchu nie podnoszą: poła rozpiętej kurtki leży na kamizelce i nie rozdyma się
  nad schowanymi ładownicami.
- **Kawałki sztywne** (`LayerFit`): osobny obiekt `rzecz__część` z generatora (ładownica z klapką, pas, doszywka, do 1500
  wierzchołków) jest sztywny w całości, w reszcie siatki spójne kawałki do 1500 wierzchołków. Kawałek idzie za
  przesunięciem w zaczepie (wierzchołek najbliżej ciała), nie niżej niż na to, co pod spodem; gdzie mapy rzeczy nie ma
  (ładownica barkowa nad dziurą mapy), kładzie się na tym, co pod spodem. Wierzchołki bez mapy nie głosują.
- **Maska warstw i ciała**: wierzchołek rzeczy jest ukryty, gdy maska ciała (`.maska.png`) którejś rzeczy wyżej zakrywa
  jego punkt UV ciała; ściana z ukrytym wierzchołkiem znika (jak modyfikator Mask w podglądzie generatora). Sztywny kawałek
  chowa się w całości, gdy ukryta jest większość jego wierzchołków albo gdy leży pod wyższą rzeczą (jest nad nim w mapie
  albo jej wierzch jest wyżej, `LayerStack.UnderSurfaceAbove`, zapas 1,5 cm): osobny obiekt (ładownica) od 50%
  wierzchołków, kawałek siatki od 80%. Tak znikają ładownice pod połą rozpiętej kurtki, gdzie kurtka nie dotyka ciała
  i nie ma maski. Długi sztywny kawałek (ponad 30 cm, pas, także osobny obiekt) chowa się wierzchołkami: pod połą znika,
  w rozpięciu widać. Ukrywanie liczy się po wypchnięciu całego stosu. Ciało chowa się pod maskami wszystkich rzeczy (kopia siatki
  ciała z mniejszą liczbą trójkątów; powłoki z kodu budują się na oryginale). Zrobione na CPU przy przebraniu, nie
  w shaderze: działa z każdym materiałem (także z przyszłym shaderem pikselującym).
- **Spłaszczanie** (do porównania, prośba Damiana 15.12; `LayerFitMode.Flatten`, lustro → „Kolejność warstw” → ostatni
  wpis „Dopasowanie: …” przełącza nakładanie → wypychanie → spłaszczanie, F3 dopisuje tryb): od wierzchu do ciała, rzecz na wierzchu zostaje jak w eksporcie,
  nic nie wychodzi na zewnątrz: rzecz schodzi tam, gdzie pod nią jest mniej niż przy eksporcie, a każda niższa tak,
  żeby jej wierzch był pod spodem rzeczy wyżej (R − grubość − 2 mm), nie niżej niż do skóry.
  Sztywne kawałki się nie spłaszczają (idą za zaczepem); ładownica pod połą chowa się już od ćwierci, kawałek siatki od
  połowy.
- **Rozwarcie nad szpejem** (prośba Damiana 15.12): rozpięte okrycie z wariantem „rozwarcie” z generatora (0.7.1,
  `maska_ciala.warianty.rozwarcie`) rozchyla poły, gdy pod nim jest pancerz albo oporządzenie (ranga 4 ≤ r < 5,
  `LayerVariants.UseOpen`): klucz kształtu `rozwarcie` = 1, `rozpieta` = 0, mapy `.rozwarcie.*` i kanał UV
  `UVCiala_rozwarcie` zamiast zwykłych. Dopasowanie liczy się na kształcie z kluczami, do siatki idzie różnica
  (`LayerVariants.Posed`/`Unposed`), GPU dodaje klucze z powrotem. Na LBV-88 widać przednie ładownice; boczne i dolne
  zostają pod połami (zawias poły ok. 15 cm od środka w generatorze).

![Rozpięta kurtka na LBV-88: zwykła i rozwarta (przód, skos)](img/warstwy_rozwarcie.jpg)
- **Klucze korekcyjne rąk** (decyzja Damiana 15.12, „blendshape korekcyjny w grze”; generator PR 43): długie okrycia
  (szynel `gen_greatcoat`) mają klucze `korekta_reka_<L|P>_<bok|przod|gora>` i w opisie sekcję `korekty`.
  `Equipment.UpdateCorrectives` (LateUpdate) liczy kierunek UpperArm → LowerArm w układzie postaci, przelicza na układ
  kończyny [na zewnątrz, przód, góra] (`ArmCorrectives.ToLimb`) i wagi Sheparda (`ArmCorrectives.Weights`, kąt^−2;
  punkty bez klucza, poza A i ręka w dół, tylko w sumie). Dopasowanie warstw liczy bez tych kluczy.
- **Fałdy w ruchu** (mapy zmarszczek z generatora, shader `Strefa/Ubranie`): [faldy-ubran.md](faldy-ubran.md).
- **Przebieralnia warstw** w TestGym (na lewo od zbrojowni, `TestSceneKit.BuildLayerRoom`): szafa z rzeczami z generatora
  (koszula, kurtka, kurtka rozpięta, LBV-88; kategoria „Warstwy (generator)” jest też w zwykłych szafach) i lustro.
  Zadanie: gdzie nosisz LBV (na wierzchu: pod ręką; pod rozpiętą kurtką: zasłonięte; pod zapiętą: zakryte).
- F3, linia „Warstwy”: kolejność od ciała i raport ostatniego dopasowania (ile wierzchołków przesuniętych, zakres, ile ukrytych).

## Dane
- `WearableDefinition.LayerData` (`WearableLayerData`): `HeightMap` (`<nazwa>.wysokosc.png`: R wysokość rzeczy nad skórą,
  G co było pod nią przy eksporcie, A gdzie leży; 1 mm na poziom), `BodyMask` (`<nazwa>.maska.png`), `BodyUvChannel` (2 =
  `UVCiala`), `Open` (`WearableLayerVariant`: klucz kształtu, klucze zastępowane, mapy i kanał UV wariantu; kanał z opisu
  `.ubranie.json`). Importer `LayerMapImport`: Read/Write, liniowo, bez kompresji i mipmap. FBX w `Characters/Wearables`
  importują klucze kształtu (`CharacterModelImport`).
- `BodyMeshBinder` przenosi wszystkie kanały UV (wcześniej tylko 0), więc `UVCiala` dociera do prefabu.
- Rzeczy z generatora (wersja z PR 30 generatora, eksport 15.12; kurtka rozpięta z PR 32, z rozwarciem): `Art/Characters/Wearables/Gen_*.fbx` z mapami i opisem
  `.ubranie.json`; definicje `gen_shirt`, `gen_jacket`, `gen_lbv88`, `gen_jacket_open` (`ItemCatalogBuilder.GeneratorLayers`).
- Spodnie bojówki (`pants_cargo`) od 17.12 mają model z generatora `Gen_Spodnie` (generator 0.8.0, preset bojówki, eksport 16.12)
  zamiast starej powłoki `Clothing_PantsCargo`, która nie miała maski ciała, więc skóra nóg przebijała w ruchu (`ItemCatalogBuilder.UseGeneratorModel`).

## Ubrania z wtyczki kroju
Spodnie, sweter i kurtka z wtyczki do Blendera (repo `nowy_generator_ubran`), po trzy na komplet: `Lekki`, `Mundur`, `Zimowy`
(`ItemCatalogBuilder.CutOutfits`, w lustrze „Nowy krój”). Scena do oglądania: `Ubrania` (`sceny-testowe.md`).

- **Klucze korekcyjne** barków, łokci, bioder i kolan rozpoznaje się po nazwie w siatce (`Knee_Left_060`, `Arm_Right_Down`, `Hip_Both_085`);
  wagi co klatkę z kątów stawów, tymi samymi wzorami co w Blenderze (`GarmentCorrectives`, `Equipment.GarmentShapes.cs`).
- **Maska** `<nazwa>.maska.png`: R chowa skórę, G chowa niższe ubrania. G ma szerszy margines przy brzegach, żeby spod kurtki nie znikał sweter
  widoczny w wycięciu kołnierza. Stare maski mają oba kanały równe, więc działają jak dotąd.
- **`WearableLayerData.Cloth`**: długie siatki to tkanina i chowają się wierzchołkami, siatki do 30 cm (kieszeń, łata, guzik) znikają w całości od 25% pod maską.
- **Kolory** szwów, brzegów i guzików z sekcji `kolory` w `.ubranie.json`; tkanina matowa i dwustronna (`Greybox_Tkanina`), detale jednostronne.
- Rzecz z maską ciała rzuca cień (dawniej ubrana postać rzucała tylko cień dłoni i stóp).
- Spodnie mają rangę 1,4, więc wchodzą pod sweter także wtedy, gdy zakłada się je po nim.
- **Automatyczna przymiarka** (`ClothingPosesTests`, PlayMode) wymaga trzech konkretnych sylwetek, co najmniej siedmiu różnych póz, ciała i właściwych powłok ubrań z widocznymi trójkątami. W `Logs/przymiarka.csv` liczy trafienia od 1,5 do 10 mm łącznie dla każdej pary warstw wraz z detalami. Trafienia powyżej 10 do 30 mm przy zbliżonych normalnych zapisuje osobno do oględzin, bo promień może trafić np. w drugi rękaw. Wiersze rozciągnięcia podają promile krawędzi wydłużonych ponad dwukrotnie i największy iloraz długości. Oba pomiary uwzględniają wydłużenie o co najmniej 1 cm.
- Brak mapy wysokości: kamizelka i szelki nie podnoszą się na nową kurtkę i mogą się w nią wcinać.

## Kluczowe klasy
`LayerOrder`, `LayerVariants`, `ArmCorrectives`, `Equipment.Correctives.cs`, `WornSet` (`Layered`, `MoveLayer`, `CycleInward`, `RankOf`, `AlwaysLast`), `LayerField`, `LayerStack`,
`BodyNormalAtlas` (normalne ciała w UV, 256²), `LayerFit`, `Equipment.Layers.cs` (`RefitLayers`, `LayerTarget`),
`WardrobeMenu.OrderEntries`, `MirrorView.OpenOrder`, `LayerMapImport`.

## Otwarte kwestie
- Ładownice przy brzegu poły są przecięte trójkątami (schodkowy brzeg za połą).
- Klamry przy naramiennikach LBV na samej koszuli częściowo w panelu; na kurtce taśma przecina klamrę.
- Pas LBV na samej koszuli odstaje od bioder (najbardziej z tyłu). Brzegi paneli przy połach są schodkowe (maska ciała kurtki tnie trójkątami).
- Na barkach rozpiętej kurtki zostają drobne wgniecenia i wąskie szczeliny przy kołnierzu.
- Spłaszczanie pod rozpiętą kurtką: brzegi paneli LBV i dolne taśmy z klamerkami przebijają poły (sztywne kawałki
  nie spłaszczają się); w porównaniu z Unity wypychanie wygląda lepiej i zostaje domyślne.
- Koszula przebija kurtkę u nasady kołnierza (obie kurtki). Próba chowania wierzchołków nad prawdziwym wierzchem wyższej
  rzeczy robiła dziury przy LBV na wierzchu (UV ciała pach łapało cudze taśmy), więc wycofana.
- Pacha: G z generatora bywa tam za duże (promień przez przerwę pod ramieniem), kurtka schodzi do kontaktu z koszulą
  i pod pachą zostaje mała dziura (widać ją też bez LBV).
- Ładownice barkowe LBV na wierzchu sterczą przed barkiem ze szparą od boku: tak są w eksporcie z generatora.
- LBV na samej koszuli: pas zostaje na wysokości z eksportu (mapa mówi, że pod nim nic nie było), panele schodzą o ok. 4 cm.
- LBV-88 jest tu ubraniem (lustro zakłada tylko ubrania), z dwiema małymi ładownicami zamiast pełnego oporządzenia.
- Czas przebrania: ok. 0,15 s na zestaw poza Unity (dotnet, Release), w edytorze więcej; przy wielu postaciach
  (przeciwnicy) warto liczyć raz na zestaw albo w tle.
