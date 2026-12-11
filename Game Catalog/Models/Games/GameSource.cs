namespace Game_Catalog.Models
{
    /// <summary>
    /// Where the data of a game comes from, for the library filter: the Steam library, IGDB metadata,
    /// or neither (filled in by hand). A game may come from both Steam and IGDB.
    /// </summary>
    public enum GameSource { Steam, Igdb, Manual }
}