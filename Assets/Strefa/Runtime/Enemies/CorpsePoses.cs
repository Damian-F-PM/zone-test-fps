using System.Collections.Generic;
using Strefa.Inventory;
using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Poza ciała przy przeszukaniu (stała, z pozy spoczynkowej): na plecach, na lewym boku, na prawym boku, na brzuchu.</summary>
    public enum CorpsePose { Back, LeftSide, RightSide, Belly }

    /// <summary>Strona ciała, na której jest kieszeń (albo „dookoła”: głowa, dłonie, stopy, zawsze pod ręką).</summary>
    public enum CorpseFace { Front, Back, Left, Right, Around }

    /// <summary>
    /// Miejsce, gdzie gracz klęka i nachyla się nad ciałem, w układzie ciała: <see cref="Side"/> w poprzek (m, dodatnio w prawo
    /// od kierunku bioder do głowy, patrząc z góry), <see cref="Along"/> wzdłuż (m, dodatnio w stronę głowy). Wzrok na punkt
    /// <see cref="LookAlong"/> na osi ciała.
    /// </summary>
    public readonly struct CorpseLeanPoint
    {
        public readonly string Name;
        public readonly float Side;
        public readonly float Along;
        public readonly float LookAlong;

        public CorpseLeanPoint(string name, float side, float along, float lookAlong) { Name = name; Side = side; Along = along; LookAlong = lookAlong; }

        /// <summary>Kąt wokół ciała (stopnie, przeciwnie do wskazówek zegara patrząc z góry, 0 = w prawo od osi).</summary>
        public float Angle => Mathf.Atan2(Along, Side) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// Przeszukanie ciała jak plecaka na ziemi (czysty C#): w której pozie kieszeń jest pod ręką, a w której leży pod ciałem,
    /// i stałe miejsca wokół ciała, w których gracz klęka. Kieszeń jest zasłonięta, gdy jej strona ciała leży na ziemi
    /// (na plecach: ładownice na plecach; na brzuchu: przód; na boku: ten bok). Zasłoniętą odsłania obrót ciała (inna poza).
    /// </summary>
    public static class CorpsePoses
    {
        public const int Count = 4;
        /// <summary>Kieszeń na biodrach dalej niż tyle od osi ciała (m) liczy się jako boczna (lewa / prawa), bliżej jako przednia.</summary>
        public const float SideThreshold = 0.07f;

        /// <summary>Następna poza przy obrocie (<paramref name="step"/> 1 dalej, −1 wstecz): plecy → lewy bok → brzuch → prawy bok → plecy.</summary>
        public static CorpsePose Next(CorpsePose pose, int step = 1)
        {
            int i = System.Array.IndexOf(Cycle, pose);
            int n = Cycle.Length;
            return Cycle[(((i + step) % n) + n) % n];
        }

        private static readonly CorpsePose[] Cycle = { CorpsePose.Back, CorpsePose.LeftSide, CorpsePose.Belly, CorpsePose.RightSide };

        public static string Name(CorpsePose pose) => pose switch
        {
            CorpsePose.LeftSide => "na lewym boku",
            CorpsePose.RightSide => "na prawym boku",
            CorpsePose.Belly => "na brzuchu",
            _ => "na plecach",
        };

        /// <summary>Strona ciała leżąca na ziemi w danej pozie.</summary>
        public static CorpseFace Down(CorpsePose pose) => pose switch
        {
            CorpsePose.LeftSide => CorpseFace.Left,
            CorpsePose.RightSide => CorpseFace.Right,
            CorpsePose.Belly => CorpseFace.Front,
            _ => CorpseFace.Back,
        };

        /// <summary>
        /// Strona ciała kieszeni ze strefy; <paramref name="lateral"/> to odsunięcie kieszeni od osi ciała w bok (m, dodatnio
        /// w prawo postaci) – rozstrzyga kieszenie na biodrach (boczne albo przednie).
        /// </summary>
        public static CorpseFace FaceOf(BodyZone zone, float lateral)
        {
            switch (zone)
            {
                case BodyZone.Back: return CorpseFace.Back;
                case BodyZone.Chest:
                case BodyZone.Abdomen:
                case BodyZone.Neck:
                case BodyZone.Face: return CorpseFace.Front;
                case BodyZone.LeftArm:
                case BodyZone.LeftThigh:
                case BodyZone.LeftShin: return CorpseFace.Left;
                case BodyZone.RightArm:
                case BodyZone.RightThigh:
                case BodyZone.RightShin: return CorpseFace.Right;
                case BodyZone.Hips:
                    if (lateral > SideThreshold) return CorpseFace.Right;
                    if (lateral < -SideThreshold) return CorpseFace.Left;
                    return CorpseFace.Front;
                default: return CorpseFace.Around;
            }
        }

        /// <summary>Kieszeń pod ręką w tej pozie (jej strona ciała nie leży na ziemi).</summary>
        public static bool Accessible(BodyZone zone, float lateral, CorpsePose pose)
        {
            var face = FaceOf(zone, lateral);
            return face == CorpseFace.Around || face != Down(pose);
        }

        /// <summary>Najbliższa poza (licząc obroty od <paramref name="from"/>), w której kieszeń jest pod ręką.</summary>
        public static CorpsePose Revealing(BodyZone zone, float lateral, CorpsePose from)
        {
            for (int k = 0; k < Count; k++)
            {
                var pose = Next(from, k);
                if (Accessible(zone, lateral, pose)) return pose;
            }
            return from;
        }

        /// <summary>
        /// Stałe miejsca wokół ciała w danej pozie, uporządkowane przeciwnie do wskazówek zegara patrząc z góry (krok „w prawo”
        /// gracza zwróconego do ciała to następny punkt): bok, przy głowie (nad klatką), drugi bok, przy nogach.
        /// Nazwy wg strony ciała widocznej z tego miejsca.
        /// </summary>
        public static List<CorpseLeanPoint> LeanPoints(CorpsePose pose, float sideDistance = 0.75f, float headDistance = 1.2f, float legsDistance = 1.25f)
        {
            // Oś „w prawo od osi” (patrząc z góry, głową do przodu) to u leżącego na plecach jego lewa strona, na brzuchu prawa;
            // na lewym boku przód patrzy w prawo od osi, na prawym w lewo.
            string plusSide, minusSide;
            switch (pose)
            {
                case CorpsePose.Belly: plusSide = "przy prawym boku"; minusSide = "przy lewym boku"; break;
                case CorpsePose.LeftSide: plusSide = "od przodu"; minusSide = "od pleców"; break;
                case CorpsePose.RightSide: plusSide = "od pleców"; minusSide = "od przodu"; break;
                default: plusSide = "przy lewym boku"; minusSide = "przy prawym boku"; break;
            }
            return new List<CorpseLeanPoint>
            {
                new CorpseLeanPoint(plusSide, sideDistance, 0.25f, 0.25f),
                new CorpseLeanPoint("przy głowie", 0f, headDistance, 0.4f),
                new CorpseLeanPoint(minusSide, -sideDistance, 0.25f, 0.25f),
                new CorpseLeanPoint("przy nogach", 0f, -legsDistance, -0.35f),
            };
        }

        /// <summary>Indeks miejsca najbliższego punktowi (układ ciała jak w <see cref="CorpseLeanPoint"/>); −1 przy pustej liście.</summary>
        public static int Nearest(IReadOnlyList<CorpseLeanPoint> points, float side, float along)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                float ds = points[i].Side - side, da = points[i].Along - along;
                float d = ds * ds + da * da;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>Sąsiednie miejsce przy obchodzeniu ciała (w kółko): <paramref name="direction"/> +1 w prawo, −1 w lewo.</summary>
        public static int Step(int index, int count, int direction) => count <= 0 ? -1 : (((index + direction) % count) + count) % count;
    }
}
