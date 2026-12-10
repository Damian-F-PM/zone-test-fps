using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>Wynik jednego przebiegu świata poza bańką.</summary>
    public sealed class OfflineMetrics
    {
        public int Seed;
        public float Seconds;
        public readonly List<OfflineFightResult> Fights = new List<OfflineFightResult>();
        public readonly List<TokenSummary> Squads = new List<TokenSummary>();
        /// <summary>Co minutę: czas; na oddział: aktywni / węzeł.</summary>
        public readonly List<string> Timeline = new List<string>();

        public sealed class TokenSummary
        {
            public string Name;
            public string Faction;
            public int Start, Active, Killed, Fled, Surrendered, Fights;
            public float Ammo, Morale;
            public int Node;
        }
    }

    /// <summary>
    /// Scenariusz bez gracza, tylko poza bańką: oddziały z <see cref="WastelandLayout"/> na grafie przez zadany czas gry (np. 30 min),
    /// ten sam <see cref="OfflineWorld"/> co w scenie (tick 1 s), log starć i wyników. Zapis: <c>CombatScenario.RunOffline</c>.
    /// </summary>
    public static class OfflineSimulation
    {
        public static OfflineWorld Wasteland(int seed, SquadDoctrine army = null, SquadDoctrine bandits = null, OfflineCombatSettings settings = null)
        {
            army ??= SquadDoctrineBuilder.BuildArmy();
            bandits ??= SquadDoctrineBuilder.BuildBandits();
            var world = new OfflineWorld(WastelandLayout.Graph(), settings, FactionRelationsBuilder.Build().ToTable(), seed);
            // Ziarno 0: start jak w scenie; inne: losowy punkt trasy na start (różne pierwsze spotkania).
            var random = new System.Random(seed * 31 + 7);
            foreach (var s in WastelandLayout.Squads)
                world.Add(s.Name, s.Army ? army : bandits, s.Members, s.Leader, s.Route, seed == 0 ? s.Start : s.Start + random.Next(s.Route.Length), s.Armor);
            return world;
        }

        public static OfflineMetrics Run(int seed, float seconds, float tick = 1f) => Run(Wasteland(seed), seed, seconds, tick);

        public static OfflineMetrics Run(OfflineWorld world, int seed, float seconds, float tick = 1f)
        {
            var metrics = new OfflineMetrics { Seed = seed, Seconds = seconds };
            int steps = Mathf.CeilToInt(seconds / tick);
            for (int i = 1; i <= steps; i++)
            {
                float now = i * tick;
                world.Tick(now, tick);
                if (i % Mathf.Max(1, Mathf.RoundToInt(60f / tick)) == 0)
                {
                    var sb = new StringBuilder();
                    sb.Append(now.ToString("0", CultureInfo.InvariantCulture));
                    foreach (var t in world.Tokens) sb.Append(';').Append(t.ActiveCount).Append('/').Append(t.Node(world.Graph));
                    metrics.Timeline.Add(sb.ToString());
                }
            }
            metrics.Fights.AddRange(world.Fights);
            foreach (var t in world.Tokens)
            {
                var s = new OfflineMetrics.TokenSummary
                {
                    Name = t.Name, Faction = Factions.DisplayName(t.Faction), Start = t.Members.Count, Active = t.ActiveCount,
                    Fights = t.Fights, Node = t.Node(world.Graph),
                };
                int n = 0;
                foreach (var m in t.Members)
                {
                    if (m.Status == TokenMemberStatus.Dead) s.Killed++;
                    else if (m.Gone == GoneReason.Fled) s.Fled++;
                    else if (m.Gone == GoneReason.Surrendered) s.Surrendered++;
                    if (m.Active) { s.Ammo += m.Ammo; s.Morale += m.Morale; n++; }
                }
                if (n > 0) { s.Ammo /= n; s.Morale /= n; }
                metrics.Squads.Add(s);
            }
            return metrics;
        }

        public const string FightsHeader = "ziarno;czas;wezel;strona_a;strona_b;rundy;zwyciezca;a_zabici;a_ranni;a_uciekli;a_poddani;a_amunicja;a_morale_przed;a_morale_po;a_odwrot;b_zabici;b_ranni;b_uciekli;b_poddani;b_amunicja;b_morale_przed;b_morale_po;b_odwrot";

        public static IEnumerable<string> FightLines(OfflineMetrics m)
        {
            foreach (var f in m.Fights)
            {
                var sb = new StringBuilder();
                sb.Append(m.Seed).Append(';').Append(F(f.Time)).Append(';').Append(f.Node).Append(';').Append(f.Names[0]).Append(';').Append(f.Names[1])
                    .Append(';').Append(f.Rounds).Append(';').Append(f.WinnerName);
                for (int s = 0; s < 2; s++)
                    sb.Append(';').Append(f.Killed[s]).Append(';').Append(f.Wounded[s]).Append(';').Append(f.Fled[s]).Append(';').Append(f.Surrendered[s])
                        .Append(';').Append(F(f.AmmoUsed[s])).Append(';').Append(F(f.MoraleBefore[s])).Append(';').Append(F(f.MoraleAfter[s]))
                        .Append(';').Append(f.Retreated[s] ? 1 : 0);
                yield return sb.ToString();
            }
        }

        public static string ToJson(List<OfflineMetrics> runs)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"przebiegi\": [\n");
            for (int r = 0; r < runs.Count; r++)
            {
                var m = runs[r];
                sb.Append("    {\"ziarno\": ").Append(m.Seed).Append(", \"czas\": ").Append(F(m.Seconds)).Append(", \"starcia\": ").Append(m.Fights.Count)
                    .Append(", \"oddzialy\": [");
                for (int i = 0; i < m.Squads.Count; i++)
                {
                    var s = m.Squads[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append("{\"nazwa\": \"").Append(s.Name).Append("\", \"frakcja\": \"").Append(s.Faction).Append("\", \"start\": ").Append(s.Start)
                        .Append(", \"aktywni\": ").Append(s.Active).Append(", \"zabici\": ").Append(s.Killed).Append(", \"uciekli\": ").Append(s.Fled)
                        .Append(", \"poddani\": ").Append(s.Surrendered).Append(", \"starcia\": ").Append(s.Fights)
                        .Append(", \"amunicja\": ").Append(F(s.Ammo)).Append(", \"morale\": ").Append(F(s.Morale)).Append(", \"wezel\": ").Append(s.Node).Append('}');
                }
                sb.Append("], \"wyniki\": [");
                for (int i = 0; i < m.Fights.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append('"').Append(m.Fights[i].Describe().Replace("\"", "'")).Append('"');
                }
                sb.Append("]}").Append(r < runs.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
