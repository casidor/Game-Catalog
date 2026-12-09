using System;

namespace Game_Catalog.Services
{
    /// <summary> Failed request to IGDB, with a message that can be shown to the user. </summary>
    public class IgdbException : Exception
    {
        public IgdbException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
