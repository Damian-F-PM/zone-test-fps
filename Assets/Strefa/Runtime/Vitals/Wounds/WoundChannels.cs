namespace Strefa.Vitals
{
    /// <summary>Kanały, które czytają systemy zależne od ran (ruch, kroki, kopniak, lina, później shader).</summary>
    public static class WoundChannels
    {
        public static readonly StatChannel MoveSpeedScale = new StatChannel("move_speed", "Mnożnik prędkości ruchu", ChannelAggregation.Product);
        public static readonly StatChannel FootstepNoiseScale = new StatChannel("footstep_noise", "Mnożnik hałasu kroków", ChannelAggregation.Product);
        public static readonly StatChannel KickPowerScale = new StatChannel("kick_power", "Mnożnik siły kopniaka", ChannelAggregation.Product);
        public static readonly StatChannel RopeGripDrainScale = new StatChannel("rope_grip_drain", "Mnożnik utraty sił rąk na linie", ChannelAggregation.Product);
        /// <summary>Ból 0..1 (dla efektów obrazu).</summary>
        public static readonly StatChannel Pain = new StatChannel("pain", "Ból (0..1)", ChannelAggregation.Max);
        /// <summary>Utrata krwi 0..1 (0 = pełna krew; dla efektów obrazu).</summary>
        public static readonly StatChannel BloodLoss = new StatChannel("blood_loss", "Utrata krwi (0..1)", ChannelAggregation.Max);

        public static StatChannel For(WoundEffectKind kind) => kind switch
        {
            WoundEffectKind.Tremor => VitalChannels.Tremor,
            WoundEffectKind.MoveSpeedScale => MoveSpeedScale,
            WoundEffectKind.FootstepNoiseScale => FootstepNoiseScale,
            WoundEffectKind.KickPowerScale => KickPowerScale,
            WoundEffectKind.RopeGripDrainScale => RopeGripDrainScale,
            WoundEffectKind.AdsSpeedScale => VitalChannels.AdsSpeedScale,
            _ => VitalChannels.HeartRateOffset,
        };
    }
}
