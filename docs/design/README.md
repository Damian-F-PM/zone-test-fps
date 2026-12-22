# Notatki techniczne systemów

Jedna krótka notatka na system: stan, kluczowe klasy, dane, otwarte kwestie. Każdy PR zmieniający system aktualizuje jego notatkę. Ustalenia projektowe (co i dlaczego) są w game design document: https://claude.ai/artifact/G7f29LJU8sjr4Anvv7mDwr

| System | Notatka | Stan |
| --- | --- | --- |
| Sceny testowe: TestGym (wszystko), Strzelnica (broń), Tor przeszkód (ruch i ekwipunek), Przeciwnicy (pokoje z przeciwnikami); wspólne klocki | [sceny-testowe.md](sceny-testowe.md) | pierwsza wersja |
| Statusy gracza, kołysanie broni; feeling broni (odrzut jako wymuszenie + PID, chwyt wypoczęty i zmęczony, strojenie pod F1) | [statusy-gracza.md](statusy-gracza.md) | etap 1 + feeling broni |
| Ekwipunek, kieszenie, plecaki | [ekwipunek.md](ekwipunek.md) | zrobione (placeholdery) |
| Ekwipunek: opis całości (jest / planowane) i recenzja | [ekwipunek-opis-systemu.md](ekwipunek-opis-systemu.md), [ekwipunek-recenzja.md](ekwipunek-recenzja.md) | opis na 2026-12-03 |
| Modele placeholderów z Blendera (plecaki, ubrania, kamizelki, łom) | [modele-placeholdery.md](modele-placeholdery.md) | pierwsza wersja |
| Broń z podzespołów, brud i zużycie, tryby ognia (X) | [bron-modulowa.md](bron-modulowa.md) | rdzeń, AR-15 z części, tryby ognia |
| Arsenał: 34 bronie z rzutów (modele z Kreatora FreeCAD), kaliber i pojemność magazynka | [arsenal.md](arsenal.md) | modele i amunicja, reszta statystyk później |
| Rusznikarz: wymiana części z podglądem, szyny ustawiane na łożu i lufie, lasery, kolimator, luneta | [rusznikarz.md](rusznikarz.md) | druga wersja |
| Hideout: ekran stacji (placeholder), czyszczenie broni z rozbieraniem na macie (AR-15) | [hideout.md](hideout.md) | pierwsza wersja |
| Montaż na opaski: latarka na łożu (trytytki, stalowe, ślimakowe, taśma), włącznik z tyłu albo pad żelowy, ciemna piwnica | [montaze-opaski.md](montaze-opaski.md) | pierwszy etap |
| Zacięcia i magazynki | [zaciecia-i-magazynki.md](zaciecia-i-magazynki.md) | zacięcia podpięte, usuwanie placeholder |
| Drzwi i zamki, hałas | [drzwi.md](drzwi.md) | pierwsza wersja |
| Lina: kotwiczenie, zjazd, wspinanie | [lina.md](lina.md) | niedokończone |
| Zbrojownia testowa (szafa, broń, sprzęt, przedmioty) | [zbrojownia.md](zbrojownia.md) | placeholder do debugowania |
| Pierścień wyboru 3D (kieszenie, plecak, zbrojownia, lustro; rozmiar wg pojemności, F/E/Q/R) i koło 2D linii 1 (V) | [pierscien.md](pierscien.md) | druga wersja |
| Kieszenie pod H: plansza (rzut postaci) i dotyk (dłoń po ciele), U przełącza | [schemat-kieszeni.md](schemat-kieszeni.md) | dwa warianty, plansza jako rzut |
| Ręce: model rąk (żądania pasu, obu rąk, jednej ręki i postawy), low ready przy sięganiu, broń w jednej ręce, przedmioty jedno- i dwuręczne, zamiana trzymanego, proceduralne sięganie do ładownic | [rece.md](rece.md) | etap 4 |
| Przedramię (Tab): sloty na urządzenia naręczne, zegarek z czasem gry, kompas | [przedramie.md](przedramie.md) | pierwsza wersja |
| Nakrycia głowy i twarzy, okrycia wierzchnie (płaszcz, rozpięta kurtka: zasłaniają ładownice) | [glowa-i-okrycia.md](glowa-i-okrycia.md) | pierwsza wersja |
| Organizery i warstwy w komorach plecaka (wejścia z kilku stron) | [organizery.md](organizery.md) | pierwsza wersja |
| Stół MOLLE (siatki MOLLE, stół 3D z siedzeniem, układanie ładownic na modelu, presety) | [stol-molle.md](stol-molle.md) | stół 3D |
| Karabińczyki, troki i kieszenie na butelkę (przypinanie na zewnątrz, mocowania plecaków, biwak, hałas, odpadanie) | [karabinczyki.md](karabinczyki.md) | pierwsza wersja |
| Lustro przy szafie (przebieranie, opisy kieszeni) | [lustro.md](lustro.md) | pierwsza wersja |
| Warstwy dynamiczne ubioru: kolejność ubierania (plecak ostatni, przestawianie w lustrze), wypychanie wyższych warstw i maska warstw z danych generatora ubrań, przebieralnia | [warstwy.md](warstwy.md) | pierwsza wersja (nieskompilowana) |
| Fałdy ubrań w ruchu: mapy zmarszczek z generatora (normal mapy, maska stref), wagi z kątów łokci, kolan i uniesienia rąk, shader `Strefa/Ubranie` | [faldy-ubran.md](faldy-ubran.md) | kod gotowy, bez danych z generatora (nieskompilowany w Unity) |
| Rany, krew, ból, hałas kroków | [rany.md](rany.md) | pierwsza wersja |
| Przeciwnicy: warstwy AI (plan), manekin: trafienia w segmenty i strefy krytyczne, pancerz jako dane, rany, ragdoll, przeszukanie ciała, podwórko; żołnierz: percepcja, utility AI, osłony z NavMesha, ukryty dyrektor walki, plac; oddział: mózg oddziału, doktryny bandyci/wojsko, dowódca, okrzyki, frakcje, pole starcia, scenariusze bez gracza; morale; relacje frakcji i oddziały poza bańką (żetony, starcia z tabeli, pustkowie) | [przeciwnicy.md](przeciwnicy.md) | etap 6 (poza bańką, nieskompilowany w Unity) |
| Ruch: inercja z obciążeniem, skok, leżenie, przeskoki i wspinanie, obrys postaci ze sprzętem (przeciskanie, plecak przed sobą), upadki | [ruch.md](ruch.md) | pierwsza wersja |
| Swobodne celowanie (O): broń nie w środku ekranu, martwa strefa, bezwładność (jak w Bodycam) | [swobodne-celowanie.md](swobodne-celowanie.md) | domyślne, O = stare celowanie |
| Wychylanie (Q / E): kamera, tułów i broń w bok, skrócenie przy ścianie | [wychylanie.md](wychylanie.md) | pierwsza wersja |
| Pierwsza pomoc (bandaż, opaska, szyna, leki, stymulant), gojenie ran, zabiegi z minigrami i oględziny (I) | [leczenie.md](leczenie.md) | zabiegi z minigrami na grafice zastępczej; brak zakażenia i gojenia w bazie |
| Trafienie gracza: miejsce zależne od sprzętu (płyta), wstrząs, rana nieobejrzana do oględzin, strzelec testowy | [trafienie-gracza.md](trafienie-gracza.md) | pierwsza wersja (nieskompilowana) |
| Obraz retro i efekty stanu na pikselach | (brak) | wycofany (PR #47 cofnięty w PR #50), wróci później |
| Obóz (ekran czynności nocy, sen, powrót do noclegu) | [oboz.md](oboz.md) | placeholder jako ekran, wersja diegetyczna od nowa |
| Rig postaci: szkielet, łańcuchy IK, wymiary postaci (preset, kości kształtu rozciągające ciało i ubrania), dłonie (rozstaw, kciuk, pozy jako assety, owijanie chwytu), nogi (krok proceduralny, IK stóp do ziemi) | [rig-postaci.md](rig-postaci.md) | etapy 1–3 |
| Teren z fikcyjnej mapy topograficznej (QGIS → GeoJSON → Unity Terrain: poziomice, formy terenu, erozja, drogi, woda, las, bryły budynków) | [teren.md](teren.md) | pierwsza wersja |
| Wyprawa (MVP całej gry): odprawa, mapa podróży ze zdarzeniami, obóz, lokacja, raport | [wyprawa.md](wyprawa.md) | rdzeń (model i treść) |
| Assety graficzne (modele, materiały, Blender) | [assety.md](assety.md) | greybox + modele z Blendera |
| Strefa CAD: dodatek Blendera w stylu Fusion 360 (parametry, historia, relacje złożeniowe) | [blender-cad.md](blender-cad.md) | MVP |
