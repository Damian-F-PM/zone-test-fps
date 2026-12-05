# Obraz retro i stan postaci na pikselach: notatka techniczna

Stan: pierwsza wersja. Niska rozdzielczość bez wygładzania, ograniczona paleta z ditheringiem i trzy stany postaci pokazane pikselami: utrata krwi, ból, leki przeciwbólowe. Bez wstrząśnięcia, gorączki, wychłodzenia, stresu i łagodzenia w walce (te stany jeszcze nie istnieją).

## Zasada
- **Obraz:** kamera gracza rysuje normalnie, a pełnoekranowy przebieg skaluje obraz do ok. 360 px wysokości (szerokość z proporcji ekranu), próbkując bez wygładzania. Kolory: 6 poziomów na kanał (216 barw) z ditheringiem Bayera 4×4 liczonym w siatce dużych pikseli, kwantyzacja w sRGB.
- **Utrata krwi:** od 10% utraty piksele rosną, a przy progu śmierci są 8 razy większe (krzywa 1,6: długo prawie nic, potem szybko). Świat rozpada się na bloki.
- **Ból (po lekach):** od bólu 0,15 część wierszy pikseli przeskakuje o jeden w bok, kilkanaście razy na sekundę (przy bólu 1: połowa wierszy).
- **Leki przeciwbólowe:** obraz podejrzanie gładki i czysty: mniej ditheringu, kolory wracają ponad paletę, rozdzielczość rośnie do 1,5 raza. Ból jest stłumiony, więc drżenie słabnie. Utrata krwi dalej powiększa piksele.
- **Zakres:** efekt jest tylko na kamerze gracza (osobny renderer URP). Pierścień 3D, lustro, widok sceny i cały interfejs IMGUI (oględziny, schemat, nakładka F3) zostają ostre.
- **F1** włącza i wyłącza efekt (porównanie); parametry bieżące w F3 („Obraz”).

## Kod
- `Strefa.Rendering.RetroSettings` (asset, wszystkie progi i siły), `RetroModel` (bez MonoBehaviour: stan → `RetroState`, testy `RetroTests`), `RetroScreen` (na kamerze gracza: czyta `WoundChannels.Pain`, `WoundChannels.BloodLoss`, `WoundsStatus.PainkillerStrength`, ustawia globalne `_StrefaRetroOn`, `_StrefaRetroRes`, `_StrefaRetroParams`).
- Shader `Strefa/RetroScreen` (`Runtime/Rendering/RetroScreen.shader`): przebieg dla `FullScreenPassRendererFeature` (Blit.hlsl, `_BlitTexture`). Bez parametrów (`_StrefaRetroOn = 0`) przepuszcza obraz.
- Edytor: `Strefa.Editor.Rendering.RetroSetup` tworzy `Generated/Rendering/RetroSettings.asset` i `RetroScreen.mat`, kopiuje `Settings/URP_Renderer.asset` do `URP_Renderer_Retro.asset` z cechą pełnoekranową, dopisuje go do listy rendererów `URP_Pipeline.asset` i ustawia kamerę gracza na ten renderer. Wołane z `TestGymBuilder.CreatePlayer`.

## Pokój testowy
`RetroRoom` (x ≈ 46–54, z ≈ 46–80; `TestGymLayout.RetroRoomOrigin`, obok pokoju leczenia): sala 8 × 32 m z tablicami cyfr na 10, 20 i 30 m oraz pasami szarości i barw na ścianach (paleta, dithering). Pola: krew 85 / 70 / 60%, ból (złamanie ręki), leki, wylecz. Zadanie: odczytaj cyfry przy każdym stanie; do której tablicy jeszcze widać?

## Dalej
- Paleta oliwkowo-brązowa zamiast równych poziomów (tablica kolorów jako dane), ciepły akcent dla anomalii.
- Pozostałe stany z tabeli w dokumencie gry (wstrząśnięcie, gorączka, wychłodzenie, stres), łagodzenie w walce (adrenalina), suwak intensywności w opcjach.
- Render naprawdę w niskiej rozdzielczości (wydajność) zamiast próbkowania pełnego obrazu.
