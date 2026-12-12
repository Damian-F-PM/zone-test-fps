using Strefa.Debugging;
using Strefa.Inventory;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Wejście dla kul lecących w gracza (<see cref="IBulletReceiver"/>, ta sama droga co u przeciwników; na razie strzela
    /// <c>TestShooterPost</c>, później broń przeciwników): spina <see cref="PlayerHitModel"/> z ranami i założonym sprzętem
    /// (ochrona z <c>prop_ballistic</c> przez <see cref="WornArmorQuery"/>, energia z kalibru: <see cref="Ballistics"/>). Gracz nie wie, jak źle jest: zwykły interfejs mówi tylko
    /// „coś cię trafiło” (dopóki rana jest nieobejrzana), prawdę pokazują oględziny (I w kucnięciu) i nakładka F3.
    /// </summary>
    [DefaultExecutionOrder(6)]
    public sealed class PlayerHitReceiver : MonoBehaviour, IBulletReceiver
    {
        [SerializeField] private PlayerWounds wounds;
        [SerializeField] private Equipment equipment;
        [SerializeField] private WoundInspectionView inspection;
        public PlayerHitSettings Settings = new PlayerHitSettings();
        [Tooltip("Właściwość ochrony balistycznej (prop_ballistic, J) w strefach elementów zakładanych (płyta, wkład miękki, hełm).")]
        [SerializeField] private PropertyDefinition ballisticProtection;
        [Tooltip("Stały cień trafienia na dole ekranu, dopóki rana jest nieobejrzana.")]
        public string UncheckedCue = "Coś cię trafiło. Kucnij i obejrzyj się (I).";

        private PlayerHitModel _model;
        private GUIStyle _style;

        public PlayerHitModel Model => _model ??= new PlayerHitModel(Settings);

        public void Configure(PlayerWounds playerWounds, Equipment gear, WoundInspectionView view, PropertyDefinition protection)
        {
            wounds = playerWounds; equipment = gear; inspection = view; ballisticProtection = protection;
        }

        public IArmorQuery Armor => new WornArmorQuery(equipment != null ? equipment.Worn : null, ballisticProtection);

        /// <summary>Kula trafiła gracza (punkt i collider nieważne: miejsce trafienia losuje <see cref="PlayerHitModel"/>).</summary>
        public void ReceiveBullet(in BulletHit hit) => TakeBullet(hit.Direction, Ballistics.MuzzleEnergy(hit.Caliber));

        /// <summary>Kula trafiła gracza. <paramref name="direction"/>: kierunek lotu kuli, <paramref name="energy"/>: energia (J).</summary>
        public PlayerHit TakeBullet(Vector3 direction, float energy)
        {
            bool fromBehind = Ballistics.FromBehind(direction, transform.forward);
            var hit = Model.Roll(Armor, energy, fromBehind);
            var status = wounds != null ? wounds.Status : null;
            var definition = wounds != null && wounds.Catalog != null ? wounds.Catalog.Get(hit.WoundId) : null;
            if (definition == null) Debug.LogWarning($"[Strefa] Brak rany „{hit.WoundId}” w katalogu.");
            Model.Apply(status, definition, hit);
            if (wounds != null) wounds.Show("Coś cię trafiło.", hit.ShockSeconds);
            DebugOverlay.SetLine("Trafienie", $"{WoundDefinition.PartName(hit.Part)} ({hit.Zone}{(fromBehind ? ", od tyłu" : "")}), " +
                $"{(hit.Stopped ? "płyta zatrzymała" : hit.Graze ? "draśnięcie" : "przebite")}: {hit.WoundId}, ochrona {hit.Protection:0} J / {energy:0} J, wstrząs {hit.ShockSeconds:0.0} s");
            return hit;
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Trafienie");

        private void OnGUI()
        {
            var status = wounds != null ? wounds.Status : null;
            if (status == null || !status.HasUnchecked || (inspection != null && inspection.Open)) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, normal = { textColor = new Color(0.95f, 0.8f, 0.75f, 0.7f) } };
            GUI.Label(new Rect(0, Screen.height * 0.86f, Screen.width, 24), UncheckedCue, _style);
        }
    }
}
