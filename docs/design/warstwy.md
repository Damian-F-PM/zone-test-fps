# Warstwy dynamiczne ubioru

Ustalenie Damiana (15.12): przydział warstw jest dynamiczny (koszula, na nią kurtka itd.), szelki dopasowują się do tego,
co pod nimi, plecak jest zawsze na ostatniej warstwie, oporządzenie może być pod rozpiętą kurtką albo płaszczem.
Metoda: **wypychanie wyższych warstw** nad niższe (nie ściskanie niższych). Dane daje generator ubrań (repo
generator-ubran, `docs/moduly/warstwy.md`, sekcje „Wypychanie w grze” i „Maska warstw”).

![Przed i po: LBV-88 pod rozpiętą kurtką, LBV-88 na samej koszuli, zestaw jak przy eksporcie](img/warstwy_przed_po.jpg)

Render z Blendera na siatkach z generatora, przesunięcia i maski policzone tym samym kodem C# (`LayerStack`, `LayerFit`)
poza Unity. W grze tego jeszcze nikt nie oglądał (patrz otwarte kwestie).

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
- **Wypychanie** (`LayerStack`): przy każdym przebraniu, w siatce UV ciała 512², od ciała na zewnątrz. E = wierzch tego, co
  już leży pod rzeczą (po ich przesunięciu). Rzecz przesuwa się wzdłuż normalnej ciała (`LayerStack.Offset`):
  na zewnątrz dokładnie tyle, żeby jej spód (R − 3 mm) nie wszedł w to, co pod nią (+ 2 mm luzu); gdy ma miejsce,
  schodzi o E − G (pod spodem mniej niż przy eksporcie: kamizelka z eksportu na kurtce schodzi na samą koszulę), ale nie
  niżej niż do kontaktu. Przesunięcie wygładzone (średnia w promieniu 3 tekseli), przycięte do −6…+12 cm.
- **Kawałki sztywne** (`LayerFit.RigidParts`): spójne kawałki siatki do 1500 wierzchołków (ładownice, kieszenie, klamry,
  osobne obiekty doszywek) przesuwają się w całości (mediana, średnia normalna) i chowają w całości; inaczej ładownica
  daleko od ciała gniotła się i strzępiła na brzegu maski. Wierzchołki rozcięte na szwach UV łączy wspólne położenie.
- **Maska warstw i ciała**: wierzchołek rzeczy jest ukryty, gdy maska ciała (`.maska.png`) którejś rzeczy wyżej zakrywa
  jego punkt UV ciała; ściana z ukrytym wierzchołkiem znika (jak modyfikator Mask w podglądzie generatora). Ciało chowa
  się tak samo pod wszystkimi rzeczami (kopia siatki ciała z mniejszą liczbą trójkątów; powłoki z kodu budują się na
  oryginale). Zrobione na CPU przy przebraniu, nie w shaderze: wynik jak próbkowanie w shaderze wierzchołków z progiem 0,5,
  a działa z każdym materiałem (także z przyszłym shaderem pikselującym) i nie zależy od materiału ubrań.
- **Przebieralnia warstw** w TestGym (na lewo od zbrojowni, `TestSceneKit.BuildLayerRoom`): szafa z rzeczami z generatora
  (koszula, kurtka, kurtka rozpięta, LBV-88; kategoria „Warstwy (generator)” jest też w zwykłych szafach) i lustro.
  Zadanie: gdzie nosisz LBV (na wierzchu: pod ręką; pod rozpiętą kurtką: zasłonięte; pod zapiętą: zakryte).
- F3, linia „Warstwy”: kolejność od ciała i raport ostatniego dopasowania (ile wierzchołków przesuniętych, zakres, ile ukrytych).

## Dane
- `WearableDefinition.LayerData` (`WearableLayerData`): `HeightMap` (`<nazwa>.wysokosc.png`: R wysokość rzeczy nad skórą,
  G co było pod nią przy eksporcie, A gdzie leży; 1 mm na poziom), `BodyMask` (`<nazwa>.maska.png`), `BodyUvChannel` (2 =
  `UVCiala`). Importer `LayerMapImport`: Read/Write, liniowo, bez kompresji i mipmap.
- `BodyMeshBinder` przenosi wszystkie kanały UV (wcześniej tylko 0), więc `UVCiala` dociera do prefabu.
- Rzeczy z generatora (wersja z PR 30 generatora, eksport 15.12): `Art/Characters/Wearables/Gen_*.fbx` z mapami i opisem
  `.ubranie.json`; definicje `gen_shirt`, `gen_jacket`, `gen_lbv88`, `gen_jacket_open` (`ItemCatalogBuilder.GeneratorLayers`).

## Kluczowe klasy
`LayerOrder`, `WornSet` (`Layered`, `MoveLayer`, `CycleInward`, `RankOf`, `AlwaysLast`), `LayerField`, `LayerStack`,
`BodyNormalAtlas` (normalne ciała w UV, 256²), `LayerFit`, `Equipment.Layers.cs` (`RefitLayers`, `LayerTarget`),
`WardrobeMenu.OrderEntries`, `MirrorView.OpenOrder`, `LayerMapImport`.

## Otwarte kwestie
- Nie skompilowane ani nieoglądane w Unity w chwili PR (chmura bez Unity); testy modelu przeszły poza Unity (dotnet z zaślepkami).
- R z generatora to najbliższa powierzchnia nad skórą, więc ładownice daleko od ciała nie podnoszą E: kurtka na LBV
  wychodzi nad panel kamizelki, a ładownice chowa maska (na bokach rozpiętej kurtki); pas LBV i ładownice naramienne
  zostają na wierzchu rozpiętej kurtki.
- Pacha: G z generatora bywa tam za duże (promień przez przerwę pod ramieniem), kurtka schodzi do kontaktu z koszulą.
- LBV-88 jest tu ubraniem (lustro zakłada tylko ubrania), z dwiema małymi ładownicami zamiast pełnego oporządzenia.
- Przebranie liczy wszystko od nowa (ok. 0,1 s na zestaw poza Unity); przy wielu postaciach (przeciwnicy) warto liczyć raz na zestaw.
