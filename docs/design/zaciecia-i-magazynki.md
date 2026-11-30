# Zacięcia i magazynki: notatka projektowa (na przyszłość)

Stan po etapie 6: **placeholder**. Broń wysyła eventy strzału, system zacięć jest podpięty, ale nigdy nie blokuje.

## Co już jest
- `WeaponShooter` emituje eventy (jedna współdzielona instancja `ShotEvent`, bez alokacji na strzał):
  - `BeforeFire`: przed odpaleniem naboju z komory. Słuchacz może wywołać `shot.Block(typ, przyczyna)` dla zacięć etapu *przed strzałem* (niewypał, pocisk w lufie). Strzału wtedy nie ma.
  - `Fired`: po strzale, przed dosłaniem. Blokada = brak dosłania (łuska w oknie, łuska w komorze, brak dosłania, podwójne podanie). Komora zostaje pusta.
  - `Dry`: LPM przy pustej komorze.
- `WeaponAmmo` rozdziela `FireChambered()` i `Feed()`, więc zacięcie po strzale może pominąć dosłanie.
- `WeaponShooter.ActiveMalfunction` blokuje kolejne strzały do `ClearMalfunction()`.
- `MalfunctionType`, `MalfunctionStage`, `MalfunctionCause`, `MalfunctionCatalog` (nazwy, etap każdego typu).
- `MalfunctionSchedule`: losowanie *z góry*, przy którym strzale wypadnie awaria, potem tylko odliczanie (`Tick()`).
- `MalfunctionSystem` (na graczu): podpina się pod eventy, `Reroll()` ustawia „nigdy”.

## Docelowo: zacięcia
1. **Losowanie** w `MalfunctionSystem.Reroll()`: rozkład geometryczny z prawdopodobieństwem awarii na strzał `p`, liczonym z przyczyn. Ponowne losowanie tylko przy zmianie warunków: nowy magazynek, inna amunicja, zmiana zabrudzenia/temperatury, strzał bez kolby w dołku.
2. **Przyczyny → typy**: wagi typów zależą od przyczyny, np.
   - amunicja: niewypał, pocisk w lufie;
   - magazynek (sprężyna, wargi): brak dosłania, podwójne podanie;
   - brud, smarowanie, zużycie wyciągu: łuska w komorze, łuska w oknie;
   - chwyt (strzał bez oparcia kolby): łuska w oknie;
   - przegrzanie: wszystkie częściej.
3. **Skutki**: niewypał = suchy trzask z pełną komorą; pocisk w lufie = następny strzał niebezpieczny (do decyzji); pozostałe = pusta lub zablokowana komora.
4. **Usuwanie**: sekwencje faz jak w `ReloadPlan` (ta sama maszyna, lewa dłoń przez `ILeftHandGoal`), np.
   - niewypał: uderz w magazynek, przeładuj zamek, sprawdź (tap-rack-bang);
   - łuska w oknie: przeładuj zamek z obrotem broni oknem w dół;
   - podwójne podanie / łuska w komorze: zablokuj zamek, wyjmij magazynek, kilka razy przeładuj, nowy magazynek, przeładuj.
   Gracz rozpoznaje zacięcie po objawach (dźwięk, widok okna), a nie z napisu; F3 pokazuje je tylko do debugowania.

## Docelowo: magazynki z własnym stanem
Dziś broń pamięta tylko naboje we wpiętym magazynku; schowany magazynek traci stan, a z ładownicy zawsze przychodzi pełny.
- Każdy magazynek to osobny przedmiot: liczba naboi, rodzaj amunicji (ew. kolejność naboi), stan techniczny (sprężyna, wargi, brud).
- Ładownica trzyma konkretne magazynki. Przeładowanie z zatrzymaniem odkłada częściowy magazynek z jego stanem; przeładowanie bierze najpełniejszy albo wybrany.
- Stan magazynka i amunicji to wejście do przyczyn zacięć (pkt 2).
- `WeaponAmmo` zostaje jako stan broni (komora + referencja do wpiętego magazynka), magazynek wyjęty z broni zabiera swoje naboje.
