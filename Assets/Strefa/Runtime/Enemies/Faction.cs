namespace Strefa.Enemies
{
    /// <summary>Frakcja aktora walki. Gracz jest wrogiem wszystkich; frakcje przeciwników walczą też między sobą.</summary>
    public enum FactionId
    {
        Player = 0,
        Bandits = 1,
        Army = 2,
    }

    public static class Factions
    {
        /// <summary>Czy <paramref name="a"/> i <paramref name="b"/> do siebie strzelają (na razie: każda inna frakcja jest wroga).</summary>
        public static bool Hostile(FactionId a, FactionId b) => a != b;

        public static string DisplayName(FactionId faction) => faction switch
        {
            FactionId.Player => "gracz",
            FactionId.Bandits => "bandyci",
            _ => "wojsko",
        };
    }
}
