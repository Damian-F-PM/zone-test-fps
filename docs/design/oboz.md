# Obóz: notatka techniczna

Stan: placeholder jako ekran w wyprawie (Damian, 2026-12-22). Scenka FPP z PR #48 (ognisko, namiot, wejście, pokój testowy) usunięta; obóz diegetyczny będzie zrobiony od nowa i podmieni tylko widok.

## Zasada
- **Noc ma koniec:** zmrok 22:00, świt 05:00 (dane). Każda czynność ma czas; ta, która nie skończy się przed świtem, jest zablokowana.
- **Czynności:** leczyć rany (osobny ekran z zabiegami i minigrami, każdy zabieg ma swój czas; [leczenie.md](leczenie.md)), wyczyścić broń (1,5 h), czekać do zmroku, spać do świtu. 6 h snu to pełny odpoczynek, mniej daje niewyspanie (drobna kara).
- **Ciało żyje dalej:** w czasie czynności rany krwawią, ból słabnie, krew wraca. Sen z krwawiącą raną zabija, ekran ostrzega.
- **Nocleg zapisuje stan** (czas, krew, rany, leki, niewyspanie, punkt mapy); śmierć na wyprawie wraca do ostatniego noclegu, a bez niego kończy ją raportem. Zapis jest tylko w pamięci bieżącej wyprawy, bez ekwipunku.

## Kod
- Logika (`Strefa.World`, `Runtime/World/Camp`, bez MonoBehaviour, testy `CampTests`): `CampSettings` (dane, `CreateDefault`), `CampNight` (godziny, odmowa, skutek, upływ czasu), `CampSave` (`Capture` / `Restore`).
- Ekran (`Strefa.Wyprawa`): `CampScreen` (model: wiersze, blokady, stan ciała, testy `CampScreenTests`), `IExpeditionView.DrawCamp` (widok; dziś IMGUI w `ExpeditionGuiView`), `ExpeditionDirector` spina jedno z drugim, czyści broń i trzyma zapis.
- Generator wyprawy zapisuje ustawienia jako `Oboz_MVP.asset` (`ExpeditionSite.Camp`).

## Dalej
- Obóz diegetyczny jako scenka FPP: strefy na mapie (tunel, wieża zegarowa, strych, kiosk) i namiot rozstawiany w dowolnym miejscu; koncepcja w GDD, sekcja „Obóz”.
- Obóz działa tylko w scenie Wyprawa; w TestGym leczenie i zdjęcie opaski są na stole opatrunkowym w pokoju leczenia.
- Zapis na dysk, ekwipunek w zapisie, nocne zdarzenia.
