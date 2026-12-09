namespace Game_Catalog.Models
{
    /// <summary> Keys of the Twitch application used to access IGDB. </summary>
    public class IgdbSettings
    {
        /// <summary> Client ID of the Twitch application, or null when not set. </summary>
        public string? ClientId { get; set; }

        /// <summary> Client secret of the Twitch application, or null when not set. </summary>
        public string? ClientSecret { get; set; }
    }
}
