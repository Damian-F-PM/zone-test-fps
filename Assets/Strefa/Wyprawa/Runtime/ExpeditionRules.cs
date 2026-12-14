using System;
using System.Globalization;
using Strefa.Vitals;

namespace Strefa.Wyprawa
{
    /// <summary>Co zrobić, gdy gracz wchodzi w obszar wyjścia na mapę.</summary>
    public enum ExitResponse
    {
        /// <summary>Nic (np. ekran już otwarty, raport).</summary>
        None,
        /// <summary>Przed odprawą: komunikat „najpierw odprawa”.</summary>
        NeedBriefing,
        /// <summary>Otwiera mapę podróży.</summary>
        OpenMap,
    }

    /// <summary>
    /// Reguły przeliczeń wyprawy bez MonoBehaviour: godziny → sekundy gry, zmęczenie → niewyspanie, część ciała rany,
    /// czas od wyjścia, nazwy faz i linia HUD. Komponent sceny tylko je stosuje.
    /// </summary>
    public static class ExpeditionRules
    {
        public const float SecondsPerHour = 3600f;
        public const float SecondsPerDay = 24f * SecondsPerHour;

        private static readonly BodyPart[] Limbs = { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };

        /// <summary>Godziny gry → sekundy gry (do <c>GameClock.AdvanceGame</c>); ujemne jako zero.</summary>
        public static float GameSeconds(float hours) => Math.Max(0f, hours) * SecondsPerHour;

        /// <summary>Niewyspanie po dołożeniu zmęczenia z drogi, w zakresie 0..1.</summary>
        public static float AddFatigue(float sleepDebt, float fatigue) => Clamp01(sleepDebt + Math.Max(0f, fatigue));

        /// <summary>Godziny między dwiema chwilami zegara gry (dzień, sekunda doby); nie mniej niż zero.</summary>
        public static float ElapsedHours(int startDay, float startSecond, int nowDay, float nowSecond)
        {
            double seconds = (nowDay - startDay) * (double)SecondsPerDay + (nowSecond - startSecond);
            return (float)Math.Max(0.0, seconds / SecondsPerHour);
        }

        /// <summary>Część ciała z nazwy (np. „LeftLeg”, wielkość liter bez znaczenia). False dla pustej albo nieznanej.</summary>
        public static bool TryParsePart(string name, out BodyPart part)
        {
            part = BodyPart.LeftArm;
            if (string.IsNullOrWhiteSpace(name)) return false;
            if (!Enum.TryParse(name.Trim(), true, out BodyPart parsed) || !Enum.IsDefined(typeof(BodyPart), parsed)) return false;
            // Enum.TryParse przyjmuje też liczby: nazwa ma być nazwą.
            if (int.TryParse(name.Trim(), out _)) return false;
            part = parsed;
            return true;
        }

        /// <summary>Losowa kończyna dla <paramref name="random01"/> z [0, 1).</summary>
        public static BodyPart RandomLimb(double random01)
        {
            int i = (int)Math.Floor(Clamp01((float)random01) * Limbs.Length);
            return Limbs[Math.Min(Limbs.Length - 1, Math.Max(0, i))];
        }

        /// <summary>Część ciała rany ze zdarzenia: nazwana, a gdy pusta albo błędna, losowa kończyna.</summary>
        public static BodyPart WoundPart(string name, double random01) => TryParsePart(name, out var p) ? p : RandomLimb(random01);

        /// <summary>Odpowiedź na wejście w obszar wyjścia w danej fazie.</summary>
        public static ExitResponse OnExit(ExpeditionPhase phase) => phase switch
        {
            ExpeditionPhase.Briefing => ExitResponse.NeedBriefing,
            ExpeditionPhase.Preparing => ExitResponse.OpenMap,
            ExpeditionPhase.Camp => ExitResponse.OpenMap,
            ExpeditionPhase.Location => ExitResponse.OpenMap,
            _ => ExitResponse.None,
        };

        public const string NeedBriefingText = "Najpierw odprawa przy stole";

        /// <summary>Godziny po polsku: „4 h”, „1,5 h”.</summary>
        public static string Hours(float hours) => hours.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " h";

        public static string PhaseName(ExpeditionPhase phase) => phase switch
        {
            ExpeditionPhase.Briefing => "odprawa",
            ExpeditionPhase.Preparing => "pakowanie",
            ExpeditionPhase.Map => "mapa podróży",
            ExpeditionPhase.Event => "zdarzenie w drodze",
            ExpeditionPhase.Camp => "obóz",
            ExpeditionPhase.Location => "lokacja",
            _ => "raport",
        };

        public static string NodeKindName(TravelNodeKind kind) => kind switch
        {
            TravelNodeKind.Base => "baza",
            TravelNodeKind.Camp => "obóz",
            TravelNodeKind.Location => "lokacja",
            _ => "po drodze",
        };

        /// <summary>Stan celu kontraktu do HUD i raportu.</summary>
        public static string ObjectiveStatus(string objectiveName, bool taken, bool carried)
        {
            string name = string.IsNullOrEmpty(objectiveName) ? "cel" : objectiveName;
            if (carried) return $"{name}: przy sobie";
            return taken ? $"{name}: zgubiony" : $"{name}: do zdobycia";
        }

        /// <summary>Linia HUD: faza, punkt mapy, cel, zegar.</summary>
        public static string HudLine(Expedition x, bool carryingObjective, string clock)
        {
            if (x == null) return "";
            string node = x.Node?.Name ?? x.NodeId;
            string goal = ObjectiveStatus(x.Contract?.ObjectiveName, x.ObjectiveTaken, carryingObjective);
            return $"Wyprawa: {PhaseName(x.Phase)}   |   {node}   |   Cel: {goal}   |   {clock}";
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
