using System;

namespace Game_Catalog.Services
{
    /// <summary> Failed request to Steam, with a message that can be shown to the user. </summary>
    public class SteamException : Exception
    {
        public SteamException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
