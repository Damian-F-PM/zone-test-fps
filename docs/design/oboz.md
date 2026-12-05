# Obóz: notatka techniczna

Stan: pierwsza wersja. Obóz jako scenka z trzema miejscami (ognisko, namiot, wejście), czynności zjadające czas nocy, sen do świtu z zapisem gry i powrót do ostatniego noclegu po śmierci. Bez rozbijania obozu na mapie, rozbudowy, nocnych zdarzeń, ogniska kontra kuchenka i zapisu ekwipunku.

## Zasada
- **Noc ma koniec:** zmrok 22:00, świt 05:00 (dane). Każda czynność ma czas, a sen trwa od teraz do świtu. Czynność, która nie skończy się przed świtem, jest niedostępna. Spóźnione przybycie (np. 01:00) zostawia mniej nocy.
- **Decyzja:** opatrzyć rany (1,5 h), zdjąć opaskę uciskową (0,5 h), wyczyścić broń (1,5 h), a resztę przespać. Pełny odpoczynek to 6 h snu; mniej daje niewyspanie (lekkie drżenie, wolniejsze celowanie) do następnego noclegu. Kary są drobne, zgodnie z zasadą „gra klimatyczna, nie hardkorowa”.
- **Ciało żyje dalej:** w czasie czynności i snu rany krwawią, ból słabnie, krew wraca (symulacja w krokach po minucie gry). Sen z krwawiącą raną kończy się śmiercią; pierścień ostrzega („krwawisz!”).
- **Leczenie w obozie:** oczyszczenie i porządne opatrzenie zatrzymuje krwawienie każdej rany i zmniejsza jej ból (×0,7). Zdjęcie opaski usuwa jej upośledzenie, a ranę pod nią porządnie opatruje.
- **Zapis:** sen zapisuje grę (dzień i godzina, krew, rany, leki, niewyspanie, miejsce). Śmierć wraca do ostatniego noclegu; bez zapisu wszystko się leczy (test). Ekwipunek nie jest jeszcze zapisywany.

## Kod (`Strefa.World`, `Runtime/World/Camp`)
- `CampSettings` (asset: noc, pełny sen, ból po leczeniu, lista `CampActivity`: id, nazwa, miejsce, rodzaj, godziny).
- `CampNight` (bez MonoBehaviour: noc, godziny do świtu, odmowa, skutek, upływ czasu). Testy `CampTests`.
- `CampSave` (zapis jako JSON przez `JsonUtility`; `Capture` / `Restore`).
- `CampSpot` (miejsce w świecie), `CampInteraction` (na graczu: spojrzenie + F, pierścień czynności, plik `strefa_nocleg.json` w `Application.persistentDataPath`, `PlayerWounds.DeathHandler`).
- `SleepDebtStatus` (nowy status w `PlayerVitals.DefaultStatuses`), `GameClock.AdvanceGame` / `Set`, `Wound.Cleaned`, `WoundsStatus.Remove` / `Add` / `SetPainkillers`.
- Generator: `Editor/Camp/CampSettingsBuilder` → `Generated/Camp/CampSettings.asset`.

## Pokój testowy
`Camp` (x ≈ −24…−16, z ≈ 56–66; `TestGymLayout.CampOrigin`): ognisko ze światłem, namiot za nim, wejście z dwóch palików. Pola: „Ranny przybysz (22:00)” i „Późne przybycie (01:00)” zadają postrzał nogi z opaską, ranę ciętą ręki, brudzą broń i ustawiają godzinę; zielone leczy. Zadanie: przetrwaj noc i rano bądź sprawny.

## Dalej
- Rozbijanie obozu w świecie i na mapie podróży, obóz jako skrytka między wyprawami, rozbudowa.
- Nocne dźwięki z wyborem reakcji, linka z puszkami, ognisko kontra kuchenka (światło, hałas), meldunek radiowy.
- Zapis ekwipunku i świata; zapis przez meldunek radiowy w terenie.
