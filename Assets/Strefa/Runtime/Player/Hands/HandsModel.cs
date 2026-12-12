using System.Collections.Generic;
using Strefa.Inventory;
using Strefa.Weapons;

namespace Strefa.Player.Hands
{
    /// <summary>Co robi dana ręka.</summary>
    public enum HandState
    {
        Free,
        /// <summary>Prawa na chwycie pistoletowym broni.</summary>
        WeaponGrip,
        /// <summary>Lewa na łożu broni.</summary>
        WeaponForend,
        /// <summary>Trzyma przedmiot (żądanie <see cref="HandUse.Item"/>).</summary>
        Item,
        /// <summary>Sięga (do kieszeni, ładownicy, przedmiotu).</summary>
        Reach,
        /// <summary>Zajęta czynnością na dwie ręce (plecak w rękach, wspinaczka, stół).</summary>
        Busy,
    }

    /// <summary>Jak trzymana jest broń.</summary>
    public enum WeaponHold
    {
        /// <summary>Prawa na chwycie, lewa na łożu.</summary>
        BothHands,
        /// <summary>Sama prawa na chwycie (lewa wolna; kolba zostaje w dołku).</summary>
        RightOnly,
        /// <summary>Sama lewa za łoże (prawa wolna; kolba poza ramieniem, lufą w dół).</summary>
        LeftOnly,
        /// <summary>Na pasie (obie ręce wolne od broni).</summary>
        Slung,
    }

    /// <summary>Do czego żądanie zajmuje jedną rękę.</summary>
    public enum HandUse { Reach, Item }

    /// <summary>Cele zaczepienia broni (0..1), do których płynnie dochodzi <see cref="WeaponHandler"/>.</summary>
    public struct WeaponAnchorTargets
    {
        /// <summary>1 = broń na pasie.</summary>
        public float Sling;
        /// <summary>1 = prawa dłoń na chwycie.</summary>
        public float RightHand;
        /// <summary>1 = kolba w dołku strzeleckim.</summary>
        public float Shoulder;
        /// <summary>1 = lewa dłoń na łożu.</summary>
        public float LeftHand;

        public static WeaponAnchorTargets Ready => new WeaponAnchorTargets { Sling = 0f, RightHand = 1f, Shoulder = 1f, LeftHand = 1f };
        public static WeaponAnchorTargets SlungBundle => new WeaponAnchorTargets { Sling = 1f, RightHand = 0f, Shoulder = 0f, LeftHand = 0f };
    }

    /// <summary>
    /// Kto ma ręce: systemy składają żądania (z identyfikatorem właściciela), model rozstrzyga je deterministycznie
    /// i wystawia cele broni (pas, prawa dłoń, kolba, lewa dłoń) oraz narzuconą postawę.
    /// <para>Reguły:</para>
    /// <list type="bullet">
    /// <item>Ręka ma najwyżej jednego właściciela. Żądanie ręki zajętej przez innego właściciela dostaje odmowę (bez kolejki);
    /// ten sam właściciel może swoje żądanie zmienić.</item>
    /// <item>„Obie ręce” wymaga obu rąk wolnych od innych właścicieli; broń idzie wtedy na pas.</item>
    /// <item>„Pas” niczego nie zajmuje i nigdy nie dostaje odmowy (np. rusznikarz: broń na pasie, dłonie bez zmian).</item>
    /// <item>Pierwszeństwo przy celach broni: obie ręce / obie ręce zajęte &gt; pas &gt; pojedyncza ręka &gt; cele bezpośrednie.
    /// Zajęta lewa: lewa puszcza łoże (kolba zostaje w dołku). Zajęta prawa: prawa puszcza chwyt, broń trzyma lewa za łoże.</item>
    /// <item>Postawa: wygrywa najpóźniejsze żądanie postawy; bez żądań – postawa bezpośrednia (<see cref="SetDirectStance"/>).</item>
    /// <item>Zwolnienie po właścicielu. Gdy znika ostatnie żądanie pasu / obu rąk, cele bezpośrednie wracają do broni w rękach
    /// (albo zostają na pasie przy przekazaniu: <c>keepSlung</c>, np. narzędzie w dłoni).</item>
    /// </list>
    /// Cele bezpośrednie (<see cref="SetDirect"/>) to stary interfejs dla systemów jeszcze nieprzepiętych (kieszenie, przeładowanie):
    /// ostatni zapis wygrywa, jak dawniej.
    /// </summary>
    public sealed class HandsModel
    {
        private enum Kind { Sling, BothHands, Hand, Stance }

        private sealed class Claim
        {
            public object Owner;
            public Kind Kind;
            public Hand Hand;
            public HandUse Use;
            public ReadyStance Stance;
            /// <summary>Pas z wolnymi rękami (czynność na dwie ręce, której ręce ma już ktoś inny): dłonie puszczają broń.</summary>
            public bool FreeHands;
            public int Order;
        }

        private readonly List<Claim> _claims = new List<Claim>();
        private int _order;
        private WeaponAnchorTargets _direct = WeaponAnchorTargets.Ready;
        private ReadyStance? _directStance;

        /// <summary>Liczba aktywnych żądań (diagnostyka i testy).</summary>
        public int ClaimCount => _claims.Count;

        // ---- żądania ----

        /// <summary>Broń na pas (bez zajmowania rąk). Zawsze przyznane.</summary>
        public bool ClaimSling(object owner) => ClaimSling(owner, false);

        private bool ClaimSling(object owner, bool freeHands)
        {
            Remove(owner, Kind.Sling);
            Add(new Claim { Owner = owner, Kind = Kind.Sling, FreeHands = freeHands });
            return true;
        }

        /// <summary>Obie ręce dla właściciela (broń na pas). Odmowa, gdy którąś rękę ma inny właściciel.</summary>
        public bool ClaimBothHands(object owner)
        {
            if (OwnerOf(Hand.Left, owner) != null || OwnerOf(Hand.Right, owner) != null) return false;
            RemoveHands(owner);
            Add(new Claim { Owner = owner, Kind = Kind.BothHands });
            return true;
        }

        /// <summary>
        /// Czynność na dwie ręce (plecak w rękach, wspinaczka, stół): obie ręce dla właściciela i broń na pas.
        /// Gdy rękę ma już inny właściciel, zostaje żądanie pasu z wolnymi rękami (broń i tak idzie na pas, dłonie ją puszczają).
        /// Zwraca, czy dostał ręce na wyłączność.
        /// </summary>
        public bool ClaimFreeHands(object owner)
        {
            if (ClaimBothHands(owner)) return true;
            ClaimSling(owner, true);
            return false;
        }

        /// <summary>Jedna ręka (sięgnięcie albo trzymanie przedmiotu). Odmowa, gdy rękę ma inny właściciel.</summary>
        public bool ClaimHand(object owner, Hand hand, HandUse use)
        {
            if (OwnerOf(hand, owner) != null) return false;
            _claims.RemoveAll(c => c.Owner == owner && (c.Kind == Kind.BothHands || (c.Kind == Kind.Hand && c.Hand == hand)));
            Add(new Claim { Owner = owner, Kind = Kind.Hand, Hand = hand, Use = use });
            return true;
        }

        /// <summary>Dowolna wolna ręka; najpierw <paramref name="preferred"/>. Zwraca przyznaną rękę albo null.</summary>
        public Hand? ClaimAnyHand(object owner, HandUse use, Hand preferred = Hand.Left)
        {
            var other = preferred == Hand.Left ? Hand.Right : Hand.Left;
            if (ClaimHand(owner, preferred, use)) return preferred;
            if (ClaimHand(owner, other, use)) return other;
            return null;
        }

        /// <summary>Narzucona postawa broni (np. low ready przy patrzeniu na kieszenie). Najpóźniejsza wygrywa.</summary>
        public void ClaimStance(object owner, ReadyStance stance)
        {
            if (_claims.Exists(c => c.Owner == owner && c.Kind == Kind.Stance && c.Stance == stance)) return; // to samo żądanie co klatkę: kolejność bez zmian
            Remove(owner, Kind.Stance);
            Add(new Claim { Owner = owner, Kind = Kind.Stance, Stance = stance });
        }

        /// <summary>
        /// Zwalnia wszystkie żądania właściciela (ręce, pas i postawę). <paramref name="keepSlung"/>: zob. <see cref="ReleaseHands"/>.
        /// </summary>
        public void Release(object owner, bool keepSlung = false)
        {
            ReleaseStance(owner);
            ReleaseHands(owner, keepSlung);
        }

        /// <summary>
        /// Zwalnia ręce i pas właściciela. Gdy znika ostatnie żądanie pasu / obu rąk, broń wraca do rąk (cele bezpośrednie
        /// = broń w obu rękach). <paramref name="keepSlung"/>: broń zostaje na pasie jako cel bezpośredni (przekazanie,
        /// np. narzędzie w dłoni: kieszenie same zdejmą potem broń z pasa).
        /// </summary>
        public void ReleaseHands(object owner, bool keepSlung = false)
        {
            bool hadSlung = _claims.Exists(c => c.Owner == owner && (c.Kind == Kind.BothHands || c.Kind == Kind.Sling));
            _claims.RemoveAll(c => c.Owner == owner && c.Kind != Kind.Stance);
            if (!hadSlung) return;
            if (keepSlung) _direct = WeaponAnchorTargets.SlungBundle;
            else if (!Any(Kind.BothHands) && !Any(Kind.Sling)) _direct = WeaponAnchorTargets.Ready;
        }

        /// <summary>Zwalnia jedną rękę właściciela (sięgnięcie skończone, przedmiot schowany).</summary>
        public void ReleaseHand(object owner, Hand hand) => _claims.RemoveAll(c => c.Owner == owner && c.Kind == Kind.Hand && c.Hand == hand);

        /// <summary>Zwalnia żądanie postawy właściciela.</summary>
        public void ReleaseStance(object owner) => Remove(owner, Kind.Stance);

        /// <summary>Czy właściciel ma jakieś żądanie.</summary>
        public bool Holds(object owner) => _claims.Exists(c => c.Owner == owner);

        // ---- cele bezpośrednie (stary interfejs) ----

        public void SetDirectSling(float value) => _direct.Sling = Clamp01(value);
        public void SetDirectRightHand(float value) => _direct.RightHand = Clamp01(value);
        public void SetDirectAnchors(float shoulder, float leftHand) { _direct.Shoulder = Clamp01(shoulder); _direct.LeftHand = Clamp01(leftHand); }
        public void SetDirect(WeaponAnchorTargets targets) => _direct = targets;
        public void SetDirectStance(ReadyStance? stance) => _directStance = stance;

        // ---- wynik ----

        /// <summary>Cele broni po rozstrzygnięciu żądań.</summary>
        public WeaponAnchorTargets Targets
        {
            get
            {
                bool leftTaken = TakenBySingle(Hand.Left), rightTaken = TakenBySingle(Hand.Right);
                if (Any(Kind.BothHands) || (leftTaken && rightTaken) || _claims.Exists(c => c.Kind == Kind.Sling && c.FreeHands))
                    return WeaponAnchorTargets.SlungBundle;
                var t = _direct;
                if (Any(Kind.Sling)) t.Sling = 1f;
                if (rightTaken) { t.RightHand = 0f; t.Shoulder = 0f; t.LeftHand = 1f; }
                else if (leftTaken) t.LeftHand = 0f;
                return t;
            }
        }

        /// <summary>Postawa narzucona przez żądania (najpóźniejsze) albo bezpośrednio; null = wybór gracza.</summary>
        public ReadyStance? StanceOverride
        {
            get
            {
                Claim latest = null;
                foreach (var c in _claims) if (c.Kind == Kind.Stance && (latest == null || c.Order > latest.Order)) latest = c;
                return latest != null ? latest.Stance : _directStance;
            }
        }

        /// <summary>Jak trzymana jest broń (z celów).</summary>
        public WeaponHold Hold
        {
            get
            {
                var t = Targets;
                if (t.Sling >= 0.5f) return WeaponHold.Slung;
                bool right = t.RightHand >= 0.5f, left = t.LeftHand >= 0.5f;
                if (right && left) return WeaponHold.BothHands;
                if (right) return WeaponHold.RightOnly;
                if (left) return WeaponHold.LeftOnly;
                return WeaponHold.Slung;
            }
        }

        /// <summary>Stan ręki: żądanie, a bez niego broń (wg celów) albo wolna.</summary>
        public HandState StateOf(Hand hand)
        {
            foreach (var c in _claims)
            {
                if (c.Kind == Kind.BothHands) return HandState.Busy;
                if (c.Kind == Kind.Hand && c.Hand == hand) return c.Use == HandUse.Item ? HandState.Item : HandState.Reach;
            }
            var hold = Hold;
            if (hand == Hand.Right) return hold == WeaponHold.BothHands || hold == WeaponHold.RightOnly ? HandState.WeaponGrip : HandState.Free;
            return hold == WeaponHold.BothHands || hold == WeaponHold.LeftOnly ? HandState.WeaponForend : HandState.Free;
        }

        /// <summary>Właściciel ręki inny niż <paramref name="except"/> (null = wolna albo należy do <paramref name="except"/>).</summary>
        public object OwnerOf(Hand hand, object except = null)
        {
            foreach (var c in _claims)
            {
                if (c.Owner == except) continue;
                if (c.Kind == Kind.BothHands || (c.Kind == Kind.Hand && c.Hand == hand)) return c.Owner;
            }
            return null;
        }

        // ---- pomocnicze ----

        private bool TakenBySingle(Hand hand) => _claims.Exists(c => c.Kind == Kind.Hand && c.Hand == hand);
        private bool Any(Kind kind) => _claims.Exists(c => c.Kind == kind);
        private void Add(Claim c) { c.Order = ++_order; _claims.Add(c); }
        private void Remove(object owner, Kind kind) => _claims.RemoveAll(c => c.Owner == owner && c.Kind == kind);
        private void RemoveHands(object owner) => _claims.RemoveAll(c => c.Owner == owner && (c.Kind == Kind.BothHands || c.Kind == Kind.Hand));
        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
