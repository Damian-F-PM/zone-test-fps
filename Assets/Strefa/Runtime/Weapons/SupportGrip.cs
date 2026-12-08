using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Gdzie lewa dłoń trzyma broń zależnie od zmęczenia: wypoczęty sięga dalej po łożu (na chwycie przednim bez zmian),
    /// zmęczony cofa dłoń na gniazdo magazynka. Obrót dłoni zostaje jak w punkcie chwytu.
    /// </summary>
    public static class SupportGrip
    {
        /// <summary>Cel lewego nadgarstka w układzie broni (lokalnie względem <paramref name="rig"/>).</summary>
        public static Vector3 LocalPosition(Vector3 leftGrip, Vector3 rightGrip, Vector3? magazineGrip, bool foregrip, WeaponDefinition def, float gripFatigue)
        {
            if (def == null) return leftGrip;
            Vector3 rested = leftGrip + (foregrip ? Vector3.zero : Vector3.forward * def.RestedHandReach);
            Vector3 tired = magazineGrip.HasValue
                ? new Vector3(leftGrip.x, magazineGrip.Value.y, magazineGrip.Value.z) + def.TiredHandOffset
                : Vector3.Lerp(leftGrip, rightGrip, def.TiredHandBack);
            // Dłoń nigdy nie wchodzi za chwyt pistoletowy.
            tired.z = Mathf.Max(tired.z, rightGrip.z + 0.06f);
            return Vector3.Lerp(rested, tired, Mathf.SmoothStep(0f, 1f, gripFatigue));
        }

        public static Vector3 WorldPosition(WeaponRig rig, float gripFatigue)
        {
            if (rig == null || rig.LeftGrip == null) return Vector3.zero;
            var t = rig.transform;
            Vector3 left = t.InverseTransformPoint(rig.LeftGrip.position);
            Vector3 right = rig.RightGrip != null ? t.InverseTransformPoint(rig.RightGrip.position) : left + Vector3.back * 0.3f;
            Vector3? mag = rig.MagazineGrip != null ? t.InverseTransformPoint(rig.MagazineGrip.position) : (Vector3?)null;
            return t.TransformPoint(LocalPosition(left, right, mag, rig.LeftGripIsForegrip, rig.Definition, gripFatigue));
        }
    }
}
