using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Jak liczyć kąt pozy dla mapy zmarszczek (generator: <c>rodzaj</c>).</summary>
    public enum WrinkleKind
    {
        /// <summary><c>zgiecie</c>: kąt między (kość1 − kość0) a (kość2 − kość1); 0 = prosta kończyna.</summary>
        Bend,
        /// <summary><c>uniesienie</c>: kąt między (kość1 − kość0) a kierunkiem „w dół postaci”; 0 = ręka wzdłuż ciała.</summary>
        Raise,
    }

    /// <summary>
    /// Jedna mapa zmarszczek z generatora (opis <c>.ubranie.json</c>, sekcja <c>normalne.zmarszczki</c>): pełna normal mapa
    /// z fałdami pozy, strefy w kanałach maski (L i P = lewa i prawa strona postaci), kości do kąta i zakres kąta.
    /// </summary>
    [Serializable]
    public sealed class WrinkleEntry
    {
        [Tooltip("Id z generatora, np. lokiec, kolano, reka_w_gore.")]
        public string Id;
        [Tooltip("Pełna normal mapa (fałdy stałe + zmarszczki pozy), przestrzeń styczna, zielony +Y, UV 0.")]
        public Texture2D Map;
        public WrinkleKind Kind = WrinkleKind.Bend;
        [Tooltip("Kanał maski strefy lewej strony: 0 R, 1 G, 2 B, 3 A; −1 = brak.")]
        public int ChannelLeft = -1;
        [Tooltip("Kanał maski strefy prawej strony: 0 R, 1 G, 2 B, 3 A; −1 = brak.")]
        public int ChannelRight = -1;
        [Tooltip("Kości lewej strony: zgięcie 3 (np. ramię, przedramię, dłoń), uniesienie 2 (ramię, przedramię).")]
        public HumanBodyBones[] BonesLeft = Array.Empty<HumanBodyBones>();
        [Tooltip("Kości prawej strony, jak lewej.")]
        public HumanBodyBones[] BonesRight = Array.Empty<HumanBodyBones>();
        [Tooltip("Kąt (°), przy którym zmarszczki zaczynają się pojawiać (generator: kat_0).")]
        public float Angle0;
        [Tooltip("Kąt (°), przy którym zmarszczki są w pełni (generator: kat_1).")]
        public float Angle1 = 90f;

        /// <summary>Kości potrzebne do kąta tego rodzaju.</summary>
        public int RequiredBones => Kind == WrinkleKind.Bend ? 3 : 2;
    }

    /// <summary>
    /// Mapy zmarszczek rzeczy (generator: sekcja <c>normalne</c>): normal mapa bazowa, maska stref (liniowa RGBA:
    /// R lewa góra, G prawa góra, B lewa noga, A prawa noga) i do <see cref="ClothWrinkles.Slots"/> map pozy.
    /// Materiał (shader Strefa/Ubranie z teksturami tej rzeczy) tworzy edytor; wagi idą co klatkę w MaterialPropertyBlock.
    /// </summary>
    [Serializable]
    public sealed class WrinkleMaps
    {
        [Tooltip("<nazwa>_Normal.png: normal mapa bazowa (fałdy stałe), UV 0.")]
        public Texture2D NormalMap;
        [Tooltip("<nazwa>_Zmarszczki_maska.png: strefy zmarszczek, liniowa (bez sRGB).")]
        public Texture2D Mask;
        [Tooltip("<nazwa>_Fabric.png: wzór tkaniny (opcjonalny; brak = biała × kolor greybox).")]
        public Texture2D FabricMap;
        [Tooltip("Materiał slotu tkaniny (shader Strefa/Ubranie) z teksturami tej rzeczy; tworzy go ItemCatalogBuilder.")]
        public Material Material;
        [Tooltip("Mapy pozy w kolejności slotów shadera (_WrinkleMap0.._WrinkleMap2).")]
        public List<WrinkleEntry> Entries = new List<WrinkleEntry>();

        /// <summary>Rzecz ma materiał z normal mapami (bez wpisów też: wtedy same fałdy stałe).</summary>
        public bool IsSet => Material != null && NormalMap != null;
        /// <summary>Są mapy pozy: wagi trzeba liczyć co klatkę.</summary>
        public bool HasEntries => IsSet && Entries != null && Entries.Count > 0;
    }

    /// <summary>
    /// Fałdy ubrań w ruchu (mapy zmarszczek, jak w grach AAA): kąty stawów z pozycji kości, wagi stron (smoothstep)
    /// i wagi slotów shadera Strefa/Ubranie. Shader miesza: xy = n_baza.xy + Σ_i dot(maska, W_i) · (n_i.xy − n_baza.xy),
    /// gdzie W_i (<see cref="SlotWeights"/>) ma wagę lewej strony w kanale lewej strefy i prawej w kanale prawej. Czysty C#.
    /// </summary>
    public static class ClothWrinkles
    {
        /// <summary>Liczba map pozy w shaderze (_WrinkleMap0..2, _WrinkleWeights0..2); nadmiarowe wpisy są pomijane.</summary>
        public const int Slots = 3;

        /// <summary>Kąt zgięcia (°) między odcinkami kość0→kość1 i kość1→kość2; 0 = prosta kończyna, 0 przy zerowym odcinku.</summary>
        public static float BendAngle(Vector3 bone0, Vector3 bone1, Vector3 bone2) => Vector3.Angle(bone1 - bone0, bone2 - bone1);

        /// <summary>Kąt uniesienia (°) odcinka kość0→kość1 od kierunku „w dół postaci” (−<paramref name="characterUp"/>).</summary>
        public static float RaiseAngle(Vector3 bone0, Vector3 bone1, Vector3 characterUp) => Vector3.Angle(bone1 - bone0, -characterUp);

        /// <summary>
        /// Kąt pozy wg rodzaju z pozycji kości w świecie (zgięcie: 3 pozycje, uniesienie: 2); 0, gdy pozycji za mało.
        /// </summary>
        public static float Angle(WrinkleKind kind, IReadOnlyList<Vector3> positions, Vector3 characterUp)
        {
            if (positions == null) return 0f;
            if (kind == WrinkleKind.Bend) return positions.Count >= 3 ? BendAngle(positions[0], positions[1], positions[2]) : 0f;
            return positions.Count >= 2 ? RaiseAngle(positions[0], positions[1], characterUp) : 0f;
        }

        /// <summary>3t² − 2t³ dla t przyciętego do [0, 1].</summary>
        public static float Smoothstep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Waga strony: smoothstep(clamp01((kąt − kat_0) / (kat_1 − kat_0))). Przy kat_1 ≤ kat_0 próg: 1 od kat_0 w górę.
        /// </summary>
        public static float Weight(float angle, float angle0, float angle1)
        {
            float span = angle1 - angle0;
            if (span <= 1e-5f) return angle >= angle0 ? 1f : 0f;
            return Smoothstep01((angle - angle0) / span);
        }

        /// <summary>Waga strony wpisu z jego zakresu kąta.</summary>
        public static float Weight(WrinkleEntry entry, float angle) => entry == null ? 0f : Weight(angle, entry.Angle0, entry.Angle1);

        /// <summary>Kanał maski (0–3) z litery generatora: R, G, B, A; −1 dla innej.</summary>
        public static int ChannelIndex(string channel)
        {
            channel = channel?.Trim();
            if (string.IsNullOrEmpty(channel) || channel.Length != 1) return -1;
            switch (char.ToUpperInvariant(channel[0]))
            {
                case 'R': return 0;
                case 'G': return 1;
                case 'B': return 2;
                case 'A': return 3;
                default: return -1;
            }
        }

        /// <summary>
        /// Wektor wag kanałów maski jednego slotu: waga lewej strony w kanale lewej strefy, prawej w kanale prawej
        /// (ten sam kanał: suma). Shader: m = dot(maska, wektor). Kanał spoza 0–3 = strona pominięta.
        /// </summary>
        public static Vector4 SlotWeight(int channelLeft, float weightLeft, int channelRight, float weightRight)
        {
            var v = Vector4.zero;
            if (channelLeft >= 0 && channelLeft < 4) v[channelLeft] += weightLeft;
            if (channelRight >= 0 && channelRight < 4) v[channelRight] += weightRight;
            return v;
        }

        /// <summary>
        /// Wagi wszystkich slotów shadera: slot i = wpis i (do <see cref="Slots"/>), reszta zero. <paramref name="left"/>
        /// i <paramref name="right"/> to wagi stron per wpis (np. z <see cref="Weight(WrinkleEntry, float)"/>).
        /// <paramref name="slots"/> ma długość co najmniej <see cref="Slots"/>.
        /// </summary>
        public static void SlotWeights(IReadOnlyList<WrinkleEntry> entries, IReadOnlyList<float> left, IReadOnlyList<float> right, Vector4[] slots)
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = Vector4.zero;
            if (entries == null) return;
            int n = Mathf.Min(Mathf.Min(entries.Count, slots.Length), Slots);
            for (int i = 0; i < n; i++)
            {
                var e = entries[i];
                if (e == null) continue;
                float wl = left != null && i < left.Count ? left[i] : 0f;
                float wr = right != null && i < right.Count ? right[i] : 0f;
                slots[i] = SlotWeight(e.ChannelLeft, wl, e.ChannelRight, wr);
            }
        }
    }
}
