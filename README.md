# zone-test-fps

Demo technologiczne modułu FPS (greybox) dla gry o Strefie. Unity 6.6, URP, Input System, Animation Rigging.

Notatki techniczne systemów: `docs/design/` (indeks: `docs/design/README.md`). Ustalenia projektowe gry: Claude Doc „Strefa: game design document” (https://claude.ai/artifact/G7f29LJU8sjr4Anvv7mDwr).

## Pierwsze uruchomienie

1. Sklonuj repo do `C:\claude\test_fps` i dodaj folder w Unity Hub (Add → Add project from disk), edytor Unity 6.6.
2. W menu **Strefa → Konfiguruj projekt (URP i Input System)**. Jeśli pojawi się prośba o restart edytora, zrestartuj.
3. **Strefa → Zbuduj scenę testową** tworzy `Assets/Strefa/Scenes/TestGym.unity`. Naciśnij Play. Gdy kod i modele się nie zmieniły od ostatniej przebudowy (odcisk w `Assets/Strefa/Generated/TestGym.fingerprint.txt`), tylko otwiera istniejącą scenę i nie zmienia plików; **Zbuduj scenę testową od nowa (wymuś)** buduje zawsze. Razem z TestGym budują się dwie mniejsze sceny: `Strzelnica` (wszystkie bronie, amunicja, rusznikarz, panel strojenia F1; stół strzelecki sam wykłada magazynki do broni w rękach) i `TorPrzeszkod` (ruch ze sprzętem: kamizelki, plecaki, kieszenie, jedno M16); opis w `docs/design/sceny-testowe.md`.
4. Testy: **Window → General → Test Runner → EditMode → Run All**.

## Sterowanie (docelowe)

| Akcja | Klawisz |
| --- | --- |
| Chodzenie | W, S, A, D |
| Low ready / przed siebie / high ready | kółko myszy (w górę podnosi, w dół opuszcza) |
| Celowanie przez przyrządy (ADS) | prawy przycisk myszy (przytrzymany; z low/high ready najpierw wyprowadza broń przed siebie) |
| Strzał: pojedynczy (kliknięcie), seria (kliknięcie, cała seria), ciągły (trzymany LPM). Szybkostrzelność z konfiguracji broni; broń powtarzalna i pompka strzelają w tempie przeładowania | lewy przycisk myszy, gdy kursor jest zablokowany |
| Tryb ognia: następna pozycja przełącznika (tryby z konfiguracji, np. AK pojedynczy / ciągły, M16A2 pojedynczy / seria 3, PKM tylko ciągły); pozycja zostaje przy broni | X |
| Przeładowanie (w otwartym menu R cofa / zamyka zamiast przeładowania) | R: najpełniejszy magazynek z ładownic pod ręką (plecak się nie liczy). Częściowy wraca do ładownicy, pusty spada na ziemię jako przedmiot. Każdy magazynek pamięta swoje naboje (F3: Magazynki) |
| Freelook | lewy Alt (przytrzymany) |
| Linie ekwipunku: linia 1 (kieszenie ubrania) nie ma cyfr – cała jest pod V (koło 2D); cyfry 1–9, 0 to zawsze ładownice linii 2 (kamizelka, rig). W trybie kieszeni numer widać przy ładownicach blisko środka ekranu (krąg 30% wysokości) i przy krawędzi dla tych poza kadrem; cyfra działa i tak. Lewy Alt (freelook) przełącza, którą linię wskazuje się wzrokiem. Plecak (linia 3) bez zmian | V, cyfra, lewy Alt |
| Bieg | lewy Shift; dwa razy Shift: sprint taktyczny (broń w górze, szybciej, kończy się przy wysokim tętnie) |
| Wstrzymanie oddechu | lewy Shift w celowaniu na stojąco (3–8 s, krócej przy wysokim tętnie) |
| Kucanie | C (przełącznik; z leżenia: kucanie) |
| Leżenie, czołganie | Z (przełącznik; z leżenia: kucanie) |
| Skok / przeskok / wejście / przejście górą przez płot | spacja (z leżenia: kucanie, z kucania: wstanie) |
| Plecak pchany przed sobą (leżąc); przerzucenie plecaka przez płot albo barierkę: B, stojąc przodem do niej | B (G zostawia plecak) |
| Wychylenie w lewo / w prawo (w staniu i kucaniu, nie w biegu; przy ścianie krótsze). Przy otwartym menu Q / E obracają pierścień zamiast wychylać | Q / E (przytrzymane) |
| Zablokuj / zwolnij kursor | LPM (pierwsze kliknięcie nie strzela) / Escape |
| Kieszenie: spójrz w dół, od 45° (broń schodzi do low ready; wraca poniżej 38°), cyfra przy ładownicy (linia 2) bierze przedmiot / wykonuje akcję / chowa trzymany przedmiot; przy kilku przedmiotach otwiera się pierścień wyboru; spojrzenie na kieszeń/ładownicę/komorę plecaka + F zawsze otwiera pierścień; PPM lub spojrzenie w górę zamyka tryb. Ręka wg zegara: przód i lewa strona lewą, od 1:30 do 6 prawą (puszcza chwyt). Magazynek z ładownicy: przeładowanie taktyczne (nowy w dłoni, wypięcie starego, wpięcie nowego, stary do tej ładownicy) | 1–9, 0 |
| Plecak: zdejmij (broń na pas, plecak lewym bokiem do przodu; do 8 kg zostaje w rękach, cięższy: kucasz i kładziesz go przed sobą) / załóż (z rąk, z ziemi; przy ciężkim także ruch). Przedmiot w dłoni (np. lina wyjęta z plecaka) nie blokuje zakładania; zdjęcie z pleców wymaga wolnych rąk | B |
| Szybki dostęp: broń ↔ wybrane narzędzie (ostatnie wzięte do ręki; bez wyboru pierwsze narzędzie w kieszeniach na ciele). Drugie Y chowa narzędzie do jego kieszeni i bierze broń z pasa | Y |
| Odłóż plecak z rąk na ziemię (gdy nic nie trzymasz) | G |
| Przedmiot na ziemi: spójrz w dół na niego, cyfry 1, 2… to komory plecaka albo „weź” dla luźnego przedmiotu (np. zrzucony magazynek) | 1–9, 0 |
| Upuść przedmiot z dłoni. Narzędzie (wytrych, łom, lina) w dłoni: broń sama idzie na pas i wraca po schowaniu albo upuszczeniu narzędzia | G |
| Drzwi: otwórz / zamknij (patrząc na drzwi) | F |
| Drzwi zamknięte na klucz: najpierw weź wytrych albo łom do ręki (Y albo cyfrą z kieszeni), potem praca przy zamku przy przytrzymanym F (dłoń z narzędziem idzie do zamka). Wytrych cicho i wolno (puszczenie zeruje postęp), łom głośno i zostawia ślad | F (przytrzymane) |
| Drzwi na klucz (szopa na podwórku): klucz w ręce (cyfrą z kieszeni albo prosto z przeszukania), F przy drzwiach | F |
| Przeciwnicy (podwórko, x ≈ 18, z ≈ 50): manekiny stoją, trafienie zadaje ranę (F3: „Przeciwnik: …”). Płyta w kamizelce zatrzymuje kulę (stłuczenie), mózg i serce zabijają od razu, dwa postrzały w tułów albo duża utrata krwi powalają: ranny leży na plecach i wykrwawia się w kilka minut. Martwego przeszukasz: kucnij przy nim (C), spójrz na ciało i F – mrugnięcie, ciało leży na plecach, plecak obok (jak każdy plecak na ziemi). Pierścień: najpierw kieszeń (E / Q, kółko), potem jej zawartość (1 s na krok, kieszeń pod ciałem 3× wolniej); wybrana rzecz trafia do ręki (V chowa). R / PPM wraca do listy kieszeni | C, F, E / Q, F / LPM, R / PPM |
| Żołnierz (plac za podwórkiem, x ≈ 20, z ≈ 66–84): wartownik przy skrzynce z łupem. Spokojny trzyma broń nisko, podejrzliwy wysoko, w walce przed sobą. Widzi w stożku przed sobą (kucającego z bliżej), słyszy kroki i strzały. Skradaj się w kucnięciu za skrzyniami albo wejdź głośno (F3: „Żołnierz: …”, „Dyrektor walki”) | C, F, F3 |
| Oddziały (pole starcia, x ≈ -57..-31, z ≈ 54–86, na lewo za obozem): wojsko (4, dowódca, klin) i bandyci (4, herszt, luźna gromada) patrolują i wpadają na siebie. Okrzyki jako napisy nad głowami („Flankuję z lewej!”, „Osłaniam!”, „Dowódca padł!”). Przeczekaj i dobij zwycięzców albo najpierw zdejmij dowódcę wojska (F3: „Oddział: …” plan, koordynacja, role, morale). Morale: dwie szybkie straty łamią bandytów („Spadam stąd!”, „Nie strzelaj! Poddaję się!”), wojsko cofa się skokami („Wycofujemy się!”), ranny na ziemi woła „Pomocy!”, kolega go odciąga („Ciągnę go!”). Poddany klęczy z rękami w górze, broń na ziemi: podejdź, spójrz na niego i F – plansza (rozbrój i puść / zwiąż / zostaw; E / Q, F) | F, E / Q, F3 |
| Kopniak w drzwi (na stojąco, bardzo głośno; przeniesiony z F, bo F to teraz interakcja) | K |
| Lina: zawiąż na punkcie kotwicznym (lina w dłoni, wyjmij z plecaka; wystarczy patrzeć w pobliże punktu) / szarpnij, żeby sprawdzić punkt / zwiń | F (przytrzymane) / F / F (przytrzymane) |
| Lina po zawiązaniu zostaje w rękach: przy krawędzi zjazd; puść linę (zostaje zawiązana) | F / G |
| Lina: zjazd przy krawędzi; W hamuje, S puszcza, spacja odbicie od ściany, na końcu liny spacja puszcza | F, W / S, spacja |
| Lina: wspinanie (pod liną albo w trakcie zjazdu) na przemian lewą i prawą ręką w rytmie; S zjazd; na górze F wyjście | LPM / PPM, S, F |
| Rany: stan krwi, bólu i ran w nakładce F3 („Rany”); w pokoju ran czerwone pola zadają rany, zielone leczy; po szkle idź w kucaniu (C), żeby się nie skaleczyć | F3, C |
| Leczenie: przedmiot medyczny z kieszeni (cyfra, pierścień, koło V) działa na najgorszą pasującą ranę: bandaż i gaza (krwawienie; bandaż na krwotoku przesiąka, gaza go zatrzyma, ale trwa dłużej), opaska uciskowa (szybko zatrzymuje krwawienie kończyny, ale ją upośledza), szyna (złamanie, skręcenie), leki (mniej bólu, ale znika z oględzin). Gdy nic nie da, przedmiot zostaje w kieszeni. Pokój leczenia za pokojem ran: pole „Zasadzka”, szafka medyczna (F), wyjście na końcu korytarza | 1–9, 0 / V, F |
| Oględziny: przytrzymaj I – po chwili sylwetka z zaznaczonymi ranami i opis słowami (krwawi, boli, opatrzona, w szynie, opaska od N minut, stan ogólny z ilości krwi); świeże trafienie („coś cię trafiło”) sprawdzisz tylko w kucnięciu albo leżąc | I (przytrzymaj) |
| Obóz: spójrz na ognisko, namiot albo wejście i naciśnij F – pierścień czynności (opatrz rany, zdejmij opaskę, wyczyść broń, śpij do świtu). Czynności zjadają noc (zmrok 22:00, świt 05:00), 6 h snu = wypoczęty. Sen zapisuje grę, śmierć wraca do ostatniego noclegu. Obóz testowy na zachód od pokoi (x ≈ −20, z ≈ 62): pola „Ranny przybysz” (22:00) i „Późne przybycie” (01:00) | F, E / Q, F / LPM |
| Zbrojownia testowa za punktem startu (obróć się): szafa, stojak z bronią, skrzynia ze sprzętem, skrzynka z przedmiotami. Podejdź do stanowiska (strefa ok. 1,3 m od niego, celować nie trzeba; przy dwóch obok wygrywa to, w które jesteś zwrócony), F otwiera pierścień wyboru (krótki obrót, działa też kółko myszy) | F, kółko |
| Pierścień wyboru 3D (kieszenie, ładownice, plecak, zbrojownia, lustro): elipsa u góry ekranu, przód = wybrana rzecz (nazwa pod nią). Rozmiar pierścienia to pojemność kieszeni (kieszonka mała, komora plecaka duża), wycinki pokazują, ile miejsca zajmuje rzecz, pusty łuk to wolne miejsce. Obrót skokowy (w kieszeniach 1 s na krok, wciśnięcia w trakcie czekają w kolejce). W otwartym pierścieniu mysz dalej obraca kamerę | E / Q: obróć, F lub LPM: wybierz, R (albo PPM / Esc): wstecz / zamknij |
| Schemat kieszeni: przytrzymaj H – półprzezroczysta sylwetka (widok od tyłu, lewa strona po lewej) z czerwonymi (linia 1) i żółtymi (linia 2) znacznikami kieszeni, klawiszem (linia 1: „V”, linia 2: cyfra) i krótką zawartością; znacznik z ciemnym środkiem = kieszeń z tyłu. Cyfra w trakcie sięga do ładownicy linii 2 (pierścień albo od razu do ręki). Mysz dalej obraca kamerę. Puszczenie H chowa schemat | H (przytrzymaj), cyfra |
| Przedramię: przytrzymaj Tab – lewa ręka unosi przedramię przed oczy (broń zostaje w prawej, w low ready; przedmiot z lewej dłoni najpierw wraca do kieszeni). Na przedramieniu zegarek (czas gry) i kompas (igła na północ). Urządzenia: skrzynka z przedmiotami w zbrojowni (od razu na przedramię) albo z kieszeni (cyfra, pierścień: „Załóż na przedramię”); zdjęcie w skrzynce. Puszczenie Tab opuszcza rękę | Tab (przytrzymaj) |
| Głowa, twarz, okrycie: w lustrze przy szafie kategorie „Głowa” (czapka, beanie, kominiarka, hełm), „Twarz” (chusta, maska przeciwpyłowa, gogle), „Okrycie” (płaszcz z pałatki, kurtka rozpięta – na oporządzenie). Ładownice pod okryciem są dostępne, ale pierścień obraca się w nich 3× wolniej; na schemacie H mają kreskowany znacznik | lustro / szafa: F |
| Organizery i wejścia do komór plecaka: komora może mieć kilka wejść (kropki: z góry/spod klapy, boczny zamek, dolny zamek, panel przedni; do bocznego obróć plecak strzałką). Pierścień od wejścia: z góry od wierzchu (ostatnio włożone), z dołu od spodu, z boku i z przodu od środka. Organizer (saszetka, kosmetyczka-apteczka, worek, pokrowiec) to jedna pozycja: F / LPM otwiera jego zawartość („Weź całą” bierze organizer), R / PPM / Esc wraca do komory | spojrzenie + F, F / LPM, R / PPM / Esc |
| Koło linii 1: wszystkie kieszenie ubrania jako jedna kieszeń, przedmioty równo wokół środka ekranu, bez patrzenia w dół i bez obrotu. Mysz wskazuje kierunkiem (tylko w kole kamera stoi), nazwa wskazanego w środku; F / LPM bierze, R / PPM / V zamyka. Z przedmiotem w ręce V chowa go z powrotem do kieszeni, z której go wzięto (gdy tam nie wejdzie, do pierwszej wolnej na ciele) | V, mysz, F / LPM, R / PPM |
| Stół MOLLE w zbrojowni: F, wybierz kamizelkę/plecak; postać siada, model stoi na blacie. Przeciągnij ładownicę z palety (prawa strona) albo z kratownicy obok modelu na slot na modelu (zielone: pasuje, czerwone: nie); Q / E obraca model (widać panele tej strony); przeciągnij poza model albo PPM: zdejmij; Z zapisz preset (presety w skrzyni ze sprzętem), Enter weź (załóż), R / Esc wstań | F, LPM (przeciągnij), PPM, Q / E, Z, Enter, R / Esc |
| Karabińczyki i troki: przypięte rzeczy wiszą na zewnątrz (kamizelka: linia 2, plecak: po zdjęciu), cyfra albo wzrok + F bierze do ręki, ta sama cyfra przypina z powrotem; na stole MOLLE przeciągnij przedmiot z palety na punkt, PPM odpina. Rzecz na karabińczyku kołysze się i cicho brzęczy przy ruszaniu, zatrzymaniu i skrętach (troki trzymają mocno). Odpaść może tylko przy upadku, który zadaje obrażenia | cyfra / F, stół: LPM, PPM |
| Lustro obok szafy w zbrojowni: F przy lustrze (albo „Lustro: przebierz się” w menu szafy) – widok na odbicie, przy kieszeniach noszonego ubrania i oporządzenia opisy (nazwa, rozmiar, co się mieści). Pierścień: kategoria (spodnie, góra, kurtka), potem wariant albo „Zdejmij”; zdjęte wraca do szafy z zawartością kieszeni | F, E / Q / kółko: obróć, F / LPM: wybierz, R / PPM / Esc: wstecz i wyjście |
| Latarka na broni: włącz / zgaś (lewa ręka sięga do włącznika: z tyłu latarki wolniej, pad żelowy szybko). Latarkę przypina się na stole z opaskami przed ciemną piwnicą (x ≈ −18, z ≈ 34): F – przypnij (trytytki, stalowe trytytki, opaski ślimakowe, taśma), zmień opaski, stronę, przód / tył łoża, włącznik, zdejmij | L, stół: F |
| Nakładka debugowa | F3 |
| Strzelnica do strojenia broni: scena `Strzelnica` (menu Strefa → Zbuduj strzelnicę) albo F1 w TestGym (rozrzut na tarczy 20 m). Wybór broni, suwaki odrzutu, kołysania, ADS i obu chwytów (wypoczęty / zmęczony), statusy, rozrzut na tarczy 25 m; Zapisz / Cofnij / Osobne strojenie dla tej broni | F1 (panel), Esc (kursor do suwaków) |
| Chwyt broni: wypoczęty (zmęczenie długie < ok. 0,7) trzyma dalej na łożu i pochyla się do przodu, mniej kołysze i łagodniej odrzuca; zmęczony trzyma przy gnieździe magazynka, wyprostowany | F11 (zmęczenie długie) |
| Rusznikarz (stół obok zbrojowni, x ≈ 9,5, z ≈ −4,5): spójrz na stół, F – usiądź. Punkt montażu: LPM albo W / S + F; warianty: A / D albo kółko (od razu na broni, słupki pokazują zmianę); W / S albo linijka ząbków przesuwa dodatek po szynie co ząbek (chwyt przedni trzymany na godz. 6–9 i w zasięgu ręki, tylko jeden w broni); szyna na łożu / lufie: zegar obok broni (klik albo Z / X: godzina co 30°), W / S płynnie wzdłuż, C albo przyciski: mocowanie (śruby, obejmy, trytytki, taśma); F / Enter zostaw, Esc wróć; Q / E albo PPM obraca broń; Esc w widoku broni wstaje | F, LPM, A / D, W / S, Z / X, C, Esc |
| Laser na broni: włącz / wyłącz; podgląd IR (widać laser podczerwieni). Luneta powiększa obraz w okularze w celowaniu (PPM), kolimator: kropka w tubusie | J / N |
| Broń z podzespołów (test, AR-15: M16A2 → M4A1 → M16A1, potem 34 bronie arsenału z modeli z rzutów; stojak z bronią w zbrojowni wybiera wprost, magazynki do każdej w skrzynce z przedmiotami): następna konfiguracja / wyczyść / brud +25% / zużycie +20% | F4 / F5 / F2 / Shift+F2 |
| Usuń zacięcie (placeholder: przeładowanie zamka; pełne przeładowanie R też usuwa) | T |
| Statusy testowe: tętno +30, zmęczenie długie (0 / 0,4 / 0,8), zmęczone ręce | F10, F11, F12 |
| Ekwipunek testowy: nogi (spodnie / ogrodniczki / nic), kurtka, oporządzenie (plate carrier / chest rig / nic), plecak | F6, F7, F8, F9 |

## Struktura

- `Assets/Strefa/Runtime` — kod gry (`Strefa.Runtime`).
- `Assets/Strefa/Runtime/Inventory` — ekwipunek (`Strefa.Inventory`): definicje przedmiotów, tagi, właściwości, kieszenie z upakowaniem, sloty. Przedmioty testowe: **Strefa → Ekwipunek → Wygeneruj przedmioty testowe** (`Assets/Strefa/Generated/Items`), kontrola tagów: **Strefa → Ekwipunek → Sprawdź tagi**.
- `Assets/Strefa/Runtime/Devices` — urządzenia z podzespołów w slotach (`Strefa.Devices`): broń, później detektory. Części testowe broni: **Strefa → Broń → Wygeneruj części testowe** (`Assets/Strefa/Generated/WeaponParts`). Opis: `docs/design/bron-modulowa.md`.
- Chwyty broni (walce na broni, dłonie dobierają nadgarstek same): poprawki w trybie gry w **Strefa → Narzędzia → Kalibracja chwytów broni**, przegląd wszystkich broni **Strefa → Narzędzia → Zrzuty trzymania wszystkich broni** (PNG w `Zrzuty/Chwyty`). Opis: `docs/design/rig-postaci.md`.
- Scenariusz walki bez gracza (wojsko przeciw bandytom, symulacja modeli AI bez Play Mode): **Strefa → Scenariusz walki** albo batch `-executeMethod Strefa.Editor.Enemies.CombatScenario.Run -czas 180 -przebiegi 5`; log w `Logs/Scenariusze/` w katalogu projektu (JSON + CSV; pełna ścieżka w logu Unity). Opis: `docs/design/przeciwnicy.md`.
- `Assets/Strefa/Editor` — generatory sceny i manekina, konfiguracja projektu (`Strefa.Editor`).
- `Assets/Strefa/Tests/EditMode` — testy EditMode.
- `Assets/Strefa/Art` — modele z Blendera (ciało gracza, plecaki, ubrania i kamizelki, łom); źródła `.blend` i skrypty generujące w `ArtSource/`. Opis: `docs/design/assety.md`.
- `docs/design` — krótkie notatki techniczne per system (indeks: `docs/design/README.md`).
- `docs/superpowers/plans` — plany etapów.
- `CLAUDE.md` — architektura i zasady pracy dla Claude.
