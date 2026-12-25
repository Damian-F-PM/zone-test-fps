# Ruch i otoczenie — próbki CC0

Licencja wszystkich wymienionych materiałów: https://creativecommons.org/publicdomain/zero/1.0/
Pobrano z OpenGameArt. Zapis mono PCM 44,1 kHz, wyrównanie poziomów, przycięcie ciszy, przenikanie końców pętli.

| Zasoby w Assets/Strefa/Resources/Strefa/Movement | Autor i źródło |
|---|---|
| Stone, Soft (po 6, Stone i Sand) | Fantozzi, opracowanie qubodup, https://opengameart.org/content/fantozzis-footsteps-grasssand-stone |
| Snow (6, śnieg na żwirze) | Corsica_S, opracowanie Iwan Gabovitch, https://opengameart.org/content/42-snow-and-gravel-footsteps |
| Cloth, Leather, Gear (po 4) | haeldb, https://opengameart.org/content/footsteps-leather-cloth-armor (wybrano CC0) |
| Forest | TinyWorlds, https://opengameart.org/content/forest-ambience |
| Wind | ignasd, https://opengameart.org/content/wind |

FootstepNoise dodaje MovementAudio przy starcie gracza. FootstepSurface na obiekcie kolizji lub jego rodzicu ma pierwszeństwo przed nazwą obiektu i materiału. Domyślna podłoga używa Stone. Terrain i trawa korzystają z Soft. Wood używa kroków w skórze, Metal łączy Stone z brzękiem pancerza. To zamienniki do czasu osobnych nagrań. Kroki pozostają zależne od przebytego dystansu. Las i wiatr są lokalnymi pętlami gracza. Osłona w odległości do 10 m nad graczem zmniejsza ich docelową głośność do 22%. Testy PlayMode w MovementAudioTests.
