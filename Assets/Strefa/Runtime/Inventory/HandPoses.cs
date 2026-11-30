using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>Cele lewej dłoni przy kieszeniach: na ciele (wnętrze dłoni do ciała, palce w dół) i na ziemi (dłoń z góry).</summary>
    public static class HandPoses
    {
        /// <summary>Orientacja dłoni jak przy ładownicy w przeładowaniu: wnętrze dłoni do ciała, palce w dół (w układzie kości).</summary>
        public static readonly Quaternion PalmToBody = Quaternion.LookRotation(Vector3.right, Vector3.forward);

        /// <param name="anchor">Punkt kieszeni (klocek na kości albo punkt przedmiotu w świecie).</param>
        /// <param name="viewForward">Kierunek patrzenia gracza: na ziemi dłoń sięga palcami od gracza.</param>
        public static (Vector3 position, Quaternion rotation) AtPocket(Transform anchor, Vector3 viewForward)
        {
            if (anchor.GetComponentInParent<WorldItem>() != null) return OnGround(anchor.position, viewForward);
            var bone = anchor.parent != null ? anchor.parent : anchor;
            return (anchor.position + bone.forward * 0.04f, bone.rotation * PalmToBody);
        }

        /// <summary>Dłoń nad punktem, wnętrzem w dół, palce od gracza (ten sam układ co przy ciele, obrócony „twarzą” do góry).</summary>
        public static (Vector3 position, Quaternion rotation) OnGround(Vector3 point, Vector3 viewForward)
        {
            var flat = Vector3.ProjectOnPlane(viewForward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            var frame = Quaternion.LookRotation(Vector3.up, -flat.normalized);
            return (point + Vector3.up * 0.05f, frame * PalmToBody);
        }
    }
}
