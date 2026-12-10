using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Gdzie lewa dłoń trzyma broń zależnie od zmęczenia: wypoczęty sięga dalej po łożu (na chwycie przednim bez zmian),
    /// zmęczony cofa dłoń przed gniazdo magazynka. Obrót dłoni zostaje jak w punkcie chwytu.
    /// </summary>
    public static class SupportGrip
    {
        /// <summary>Lewa dłoń bliżej niż tyle przed prawą (m) = chwyt pistoletowy oburącz: dłoń zostaje na miejscu.</summary>
        public const float PistolSpan = 0.12f;
        /// <summary>
        /// Zmęczona lewa dłoń zostaje co najmniej tyle przed chwytem pistoletowym (m). Punkty chwytów to knykcie wskazujących,
        /// a mały palec lewej dłoni jest ok. 7 cm za jej wskazującym, więc odstęp musi zmieścić lewą dłoń przed spustem.
        /// </summary>
        public const float MinAheadOfRightGrip = 0.10f;
        /// <summary>Gniazdo magazynka liczy się tylko pod bronią: tyle w bok od linii lewej dłoni (m), dalej to np. skrzynka z taśmą z boku.</summary>
        public const float MagazineWellSide = 0.06f;
        /// <summary>Zmęczona dłoń najwyżej tyle niżej / wyżej niż chwyt na łożu (m).</summary>
        public const float MaxTiredDrop = 0.02f, MaxTiredRise = 0.03f;

        /// <summary>
        /// Cel lewego nadgarstka w układzie broni. <paramref name="magazineGrip"/> = punkt chwytu magazynka w gnieździe
        /// (null, gdy broń nie ma gniazda pod spodem). <paramref name="reachScale"/> skraca sięgnięcie wypoczęte (zasięg ręki).
        /// </summary>
        public static Vector3 LocalPosition(Vector3 leftGrip, Vector3 rightGrip, Vector3? magazineGrip, bool foregrip, WeaponDefinition def,
            float gripFatigue, float reachScale = 1f, float frontReach = -1f)
        {
            if (def == null || leftGrip.z - rightGrip.z < PistolSpan) return leftGrip;
            // Wypoczęta dłoń sięga do przodu łoża (gdy część go podaje), inaczej o RestedHandReach.
            float restedReach = frontReach >= 0f ? frontReach : def.RestedHandReach;
            Vector3 rested = leftGrip + (foregrip ? Vector3.zero : Vector3.forward * (restedReach * Mathf.Clamp01(reachScale)));
            // Gniazdo tylko między chwytami i pod bronią (nie magazynek rurowy pod lufą ani skrzynka z boku).
            bool well = magazineGrip.HasValue
                        && Mathf.Abs(magazineGrip.Value.x - leftGrip.x) < MagazineWellSide
                        && magazineGrip.Value.z < leftGrip.z
                        && magazineGrip.Value.z > rightGrip.z + MinAheadOfRightGrip;
            // Bez gniazda pod spodem dłoń cofa się po spodzie broni w stronę chwytu pistoletowego (na tej samej wysokości i z boku).
            Vector3 tired = well
                ? new Vector3(leftGrip.x, magazineGrip.Value.y, magazineGrip.Value.z) + def.TiredHandOffset
                : new Vector3(leftGrip.x, leftGrip.y, Mathf.Lerp(leftGrip.z, rightGrip.z, def.TiredHandBack));
            // Dłoń nie wchodzi za chwyt pistoletowy ani przed zwykły chwyt na łożu; wysokość blisko chwytu na łożu (skrzynka pod spodem).
            tired.z = Mathf.Clamp(tired.z, rightGrip.z + MinAheadOfRightGrip, leftGrip.z);
            tired.y = Mathf.Clamp(tired.y, leftGrip.y - MaxTiredDrop, leftGrip.y + MaxTiredRise);
            return Vector3.Lerp(rested, tired, Mathf.SmoothStep(0f, 1f, gripFatigue));
        }

        /// <summary>Cel lewego nadgarstka w świecie, bez ograniczenia zasięgu ręki.</summary>
        public static Vector3 WorldPosition(WeaponRig rig, float gripFatigue) => WorldPosition(rig, gripFatigue, Vector3.zero, 0f);

        /// <summary>
        /// Punkt chwytu lewej dłoni w świecie. Gdy <paramref name="armReach"/> &gt; 0, sięgnięcie wypoczęte skraca się tak,
        /// żeby dłoń z barku <paramref name="shoulder"/> dosięgła (nie dalej niż zwykły chwyt), a gdy i zwykły chwyt jest
        /// za daleko, dłoń cofa się po broni. Odległość mierzy się od punktu chwytu: żeby liczyć do nadgarstka,
        /// podaj bark przesunięty o (nadgarstek − punkt chwytu). <paramref name="slideReach"/> (większy od armReach) = od jakiej
        /// odległości dłoń cofa się po broni (domyślnie armReach).
        /// </summary>
        public static Vector3 WorldPosition(WeaponRig rig, float gripFatigue, Vector3 shoulder, float armReach, float slideReach = 0f)
        {
            if (rig == null || rig.LeftGrip == null) return Vector3.zero;
            var t = rig.transform;
            Vector3 left = t.InverseTransformPoint(rig.LeftGrip.position);
            Vector3 right = rig.RightGrip != null ? t.InverseTransformPoint(rig.RightGrip.position) : left + Vector3.back * 0.3f;
            Vector3? mag = rig.MagazineGrip != null && rig.HasMagazineWell ? t.InverseTransformPoint(rig.MagazineGrip.position) : (Vector3?)null;
            Vector3 At(float reach) => t.TransformPoint(LocalPosition(left, right, mag, rig.LeftGripIsForegrip, rig.Definition, gripFatigue, reach, rig.LeftGripFrontReach));

            Vector3 full = At(1f);
            float r2 = armReach * armReach;
            if (armReach <= 0f || (full - shoulder).sqrMagnitude <= r2) return full;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 8; i++)
            {
                float mid = 0.5f * (lo + hi);
                if ((At(mid) - shoulder).sqrMagnitude <= r2) lo = mid; else hi = mid;
            }
            Vector3 best = At(lo);
            // Cofanie po broni dopiero poza zasięgiem slideReach (ręka wyprostowana prawie do końca), sięgnięcie wypoczęte już przy armReach.
            if (slideReach > armReach) r2 = slideReach * slideReach;
            // Chwyt przedni trzyma się zawsze na chwycie (dłoń zsunięta z niego w powietrze wygląda gorzej niż wyprostowana ręka).
            if ((best - shoulder).sqrMagnitude <= r2 || rig.LeftGripIsForegrip) return best;

            // Nawet zwykły chwyt jest poza zasięgiem (długie łoże, czółenko pompki): dłoń cofa się po broni w stronę
            // chwytu pistoletowego, najwyżej do MinAheadOfRightGrip przed nim.
            Vector3 local = t.InverseTransformPoint(best);
            float maxBack = Mathf.Max(0f, local.z - (right.z + MinAheadOfRightGrip));
            Vector3 Slid(float s) => t.TransformPoint(local + Vector3.back * s);
            if ((Slid(maxBack) - shoulder).sqrMagnitude > r2) return Slid(maxBack);
            lo = 0f; hi = maxBack;
            for (int i = 0; i < 10; i++)
            {
                float mid = 0.5f * (lo + hi);
                if ((Slid(mid) - shoulder).sqrMagnitude <= r2) hi = mid; else lo = mid;
            }
            return Slid(hi);
        }
    }
}
