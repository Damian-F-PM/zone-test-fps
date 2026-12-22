# Pierwsza pomoc, leczenie i oględziny: notatka techniczna

Stan: niedokończone. Podział (Damian, 2026-12-22): **pierwsza pomoc** w terenie ratuje i pozwala dojść, ale rana zostaje; **leczenie** w obozie i bazie usuwa ranę. Pierwsza pomoc, gojenie i zabiegi z dwiema minigrami są w kodzie (grafika zastępcza); zakażenia i pełnego gojenia w bazie jeszcze nie ma.

## Zasada
- **Jedno obrażenie, jeden oczywisty przedmiot:** krwotok z kończyny = opaska uciskowa, każde inne krwawienie = bandaż, złamanie i skręcenie = szyna. Do tego leki przeciwbólowe i stymulant. Gaza i odkażacz to materiały do leczenia w obozie, bez akcji w terenie. Nowy środek dochodzi dopiero z nowym typem obrażeń.
- **Gracz wybiera przedmiot, model wybiera ranę:** czynność trafia w najgorszą pasującą ranę. Gdy nic nie da, przedmiot zostaje w kieszeni i pojawia się powód.
- **Czas:** opaska 4 s, bandaż 6 s, szyna 15 s, leki i stymulant 2 s; ból wydłuża czynności rąk do ok. 1,6 raza.
- **Opaska:** zatrzymuje całe krwawienie kończyny, ale noga zwalnia i hałasuje, ręka drży. Zdjęcie w obozie. Bandaż na krwotoku przesiąka (zostaje 60% krwawienia).
- **Szyna:** efekty złamania albo skręcenia do 45% siły, ból 60%.
- **Leki przeciwbólowe:** ok. 70% mniej bólu przez 10 minut, ale oględziny nie pokazują wtedy bólu.
- **Stymulant:** przez 3 minuty skutki ran są słabsze o 60%, a zmęczenie narasta wolniej; tętno wyższe. Potem zjazd: +0,35 zmęczenia długiego. Krwawienia nie zatrzymuje.
- **Gojenie idzie czasem gry** (teren, noc w obozie, podróż po mapie); skutki i ból słabną razem z nim, zagojona rana znika. Lekkie same: draśnięcie 4 h, stłuczenie 10 h, oparzone dłonie 12 h, rana cięta 16 h po opatrzeniu. Ciężkie (skręcenie, postrzał, krwotok, złamanie) w terenie się nie goją: leczenie w obozie zbija ich skutki do połowy, a do końca goją się w bazie 2–7 dni.
- **Leczenie (obóz, stół opatrunkowy):** lista ran, przy każdej następny zabieg z czasem. Postrzał: wyjmij kulę, odkaź, zszyj. Krwotok i rana cięta: odkaź, zszyj. Draśnięcie i oparzenie: odkaź. Złamanie i skręcenie: nastaw. Opaska: zdejmij. Stłuczenie nic nie wymaga.
- **Minigry:** kula (pęsetą krętym kanałem do kuli, przytrzymany LPM chwyta, powrót do wylotu; dotykanie ścianek psuje jakość) i szycie (klikanie punktów wkłucia po kolei, liczy się celność). Reszta to krótkie animacje (dziś pasek). Dłonią trzęsą ból, utrata krwi i zmęczenie; przeciwbólowe z kieszeni uspokajają.
- **Jakość** zmienia tylko tempo gojenia (×0,5 do ×1,25), nigdy nie zabija. Odkażenie samą wodą działa gorzej, odkażacz i gaza (zużywają się) poprawiają. Przerwany zabieg nic nie zmienia.
- **Podróż:** z krwawieniem, które samo nie ustanie, nie da się ruszyć na mapę.
- **Oględziny (I przytrzymane):** po chwili oglądania się sylwetka w kolorach (czerwony: krwawi, pomarańczowy: rana, żółty: opatrzone / w szynie / opaska) i opis słowami: „leje się krew”, „krwawi”, „sączy się”, „opatrunek przesiąka”, „w szynie”, „opaska założona 3 minuty temu”, „boli / bardzo boli”, plus stan ogólny z ilości krwi („lekko kręci się w głowie”, „jesteś blady, ręce drżą”, „ciemno przed oczami”). Bez liczb.

## Kod (`Strefa.Vitals`, `Runtime/Vitals/Wounds`)
- `TreatmentSpec` (dane czynności: rodzaj, czas, siła opatrunku, opaska, szyna, leki) i `WoundCare` (bez MonoBehaviour: cele, odmowa, czas, skutek). Testy `HealingTests`.
- `TreatmentAction : ItemAction` (komponent przedmiotu): domyślna akcja przedmiotu medycznego; `PocketInteraction` pyta o `Refusal` przed sięgnięciem i o `DurationFor` (czas zależny od bólu). Obie metody są wirtualne w `ItemAction`, inne akcje ich nie zmieniają.
- Gojenie: `WoundsStatus.Heal(godziny gry, inBase)`, osobno od `Tick` (krew i ból liczą się w terenie w czasie rzeczywistym). Wołają je `PlayerWounds` (co klatkę, skala `GameClock`) i `CampNight.Pass` (obóz, podróż). `inBase: true` wywoła dopiero baza; dziś nikt tego nie robi. `Wound.Healing`, `Wound.CanHeal`, `WoundsStatus.BleedsUntilDressed`.
- Stymulant: stan w `WoundsStatus` (`TakeStimulant`, `StimulantActive`).
- `Wound`: `Bandaged` + `ResidualBleed` (co zostaje pod opatrunkiem), `Splinted`, `EffectScale`, `PainScale`. `WoundsStatus`: `BleedOf` (opaska na części ciała zeruje krwawienie), `HasTourniquet`, `RawPain` / `TotalPain` (po lekach), `TakePainkiller`, `PainMasked`.
- `WoundDefinition`: `Splintable` (złamanie, skręcenie), `StopsBleedingOnPart` („rana” `tourniquet` = założona opaska).
- `WoundInspection` (słowa, raporty części ciała) i `WoundInspectionView` (IMGUI, placeholder; klawisz I w `PlayerInputReader.InspectHeld`).

- Leczenie (`Wounds/Treatment`, `World/Camp`): `WoundTreatment` (kolejność, czas, drżenie, skutek), `IProcedureGame` z `BulletGame`, `StitchGame`, `TimedProcedure` (plansza 0..1, bez widoku), `TreatmentSession` (lista, bieżący zabieg, zużycie przedmiotów, upływ czasu). Testy `TreatmentTests`.
- Widok: `ITreatmentView` (dziś `TreatmentGuiView`, IMGUI), `TreatmentPanel` spina go z wejściem. Otwierają go `ExpeditionDirector` (czynność „Lecz rany” w obozie) i `TreatmentTable` (stół w świecie, zapasy bez limitu; wzór dla stacji w bazie).

## Dane
- `WoundDefinition.Procedures`: zabiegi po kolei.
- Przedmioty (`ItemCatalogBuilder`): `bandage` (zatrzymuje do 5%/min), `tourniquet`, `splint` (1×2), `painkillers` (70%, 600 s), `stimulant` (180 s); bez akcji: `gauze`, `antiseptic`. Wszystkie z tagiem `Consumable.Medical` (mieszczą się w IFAK).
- Gojenie w `WoundDefinition`: `HealHours`, `HealsOnlyDressed`, `Severe`; siła skutków po leczeniu w obozie: `CampSettings.TreatedEffectScale`.
- Rany (`WoundCatalogBuilder`): `tourniquet` (opaska: ból 0,35 stały, noga ×0,75 prędkości, ręka drży).

## Pokój testowy
`HealRoom` (x ≈ 31–39, z ≈ 48–73; `TestGymLayout.HealRoomOrigin`, za pokojem ran): czerwone pole „Zasadzka” leczy wszystko i zadaje krwotok w lewej nodze, złamanie prawej i ranę ciętą lewej ręki. Szafka medyczna (F) daje bandaż, opaskę, szynę, leki i stymulant. Zadanie: opatrz się i dojdź korytarzem (20 m) do wyjścia. Zielone pole leczy wszystko. Przed wejściem pole „Powrót z wyprawy” (postrzał z opaską, rana cięta) i stół opatrunkowy (F) do prób minigier.

## Dalej
- Zakażenie nieodkażonej rany (gorączka po dobie lub dwóch). Stacja leczenia w bazie i upływ dni (`WoundsStatus.Heal(h, inBase: true)`). Prawdziwe animacje dłoni zamiast paska.
- Leczenie przerywane ruchem albo wymagające kucnięcia; wybór rany przez gracza (oględziny + wskazanie), gdy ran jest kilka.
- Oględziny jako patrzenie na własne ręce i nogi w świecie zamiast panelu; efekty obrazu z kanałów `Pain` i `BloodLoss`.
