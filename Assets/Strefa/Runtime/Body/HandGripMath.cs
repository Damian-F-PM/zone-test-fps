using UnityEngine;

namespace Strefa.Body
{
    /// <summary>
    /// Gdzie postawić nadgarstek, żeby dłoń objęła chwyt broni. Chwyt to walec z punktem na osi (<c>PartAnchor.Grip</c>):
    /// lokalne +Y punktu = oś od palca wskazującego do małego, lokalne +Z = kierunek od wnętrza dłoni do osi,
    /// położenie = miejsce knykcia wskazującego na osi. Dłoń sama mierzy swoją geometrię z kości (knykcie, wnętrze dłoni),
    /// więc ten sam chwyt pasuje do każdego rozmiaru dłoni, a dane broni nie zależą od szkieletu.
    /// Walec przyłożony do dłoni jest ten sam, co w <see cref="FingerRig.PalmGrip"/>, więc palce owijają się dokładnie na chwycie.
    /// </summary>
    public static class HandGripMath
    {
        /// <summary>Walec chwytu dłoni w obecnej pozie i położenie knykcia wskazującego wzdłuż osi (m od środka walca).</summary>
        public static GripCylinder PalmCylinder(FingerRig fingers, Transform hand, float radius, out float indexAlongAxis)
        {
            var cyl = fingers.PalmGrip(hand, radius);
            var index = fingers.Bones != null && fingers.Bones.Length > 3 ? fingers.Bones[3] : null;
            indexAlongAxis = index != null ? Vector3.Dot(index.position - cyl.Center, cyl.Axis) : 0f;
            return cyl;
        }

        /// <summary>
        /// Cel nadgarstka (położenie i obrót kości dłoni), przy którym walec wnętrza dłoni pokrywa się z chwytem
        /// <paramref name="gripPosition"/>/<paramref name="gripRotation"/> o promieniu <paramref name="radius"/>.
        /// Nie zależy od bieżącej pozy dłoni (liczy względną zmianę).
        /// </summary>
        public static (Vector3 position, Quaternion rotation) WristPose(FingerRig fingers, Transform hand,
            Vector3 gripPosition, Quaternion gripRotation, float radius)
        {
            if (fingers == null || hand == null) return (gripPosition, gripRotation);
            var cyl = PalmCylinder(fingers, hand, radius, out float indexAlong);
            Vector3 palmNormal = hand.TransformDirection(fingers.PalmNormal).normalized;
            // Oś knykci jest dokładna (wzdłuż niej leży chwyt), normalna dłoni rzutowana prostopadle do niej.
            Quaternion current = Quaternion.LookRotation(Vector3.ProjectOnPlane(palmNormal, cyl.Axis), cyl.Axis);
            Vector3 gripAxis = gripRotation * Vector3.up;
            Quaternion wanted = Quaternion.LookRotation(Vector3.ProjectOnPlane(gripRotation * Vector3.forward, gripAxis), gripAxis);
            Quaternion delta = wanted * Quaternion.Inverse(current);
            Vector3 center = gripPosition - gripAxis * indexAlong;
            Vector3 wrist = center + delta * (hand.position - cyl.Center);
            return (wrist, delta * hand.rotation);
        }

        /// <summary>Walec chwytu broni w świecie (do owijania palców), z punktu chwytu i promienia.</summary>
        public static GripCylinder WeaponCylinder(Vector3 gripPosition, Quaternion gripRotation, float radius) =>
            new GripCylinder(gripPosition, gripRotation * Vector3.up, radius);
    }
}
