namespace Game_Catalog.Models
{
    /// <summary>
    /// Represents the current playing status of a game in the catalog.
    /// </summary>
    public enum GameStatus
    {
        /// <summary>Game is planned but not yet started.</summary>
        Planned,

        /// <summary>Game is currently being played.</summary>
        Playing,

        /// <summary>Game is put aside for a while; the player means to come back to it.</summary>
        OnHold,

        /// <summary>Main goal or story is done; for a game without an ending, the player has had enough of it.</summary>
        Completed,

        /// <summary>Game was started but abandoned.</summary>
        Abandoned
    }
}