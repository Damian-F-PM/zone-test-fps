# Fałdy ubrań w ruchu (mapy zmarszczek)

Fałdy tkaniny przy zgiętym łokciu, kolanie i uniesionej ręce bez symulacji tkaniny: generator ubrań (repo generator-ubran)
piecze normal mapy, gra miesza je w shaderze według kątów stawów (technika „wrinkle maps” z gier AAA). Styl PSX/realizm,
obraz będzie pikselowany, więc oświetlenie jest proste.

## Stan
- **Dane**: generator 0.8.0 (`docs/moduly/normalne.md` w generator-ubran) eksportuje sekcję `normalne`. Mapy mają
  na razie przygotowane dla **koszuli** (`gen_shirt`: łokieć, ręka w górę) i **szynela** (`gen_greatcoat`: łokieć,
  kolano, ręka w górę), pasują do istniejących FBX (UV zgodne co do bitu); trafią do repo osobnym commitem (PNG idą
  przez Git LFS). Kurtka i kurtka rozpięta w repo są ze starszego generatora
  (inny układ UV): mapy dostaną po ponownym eksporcie. Rzecz bez sekcji wygląda jak dotąd (greybox). Shader i edytor **nie były kompilowane w Unity**
  (napisane w chmurze); model wag przeszedł testy EditMode w dotnet z zaślepkami UnityEngine.
- **Edytor** (`ItemCatalogBuilder.ReadWrinkleMaps`, rzeczy z generatora `gen_*`): czyta sekcję `normalne` z
  `<nazwa>.ubranie.json`, wczytuje tekstury z `Assets/Strefa/Art/Characters/Wearables/` i tworzy materiał
  `Assets/Strefa/Generated/Materials/Ubrania/<nazwa>_Ubranie.mat` (shader `Strefa/Ubranie`, tekstury rzeczy, kolor greybox).
  Materiał jest assetem z referencji w definicji, więc shader trafia do buildu bez `Shader.Find` w grze. Opcjonalny
  `<nazwa>_Fabric.png` idzie w `_BaseMap` (brak = biała × kolor).
- **Import** (`WrinkleMapImport`): `*_Normal.png` i `*_Zmarszczki_<id>.png` jako NormalMap; `*_Zmarszczki_maska.png`
  liniowa (bez sRGB), bez kompresji.
- **Na postaci** (`Equipment.Wrinkles.cs`): slot 0 (tkanina) głównej siatki rzeczy dostaje materiał zmarszczek; doszywki
  (`<nazwa>__<id>`) zostają przy greyboxie. Co klatkę po IK (`EquipmentCorrectives`, kolejność 200, razem z kluczami
  korekcyjnymi) kąty stawów z pozycji kości → wagi stron → wektory wag slotów → `MaterialPropertyBlock` slotu 0
  z kolorem greybox (blok jest jeden na slot, więc kolor idzie razem z wagami). Blok wysyłany tylko przy zmianie wag.

## Model (`ClothWrinkles`, `Runtime/Inventory/Layers/ClothWrinkles.cs`, testy `ClothWrinklesTests`)
- Kąt `zgiecie` (`Bend`): między (kość1 − kość0) a (kość2 − kość1), 0 = prosta kończyna. `uniesienie` (`Raise`):
  między (kość1 − kość0) a −up animatora postaci (poza A ≈ 40°, ręka w górę 180°).
- Waga strony: `smoothstep(clamp01((kąt − kat_0) / (kat_1 − kat_0)))`.
- Slot i = wpis i z listy (najwyżej 3). Wektor wag slotu `W_i` (float4 na kanały maski) ma wagę lewej strony w kanale
  lewej strefy i prawej w kanale prawej, więc shader liczy `m_i = dot(maska, W_i)` (to samo co
  maska[L]·w_L + maska[P]·w_P z kontraktu, bez osobnych stałych kanałów w materiale).
- Dane: `WearableDefinition.Wrinkles` (`WrinkleMaps`: `NormalMap`, `Mask`, `FabricMap`, `Material`, `Entries`),
  wpis `WrinkleEntry` (Id, Map, Kind, ChannelLeft/Right 0–3, BonesLeft/Right `HumanBodyBones`, Angle0, Angle1).

## Kontrakt generatora (`normalne`, wersja 1)
`baza`, `maska`, `zmarszczki[]` z `id`, `plik`, `kanaly` {L, P} (litery R/G/B/A), `rodzaj` (`zgiecie`/`uniesienie`),
`kosci` {L, P} (nazwy `HumanBodyBones`; zgięcie 3, uniesienie 2), `kat_0`, `kat_1`. Mapy: PNG RGBA8, MikkTSpace,
zielony +Y, UV 0; mapa zmarszczek to pełna normal mapa (od bazy różni się tylko w swojej strefie). Maska: R lewa góra,
G prawa góra, B lewa noga, A prawa noga.

## Shader `Strefa/Ubranie` (`Runtime/Shaders/Ubranie.shader`, wymienny)
Przebiegi: ForwardLit (`UniversalFragmentBlinnPhong` bez odbić: Lambert, SH/APV, główne światło z cieniami, dodatkowe
światła, Forward+), ShadowCaster i DepthOnly (przebiegi URP), DepthNormals (ze zmarszczkami). Normalna:
`xy = baza.xy + Σ m_i (n_i.xy − baza.xy)`, `z = sqrt(saturate(1 − |xy|²))`, potem `xy *= _NormalStrength`.
Nowy shader (np. pikselujący) musi mieć te właściwości:

| Właściwość | Typ | Kto ustawia |
| --- | --- | --- |
| `_BaseMap` | tekstura (wzór tkaniny, sRGB) | materiał (edytor) |
| `_BaseColor` (i `_Color`, ignorowany) | kolor | materiał; gra: blok z kolorem greybox |
| `_NormalMap` | normal mapa bazowa | materiał |
| `_NormalStrength` | float, 1 | materiał |
| `_WrinkleMask` | tekstura liniowa RGBA | materiał |
| `_WrinkleMap0`, `_WrinkleMap1`, `_WrinkleMap2` | normal mapy pozy (pusty slot = baza) | materiał |
| `_WrinkleWeights0`, `_WrinkleWeights1`, `_WrinkleWeights2` | float4 wag kanałów maski | gra co klatkę (blok) |

Wszystkie nieteksturowe właściwości są w `CBUFFER UnityPerMaterial` (SRP Batcher; renderer z blokiem i tak idzie poza batcherem).

## Otwarte kwestie
- Pierwsza kompilacja w Unity: shader (URP 17.6, renderer Forward) i edytor; potem eksport z generatora i sprawdzenie
  w lustrze (zgięcie łokcia i kolana, ręce w górę).
- Doszywki bez fałd: jeśli generator będzie piekł je do tego samego UV, wystarczy zdjąć wyjątek w `FabricMaterial`.
- Ręce gracza z oczu (FPP) ruszają się mocno: może trzeba osobnej siły zmarszczek dla widoku z oczu.
- Renderer Deferred wymagałby przebiegu `UniversalForwardOnly`/GBuffer (teraz projekt jest na Forward).
- Mieszanie liniowe xy (z kontraktu); przy mocnych fałdach można przejść na pochodne (xy/z), shader i generator razem.
