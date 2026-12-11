using System;

namespace Game_Catalog.Models
{
    /// <summary> The game in an external metadata source: one row of GameExternalId. </summary>
    public class ExternalLink
    {
        /// <summary> Identifier of the game in the source. </summary>
        public string ExternalId { get; set; } = string.Empty;

        /// <summary> Page of the game in the source. Null if unknown. </summary>
        public string? PageUrl { get; set; }

        /// <summary> When the metadata was last taken from the source. Null if unknown. </summary>
        public DateTime? LastSyncedAt { get; set; }

        /// <summary> Play time in the source, in minutes, as of the last sync. Null if the source gives none. </summary>
        public int? SourcePlaytimeMinutes { get; set; }
    }
}
