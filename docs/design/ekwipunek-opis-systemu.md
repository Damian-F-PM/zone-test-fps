# System ekwipunku: opis całości

Stan na 2026-12-03 (main po PR #31). Dokument zbiera w jednym miejscu, jak działa ekwipunek z punktu widzenia gracza i projektu: co jest już w grze, a co jest zaplanowane w kolejnych etapach. Szczegóły techniczne są w notatkach systemów (linki przy sekcjach), sterowanie w `README.md`.

Oznaczenia:
- **[jest]** działa w main (placeholdery, greybox, IMGUI),
- **[w toku]** budowane teraz na osobnej gałęzi,
- **[plan]** ustalone z Damianem, jeszcze nie zaczęte,
- **[pomysł]** luźny pomysł o niskim priorytecie.

## Zasada nadrzędna

Gra ma być **klimatyczna, nie hardkorowa** (Damian, 2026-12-03). Ekwipunek ma dawać poczucie korzystania z prawdziwego sprzętu, ale:
- bez dziesiątek ukrytych wskaźników, o które gracz musi dbać,
- utrudnienia są w 90% sytuacji do zignorowania,
- kara to przede wszystkim coś widocznego albo słyszalnego (przedmiot się buja, brzęczy, szukanie trwa dłużej), a nie liczba w tle.

Każdy kolejny etap jest sprawdzany pod tym kątem. Dokładne rozmiary i masy przedmiotów mogą istnieć w danych, ale gracz ich nie musi znać: widzi je pośrednio (ile wycinków zajmuje rzecz na pierścieniu, czy plecak ląduje na ziemi).

## 1. Ogólny obraz: trzy linie ekwipunku [jest]

Wszystko, co postać ma przy sobie, jest w jednej z trzech linii. Linia wynika z tego, do czego przypięta jest kieszeń, nie z przedmiotu.

| Linia | Co to jest | Dostęp | Typowa zawartość |
| --- | --- | --- | --- |
| 1: ubranie | małe kieszenie spodni, koszuli, kurtki (najwyżej 2 kratki; wyjątek: kieszeń IFAK na lewym udzie 2×2, tylko leki) | cyfry bez Alta, spojrzenie w dół + E | dokumenty, woda, wytrych, łom, rękawice, bandaż, leki |
| 2: oporządzenie | kamizelka (plate carrier, chest rig), ładownice na niej, punkty zewnętrzne kamizelki | cyfry przy przytrzymanym lewym Alcie (freelook), spojrzenie + E | magazynki, granat, opatrunek |
| 3: plecak | komory plecaka, ładownice i punkty zewnętrzne na plecaku | dopiero po zdjęciu plecaka (B) | zapasy, amunicja luzem, liny, woda |

Na ekranie w trybie kieszeni (spojrzenie w dół): ikony z numerami na aktywnej linii, nieaktywna linia jako szare kropki. W linii 2 numery mają tylko ładownice w kręgu ok. 30% wysokości ekranu wokół środka; cyfra działa i tak.

Notatka techniczna: [ekwipunek.md](ekwipunek.md).

## 2. Ubrania i ciało [jest]

- Ciało podzielone na strefy i warstwy. Dwa elementy kolidują tylko w tej samej strefie i warstwie (spodnie i ogrodniczki tak, koszula i kurtka nie).
- Kategorie ubrań w szafie: spodnie (bojówki, ogrodniczki), góra (koszula), kurtka.
- Kieszeń ubrania może być zasłonięta przez kamizelkę (kieszeń koszuli pod plate carrierem), dlatego linia 1 w zestawie testowym to kieszenie spodni.
- Ubrania i kamizelki mają skórowane modele-placeholdery z Blendera, ładownice przyklejają się do ich powierzchni.
- Masa wszystkiego, co postać niesie, trafia do zmęczenia (obciążenie względem masy komfortowej).

## 3. Kieszenie i ładownice [jest]

- Kieszeń ma siatkę w kratkach (1×1 mała, 2×1 średnia, większe w plecakach), filtr tego, co przyjmuje (np. tylko leki), i regułę upakowania (podwójna ładownica 2×1 mieści dwa magazynki STANAG).
- Ładownica to osobny przedmiot z własną kieszenią: `mag_single` 1×1, `mag_double` 2×1, `mag_triple` 3×1, `small` 1×1, `grenade` 1×1, `ifak` 2×2, `admin` 2×1.
- Sięganie: ręka wg zegara (przód i lewa strona lewą ręką, od 1:30 do 6 prawą, puszczając chwyt). Ruch dłoni do kieszeni i z powrotem trwa ułamki sekundy.
- Przeładowanie R bierze najpełniejszy magazynek z ładownic pod ręką (plecak się nie liczy). Częściowy wraca do ładownicy, pusty spada na ziemię. Każdy magazynek pamięta swoje naboje.
- Magazynek wzięty z ładownicy ręcznie: przeładowanie taktyczne (nowy w dłoni, wypięcie starego, stary do tej samej ładownicy).

## 4. Wybór przedmiotu: wzrok, cyfry, menu kołowe [jest] → pierścień 3D [w toku]

### Obecnie [jest]
- Spojrzenie w dół włącza tryb kieszeni (broń schodzi do low ready). Wskazanie wzrokiem z histerezą (zapala się od 8°, gaśnie powyżej 14°). Ładownice na bokach klatki da się wskazać, środkowe i biodrowe tylko cyfrą.
- Cyfra przy ikonie: jeden przedmiot bierze od razu, kilka otwiera menu kołowe. Ta sama cyfra chowa trzymany przedmiot.
- Spojrzenie na kieszeń / ładownicę / komorę + E zawsze otwiera menu kołowe.
- Menu kołowe (IMGUI): pozycje w równych odstępach na okręgu, wybór kierunkiem ruchu myszy, LPM lub E zatwierdza, PPM lub Esc zamyka. Puste pola to wolne miejsce w kieszeni. Kamera stoi, broń wyłączona.

Notatka: [menu-kolowe.md](menu-kolowe.md).

### Pierścień 3D zamiast menu kołowego [w toku, etap A]
- Pierścień w świecie przed kamerą, pochylony do gracza, w rzucie spłaszczona elipsa w górnej części ekranu (ok. 60% szerokości). Przedmioty to małe modele albo ikony po obwodzie.
- **Q / E obraca skokowo o jeden przedmiot, ok. 1 s na krok** (wartość w danych). Przedmiot z przodu jest wybrany: podświetlony, z nazwą. **LPM bierze**, PPM lub Esc zamyka.
- Skutek bez nowych statystyk: im więcej rzeczy w ładownicy, tym dłużej się szuka.
- **Zajętość:** obwód podzielony na wycinki proporcjonalne do miejsca, jakie zajmuje każdy przedmiot, na przemian w odcieniach szarości. Wolne miejsce to pusty fragment. Dokładnego rozmiaru gracz nie widzi liczbą.
- Stanowiska zbrojowni i lustro używają tego samego pierścienia z szybkim obrotem (ok. 0,12 s) i kółkiem myszy, żeby debugowanie nie męczyło.
- Stare menu kołowe 2D zostanie usunięte, jeśli nic go nie używa.

### Cała linia 1 pod jednym klawiszem [w toku, w etapie A]
- Jeden klawisz od razu otwiera pierścień ze wszystkimi kieszeniami ubrania, bez patrzenia w dół. W kodzie wszystkie kieszenie linii 1 działają jak jedna połączona ładownica (wycinki proporcjonalne, wolne miejsce sumaryczne).
- Klawisz: G albo V, zależnie od tego, który jest wolny (G jest dziś zajęte przez upuszczanie z dłoni i odkładanie plecaka).
- Cyfry linii 1 zostają jako szybki dostęp do pojedynczych kieszeni.

## 5. Sięganie na ślepo [plan, etap 3]

- Pod jednym klawiszem półprzezroczysty schemat postaci 2D w pozie T. Ładownice zaznaczone na czerwono, przy każdej jej klawisz i od razu lista zawartości.
- Cel: dostać się do ładownicy bez patrzenia na nią (ładownice środkowe i biodrowe, których nie widać z oczu, sytuacje pod ostrzałem).

## 6. Stół MOLLE i presety [jest]

- Kamizelki i część plecaków mają panele MOLLE (siatka kratek PALS). Ładownica ma ślad w kratkach.
- Stół w zbrojowni: przeciągasz ładownicę z palety na siatkę (zielone pasuje, czerwone nie, z powodem: „poza panelem”, „koliduje z: …”), przeciągnięcie poza siatkę albo PPM zdejmuje.
- Presety układów (Z zapisuje, nazwy „Układ N”); w skrzyni ze sprzętem jako „Preset MOLLE: …” (kamizelka z pustymi ładownicami).
- Ładownice na plecaku należą do linii 3, na kamizelce do linii 2.
- Dane: plate carrier ma panel przedni 6×4 i boczne 2×3; assault pack i Zipperfox 40 l mają panel z tyłu i boczne. Chest rig nie ma jeszcze MOLLE (stare sloty).

Notatka: [stol-molle.md](stol-molle.md).

## 7. Karabińczyki i troki [jest] → uproszczenie kar [plan, etap 5]

### Obecnie [jest]
- Kamizelki i plecaki mają stałe punkty zewnętrzne: **karabińczyk** (małe rzeczy do 2×2: rękawice, woda, lina 15 m) i **troki** (długie i duże do 2×3: łom, liny 15 i 30 m).
- Punkt to kieszeń na jeden przedmiot, dostęp jak ładownica w linii swojego elementu (kamizelka: linia 2, plecak: linia 3).
- Przypinanie na stole MOLLE (przeciągnięcie na punkt). Skrzynka z przedmiotami i zwijanie liny przypinają same, gdy rzecz nie mieści się w kieszeniach.
- Przypięta rzecz wisi widocznie (model zwisa z karabińczyka albo leży w poprzek troków).
- Kary dziś: hałas kroków (karabińczyk +12%, troki +4%) i losowe odpadnięcie (upadek od 2,5 m: karabińczyk 35%, troki 6%; słabsze zdarzenia: twarde lądowanie od 1,2 m z siłą 0,4, co 3 m zjazdu na linie z siłą 0,15).

Notatka: [karabinczyki.md](karabinczyki.md).

### Uproszczenie [plan, etap 5]
- Zostaje tylko to, co widać i słychać: przedmiot się buja i wydaje swój dźwięk.
- Odpadnięcie tylko przy naprawdę dużym upadku. Znikają losowanie przy zjeździe na linie i ukryte procenty.

## 8. Plecaki [jest] → organizery, wiele dostępów, więcej mocowań [plan]

### Obecnie [jest]
- Plecak zdejmuje się klawiszem B. Broń idzie na pas, plecak schodzi lewym bokiem do przodu. Do 8 kg zostaje w rękach, cięższy (i każdy duży plecak ze stelażem) postać kładzie na ziemi i ogląda, kucając. Zakładanie z rąk albo z ziemi.
- Komory dostępne dopiero po zdjęciu (spojrzenie + E albo cyfra). Przedmiot na ziemi: spojrzenie w dół, cyfry to komory albo „weź”.
- Plecaki testowe:

| Plecak | Komory | MOLLE | Punkty zewnętrzne |
| --- | --- | --- | --- |
| mały (greybox) | główna 4×4, dolna 4×4 | nie | karabińczyk, troki |
| ALICE duży, stelaż | główna 6×6, trzy kieszenie 2×3, dwie boczne 1×2, troki pod spodem 4×2 | nie | karabińczyk |
| Bundeswehra (duży) | główna 5×6, klapa 3×1, przednia 3×2, boczne 1×3, dolna od spodu 4×2 | nie | karabińczyk, troki |
| Assault pack | główna 4×5, organizacyjna 3×1 | tył 6×5, boki 3×3 | karabińczyk, troki |
| Zipperfox 40 l | główna 5×6, przednia 4×4 | tył 6×7, boki 4×5 | karabińczyk, troki |

- Ustalone przez Damiana: przy grzebaniu w ekwipunku broń umownie zjeżdża z prawego ramienia jak na klasycznym zawieszeniu dwupunktowym (bez symulacji pasa nośnego), a plecak jest zdejmowany. Animację zdejmowania plecaka trzeba jeszcze poprawić (mało immersyjna).

### Organizery i dostęp z kilku stron [plan, etap 2]
- W komorach plecaka mogą być organizery (wkłady z przegródkami), co daje poczucie korzystania z różnych typów sprzętu.
- Do komory można sięgnąć z kilku miejsc (np. od góry, od spodu, z boku). Przeglądanie zawsze idzie **od wierzchu w dół**: najpierw rzeczy na wierzchu, potem coraz niżej. W połączeniu z pierścieniem znaczy to, że rzecz na dnie wymaga więcej obrotów.

### Dużo mocowań na zewnątrz [plan, etap 4]
- Plecaki mają mieć znacznie więcej miejsc na sprzęt na zewnątrz, jak na zdjęciach referencyjnych Damiana: rękawice, termos, kubek, siekiera, karimata, śpiwór.
- Cel: plecaki mają się wyraźnie od siebie różnić (nie tylko pojemnością).

## 9. Lewe przedramię pod Tab [plan, etap 6]

- Tab unosi lewe przedramię na wysokość oczu.
- Na przedramieniu są sloty: zegarek, kompas, później wyświetlacze (HMI) z detektorów składanych przez gracza.
- Nie zastępuje pierścienia ani kieszeni, to stałe miejsce na urządzenia do odczytu.

## 10. Nakrycia głowy, twarzy i okrycie wierzchnie [plan, etap 7]

- Nowe sloty: nakrycie głowy (headwear) i nakrycie twarzy (facewear).
- Nowa kategoria: **okrycie wierzchnie** (overcoat), noszone na oporządzeniu. Na początek płaszcz z pałatki i rozpięta kurtka. Dobrze izoluje: warto je wziąć na daleką wyprawę, gorzej do szturmu.
- Okrycie **zasłania, ale nie blokuje** ładownic, na które nachodzi: przeszukanie takiej ładownicy trwa 3× dłużej (pierścień obraca się 3× wolniej). Poza tym nic się nie zmienia.
- Modele-placeholdery z Blendera.

## 11. Zbrojownia i lustro (narzędzia testowe) [jest]

- Pokój za punktem startu z czterema stanowiskami (E otwiera menu): szafa (ubrania), stojak z bronią, skrzynia ze sprzętem (zestawy oporządzenia i plecaki, presety MOLLE), skrzynka z narzędziami i przedmiotami (przedmiot trafia do pierwszej pasującej kieszeni linii 1, 2, 3, potem na punkt zewnętrzny, potem do ręki, na końcu na ziemię).
- Lustro obok szafy: widok odbicia, przebieranie menu kołowym (kategoria, potem wariant albo „Zdejmij”), przy każdej kieszeni noszonych rzeczy opis: nazwa, rozmiar słownie (mała, średnia, duża), filtr („tylko leki i opatrunki”) i do 4 rodzajów rzeczy, które się mieszczą. Zdjęte ubranie wraca do szafy z zawartością kieszeni.
- Zbrojownia jest placeholderem do debugowania, nie elementem rozgrywki. Lustro może zostać w obozie / hubie jako sposób na obejrzenie siebie i kieszeni.

Notatki: [zbrojownia.md](zbrojownia.md), [lustro.md](lustro.md).

## 12. Narzędzia w dłoni i szybki dostęp [jest]

- Narzędzie (wytrych, łom, lina) wzięte do ręki: broń sama idzie na pas, dłoń trzyma narzędzie w kadrze. Schowanie albo upuszczenie (G) oddaje broń do rąk.
- X przełącza broń i ostatnio wzięte narzędzie (bierze je z kieszeni na ciele i chowa z powrotem do tej samej kieszeni).

## 13. Powiązania z ranami i innymi systemami [jest]

- **Rany** ([rany.md](rany.md)) nie zmieniają dziś samego ekwipunku. Działają obok: ranna ręka trzęsie dłonią (broń, wytrych) i szybciej męczy na linie, ranna noga spowalnia i daje głośniejsze kroki.
- **Hałas kroków** jest jednym kanałem: dokładają do niego rany nóg i przedmioty przypięte na zewnątrz (dziś mnożnik, po uproszczeniu z etapu 5 tylko dźwięk przedmiotu).
- **Masa** wszystkiego, co postać niesie, wpływa na zmęczenie; ciężki plecak przyspiesza zjazd na linie i szybciej męczy przy wspinaniu.
- **Leczenie** (następny priorytet modułu FPP) skorzysta z istniejącego sięgania do kieszeni: opatrunek, opaska, leki biorą się z IFAK i kieszeni jak każdy przedmiot, a czas sięgnięcia wynika z miejsca (i po etapie A: z obrotów pierścienia).

## 14. Drobne pomysły [pomysł, niski priorytet]

- Dźwięk zamiast wskaźnika: pełny plecak brzęczy i szeleści przy biegu, pusty jest cichy.
- Ręce w kadrze przy sięganiu: dłoń przy pasie dla ładownicy, zdjęcie plecaka z ramienia dla komory.
- Ostatnio używane na wierzchu pierścienia (włożona rzecz wraca na górę).
- Wizualne zużycie sprzętu (brud, przetarcia) bez paska wytrzymałości.
- Szybki zrzut plecaka na ziemię jednym klawiszem przed walką.

## 15. Kolejność etapów (runda 2 ekwipunku)

Każdy etap to osobna gałąź i osobny PR scalany do main.

1. Pierścień 3D + klawisz całej linii 1 [w toku]
2. Organizery w plecakach i dostęp do komory z kilku stron [plan]
3. Schemat sylwetki do sięgania na ślepo [plan]
4. Więcej mocowań na zewnątrz plecaków [plan]
5. Uproszczenie kar z karabińczyków [plan]
6. Tab: przedramię z zegarkiem, kompasem, później HMI [plan]
7. Nakrycia głowy i twarzy, okrycia wierzchnie [plan]

## 16. Otwarte kwestie znane już teraz

- Nakładki (stół MOLLE, etykiety lustra, menu kołowe) są w IMGUI i nie renderują się w testach bez okna; wygląd sprawdzany ręcznie.
- Zdjęte na stole ładownice z zawartością i odpięte rzeczy trafiają do skrzyni „Zdjęte rzeczy” (od 2026-12-12); presety nie zapisują przypiętych przedmiotów.
- Punkty karabińczyków i troków są stałe dla modelu (nie da się dołożyć własnego karabińczyka na dowolną pętlę).
- Rękawice nie mają modelu (szary klocek). Brak karimaty i śpiwora, choć troki są na nie gotowe.

Niezależna recenzja tego dokumentu: [ekwipunek-recenzja.md](ekwipunek-recenzja.md).
