namespace Game_Catalog.Models
{
    /// <summary>
    /// Stores user-configurable application settings persisted between sessions.
    /// </summary>
    public class AppSettings
    {
        /// <summary>The selected UI theme: "Dark" or "Light".</summary>
        public string Theme { get; set; } = "Dark";

        /// <summary>True when the navigation sidebar shows captions next to the icons.</summary>
        public bool SidebarExpanded { get; set; }

        /// <summary>Scale of the interface: 1 is 100 %.</summary>
        public double UiScale { get; set; } = 1.0;

        /// <summary>Keys for IGDB.</summary>
        public IgdbSettings Igdb { get; set; } = new();

        /// <summary>Key and profile for Steam.</summary>
        public SteamSettings Steam { get; set; } = new();
    }
}
