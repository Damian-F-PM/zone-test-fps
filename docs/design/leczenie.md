# Leczenie w terenie i oględziny: notatka techniczna

Stan: niedokończone. Jest pierwsza wersja: leczenie ratujące życie przedmiotami z kieszeni (bandaż, gaza, opaska uciskowa, szyna, leki przeciwbólowe) i oględziny słowami zamiast paska życia. Bez zdejmowania opaski, zakażenia i zszywania.

**Znany skutek usunięcia obozu:** opaskę zdejmował tylko obóz, więc założona zostaje na stałe (schodzi dopiero przy wyleczeniu wszystkiego: zielone pole testowe albo śmierć poza wyprawą).

## Zasada
- **Gracz wybiera przedmiot, model wybiera ranę:** czynność trafia w najgorszą pasującą ranę (najsilniej krwawiącą, najbardziej bolesne złamanie). Gdy nic nie da (np. nic nie krwawi), przedmiot zostaje w kieszeni i pojawia się powód.
- **Czas:** każda czynność trwa (opaska 4 s, bandaż 6 s, gaza 12 s, szyna 15 s, leki 2 s), ból wydłuża ją do ok. 1,6 raza. Ręce są wtedy zajęte (sekwencja dłoni z kieszeni jak przy piciu).
- **Decyzja przy krwotoku z kończyny:** opaska szybko i pewnie zatrzymuje całe krwawienie kończyny, ale noga zwalnia i hałasuje, ręka drży (opaska jest „raną” z efektami; na razie nie da się jej zdjąć). Gaza hemostatyczna zatrzyma nawet krwotok i zostawia kończynę sprawną, ale trwa trzy razy dłużej. Zwykły bandaż na krwotoku przesiąka (krwawienie spada do 60%); przesiąknięty opatrunek można jeszcze upchnąć gazą. Na tułów i głowę opaski nie ma: zostaje gaza.
- **Szyna:** złamanie albo skręcenie dalej działa, ale słabiej (efekty do 45% siły, ból 60%).
- **Leki przeciwbólowe:** ok. 70% mniej bólu przez 10 minut (wygasają w ostatniej minucie), więc mniej drżenia i niższe tętno. Ceną jest informacja: w oględzinach ból znika z opisu („nie czujesz bólu (leki)”).
- **Oględziny (I przytrzymane):** po chwili oglądania się sylwetka w kolorach (czerwony: krwawi, pomarańczowy: rana, żółty: opatrzone / w szynie / opaska) i opis słowami: „leje się krew”, „krwawi”, „sączy się”, „opatrunek przesiąka”, „w szynie”, „opaska założona 3 minuty temu”, „boli / bardzo boli”, plus stan ogólny z ilości krwi („lekko kręci się w głowie”, „jesteś blady, ręce drżą”, „ciemno przed oczami”). Bez liczb.

## Kod (`Strefa.Vitals`, `Runtime/Vitals/Wounds`)
- `TreatmentSpec` (dane czynności: rodzaj, czas, siła opatrunku, opaska, szyna, leki) i `WoundCare` (bez MonoBehaviour: cele, odmowa, czas, skutek). Testy `HealingTests`.
- `TreatmentAction : ItemAction` (komponent przedmiotu): domyślna akcja przedmiotu medycznego; `PocketInteraction` pyta o `Refusal` przed sięgnięciem i o `DurationFor` (czas zależny od bólu). Obie metody są wirtualne w `ItemAction`, inne akcje ich nie zmieniają.
- `Wound`: `Bandaged` + `ResidualBleed` (co zostaje pod opatrunkiem), `Splinted`, `EffectScale`, `PainScale`. `WoundsStatus`: `BleedOf` (opaska na części ciała zeruje krwawienie), `HasTourniquet`, `RawPain` / `TotalPain` (po lekach), `TakePainkiller`, `PainMasked`.
- `WoundDefinition`: `Splintable` (złamanie, skręcenie), `StopsBleedingOnPart` („rana” `tourniquet` = założona opaska).
- `WoundInspection` (słowa, raporty części ciała) i `WoundInspectionView` (IMGUI, placeholder; klawisz I w `PlayerInputReader.InspectHeld`).

## Dane
- Przedmioty (`ItemCatalogBuilder`): `bandage` (6 s, zatrzymuje do 5%/min), `gauze` (12 s, do 20%/min), `tourniquet` (4 s), `splint` (nowy, 1×2, 15 s), `painkillers` (2 s, 70%, 600 s). Wszystkie z tagiem `Consumable.Medical` (mieszczą się w IFAK).
- Rany (`WoundCatalogBuilder`): `tourniquet` (opaska: ból 0,35 stały, noga ×0,75 prędkości, ręka drży).

## Pokój testowy
`HealRoom` (x ≈ 31–39, z ≈ 48–73; `TestGymLayout.HealRoomOrigin`, za pokojem ran): czerwone pole „Zasadzka” leczy wszystko i zadaje krwotok w lewej nodze, złamanie prawej i ranę ciętą lewej ręki. Szafka medyczna (F) daje bandaż, gazę, opaskę, szynę i leki. Zadanie: opatrz się i dojdź korytarzem (20 m) do wyjścia. Zielone pole leczy wszystko.

## Dalej
- Za długo założona opaska uszkadza kończynę, zakażenie od brudnego opatrunku. Zdjęcie opaski i porządne opatrzenie (dawniej w obozie).
- Leczenie przerywane ruchem albo wymagające kucnięcia; wybór rany przez gracza (oględziny + wskazanie), gdy ran jest kilka.
- Oględziny jako patrzenie na własne ręce i nogi w świecie zamiast panelu; efekty obrazu z kanałów `Pain` i `BloodLoss`.
