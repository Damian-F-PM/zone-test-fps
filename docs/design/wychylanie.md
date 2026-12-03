# Wychylanie (Q / E)

## Stan
- Przytrzymanie **Q** wychyla postać w lewo, **E** w prawo: kamera, górna część ciała i broń przesuwają się w bok (domyślnie 0,3 m) i przechylają (13°). Wejście i powrót płynne, ok. 0,2 s; przejście z jednej strony na drugą bez szarpnięcia (limit prędkości).
- Działa w staniu i w kucaniu, nie w biegu (Shift do przodu, także sprint taktyczny) ani na linie. Po zaczęciu biegu postać płynnie wraca do pionu.
- **Ściany:** co klatkę kula (promień 0,12 m) jest rzucana od oka bez wychylenia w lewo i w prawo, prostopadle do kierunku celowania. Wychylenie po danej stronie nie sięga dalej niż wolna droga: przy ścianie jest krótsze, przy ścianie tuż przy głowie żadne. Skrócenie działa od razu (bez wjeżdżania kamerą w ścianę), powrót do pełnego po odejściu od ściany jest płynny.
- **Menu:** przy otwartym pierścieniu, kole V, schemacie H, lustrze albo stole MOLLE Q / E nie wychylają (w pierścieniu dalej obracają). Poza menu E i Q nie robią nic innego (interakcja jest na F).
- Celowanie przez przyrządy działa w wychyleniu: broń przechyla się razem z kamerą, przyrządy zostają w oku.

## Kluczowe klasy
- `LeanModel` (czysty C#, `Runtime/Player/LeanModel.cs`): cel z klawiszy (`Target`), miejsce po stronie (`Limit` z wolnej drogi), krok wygładzenia z przycięciem do miejsca po obu stronach (`Step`), przesunięcie i przechył (`Offset`, `Roll`, `RollRotation`). Testy: `LeanTests`.
- `LeanSettings`: przesunięcie, przechył, czas przejścia, promień kuli (w Inspectorze na `LeanController`).
- `LeanController` (komponent gracza): czyta `PlayerInputReader.LeanAxis`, `PlayerMotor.Running` / `ExternalControl`, rzuca kule i ustawia `FirstPersonBodySolver.LeanOffset` / `LeanRoll`.
- `ControlScheme.Route`: `LeanLeft` / `LeanRight` tylko przy zamkniętym menu; `PlayerInputReader.LeanAxis` dodatkowo zeruje ekran z kursorem (stół MOLLE).
- `FirstPersonBodySolver`: przechył tułowia (cały łańcuch kręgosłupa), szyi i głowy wokół osi patrzenia; przesunięcie oka, którego nie daje sam przechył, dokłada przesunięciem kości kręgosłupa (barki, ręce, dołek strzelecki i broń idą razem z głową, dłonie zostają na chwytach). Kamera = wygładzone oko bez wychylenia + przesunięcie z modelu (bez drugiego wygładzania, więc skrócenie przy ścianie działa w tej samej klatce). Oko bez wychylenia (`UnleanedEye`) służy do rzutu kul.
- `MotorMath.IsRunning`: bieg = docelowa prędkość powyżej chodu.

## Otwarte kwestie
- Lufa w wychyleniu może wejść w ścianę (kamera nie): broń nie ma jeszcze kolizji z otoczeniem.
- Nogi stoją w miejscu, przesuwa się tylko górna część ciała (w pasie siatka się ścina, z perspektywy FPP prawie niewidoczne); bez wpływu na hałas i na widoczność dla przeciwników (ich jeszcze nie ma).
- Kapsuła gracza ma promień 0,3 m, więc oko nigdy nie stoi bliżej ściany niż ok. 0,3 m: przy ścianie wychylenie skraca się do ok. 0,2 m, kamera zostaje 0,12 m od ściany.
