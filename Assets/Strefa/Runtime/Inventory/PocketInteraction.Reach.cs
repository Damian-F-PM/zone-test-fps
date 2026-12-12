using System.Collections;
using Strefa.Player.Hands;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Proceduralne sięganie do kieszeni na ciele: dłoń idzie łukiem wokół tułowia (nie przez ciało) do punktu podejścia przed
    /// otworem ładownicy, potem w otwór; palce otwarte w drodze, zaciskają się w otworze; czas od długości drogi.
    /// Kieszeń za ciałem (nerki, tył biodra): łokieć w bok i do tyłu. Poza zasięgiem: komunikat zamiast sięgnięcia (<see cref="ReachPath"/>).
    /// </summary>
    public sealed partial class PocketInteraction
    {
        /// <summary>Zaciśnięcie palców dłoni z zadaniem (−1 = domyślne): lewa, prawa.</summary>
        private readonly float[] _curl = { -1f, -1f };
        /// <summary>Waga i biegun łokcia przy sięganiu za siebie: lewa, prawa.</summary>
        private readonly float[] _reachElbow = new float[2];
        private readonly Vector3[] _reachElbowHint = new Vector3[2];
        /// <summary>Skąd dłoń wyszła po kieszeń (układ gracza): tam wraca przed oddaniem chwytu broni.</summary>
        private readonly Vector3[] _reachStartLocal = new Vector3[2];
        private readonly Quaternion[] _reachStartRot = { Quaternion.identity, Quaternion.identity };
        private readonly bool[] _reachStartValid = new bool[2];

        /// <summary>Ostatnie sięgnięcie: ręka, długość drogi (m) i czas (s); do testów i nakładki.</summary>
        public (Hand hand, float length, float duration) LastReach { get; private set; }

        /// <summary>Kieszeń na ciele gracza (nie przedmiot w świecie ani plecak w rękach).</summary>
        private bool IsBodyAnchor(Transform anchor) =>
            anchor != null && anchor.IsChildOf(transform) && anchor.GetComponentInParent<WorldItem>() == null;

        /// <summary>Otwór kieszeni w układzie gracza: z klocka ładownicy (obrót i rozmiar), a bez klocka z kierunku od osi tułowia.</summary>
        private PocketOpening OpeningLocal(Transform anchor)
        {
            Vector3 c = transform.InverseTransformPoint(anchor.position);
            if (anchor.GetComponent<Renderer>() == null) return ReachPath.OpeningAt(c);
            return ReachPath.OpeningOf(c, Quaternion.Inverse(transform.rotation) * anchor.rotation, anchor.lossyScale);
        }

        /// <summary>Bark (świat) i długość ręki (m) z kości; bez kości wartości typowe.</summary>
        private (Vector3 shoulder, float length) ArmOf(Hand hand)
        {
            var h = hand == Hand.Right ? rightHand : leftHand;
            var lower = h != null ? h.parent : null;
            var upper = lower != null ? lower.parent : null;
            if (upper == null) return (transform.TransformPoint(new Vector3(hand == Hand.Right ? 0.18f : -0.18f, 1.45f, 0f)), 0.62f);
            return (upper.position, Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, h.position));
        }

        /// <summary>Ocena zasięgu ręki do kieszeni na ciele (przedmioty w świecie zawsze „z przodu”).</summary>
        private ReachVerdict VerdictFor(Transform anchor, Hand hand)
        {
            if (!IsBodyAnchor(anchor)) return ReachVerdict.Front;
            var wrist = ReachPath.WristAt(OpeningLocal(anchor), reachSettings);
            var (shoulder, arm) = ArmOf(hand);
            return ReachPath.Check(wrist, transform.InverseTransformPoint(shoulder), arm * reachArmScale, hand, reachSettings);
        }

        private bool OutOfReach(Transform anchor, Hand hand) => VerdictFor(anchor, hand) == ReachVerdict.OutOfReach;

        /// <summary>Zasięg ręki do kieszeni (do testów i zrzutów).</summary>
        public ReachVerdict ReachVerdictOf(Pocket pocket, Hand hand)
        {
            var anchor = AnchorOf(pocket);
            return anchor == null ? ReachVerdict.OutOfReach : VerdictFor(anchor, hand);
        }

        /// <summary>Ręka do kieszeni: z „dotyku” (H), inaczej z zegara; zajęta ręka (inny system, przedmiot w dłoni) oddaje kieszeń drugiej.</summary>
        private Hand? ReachHand(Transform anchor)
        {
            if (_touchHandoff.HasValue) return _touchHandoff.Value;
            var clock = HandFor(anchor);
            if (BackpackInHands) return clock;
            bool Busy(Hand h) => (_held != null && _heldHand == h) || (handler != null && handler.Hands.OwnerOf(h, this) != null);
            // Obie ręce zajęte przez inny system (np. pas z wolnymi rękami trzyma plecak): zostaje zegar, jak dotąd.
            return ReachPath.ChooseHand(clock, Busy(Hand.Left), Busy(Hand.Right)) ?? clock;
        }

        /// <summary>Poza dłoni teraz: cel, jeśli dłoń już go ma (np. z dotyku), inaczej kość dłoni.</summary>
        private (Vector3, Quaternion) CurrentHandPose(Hand hand)
        {
            int i = (int)hand;
            if (_goalActive[i]) return (_goalPos[i], _goalRot[i]);
            var bone = hand == Hand.Right ? rightHand : leftHand;
            return bone != null ? (bone.position, bone.rotation) : RestPose(hand);
        }

        /// <summary>
        /// Droga dłoni między pozą „wolną” (broń, przy boku, przed oczami) a otworem kieszeni na ciele: łuk wokół tułowia i wejście
        /// w otwór; czas z długości drogi. Inne kieszenie (plecak, przedmiot w świecie): prosto, stały czas.
        /// </summary>
        private IEnumerator Travel(System.Func<(Vector3, Quaternion)> from, System.Func<(Vector3, Quaternion)> to, Transform anchor, bool intoPocket,
            System.Action<float> progress = null)
        {
            if (!IsBodyAnchor(anchor)) { yield return Move(from, to, moveTime); progress?.Invoke(1f); yield break; }
            var free = intoPocket ? from : to;
            var o = OpeningLocal(anchor);
            var (freePos, _) = free();
            float length = ReachPath.Length(transform.InverseTransformPoint(freePos), ReachPath.Approach(o, reachSettings), ReachPath.WristAt(o, reachSettings), reachSettings);
            float duration = ReachPath.Duration(length, reachSettings);
            LastReach = (_hand, length, duration);
            int i = (int)_hand;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                float u = intoPocket ? k : 1f - k; // 0 = poza wolna, 1 = w otworze
                o = OpeningLocal(anchor);
                (freePos, _) = free();
                var p = ReachPath.Evaluate(transform.InverseTransformPoint(freePos), ReachPath.Approach(o, reachSettings), ReachPath.WristAt(o, reachSettings), u, reachSettings);
                var (_, ra) = from();
                var (_, rb) = to();
                SetGoal((transform.TransformPoint(p), Quaternion.Slerp(ra, rb, k)));
                UpdateReachElbow(anchor, u);
                // Dłoń otwiera się w drodze do kieszeni (trzymany przedmiot zostaje w zaciśniętej).
                _curl[i] = intoPocket ? Mathf.Lerp(_held != null ? 0.7f : 0.35f, _held != null ? 0.7f : 0.05f, k) : 0.7f;
                progress?.Invoke(k);
                yield return null;
            }
            SetGoal(to());
            UpdateReachElbow(anchor, intoPocket ? 1f : 0f);
            progress?.Invoke(1f);
        }

        /// <summary>Łokieć przy sięganiu za siebie: w bok i do tyłu, tym mocniej, im dalej dłoń jest na drodze (<paramref name="u"/>).</summary>
        private void UpdateReachElbow(Transform anchor, float u)
        {
            int i = (int)_hand;
            if (!IsBodyAnchor(anchor)) { _reachElbow[i] = 0f; return; }
            var wrist = ReachPath.WristAt(OpeningLocal(anchor), reachSettings);
            var (shoulder, _) = ArmOf(_hand);
            var (hint, weight) = ReachPath.ElbowHint(transform.InverseTransformPoint(shoulder), wrist, _hand, reachSettings);
            _reachElbow[i] = weight * Mathf.SmoothStep(0f, 1f, u);
            _reachElbowHint[i] = transform.TransformPoint(hint);
        }

        /// <summary>Dłoń puszcza broń i idzie łukiem do otworu kieszeni; początek drogi zapamiętany (tam wraca).</summary>
        private IEnumerator ReachFromWeapon(Transform anchor)
        {
            handler.Hands.ClaimHand(this, _hand, HandUse.Reach);
            int i = (int)_hand;
            var (sp, sr) = CurrentHandPose(_hand);
            _reachStartLocal[i] = transform.InverseTransformPoint(sp);
            _reachStartRot[i] = Quaternion.Inverse(transform.rotation) * sr;
            _reachStartValid[i] = true;
            _touchHandoff = null;
            System.Func<(Vector3, Quaternion)> start = () => (transform.TransformPoint(_reachStartLocal[i]), transform.rotation * _reachStartRot[i]);
            yield return Travel(start, () => PocketPose(anchor), anchor, true);
        }

        /// <summary>Krótkie przytrzymanie w otworze: palce zaciskają się na przedmiocie (albo puszczają chowany).</summary>
        private IEnumerator Grip(Transform anchor, bool letGo = false)
        {
            int i = (int)_hand;
            float hold = Mathf.Max(0.05f, reachSettings.GripHold);
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                float k = t / hold;
                _curl[i] = letGo ? Mathf.Lerp(0.7f, 0.05f, k) : Mathf.Lerp(0.05f, 0.8f, k);
                SetGoal(PocketPose(anchor));
                yield return null;
            }
        }

        /// <summary>
        /// Dłoń wraca z kieszeni na broń: łukiem do miejsca, skąd wyszła (bez zapamiętanego – przed klatkę piersiową), w drugiej
        /// połowie drogi oddaje rękę broni (waga przenika do chwytu). Plecak w rękach: jak dotąd (<see cref="BackToWeapon"/>).
        /// </summary>
        private IEnumerator BackFromPocket(Transform anchor, System.Func<(Vector3, Quaternion)> from)
        {
            if (!IsBodyAnchor(anchor) || (_hand == Hand.Right && BackpackInHands)) { yield return BackToWeapon(from); yield break; }
            int i = (int)_hand;
            if (!_reachStartValid[i])
            {
                _reachStartLocal[i] = new Vector3(_hand == Hand.Right ? 0.12f : -0.10f, 1.20f, 0.35f);
                _reachStartRot[i] = Quaternion.Inverse(transform.rotation) * from().Item2;
            }
            System.Func<(Vector3, Quaternion)> start = () => (transform.TransformPoint(_reachStartLocal[i]), transform.rotation * _reachStartRot[i]);
            bool released = false;
            yield return Travel(from, start, anchor, false, k =>
            {
                if (released || k < 0.55f) return;
                released = true;
                handler.Hands.ReleaseHand(this, _hand);
            });
            if (!released) handler.Hands.ReleaseHand(this, _hand);
            _reachStartValid[i] = false;
            System.Func<float> weight = () => _hand == Hand.Left ? handler.LeftHandWeight : handler.RightHandWeight;
            for (float t = 0f; t < blendTimeout && weight() < 0.98f; t += Time.deltaTime) { SetGoal(start()); yield return null; }
            ClearGoal();
        }
    }
}
