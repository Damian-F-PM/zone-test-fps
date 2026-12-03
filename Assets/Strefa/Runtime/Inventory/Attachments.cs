using System;
using System.Collections.Generic;

namespace Strefa.Inventory
{
    /// <summary>
    /// Zdarzenie, przy którym przypięte na zewnątrz rzeczy mogą odpaść. Tylko naprawdę duży upadek – taki, który zadaje obrażenia;
    /// skoki, ostre lądowania i zjazd na linie niczego nie zrywają (klimat, nie hardkor).
    /// </summary>
    public enum AttachShock
    {
        /// <summary>Upadek z obrażeniami: pełna szansa z punktu.</summary>
        Fall,
    }

    /// <summary>Przedmiot, który odpadł z punktu zewnętrznego.</summary>
    public readonly struct AttachDrop
    {
        public readonly ItemInstance Owner;
        public readonly Pocket Point;
        public readonly ItemInstance Item;
        public AttachDrop(ItemInstance owner, Pocket point, ItemInstance item) { Owner = owner; Point = point; Item = item; }
    }

    /// <summary>
    /// Karabińczyki i troki (bez MonoBehaviour): punkty zewnętrzne to kieszenie z <see cref="PocketSpec.Mount"/> = Carabiner / Strap
    /// i jednym miejscem, więc dostęp (cyfry, wzrok, menu kołowe, branie do ręki) działa jak przy ładownicach. Tu wady:
    /// lekki brzęk przy ruchu (dźwięk i kołysanie, w hałasie kroków drobny wkład) i odpadanie tylko przy upadku z obrażeniami; oraz chowanie „najpierw kieszenie, potem punkty”.
    /// </summary>
    public static class Attachments
    {
        /// <summary>Drobny wkład do hałasu kroków (dla przyszłego AI); gracz słyszy i widzi brzęk, liczby nie pokazujemy.</summary>
        public const float CarabinerNoise = 0.03f;
        public const float StrapNoise = 0.01f;
        /// <summary>Górna granica mnożnika hałasu kroków od przypiętych rzeczy, choćby wisiało ich dużo.</summary>
        public const float MaxNoiseScale = 1.08f;
        public const float CarabinerDropChance = 0.35f;
        public const float StrapDropChance = 0.06f;

        /// <summary>Siła zdarzenia: mnożnik szansy odpadnięcia z punktu.</summary>
        public static float Severity(AttachShock shock) => shock switch
        {
            AttachShock.Fall => 1f,
            _ => 0f,
        };

        public static bool IsAttachPoint(Pocket pocket) => pocket != null && pocket.Spec.IsAttachPoint;

        /// <summary>Punkty zewnętrzne elementów (założonych albo na stole), także na plecaku.</summary>
        public static IEnumerable<(ItemInstance owner, Pocket point)> Points(IEnumerable<ItemInstance> worn)
        {
            if (worn == null) yield break;
            foreach (var w in worn)
                foreach (var p in PointsOf(w)) yield return (w, p);
        }

        public static IEnumerable<Pocket> PointsOf(ItemInstance owner)
        {
            var container = owner?.GetState<ContainerState>();
            if (container == null) yield break;
            foreach (var p in container.Pockets)
                if (p.Spec.IsAttachPoint) yield return p;
        }

        public static bool HasPoints(WearableDefinition def) => def?.AttachPoints != null && def.AttachPoints.Exists(a => a != null && a.IsAttachPoint);

        /// <summary>Mnożnik hałasu kroków: 1 + suma <see cref="PocketSpec.AttachNoise"/> zajętych punktów, najwyżej <see cref="MaxNoiseScale"/>.</summary>
        public static float NoiseScale(IEnumerable<ItemInstance> worn)
        {
            float scale = 1f;
            foreach (var (_, p) in Points(worn))
                if (!p.IsEmpty) scale += Math.Max(0f, p.Spec.AttachNoise);
            return Math.Min(MaxNoiseScale, scale);
        }

        /// <summary>Szansa odpadnięcia z punktu przy zdarzeniu (0–1).</summary>
        public static float DropChance(PocketSpec spec, AttachShock shock) =>
            spec == null ? 0f : Math.Min(1f, Math.Max(0f, spec.AttachDropChance) * Severity(shock));

        /// <summary>
        /// Losuje odpadnięcie z każdego zajętego punktu (deterministycznie dla danego <paramref name="random"/>). Odpadnięte
        /// przedmioty są już wyjęte z punktów; wywołujący kładzie je w świecie.
        /// </summary>
        public static List<AttachDrop> Shake(IEnumerable<ItemInstance> worn, AttachShock shock, Random random)
        {
            var result = new List<AttachDrop>();
            if (random == null) return result;
            foreach (var (owner, p) in new List<(ItemInstance, Pocket)>(Points(worn)))
            {
                if (p.IsEmpty) continue;
                float chance = DropChance(p.Spec, shock);
                foreach (var item in new List<ItemInstance>(p.Items))
                    if (random.NextDouble() < chance && p.Remove(item)) result.Add(new AttachDrop(owner, p, item));
            }
            return result;
        }

        /// <summary>Pierwszy wolny punkt, który przyjmie przedmiot (kolejność elementów jak w liście); null, gdy żaden.</summary>
        public static Pocket TryAttach(IEnumerable<ItemInstance> owners, ItemInstance item)
        {
            if (owners == null || item == null) return null;
            foreach (var w in owners)
                foreach (var p in PointsOf(w))
                    if (p.CanAdd(item) && p.TryAdd(item)) return p;
            return null;
        }

        /// <summary>Czy przedmiot pasuje do punktu (rodzaj, rozmiar) i punkt jest wolny; powód odmowy po polsku.</summary>
        public static bool CanAttach(Pocket point, ItemInstance item, out string reason)
        {
            reason = null;
            if (!IsAttachPoint(point)) { reason = "to nie karabińczyk ani troki"; return false; }
            if (item == null) { reason = "nic nie trzymasz"; return false; }
            if (point.Contains(item)) { reason = "już tu wisi"; return false; }
            if (!point.Spec.Accepts.Matches(item.Tags))
            {
                reason = point.Spec.Mount == MountKind.Carabiner ? "na karabińczyk nie da się tego przypiąć" : "tego nie da się przypiąć trokami";
                return false;
            }
            if (!point.Accepts(item)) { reason = "za duże"; return false; }
            if (!point.CanAdd(item)) { reason = "zajęte"; return false; }
            return true;
        }

        public static string KindName(MountKind kind) => kind == MountKind.Carabiner ? "karabińczyk" : kind == MountKind.Strap ? "troki" : "kieszeń";
    }
}
