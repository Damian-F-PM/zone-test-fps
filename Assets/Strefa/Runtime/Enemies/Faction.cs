using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Frakcja aktora walki. Relacje między frakcjami: <see cref="FactionRelations"/> (asset), domyślnie każda inna wroga.</summary>
    public enum FactionId
    {
        Player = 0,
        Bandits = 1,
        Army = 2,
    }

    public static class Factions
    {
        /// <summary>Bieżąca macierz relacji (ustawia ją <see cref="SquadDirector"/> z assetu; bez niego każda inna frakcja jest wroga).</summary>
        public static FactionRelationTable Relations { get; private set; } = FactionRelationTable.AllHostile();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRelations() => Relations = FactionRelationTable.AllHostile();

        /// <summary>Ustawia macierz relacji (null: każda inna frakcja wroga).</summary>
        public static void Use(FactionRelationTable table) => Relations = table ?? FactionRelationTable.AllHostile();

        /// <summary>Czy <paramref name="a"/> i <paramref name="b"/> do siebie strzelają (macierz <see cref="Relations"/>).</summary>
        public static bool Hostile(FactionId a, FactionId b) => Relations.Hostile(a, b);

        public static string DisplayName(FactionId faction) => faction switch
        {
            FactionId.Player => "gracz",
            FactionId.Bandits => "bandyci",
            _ => "wojsko",
        };
    }
}
