using System;

namespace Cricket.Core
{
    [Serializable]
    public class Career
    {
        public static readonly string[] Tiers = { "Club", "County", "First class", "International" };
        public static readonly Format[] TierFormats = { Format.Quick, Format.T20, Format.ODI, Format.Test };
        public const int SeasonLength = 5, WinsToPromote = 3;

        public int Tier, Played, Won, Season = 1, Titles;

        public Format NextFormat => TierFormats[Tier];

        /// Records a finished match and returns a message for the player.
        public string Record(bool won)
        {
            Played++;
            if (won) Won++;
            if (Won >= WinsToPromote)
            {
                Played = Won = 0; Season++;
                if (Tier == Tiers.Length - 1) { Titles++; return "World champions! Title won."; }
                Tier++;
                return "Promoted to " + Tiers[Tier] + " cricket!";
            }
            // End the season as soon as promotion is out of reach.
            if (SeasonLength - Played < WinsToPromote - Won)
            {
                Played = Won = 0; Season++;
                return "Season over. Have another go at " + Tiers[Tier] + " level.";
            }
            return $"{Won}/{WinsToPromote} wins towards promotion";
        }
    }
}
