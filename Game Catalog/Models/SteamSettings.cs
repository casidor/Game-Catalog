namespace Game_Catalog.Models
{
    /// <summary> Web API key and the profile whose games and achievements are read from Steam. </summary>
    public class SteamSettings
    {
        /// <summary> Steam Web API key, or null when not set. </summary>
        public string? ApiKey { get; set; }

        /// <summary> The profile as the user typed it: a link, a custom name or a SteamID64; null when not set. </summary>
        public string? Profile { get; set; }

        /// <summary> SteamID64 found for the profile by the last successful check; null until then. </summary>
        public ulong? SteamId { get; set; }
    }
}
