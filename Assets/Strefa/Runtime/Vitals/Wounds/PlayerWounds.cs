using Strefa.Debugging;
using UnityEngine;

namespace Strefa.Vitals
{
    /// <summary>
    /// Rany na postaci: wejście dla świata (szkło, upadki, lina, pola testowe) do <see cref="WoundsStatus"/> w <see cref="PlayerVitals"/>.
    /// Nie ma paska życia: nowa rana daje krótki komunikat, stan widać w nakładce F3 (później: oględziny i efekty obrazu).
    /// Śmierć z utraty krwi na razie tylko leczy wszystko z komunikatem (później: powrót do stanu sprzed rajdu).
    /// </summary>
    [DefaultExecutionOrder(6)]
    public sealed class PlayerWounds : MonoBehaviour
    {
        [SerializeField] private PlayerVitals vitals;
        public WoundCatalog Catalog;
        /// <summary>Obsługa śmierci (np. powrót do ostatniego noclegu); true = obsłużona. Bez niej: wszystko się leczy.</summary>
        public System.Func<bool> DeathHandler;

        private float _messageTimer;
        private string _message;
        private bool _wasBleeding;
        private GUIStyle _style;

        public WoundsStatus Status => vitals != null ? vitals.Get<WoundsStatus>() : null;

        public void Configure(PlayerVitals playerVitals) => vitals = playerVitals;

        /// <summary>Zadaje ranę o danym identyfikatorze z katalogu. Null, gdy nie ma rodzaju albo nie trafia w tę część ciała.</summary>
        public Wound Inflict(string id, BodyPart part)
        {
            var definition = Catalog != null ? Catalog.Get(id) : null;
            if (definition == null) { Debug.LogWarning($"[Strefa] Brak rany „{id}” w katalogu."); return null; }
            return Inflict(definition, part);
        }

        public Wound Inflict(WoundDefinition definition, BodyPart part)
        {
            var status = Status;
            if (status == null) return null;
            var wound = status.Inflict(definition, part);
            if (wound != null) Show($"{definition.DisplayName}: {WoundDefinition.PartName(part)}{(wound.Bleed > 0f ? ". Krwawisz." : "")}");
            return wound;
        }

        /// <summary>Losowa noga (upadki, szkło).</summary>
        public static BodyPart RandomLeg() => Random.value < 0.5f ? BodyPart.LeftLeg : BodyPart.RightLeg;

        public void HealAll()
        {
            Status?.Clear();
            Show("Wszystkie rany wyleczone (test).");
        }

        private void Update()
        {
            _messageTimer -= Time.deltaTime;
            var status = Status;
            if (status == null) return;
            status.Heal(Time.deltaTime * Strefa.World.GameClock.Current.Scale / 3600f); // gojenie idzie czasem gry
            bool bleeding = status.TotalBleed > 0f;
            if (_wasBleeding && !bleeding) Show("Krwawienie ustało.");
            _wasBleeding = bleeding;
            if (status.Dead && (DeathHandler == null || !DeathHandler()))
            {
                status.Clear();
                Show("Wykrwawiłeś się. Brak noclegu do powrotu: wszystko wyleczone (test).", 6f);
            }
            DebugOverlay.SetLine("Rany", status.Describe());
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Rany");

        public void Show(string text, float seconds = 3f) { _message = text; _messageTimer = seconds; }

        private void OnGUI()
        {
            if (_messageTimer <= 0f || _message == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, normal = { textColor = new Color(1f, 0.75f, 0.7f) } };
            GUI.Label(new Rect(0, Screen.height * 0.30f, Screen.width, 28), _message, _style);
        }
    }
}
