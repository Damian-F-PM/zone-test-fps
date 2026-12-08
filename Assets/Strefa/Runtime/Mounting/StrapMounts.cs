using System;
using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Mounting
{
    /// <summary>
    /// Odcinek na części (łoże, lufa, w przyszłości szelka plecaka), do którego można coś przypiąć opaskami.
    /// Oś od <see cref="Start"/> do <see cref="End"/> (we współrzędnych części), kąt 0° = <see cref="Up"/>, 90° = prawo.
    /// Dozwolone kąty od <see cref="MinAngle"/> do <see cref="MaxAngle"/> (np. bez góry, żeby nie zasłaniać przyrządów).
    /// </summary>
    [Serializable]
    public struct StrapZone
    {
        public string Id;
        public string DisplayName;
        public Vector3 Start;
        public Vector3 End;
        public Vector3 Up;
        public float MinAngle;
        public float MaxAngle;

        public StrapZone(string id, string displayName, Vector3 start, Vector3 end, float minAngle = 45f, float maxAngle = 315f)
        {
            Id = id; DisplayName = displayName; Start = start; End = end; Up = Vector3.up; MinAngle = minAngle; MaxAngle = maxAngle;
        }

        public float Length => Vector3.Distance(Start, End);
        public bool AllowsAngle(float degrees)
        {
            float a = Mathf.Repeat(degrees, 360f);
            return a >= MinAngle - 0.01f && a <= MaxAngle + 0.01f;
        }
    }

    /// <summary>Rodzaj włącznika: z tyłu latarki (ręka puszcza łoże i sięga), pad żelowy na łożu (tylko kciuk).</summary>
    public enum SwitchKind { Tailcap, Pad }

    /// <summary>Jedna rzecz przypięta opaskami do części (np. latarka na łożu).</summary>
    [Serializable]
    public sealed class StrapMount
    {
        [SerializeReference] public ItemInstance Item;
        public string ZoneId;
        [Tooltip("Położenie środka przedmiotu wzdłuż odcinka, 0 = początek, 1 = koniec.")]
        [Range(0f, 1f)] public float Along = 0.8f;
        [Tooltip("Kąt wokół osi: 0° góra, 90° prawo, 180° dół, 270° lewo.")]
        public float Angle = 225f;
        public FastenerKind Fastener = FastenerKind.ZipTie;
        [Tooltip("Latarka: włącznik z tyłu albo pad żelowy przyklejony taśmą przy lewej dłoni.")]
        public SwitchKind Switch = SwitchKind.Tailcap;
        [Tooltip("Ziarno drobnych różnic opasek (stałe dla tego montażu).")]
        public int Seed;
    }

    /// <summary>Przypięte opaskami rzeczy na egzemplarzu części. Zdjęta część zabiera je ze sobą.</summary>
    [Serializable]
    public sealed class StrapMountsState : ItemState
    {
        [SerializeField] private List<StrapMount> mounts = new List<StrapMount>();
        public List<StrapMount> Mounts => mounts;

        public override string Describe()
        {
            if (mounts.Count == 0) return string.Empty;
            var names = new List<string>();
            foreach (var m in mounts) if (m.Item != null) names.Add($"{m.Item.Definition.DisplayName} ({FastenerSpec.For(m.Fastener).DisplayName})");
            return string.Join(", ", names);
        }
    }

    /// <summary>
    /// Wspólna mechanika przypinania opaskami: działa na każdej części, która ma odcinki <see cref="StrapZone"/>.
    /// Na razie używa jej broń (latarka na łożu); ta sama logika ma obsłużyć szpej (troki, rzeczy na szelkach).
    /// </summary>
    public static class StrapMounts
    {
        public static StrapMountsState StateOf(ItemInstance host, bool create)
        {
            if (host == null) return null;
            var s = host.GetState<StrapMountsState>();
            if (s == null && create)
            {
                s = new StrapMountsState();
                host.AddState(s);
            }
            return s;
        }

        public static IReadOnlyList<StrapMount> On(ItemInstance host) =>
            (IReadOnlyList<StrapMount>)StateOf(host, false)?.Mounts ?? Array.Empty<StrapMount>();

        public static bool TryFindZone(IReadOnlyList<StrapZone> zones, string id, out StrapZone zone)
        {
            if (zones != null)
                foreach (var z in zones)
                    if (z.Id == id) { zone = z; return true; }
            zone = default;
            return false;
        }

        /// <summary>Czy przedmiot da się przypiąć w danym miejscu. Powód odmowy po polsku.</summary>
        public static bool CanMount(IReadOnlyList<StrapZone> zones, ItemInstance item, string zoneId, float angle, out string reason)
        {
            reason = null;
            if (item == null) { reason = "brak przedmiotu"; return false; }
            if (StrapMountable.Of(item.Definition) == null) { reason = $"{item.Definition.DisplayName} nie da się przypiąć opaskami"; return false; }
            if (!TryFindZone(zones, zoneId, out var zone)) { reason = "brak miejsca na opaski"; return false; }
            if (!zone.AllowsAngle(angle)) { reason = $"{zone.DisplayName}: tam zasłoni przyrządy"; return false; }
            return true;
        }

        public static StrapMount Mount(ItemInstance host, IReadOnlyList<StrapZone> zones, ItemInstance item, string zoneId,
            float along, float angle, FastenerKind fastener, SwitchKind switchKind, out string reason)
        {
            if (host == null) { reason = "brak części"; return null; }
            if (!CanMount(zones, item, zoneId, angle, out reason)) return null;
            var state = StateOf(host, true);
            var m = new StrapMount
            {
                Item = item, ZoneId = zoneId, Along = Mathf.Clamp01(along), Angle = Mathf.Repeat(angle, 360f),
                Fastener = fastener, Switch = switchKind, Seed = state.Mounts.Count * 7919 + item.Definition.Id.GetHashCode(),
            };
            state.Mounts.Add(m);
            return m;
        }

        public static bool Remove(ItemInstance host, StrapMount mount)
        {
            var s = StateOf(host, false);
            return s != null && s.Mounts.Remove(mount);
        }

        // ---------- Położenie ----------

        /// <summary>
        /// Gdzie wzdłuż odcinka (w metrach od początku) leżą opaski przedmiotu o długości <paramref name="itemLength"/>
        /// ze środkiem w <paramref name="center"/>: jedna na krótkim przedmiocie, dwie (ćwierć od końców) na dłuższym.
        /// Opaski nie wychodzą poza odcinek.
        /// </summary>
        public static List<float> StrapPositions(float center, float itemLength, float zoneLength)
        {
            var list = new List<float>();
            if (itemLength < 0.07f) list.Add(Mathf.Clamp(center, 0f, zoneLength));
            else
            {
                list.Add(Mathf.Clamp(center - itemLength * 0.25f, 0f, zoneLength));
                list.Add(Mathf.Clamp(center + itemLength * 0.25f, 0f, zoneLength));
            }
            return list;
        }

        /// <summary>Środek przedmiotu na odcinku (metry od początku) dla <see cref="StrapMount.Along"/>; opaski muszą się zmieścić.</summary>
        public static float CenterOnZone(float along, float itemLength, float zoneLength)
        {
            float margin = itemLength < 0.07f ? 0f : itemLength * 0.25f;
            float lo = Mathf.Min(margin, zoneLength * 0.5f), hi = Mathf.Max(zoneLength - margin, zoneLength * 0.5f);
            return Mathf.Lerp(lo, hi, Mathf.Clamp01(along));
        }

        /// <summary>
        /// Odległość osi przedmiotu od osi odcinka tak, żeby przedmiot o profilu (z, promień) dotykał otoczki części w kierunku
        /// <paramref name="angle"/>: dla kilku przekrojów wzdłuż przedmiotu bierze najdalszy zasięg części plus promień przedmiotu.
        /// </summary>
        public static float RestDistance(IReadOnlyList<Vector3> hostPoints, SectionFrame zoneFrame, float itemTail,
            IReadOnlyList<Vector2> profile, float angle, float slab = 0.004f, float gap = 0.0005f)
        {
            var dir = SectionFrame.AngleDirection(angle);
            float best = 0f;
            bool any = false;
            for (int i = 0; i < profile.Count; i++)
            {
                var frame = zoneFrame.At(itemTail + profile[i].x);
                var hull = StrapSection.Hull(hostPoints, frame, slab);
                if (hull.Count == 0) continue;
                best = Mathf.Max(best, Hull2D.Support(hull, dir) + profile[i].y);
                any = true;
            }
            return any ? best + gap : MaxRadius(profile) + gap;
        }

        public static float MaxRadius(IReadOnlyList<Vector2> profile)
        {
            float r = 0f;
            foreach (var p in profile) r = Mathf.Max(r, p.y);
            return r;
        }
    }

    /// <summary>
    /// Komponent przedmiotu, który da się przypiąć opaskami: wymiary bryły (profil obrotowy wokół osi, od tyłu do przodu).
    /// Na razie latarka; profil wystarcza też do obrysu opaski.
    /// </summary>
    [Serializable]
    public class StrapMountable : ItemComponent
    {
        [Tooltip("Profil bryły: (odległość od tyłu, promień) w metrach, od tyłu do przodu.")]
        public List<Vector2> Profile = new List<Vector2>();

        public float Length => Profile.Count > 0 ? Profile[Profile.Count - 1].x - Profile[0].x : 0f;

        public static StrapMountable Of(ItemDefinition def)
        {
            if (def == null || def.Components == null) return null;
            foreach (var c in def.Components) if (c is StrapMountable m) return m;
            return null;
        }
    }

    /// <summary>Latarka: przypinana opaskami, z wiązką i włącznikiem. Włączenie trwa tyle, ile sięgnięcie ręki do włącznika.</summary>
    [Serializable]
    public sealed class FlashlightComponent : StrapMountable
    {
        public float Range = 25f;
        public float SpotAngle = 32f;
        public float Intensity = 6f;
        public Color Color = new Color(1f, 0.93f, 0.80f);
        public override ItemState CreateState() => new FlashlightState();

        /// <summary>Latarka taktyczna z lat 90.: zatyczka z włącznikiem, korpus, szersza głowica.</summary>
        public static FlashlightComponent Tactical90s() => new FlashlightComponent
        {
            Profile = new List<Vector2>
            {
                new Vector2(0f, 0.0105f), new Vector2(0.012f, 0.0125f), new Vector2(0.016f, 0.0115f), new Vector2(0.095f, 0.0115f),
                new Vector2(0.110f, 0.0165f), new Vector2(0.135f, 0.0165f),
            },
        };
    }

    [Serializable]
    public sealed class FlashlightState : ItemState
    {
        public bool On;
        public override string Describe() => On ? "włączona" : string.Empty;
    }
}
