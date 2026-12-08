# Rusznikarz: wymiana części, szyny, optyka

Stan: druga wersja (szyny ustawiane dowolnie, lasery, kolimator, luneta). Stół rusznikarza w warsztacie obok zbrojowni (`TestGymLayout.GunsmithOrigin` = (9,5; 0; −4,5)): siadasz, broń leży na podstawce, wybierasz punkt montażu i przeglądasz warianty, które od razu zakładają się na broni (wzór: stół z wymianą komponentów). Sterowanie: `README.md`.

## Jak działa
- Punkty montażu = sloty w drzewie części bez mechanizmu wewnętrznego (`PartSlotSpec.Internal`: zamek, iglica, sprężyna). Przy broni podpisy w dwóch kolumnach z linią do kółka (nazwa punktu i założona część; brak wymaganej na czerwono).
- Wybrany punkt: wzrok przesuwa się do niego, na dole pasek wariantów: założona, części ze skrzyni, które pasują, „nic” (gdy część nie jest wymagana) i na końcu niepasujące z powodem („inne mocowanie: część gwint 5,45, tu gwint 5,56”). Pasujący wariant zakłada się od razu; niepasujący tylko się pokazuje.
- Słupki parametrów (masa, długość, ergonomia, odrzut, niezawodność) ze zmianą względem stanu przed wejściem w punkt: zielona lepiej, czerwona gorzej. Opis części słowami (`PartDefinition.Description`).
- F / Enter zostawia wariant, Esc wraca do tego, co było. Wstanie od stołu (Esc w widoku broni) przebudowuje broń w rękach; zmieniona ma nazwę konfiguracji „własna”. Broń bez wymaganej części nie strzela (`ModularWeapon.IsComplete`).
- Wymiana przenosi na nową część to, co na starej siedziało i pasuje (lufa zabiera muszkę i tłumik płomienia, łoże szyny z dodatkami). Co nie pasuje, idzie do skrzyni, a przy dalszym przeglądaniu wraca samo w ten sam slot nowej części (krótka lufa zrzuca długie łoże, powrót do długiej je zakłada), na ten sam ząbek szyny. Zdjęte celowo („nic”) nie wraca.

## Szyny
- **Szyna jako interfejs montażowy** (placeholder Picatinny): slot z `RailLength` i `RailPitch` (10 mm). Część na szynie zajmuje `PartDefinition.RailFootprint`, stoi na ząbku (`PartSlotsState.Mounted.Notch`), `DeviceAssembly.SetNotch` przesuwa ją wzdłuż +Z slotu (przycięte do długości szyny). U rusznikarza W / S.
- **Szyny na odcinkach** (`RailZone` w `PartDefinition.RailZones`): każde łoże w grze (3 szyny; AR-15 i wszystkie bronie arsenału z łożem, `WeaponPartCatalogBuilder.HandguardRails`) i lufa AR-15 przed muszką (2 szyny). Slot z `PartSlotSpec.Zone` nie ma stałego miejsca: `PartSlotsState.Mounted.Placement` (`RailPlacement`) trzyma położenie wzdłuż (płynnie, metry), godzinę na tarczy (co 30°, 0 = góra, 3 = prawo; góra 11–1 zakazana, tam są przyrządy) i mocowanie. Szyny `rail_clamp_50` / `rail_clamp_100` (złącze `Connector.Clamp`, długość = `RailFootprint`).
- Szyna dosuwa się do powierzchni: generator liczy tablicę `RailZone.Support` (przekrój modeli płaszczyzną co 5 mm, otoczka, najdalszy punkt w kierunku każdej godziny), `RailZone.Place` bierze maksimum na długości szyny. Logika działa bez siatek.
- Zderzenia: dwie szyny na jednym odcinku zachodzące na siebie wzdłuż muszą być co najmniej 2 godziny (60°) od siebie (`RailZone.Collide`, `DeviceAssembly.CanPlace`). Nowa szyna staje w pierwszym wolnym miejscu (spód, boki, skosy, od tyłu odcinka).
- Mocowania (`FastenerKind`): śruby (łby na szyjce szyny, bez opasek; nie w lufę), obejmy śrubowe, trytytki, stalowe trytytki, opaski ślimakowe, taśma. Opaski i obejmy rysuje `WeaponVisuals` po przekroju siatek łoża / lufy i szyny: `MeshSoup` tnie trójkąty płaszczyzną (krawędzie przecięte na początku, w środku i na końcu paska), więc długie ścianki bez wierzchołków w miejscu opaski też się liczą. Ta sama technika poprawiła opaski latarki na łożu (`WeaponStrapMounts`).
- U rusznikarza przy wybranej szynie pojawia się zegar obok broni (widok od kolby): przekrój łoża, godziny do kliknięcia (szare: zakazane, czerwone: zderzenie), suwak wzdłuż i przyciski mocowania. W punktach widać zajęte szyny i jedno wolne miejsce „+ dodaj szynę”.
- Dodatki na szynę przestawia się co ząbek (10 mm): W / S albo linijka ząbków przy broni (klik w pole).
- Chwyt przedni: lewa dłoń przechodzi na niego tylko, gdy jego szyna jest na godzinie 6–9 (od spodu do lewego boku) i chwyt jest najwyżej 12 cm przed / 10 cm za miejscem dłoni na łożu (`WeaponGrips`); w innym miejscu postać go ignoruje i trzyma łoże. W broni może być tylko jeden chwyt (`PartDefinition.UniqueKind`, `DeviceAssembly.UniqueConflict`); drugi jest na liście u rusznikarza jako niepasujący.
- Dodatki na szynę: chwyt przedni pionowy (mniejszy odrzut) i latarka na szynę (`RailLights`: wiązka z punktu `LightEmitter`, włącznik `LightSwitch`, L jak latarka na opaskach).
- Lasery na szynę (`laser_visible`, `laser_ir`, `LaserComponent`): wiązka z punktu `LaserEmitter`, kropka tam, gdzie trafia promień. J włącza; laser IR widać tylko w podglądzie IR (N, zielony obraz).
- Szyna górna M4 (Picatinny, 14 cm): rączka z przeziernikiem (jak dawniej), kolimator albo luneta, przesuwane po ząbkach. Kolimator (`ReflexSightComponent`): otwarty tubus, kropka na osi oka (`Reticle` i `SightEye` na tej samej wysokości), więc cel widać przez tubus. Luneta 4× (`ScopeComponent`): obraz w obrazie. Kamera przy obiektywie renderuje do tekstury na krążku okularu tylko w celowaniu; kąt kamery `2·atan(tan(atan(r/d))/powiększenie)` z odległości oka od okularu, więc powiększone jest tylko to, co w okularze, a główna kamera się nie zmienia (`WeaponOptics`, `WeaponOpticsBuilder`).
- Modele szyn, chwytu, latarki, laserów, kolimatora i lunety są generowane w kodzie (`MeshData`, assety w `Generated/WeaponParts/Meshes`).

## Kod
- `PartBench` (`Strefa.Devices`): punkty, warianty ze skrzyni (pasujące i z tej samej rodziny złączy z powodem), `Install` z przeniesieniem dzieci, `Remove`, `Refill`.
- `GunsmithSession` (`Strefa.Weapons`, bez MonoBehaviour): otwarty punkt, warianty, `Cycle` / `Select` (podgląd), `Confirm` / `Cancel`, `MoveOnRail`, na odcinku `MoveAlong`, `SetClock` / `TurnClock`, `SetFastener` / `CycleFastener`, `Measure` (parametry).
- `GunsmithBench` (gracz, IMGUI) i `GunsmithStation` (blat, skrzynia, miejsce do siedzenia); scena: `GunsmithBuilder`.
- `WeaponVisuals`: siatki części i mocowania szyn, wspólne dla broni w rękach i na stole. `MeshSoup` (`Strefa.Mounting`): przekrój siatek płaszczyzną.
- Testy: `GunsmithTests`, `OpticsTests`.

## Otwarte kwestie
- Panel w IMGUI: w trybie batch go nie widać, sprawdzony testami logiki; wygląd i czytelność podpisów do oceny w grze.
- Latarka na opaskach i szyna na łożu mogą zająć to samo miejsce (nic tego nie sprawdza).
- Chwyt pomijany przez dłoń nadal daje swoje parametry (ergonomia, odrzut).
- Mocowanie szyny jest na razie tylko wyglądem (taśma trzyma tak samo jak śruby); masa i niezawodność bez zmian.
- Materiały optyki z `Shader.Find` (URP Unlit, Sprites/Default): w edytorze działają, w buildzie shadery trzeba dołączyć.
- Kamera lunety widzi też własną broń (np. muszkę na dole obrazu); bez osobnej warstwy.
- Laser IR i podgląd IR to tylko przełącznik widoczności, bez prawdziwego noktowizora.
- Chwyt przedni na szynie pod lufą jest za daleko na rękę manekina (ręka nie dociągnie); na razie bez blokady.
- Magazynek jako część, warianty lufy i szyny z prawdziwymi modelami.
- Stara gałąź `claude/fpp-stacja-broni` (stół do broni z własnymi modelami z Blendera) jest zastąpiona: logika stołu przeniesiona tutaj.
