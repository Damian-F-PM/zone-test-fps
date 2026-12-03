# Recenzja systemu ekwipunku

Recenzja dotyczy dokumentu `ekwipunek-opis-systemu.md` (stan na 2026-12-03) i jest recenzją niezależną, sprawdzoną z tabelą sterowania w `README.md` i z kodem wejść (`PlayerInputReader`).

## Podsumowanie

Obecny stan ekwipunku jest spójny i mocno osadzony w fizyczności (linie, sięganie wg zegara, przeładowanie z ładownic), ale już dziś ma więcej równoległych dróg dostępu niż typowy gracz zapamięta. Plany z rundy 2 w większości dokładają kolejne drogi (pierścień, klawisz linii 1, schemat sylwetki, Tab, organizery, dostęp z kilku stron) zamiast zastępować istniejące, więc suma przekracza zasadę „klimatyczna, nie hardkorowa”. Najpoważniejszy problem liczbowy to obrót pierścienia 1 s na krok, który razem z mnożnikiem 3× pod okryciem zamieni szukanie rzeczy w odczuwalną karę czasową, a nie w „drobną, do zignorowania”. Wejścia mają kilka kolizji (E, Q, G, LPM, PPM, Esc, cyfry), a zatwierdzanie i anulowanie różni się między menu kołowym, pierścieniem i stołem MOLLE. Dokument nie opisuje zachowania w walce ani kontrolera.

## 1. Złożoność

Policzyłem, co gracz musi poznać, żeby swobodnie korzystać z ekwipunku po etapach 1 do 7 (stan obecny plus plany):

- mechaniki i pojęcia: trzy linie, tryb kieszeni (spojrzenie w dół), wskazanie wzrokiem, menu kołowe albo pierścień, połączony pierścień linii 1, schemat sylwetki, plecak zdjęty / w rękach / na ziemi, przedmioty na ziemi, punkty zewnętrzne, stół MOLLE, organizery, dostęp do komory z kilku stron i kolejność od wierzchu, przedramię, okrycie zasłaniające ładownice, przeładowanie automatyczne i taktyczne, szybki dostęp X; razem ok. 16 pojęć;
- klawisze związane z ekwipunkiem: 1 do 0, lewy Alt, E, Q, LPM, PPM, Esc, B, G, X, R, klawisz linii 1 (G albo V), klawisz schematu sylwetki, Tab; razem 14 klawiszy lub grup.

**1.1. Trzy drogi do tej samej kieszeni linii 1 i 2 (wysoki).** Po etapach 1 i 3 do ładownicy prowadzą: cyfra (z Altem lub bez), wzrok + E, klawisz linii 1 i schemat sylwetki. Każda ma własną logikę wyświetlania numerów. Propozycja: scalić klawisz linii 1 i schemat sylwetki w jeden klawisz przytrzymywany (np. V), który pokazuje sylwetkę z liniami 1 i 2 i numerami przy każdej kieszeni. Wtedy Alt wraca do roli samego freelooka, a cyfry zawsze znaczą to samo. Spojrzenie w dół + E zostaje jako droga „immersyjna”.

**1.2. Lewy Alt jako przełącznik linii (wysoki).** Ten sam klawisz cyfry robi coś innego zależnie od przytrzymanego Alta, a Alt jest też freelookiem. To ukryty tryb, o który gracz musi dbać. Propozycja jak w 1.1; jeśli Alt ma zostać, numerować kieszenie obu linii rozłącznie (np. 1 do 4 ubranie, 5 do 0 oporządzenie).

**1.3. Organizery i dostęp do komory z kilku stron (średni).** Kolejność „od wierzchu w dół” to warstwa, której gracz nie widzi, a skutkuje dodatkowymi obrotami pierścienia. To dokładnie „liczba w tle”. Propozycja: organizery zrobić czysto wizualne (inne przegródki = inne wycinki pierścienia), dostęp z kilku stron odłożyć albo ograniczyć do jednej dodatkowej klapy bez kolejności warstw.

**1.4. Masa jako ukryty wskaźnik (niski).** Masa wpływa na zmęczenie, zjazd i wspinanie, a gracz jej nie widzi. Jest to zgodne z zasadą tylko wtedy, gdy obciążenie jest czytelne pośrednio. Propozycja: jeden sygnał (oddech, dźwięk plecaka z pomysłu w sekcji 14) zamiast nowych liczb.

**1.5. Do wycięcia lub scalenia (średni).** Stare menu kołowe po etapie A usunąć całkowicie, łącznie ze zbrojownią i lustrem (już planowane, warto zapisać jako warunek ukończenia etapu). „Szybki zrzut plecaka jednym klawiszem” z sekcji 14 można dać pod przytrzymane B zamiast nowego klawisza.

## 2. Intuicyjność dla nowego gracza

**2.1. Ukryte numery w linii 2 (wysoki).** Ładownice środkowe i biodrowe da się wybrać „tylko cyfrą”, a numer widać tylko w kręgu 30% wysokości ekranu. Gracz musi zgadywać cyfrę ładownicy, której nie widzi. Do czasu etapu 3 propozycja: pokazywać numery wszystkich ładownic linii 2 (mniejsze, przy krawędzi ekranu), zamiast szarych kropek.

**2.2. Dlaczego kieszeń koszuli „znika” (średni).** Kamizelka blokuje kieszeń koszuli bez wyjaśnienia. Propozycja: w trybie kieszeni pokazać zasłoniętą kieszeń jako przekreśloną ikonę, w lustrze dopisać „zasłonięta przez: …”.

**2.3. Kiedy plecak trafia na ziemię (średni).** Próg 8 kg i „każdy duży plecak ze stelażem” to reguły, których gracz nie zna; zobaczy tylko inny przebieg animacji. To jest w porządku, pod warunkiem że zachowanie jest stałe dla danego plecaka. Propozycja: decyzję ręce / ziemia uzależnić tylko od typu plecaka, nie od masy, żeby ten sam plecak nie zachowywał się raz tak, raz inaczej.

**2.4. Co bierze R (niski).** „Najpełniejszy magazynek pod ręką” jest dobre, ale gracz nie wie, że plecak się nie liczy. Wystarczy krótki komunikat „brak magazynków pod ręką” przy pustych ładownicach.

**2.5. Pierścień: jak długo jeszcze (średni).** Przy wolnym obrocie gracz nie wie, ile kroków dzieli go od przedmiotu. Propozycja: obracać zawsze krótszą drogą i pokazywać wszystkie przedmioty pierścienia naraz (podświetlenie przesuwa się, pierścień nie ukrywa reszty).

## 3. Spójność wejść

Zestawienie kolizji (stan obecny i plany, wg `README.md` i sekcji 4, 7, 9 dokumentu):

| Klawisz | Znaczenia |
| --- | --- |
| E | interakcja w świecie, otwarcie menu na kieszeni, zatwierdzenie w menu kołowym, praca przy zamku (przytrzymane), lina (trzy znaczenia), **obrót pierścienia w prawo** |
| Q | obrót pierścienia w lewo; dokument mówi o pierwszeństwie przed wychyleniem, ale w kodzie (`PlayerInputReader`) nie ma ani wychylenia, ani klawisza Q |
| G | upuść z dłoni, odłóż plecak z rąk, puść linę, kandydat na klawisz linii 1 |
| LPM | strzał, zablokowanie kursora, zatwierdzenie w menu i pierścieniu, wspinanie lewą ręką, przeciąganie na stole |
| PPM | celowanie, zamknięcie trybu kieszeni, zamknięcie menu, wspinanie prawą ręką, zdejmowanie na stole |
| Esc | zwolnienie kursora, zamknięcie menu, wyjście ze stołu |
| cyfry | linia 1, linia 2 (z Altem), komory plecaka, przedmiot na ziemi, schowanie trzymanego, przypięcie z powrotem |

**3.1. E jako otwarcie i jako obrót (wysoki).** Spojrzenie na ładownicę + E otwiera pierścień, a w pierścieniu E obraca. Przytrzymanie lub szybkie podwójne E od razu przewinie wybór. Do tego E zatwierdza w menu kołowym, a w pierścieniu zatwierdza tylko LPM: odruch z jednego trybu psuje drugi. Propozycja: obrót kółkiem myszy albo ruchem myszy w poziomie (jak dziś w menu kołowym), zatwierdzenie LPM lub E w obu trybach; Q/E jako dodatkowy obrót dopiero od drugiej klatki po otwarciu.

**3.2. Niespójne zatwierdzanie i anulowanie (średni).** Menu kołowe: LPM/E i PPM/Esc. Pierścień: LPM i PPM/Esc. Stół MOLLE: Enter „weź”, Esc wyjście, PPM zdejmuje (czyli PPM nie anuluje). Tryb kieszeni: PPM albo spojrzenie w górę. Propozycja jednej reguły dla wszystkich nakładek: LPM i E zatwierdzają, PPM i Esc cofają o jeden poziom; na stole zdejmowanie ładownicy przenieść na przeciągnięcie poza siatkę (już działa) i ewentualnie klawisz Delete.

**3.3. G przeciążone (średni).** Upuszczenie przedmiotu, odłożenie plecaka i puszczenie liny pod jednym klawiszem to trzy różne skutki, a dokument rozważa czwarty. Przypadkowe upuszczenie trzymanego przedmiotu przy próbie otwarcia linii 1 jest realne. Propozycja: klawisz linii 1 (albo scalonej sylwetki z 1.1) to V; G zostaje „puść / odłóż to, co w rękach”.

**3.4. Kółko myszy (niski).** W rozgrywce kółko to low / high ready, w zbrojowni i lustrze ma obracać pierścień. Rozbieżność jest akceptowalna dla narzędzi debugowych, ale jeśli pierścień w rozgrywce dostanie kółko (propozycja 3.1), trzeba zapisać, że przy otwartym pierścieniu kółko nie zmienia postawy broni.

**3.5. Cyfry przy patrzeniu w dół na ziemię (średni, przypuszczenie).** Spojrzenie w dół włącza tryb kieszeni linii 1, a spojrzenie w dół na przedmiot na ziemi zmienia znaczenie cyfr na komory lub „weź”. Dokument nie mówi, co wygrywa, gdy plecak leży pod nogami, a gracz chce sięgnąć do kieszeni spodni. Nie sprawdzałem tego w kodzie. Propozycja: zapisać regułę pierwszeństwa i pokazać na ekranie, do czego odnoszą się cyfry.

**3.6. Kontroler (średni).** W kodzie wejść nie ma powiązań dla pada, a dokument nie wspomina o kontrolerze. Cyfry 1 do 0 nie mają odpowiednika na padzie. Jeśli pad jest w planach, scalona sylwetka z 1.1 (wybór kierunkiem gałki) jest naturalną drogą; jeśli nie, warto zapisać w dokumencie „tylko klawiatura i mysz”.

## 4. Luki

**4.1. Walka (wysoki).** Brakuje odpowiedzi na pytania: czy przy otwartym pierścieniu postać może iść, kucnąć, biec; czy trafienie lub wybuch zamyka pierścień; czy R działa przy otwartym pierścieniu; czy pierścień zatrzymuje kamerę (menu kołowe zatrzymuje, o pierścieniu dokument milczy). Propozycja: pierścień nie blokuje ruchu (najwyżej spowalnia do chodu), kamera stoi tylko podczas obrotu, trafienie nie zamyka, R i PPM zamykają pierścień i wykonują swoją akcję.

**4.2. Stan broni w różnych trybach (średni).** Opisane są trzy różne stany: low ready (tryb kieszeni), broń na pasie (narzędzie, plecak, B), broń „zjeżdża z prawego ramienia” (sekcja 8, ustalenie Damiana). Nie wiadomo, który obowiązuje przy pierścieniu linii 1 otwartym bez patrzenia w dół i przy schemacie sylwetki. Propozycja: tabelka „tryb → stan broni → ile trwa powrót do strzału”.

**4.3. Odkładanie rzeczy przez pierścień połączonej linii 1 (średni).** Linia 1 jako jedna ładownica ma sumaryczne wolne miejsce, ale fizycznie przedmiot trafia do konkretnej kieszeni. Nie opisano, do której wraca schowany przedmiot ani co, jeśli suma wolnego miejsca wystarcza, a żadna pojedyncza kieszeń nie. Propozycja: wraca do kieszeni, z której go wzięto; wolne miejsce w pierścieniu pokazywać per kieszeń (wycinki pogrupowane), nie sumarycznie.

**4.4. Nakładanie się mechanik (średni).** Brak reguł dla kombinacji: okrycie wierzchnie + ładownica na boku + ranna ręka + organizer na dnie komory. Mnożniki czasu mogą się mnożyć. Propozycja: zapisać zasadę „najwyżej jedno spowolnienie naraz, bierze się największe” (kanał `StatChannel` z trybem max już to umożliwia).

**4.5. Odpadnięcie przedmiotu (niski).** Nie opisano, czy gracz dostaje sygnał, że coś odpadło, i gdzie przedmiot ląduje. Przy zasadzie „kara widoczna albo słyszalna” to jest konieczne: dźwięk upadku i przedmiot leżący obok.

**4.6. Utrata zawartości na stole (średni).** Sekcja 16: zdjęte ładownice z noszonej kamizelki przepadają razem z zawartością. Dziś to błąd narzędzia, ale gdy stół trafi do huba, będzie to ciche zniszczenie sprzętu gracza. Propozycja: zawartość wraca do skrzyni albo blokada zdjęcia pełnej ładownicy.

**4.7. Przedramię pod Tab (niski).** Brak informacji, czy uniesione przedramię blokuje broń, czy działa w biegu i czy da się je trzymać przy celowaniu. Propozycja: przytrzymanie Tab, lewa ręka puszcza chwyt jak przy sięganiu do przodu, prawa trzyma broń.

## 5. Sprzeczności

**5.1. Dwie reguły zasłaniania (wysoki).** Kamizelka zasłania kieszeń koszuli całkowicie (kieszeń niedostępna), a okrycie wierzchnie ma zasłaniać „ale nie blokować” (3× wolniej). Gracz zobaczy dwie warstwy odzieży nakładające się na kieszenie i dwa różne skutki. Propozycja: jedna reguła dla obu, najlepiej „zasłonięte = dostępne z krótkim opóźnieniem otwarcia” albo „zasłonięte = niedostępne”, do wyboru przez Damiana.

**5.2. „Ruch dłoni trwa ułamki sekundy” a 1 s na krok pierścienia (średni).** Sekcja 3 i sekcja 13 (leczenie: czas wynika z miejsca) zakładają, że miejsce kieszeni decyduje o czasie. Przy 1 s na krok czas sięgnięcia (ułamki sekundy) staje się pomijalny, a o wszystkim decyduje liczba przedmiotów w ładownicy. Trzeba zdecydować, która zasada jest główna.

**5.3. „Plecak jest zdejmowany” przy grzebaniu w ekwipunku (niski).** Sekcja 8 mówi, że przy grzebaniu w ekwipunku plecak jest zdejmowany, a linie 1 i 2 działają z plecakiem na plecach. Prawdopodobnie chodzi tylko o linię 3; warto doprecyzować.

**5.4. Q i wychylenie (niski).** Sekcja 4 zakłada istniejące wychylenie pod Q, którego w kodzie i w `README.md` nie ma. Albo wychylenie jest planowane i powinno trafić do planów, albo zdanie jest zbędne.

**5.5. Kara hałasu „dziś mnożnik, potem tylko dźwięk” (niski).** Sekcja 13 nazywa hałas kroków jednym kanałem. Po etapie 5 przedmioty przestaną do niego dokładać, ale nie napisano, czy dźwięk przedmiotu jest słyszalny dla przeciwników (AI). Jeśli tak, to nadal jest kara mechaniczna, tylko ukryta w innym miejscu.

**5.6. Klawisz linii 1 „G albo V” (niski).** Dokument nazywa G zajętym, a mimo to zostawia je jako opcję. Lepiej zapisać decyzję: V (wolne w kodzie).

## 6. Kary i czasy

**6.1. Obrót pierścienia 1 s na krok (wysoki).** Przykłady wg danych z dokumentu: połączona linia 1 (spodnie, koszula, kurtka, IFAK) łatwo ma 6 do 8 przedmiotów, czyli do 3 do 4 s przy obrocie krótszą drogą i do 7 s, jeśli obrót jest jednokierunkowy. Komora ALICE 6×6 może mieć kilkanaście przedmiotów. Pod okryciem 3× to odpowiednio do 12 s i więcej. W walce lub przy krwawieniu (leczenie korzysta z pierścienia) to kara dominująca, nie „do zignorowania”. Propozycja liczb:
- 0,2 do 0,25 s na krok (animacja obrotu plus krótki dźwięk szelestu), przytrzymanie Q/E przewija co 0,15 s;
- zawsze krótsza droga;
- zamiast kary za liczbę przedmiotów: stałe opóźnienie otwarcia zależne od miejsca (kieszeń 0,2 s, ładownica 0,3 s, komora plecaka 0,6 s), co od razu godzi sprzeczność 5.2;
- ostatnio używane na wierzchu (pomysł z sekcji 14) włączyć do etapu A, bo usuwa najczęstszy przypadek wielokrotnego obrotu.

**6.2. Okrycie wierzchnie 3× wolniej (wysoki).** Przy liczbach z 6.1 mnożnik 3× jest mniej bolesny, ale nadal jest to mnożnik, którego gracz nie widzi. Propozycja: zamiast mnożnika jednorazowe +0,5 s na odchylenie poły (widoczna animacja ręki), obrót bez zmian. Kara jest wtedy widoczna i stała, a decyzja „płaszcz na wyprawę, nie do szturmu” zostaje czytelna.

**6.3. Dostęp „od wierzchu w dół” (średni).** Dokłada obroty zależne od ukrytego porządku. Propozycja: kolejność od wierzchu tylko jako kolejność wycinków (wizualnie), bez dodatkowego czasu; albo wyciąć do czasu, gdy pierścień z 6.1 zostanie sprawdzony w grze.

**6.4. Odpadanie z karabińczyka (niski).** Plan z etapu 5 jest dobry. Proponowane liczby: odpadnięcie tylko przy upadku, który już zadaje obrażenia (dziś od 2,5 m), i tylko z karabińczyka, bez losowania na trokach; brak strat przy zjeździe i twardym lądowaniu.

**6.5. Przeładowanie automatyczne (niski).** Reguła „pusty spada na ziemię” jest w porządku jako kara widoczna. Warto tylko upewnić się, że R nie wyrzuca magazynku z resztką naboi przy wymianie na pełny (dokument mówi, że częściowy wraca, więc wygląda na to, że jest dobrze).

## Top 5 rekomendacji

1. Obniżyć obrót pierścienia do ok. 0,2 s na krok z obrotem krótszą drogą, a koszt czasowy przenieść na stałe opóźnienie otwarcia zależne od miejsca (kieszeń, ładownica, plecak); okrycie wierzchnie zamiast 3× daje jednorazowe +0,5 s.
2. Scalić klawisz linii 1 i schemat sylwetki z etapu 3 w jeden przytrzymywany klawisz V pokazujący linie 1 i 2 z numerami, a lewy Alt zostawić tylko jako freelook.
3. Ujednolicić wejścia nakładek: LPM i E zatwierdzają, PPM i Esc cofają we wszystkich trybach; E nie obraca pierścienia (obrót kółkiem lub ruchem myszy), G zostaje tylko „puść to, co w rękach”.
4. Dopisać zachowanie w walce i stan broni dla każdego trybu (ruch przy otwartym pierścieniu, trafienie, R, czas powrotu do strzału) oraz regułę „najwyżej jedno spowolnienie naraz”.
5. Ujednolicić zasłanianie kieszeni (kamizelka i okrycie wierzchnie według jednej reguły) i odłożyć dostęp do komory z kilku stron z kolejnością warstw, dopóki pierścień nie zostanie sprawdzony w grze.
