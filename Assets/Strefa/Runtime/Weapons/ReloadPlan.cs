using System.Collections.Generic;

namespace Strefa.Weapons
{
    public enum ReloadPhase
    {
        /// <summary>Kolba schodzi z ramienia, lewa dłoń idzie do magazynka (albo prosto do ładownicy przy pustym).</summary>
        Unshoulder,
        /// <summary>Lewa dłoń wyciąga magazynek z gniazda.</summary>
        PullMagazine,
        /// <summary>Lewa dłoń niesie magazynek do ładownicy / idzie do ładownicy.</summary>
        ToPouch,
        /// <summary>Stary magazynek do ładownicy, nowy z ładownicy.</summary>
        SwapInPouch,
        /// <summary>Nowy magazynek z ładownicy (przeładowanie z pustego: stary już spadł).</summary>
        TakeFromPouch,
        /// <summary>Lewa dłoń z nowym magazynkiem pod gniazdo.</summary>
        ToWeapon,
        /// <summary>Wpięcie magazynka.</summary>
        Insert,
        /// <summary>Lewa dłoń zwalnia zamek (komora była pusta).</summary>
        BoltRelease,
        /// <summary>Kolba do dołka, lewa dłoń na łoże.</summary>
        Reshoulder,
        /// <summary>Taktyczne: dłoń trzyma nowy magazynek i wypina nim stary (oba w dłoni).</summary>
        PullOldHoldingNew,
        /// <summary>Taktyczne: stary magazynek do ładownicy, z której wzięto nowy.</summary>
        StoreOld,
    }

    /// <summary>Punkty, między którymi lewa dłoń przesuwa się w danej fazie.</summary>
    public enum ReloadPoint { MagazineGrip, MagazineOut, Pouch, BoltCatch }

    public readonly struct ReloadStep
    {
        public readonly ReloadPhase Phase;
        public readonly float Duration;
        public readonly ReloadPoint From, To;
        /// <summary>Cele wag zaczepienia w tej fazie: kolba w dołku, lewa dłoń na łożu.</summary>
        public readonly float Shoulder, LeftHand;

        public ReloadStep(ReloadPhase phase, float duration, ReloadPoint from, ReloadPoint to, float shoulder, float leftHand)
        {
            Phase = phase; Duration = duration; From = from; To = to; Shoulder = shoulder; LeftHand = leftHand;
        }
    }

    /// <summary>
    /// Kolejność faz przeładowania. Magazynek z nabojami: przeładowanie z zatrzymaniem (stary do ładownicy).
    /// Pusty magazynek: zrzut, nowy z ładownicy. Pusta komora: na koniec zwolnienie zamka.
    /// </summary>
    public static class ReloadPlan
    {
        public static List<ReloadStep> Build(bool magazineHasRounds, bool chambered, float timeScale = 1f)
        {
            float s = timeScale <= 0f ? 1f : timeScale;
            var steps = new List<ReloadStep>();
            void Add(ReloadPhase p, float d, ReloadPoint from, ReloadPoint to, float shoulder, float left) =>
                steps.Add(new ReloadStep(p, d * s, from, to, shoulder, left));

            if (magazineHasRounds)
            {
                Add(ReloadPhase.Unshoulder, 0.30f, ReloadPoint.MagazineGrip, ReloadPoint.MagazineGrip, 0f, 0f);
                Add(ReloadPhase.PullMagazine, 0.20f, ReloadPoint.MagazineGrip, ReloadPoint.MagazineOut, 0f, 0f);
                Add(ReloadPhase.ToPouch, 0.35f, ReloadPoint.MagazineOut, ReloadPoint.Pouch, 0f, 0f);
                Add(ReloadPhase.SwapInPouch, 0.40f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
            }
            else
            {
                Add(ReloadPhase.Unshoulder, 0.30f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
                Add(ReloadPhase.TakeFromPouch, 0.25f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
            }
            Add(ReloadPhase.ToWeapon, 0.35f, ReloadPoint.Pouch, ReloadPoint.MagazineOut, 0f, 0f);
            Add(ReloadPhase.Insert, 0.20f, ReloadPoint.MagazineOut, ReloadPoint.MagazineGrip, 0f, 0f);
            bool needsBolt = !chambered;
            if (needsBolt) Add(ReloadPhase.BoltRelease, 0.25f, ReloadPoint.MagazineGrip, ReloadPoint.BoltCatch, 0f, 0f);
            var last = needsBolt ? ReloadPoint.BoltCatch : ReloadPoint.MagazineGrip;
            Add(ReloadPhase.Reshoulder, 0.30f, last, last, 1f, 1f);
            return steps;
        }

        /// <summary>
        /// Przeładowanie taktyczne wybranym magazynkiem: nowy z ładownicy, z nowym w dłoni wypięcie starego,
        /// wpięcie nowego, (zwolnienie zamka przy pustej komorze), stary do ładownicy, z której wzięto nowy.
        /// </summary>
        public static List<ReloadStep> BuildTactical(bool chambered, float timeScale = 1f)
        {
            float s = timeScale <= 0f ? 1f : timeScale;
            var steps = new List<ReloadStep>();
            void Add(ReloadPhase p, float d, ReloadPoint from, ReloadPoint to, float shoulder, float left) =>
                steps.Add(new ReloadStep(p, d * s, from, to, shoulder, left));

            Add(ReloadPhase.Unshoulder, 0.30f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
            Add(ReloadPhase.TakeFromPouch, 0.25f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
            Add(ReloadPhase.ToWeapon, 0.35f, ReloadPoint.Pouch, ReloadPoint.MagazineGrip, 0f, 0f);
            Add(ReloadPhase.PullOldHoldingNew, 0.25f, ReloadPoint.MagazineGrip, ReloadPoint.MagazineOut, 0f, 0f);
            Add(ReloadPhase.Insert, 0.25f, ReloadPoint.MagazineOut, ReloadPoint.MagazineGrip, 0f, 0f);
            if (!chambered) Add(ReloadPhase.BoltRelease, 0.25f, ReloadPoint.MagazineGrip, ReloadPoint.BoltCatch, 0f, 0f);
            Add(ReloadPhase.ToPouch, 0.35f, chambered ? ReloadPoint.MagazineGrip : ReloadPoint.BoltCatch, ReloadPoint.Pouch, 0f, 0f);
            Add(ReloadPhase.StoreOld, 0.30f, ReloadPoint.Pouch, ReloadPoint.Pouch, 0f, 0f);
            Add(ReloadPhase.Reshoulder, 0.30f, ReloadPoint.Pouch, ReloadPoint.Pouch, 1f, 1f);
            return steps;
        }

        public static float TotalDuration(List<ReloadStep> steps)
        {
            float t = 0f;
            foreach (var s in steps) t += s.Duration;
            return t;
        }

        public static string DisplayName(ReloadPhase p) => p switch
        {
            ReloadPhase.Unshoulder => "kolba z ramienia",
            ReloadPhase.PullMagazine => "wyjęcie magazynka",
            ReloadPhase.ToPouch => "do ładownicy",
            ReloadPhase.SwapInPouch => "wymiana w ładownicy",
            ReloadPhase.TakeFromPouch => "nowy magazynek",
            ReloadPhase.ToWeapon => "do broni",
            ReloadPhase.Insert => "wpięcie",
            ReloadPhase.BoltRelease => "zwolnienie zamka",
            ReloadPhase.Reshoulder => "kolba do ramienia",
            ReloadPhase.PullOldHoldingNew => "wypięcie starego (nowy w dłoni)",
            ReloadPhase.StoreOld => "stary do ładownicy",
            _ => p.ToString(),
        };
    }

    /// <summary>Cel lewej dłoni, gdy nie trzyma łoża (np. w trakcie przeładowania). Rozwiązywany po ustawieniu broni w klatce.</summary>
    public interface ILeftHandGoal
    {
        bool TryGetLeftHandGoal(out UnityEngine.Vector3 position, out UnityEngine.Quaternion rotation);
    }

    /// <summary>Cel prawej dłoni, gdy puściła chwyt (prawa kieszeń, plecak w rękach).</summary>
    public interface IRightHandGoal
    {
        bool TryGetRightHandGoal(out UnityEngine.Vector3 position, out UnityEngine.Quaternion rotation);
    }
}
