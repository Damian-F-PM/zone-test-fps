using UnityEngine;

namespace Strefa.Inventory
{
    public enum Hand { Left, Right }

    /// <summary>Cele dłoni przy kieszeniach: na ciele (wnętrze dłoni do ciała, palce w dół) i na ziemi (dłoń z góry).</summary>
    public static class HandPoses
    {
        /// <summary>Lewa dłoń: wnętrze do ciała, palce w dół (w układzie kości), jak przy ładownicy w przeładowaniu.</summary>
        public static readonly Quaternion PalmToBody = Quaternion.LookRotation(Vector3.right, Vector3.forward);
        /// <summary>Prawa dłoń: odbicie lustrzane lewej.</summary>
        public static readonly Quaternion PalmToBodyRight = Quaternion.LookRotation(Vector3.left, Vector3.forward);

        public static Quaternion Palm(Hand hand) => hand == Hand.Right ? PalmToBodyRight : PalmToBody;

        /// <summary>
        /// Która ręka sięga do punktu (położenie w układzie gracza: x w prawo, z do przodu). Zegar widziany z góry,
        /// godzina 12 na wprost: prawa ręka od <paramref name="rightFromDegrees"/> (domyślnie 45° = 1:30) do 6:00,
        /// wszystko inne (cały przód, lewa strona) lewa ręka.
        /// </summary>
        public static Hand SideFor(Vector3 localPosition, float rightFromDegrees = 45f)
        {
            float clock = Mathf.Atan2(localPosition.x, localPosition.z) * Mathf.Rad2Deg; // 0 = przód, 90 = prawo, ±180 = tył
            return clock >= rightFromDegrees && clock <= 180f ? Hand.Right : Hand.Left;
        }

        /// <param name="anchor">Punkt kieszeni (klocek na kości albo punkt przedmiotu w świecie).</param>
        /// <param name="viewForward">Kierunek patrzenia gracza: na ziemi dłoń sięga palcami od gracza.</param>
        public static (Vector3 position, Quaternion rotation) AtPocket(Transform anchor, Vector3 viewForward, Hand hand = Hand.Left)
        {
            if (anchor.GetComponentInParent<WorldItem>() != null) return OnGround(anchor.position, viewForward, hand);
            var bone = anchor.parent != null ? anchor.parent : anchor;
            return (anchor.position + bone.forward * 0.04f, bone.rotation * Palm(hand));
        }

        /// <summary>Dłoń nad punktem, wnętrzem w dół, palce od gracza (ten sam układ co przy ciele, obrócony „twarzą” do góry).</summary>
        public static (Vector3 position, Quaternion rotation) OnGround(Vector3 point, Vector3 viewForward, Hand hand = Hand.Left)
        {
            var flat = Vector3.ProjectOnPlane(viewForward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            var frame = Quaternion.LookRotation(Vector3.up, -flat.normalized);
            return (point + Vector3.up * 0.05f, frame * Palm(hand));
        }
    }
}
