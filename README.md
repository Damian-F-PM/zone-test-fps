# zone-test-fps

Demo technologiczne modułu FPS (greybox) dla gry o Strefie. Unity 6.6, URP, Input System, Animation Rigging.

Notatki techniczne systemów: `docs/design/` (indeks: `docs/design/README.md`). Ustalenia projektowe gry: Claude Doc „Strefa: dokument gry” (https://claude.ai/artifact/B4wdCetmJAVkPvnR6ViQLR).

## Pierwsze uruchomienie

1. Sklonuj repo do `C:\claude\test_fps` i dodaj folder w Unity Hub (Add → Add project from disk), edytor Unity 6.6.
2. W menu **Strefa → Konfiguruj projekt (URP i Input System)**. Jeśli pojawi się prośba o restart edytora, zrestartuj.
3. **Strefa → Zbuduj scenę testową** tworzy `Assets/Strefa/Scenes/TestGym.unity`. Naciśnij Play. Gdy kod i modele się nie zmieniły od ostatniej przebudowy (odcisk w `Assets/Strefa/Generated/TestGym.fingerprint.txt`), tylko otwiera istniejącą scenę i nie zmienia plików; **Zbuduj scenę testową od nowa (wymuś)** buduje zawsze.
4. Testy: **Window → General → Test Runner → EditMode → Run All**.

## Sterowanie (docelowe)

| Akcja | Klawisz |
| --- | --- |
| Chodzenie | W, S, A, D |
| Low ready / przed siebie / high ready | kółko myszy (w górę podnosi, w dół opuszcza) |
| Celowanie przez przyrządy (ADS) | prawy przycisk myszy (przytrzymany; z low/high ready najpierw wyprowadza broń przed siebie) |
| Strzał (ogień pojedynczy) | lewy przycisk myszy, gdy kursor jest zablokowany |
| Przeładowanie | R: najpełniejszy magazynek z ładownic pod ręką (plecak się nie liczy). Częściowy wraca do ładownicy, pusty spada na ziemię jako przedmiot. Każdy magazynek pamięta swoje naboje (F3: Magazynki) |
| Freelook | lewy Alt (przytrzymany) |
| Linia ekwipunku: bez freelooka cyfry działają na kieszeniach ubrania (linia 1); w trakcie freelooka (lewy Alt przytrzymany) na oporządzeniu (linia 2: kamizelka, rig, ładownice). W linii 2 numer widać tylko przy ładownicach blisko środka ekranu (krąg 30% wysokości), reszta to szare kropki; cyfra działa i tak. Plecak (linia 3) bez zmian | lewy Alt (przytrzymany) + spojrzenie w dół, cyfra |
| Bieg | lewy Shift; dwa razy Shift: sprint taktyczny (broń w górze, szybciej, kończy się przy wysokim tętnie) |
| Wstrzymanie oddechu | lewy Shift w celowaniu na stojąco (3–8 s, krócej przy wysokim tętnie) |
| Kucanie | C (przełącznik) |
| Zablokuj / zwolnij kursor | LPM (pierwsze kliknięcie nie strzela) / Escape |
| Kieszenie: spójrz w dół (broń schodzi do low ready), cyfra przy ikonie bierze przedmiot / wykonuje akcję / chowa trzymany przedmiot; przy kilku przedmiotach otwiera się pierścień wyboru; spojrzenie na kieszeń/ładownicę/komorę plecaka + E zawsze otwiera pierścień; PPM lub spojrzenie w górę zamyka tryb. Ręka wg zegara: przód i lewa strona lewą, od 1:30 do 6 prawą (puszcza chwyt). Magazynek z ładownicy: przeładowanie taktyczne (nowy w dłoni, wypięcie starego, wpięcie nowego, stary do tej ładownicy) | 1–9, 0 |
| Plecak: zdejmij (broń na pas, plecak lewym bokiem do przodu; do 8 kg zostaje w rękach, cięższy: kucasz i kładziesz go przed sobą) / załóż (z rąk, z ziemi; przy ciężkim także ruch). Przedmiot w dłoni (np. lina wyjęta z plecaka) nie blokuje zakładania; zdjęcie z pleców wymaga wolnych rąk | B |
| Szybki dostęp: broń ↔ wybrane narzędzie (ostatnie wzięte do ręki; bez wyboru pierwsze narzędzie w kieszeniach na ciele). Drugie X chowa narzędzie do jego kieszeni i bierze broń z pasa | X |
| Odłóż plecak z rąk na ziemię (gdy nic nie trzymasz) | G |
| Przedmiot na ziemi: spójrz w dół na niego, cyfry 1, 2… to komory plecaka albo „weź” dla luźnego przedmiotu (np. zrzucony magazynek) | 1–9, 0 |
| Upuść przedmiot z dłoni. Narzędzie (wytrych, łom, lina) w dłoni: broń sama idzie na pas i wraca po schowaniu albo upuszczeniu narzędzia | G |
| Drzwi: otwórz / zamknij (patrząc na drzwi) | E |
| Drzwi zamknięte na klucz: najpierw weź wytrych albo łom do ręki (X albo cyfrą z kieszeni), potem praca przy zamku przy przytrzymanym E (dłoń z narzędziem idzie do zamka). Wytrych cicho i wolno (puszczenie zeruje postęp), łom głośno i zostawia ślad | E (przytrzymane) |
| Kopniak w drzwi (na stojąco, bardzo głośno) | F |
| Lina: zawiąż na punkcie kotwicznym (lina w dłoni, wyjmij z plecaka; wystarczy patrzeć w pobliże punktu) / szarpnij, żeby sprawdzić punkt / zwiń | E (przytrzymane) / E / E (przytrzymane) |
| Lina po zawiązaniu zostaje w rękach: przy krawędzi zjazd; puść linę (zostaje zawiązana) | E / G |
| Lina: zjazd przy krawędzi; W hamuje, S puszcza, spacja odbicie od ściany, na końcu liny spacja puszcza | E, W / S, spacja |
| Lina: wspinanie (pod liną albo w trakcie zjazdu) na przemian lewą i prawą ręką w rytmie; S zjazd; na górze E wyjście | LPM / PPM, S, E |
| Rany: stan krwi, bólu i ran w nakładce F3 („Rany”); w pokoju ran czerwone pola zadają rany, zielone leczy; po szkle idź w kucaniu (C), żeby się nie skaleczyć | F3, C |
| Zbrojownia testowa za punktem startu (obróć się): szafa, stojak z bronią, skrzynia ze sprzętem, skrzynka z przedmiotami. Spójrz na stanowisko, E otwiera pierścień wyboru (krótki obrót, działa też kółko myszy) | E, kółko |
| Pierścień wyboru 3D (kieszenie, ładownice, plecak, zbrojownia, lustro): elipsa u góry ekranu, przód = wybrana rzecz (nazwa pod nią). Wycinki pokazują, ile miejsca zajmuje rzecz, pusty łuk to wolne miejsce. Obrót skokowy (w kieszeniach 1 s na krok, wciśnięcia w trakcie czekają w kolejce) | E / Q: obróć, LPM: wybierz, PPM lub Esc: zamknij |
| Schemat kieszeni: przytrzymaj H – półprzezroczysta sylwetka (widok od tyłu, lewa strona po lewej) z czerwonymi (linia 1) i żółtymi (linia 2) znacznikami kieszeni, numerem klawisza i krótką zawartością; znacznik z ciemnym środkiem = kieszeń z tyłu. Cyfra w trakcie sięga do kieszeni linii 1, Alt + cyfra do linii 2 (pierścień albo od razu do ręki). Puszczenie H chowa schemat | H (przytrzymaj), cyfra, Alt + cyfra |
| Przedramię: przytrzymaj Tab – lewa ręka unosi przedramię przed oczy (broń zostaje w prawej, w low ready; przedmiot z lewej dłoni najpierw wraca do kieszeni). Na przedramieniu zegarek (czas gry) i kompas (igła na północ). Urządzenia: skrzynka z przedmiotami w zbrojowni (od razu na przedramię) albo z kieszeni (cyfra, pierścień: „Załóż na przedramię”); zdjęcie w skrzynce. Puszczenie Tab opuszcza rękę | Tab (przytrzymaj) |
| Głowa, twarz, okrycie: w lustrze przy szafie kategorie „Głowa” (czapka, beanie, kominiarka, hełm), „Twarz” (chusta, maska przeciwpyłowa, gogle), „Okrycie” (płaszcz z pałatki, kurtka rozpięta – na oporządzenie). Ładownice pod okryciem są dostępne, ale pierścień obraca się w nich 3× wolniej; na schemacie H mają kreskowany znacznik | lustro / szafa: E |
| Organizery i wejścia do komór plecaka: komora może mieć kilka wejść (kropki: z góry/spod klapy, boczny zamek, dolny zamek, panel przedni; do bocznego obróć plecak strzałką). Pierścień od wejścia: z góry od wierzchu (ostatnio włożone), z dołu od spodu, z boku i z przodu od środka. Organizer (saszetka, kosmetyczka-apteczka, worek, pokrowiec) to jedna pozycja: LPM otwiera jego zawartość („Weź całą” bierze organizer), PPM / Esc wraca do komory | spojrzenie + E, LPM, PPM / Esc |
| Cała linia 1 (wszystkie kieszenie ubrania) w jednym pierścieniu, bez patrzenia w dół; cyfry dalej dają pojedyncze kieszenie | V |
| Stół MOLLE w zbrojowni: E, wybierz kamizelkę/plecak; przeciągnij ładownicę z palety na siatkę (zielone: pasuje, czerwone: nie), przeciągnij poza siatkę albo PPM: zdejmij; Z zapisz preset (presety w skrzyni ze sprzętem), Enter weź (załóż), Esc wyjdź | E, LPM (przeciągnij), PPM, Z, Enter, Esc |
| Karabińczyki i troki: przypięte rzeczy wiszą na zewnątrz (kamizelka: linia 2 z Altem, plecak: po zdjęciu), cyfra albo wzrok + E bierze do ręki, ta sama cyfra przypina z powrotem; na stole MOLLE przeciągnij przedmiot z palety na punkt, PPM odpina. Rzecz na karabińczyku kołysze się i cicho brzęczy przy ruszaniu, zatrzymaniu i skrętach (troki trzymają mocno). Odpaść może tylko przy upadku, który zadaje obrażenia | cyfra / E, stół: LPM, PPM |
| Lustro obok szafy w zbrojowni: E na lustrze (albo „Lustro: przebierz się” w menu szafy) – widok na odbicie, przy kieszeniach noszonego ubrania i oporządzenia opisy (nazwa, rozmiar, co się mieści). Pierścień: kategoria (spodnie, góra, kurtka), potem wariant albo „Zdejmij”; zdjęte wraca do szafy z zawartością kieszeni | E, E / Q / kółko: obróć, LPM: wybierz, PPM / Esc: wstecz i wyjście |
| Nakładka debugowa | F3 |
| Broń z podzespołów (test): następna konfiguracja / wyczyść / brud +25% / zużycie +20% | F4 / F5 / F2 / Shift+F2 |
| Usuń zacięcie (placeholder: przeładowanie zamka; pełne przeładowanie R też usuwa) | T |
| Statusy testowe: tętno +30, zmęczenie długie (0 / 0,4 / 0,8), zmęczone ręce | F10, F11, F12 |
| Ekwipunek testowy: nogi (spodnie / ogrodniczki / nic), kurtka, oporządzenie (plate carrier / chest rig / nic), plecak | F6, F7, F8, F9 |

## Struktura

- `Assets/Strefa/Runtime` — kod gry (`Strefa.Runtime`).
- `Assets/Strefa/Runtime/Inventory` — ekwipunek (`Strefa.Inventory`): definicje przedmiotów, tagi, właściwości, kieszenie z upakowaniem, sloty. Przedmioty testowe: **Strefa → Ekwipunek → Wygeneruj przedmioty testowe** (`Assets/Strefa/Generated/Items`), kontrola tagów: **Strefa → Ekwipunek → Sprawdź tagi**.
- `Assets/Strefa/Runtime/Devices` — urządzenia z podzespołów w slotach (`Strefa.Devices`): broń, później detektory. Części testowe broni: **Strefa → Broń → Wygeneruj części testowe** (`Assets/Strefa/Generated/WeaponParts`). Opis: `docs/design/bron-modulowa.md`.
- `Assets/Strefa/Editor` — generatory sceny i manekina, konfiguracja projektu (`Strefa.Editor`).
- `Assets/Strefa/Tests/EditMode` — testy EditMode.
- `Assets/Strefa/Art` — modele z Blendera (ciało gracza, plecaki, ubrania i kamizelki, łom); źródła `.blend` i skrypty generujące w `ArtSource/`. Opis: `docs/design/assety.md`.
- `docs/design` — krótkie notatki techniczne per system (indeks: `docs/design/README.md`).
- `docs/superpowers/plans` — plany etapów.
- `CLAUDE.md` — architektura i zasady pracy dla Claude.
