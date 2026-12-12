using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Starts a session by hand: from the details of a game, or when a launched game was not found by the tracking.
    /// </summary>
    public static class ManualSession
    {
        /// <summary>
        /// Asks about the status first, so the time of the question is not counted, then opens the session.
        /// Closing the question cancels the start; the status changes only once the session has started.
        /// Errors are reported here. Returns true if the session was started.
        /// </summary>
        public static async Task<bool> StartAsync(int gameId)
        {
            const string errorTitle = "Не вдалося розпочати сесію";

            bool? changeStatus;
            try
            {
                changeStatus = await GameStatusRules.AskPlayingAsync(gameId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync(errorTitle, ex);
                return false;
            }
            if (changeStatus == null) return false;

            try
            {
                SessionRepository.Start(gameId);
            }
            catch (DatabaseException ex)
            {
                await ShowErrorAsync(errorTitle, ex);
                return false;
            }

            if (changeStatus == true)
                await GameStatusRules.SetPlayingAsync(gameId);
            return true;
        }

        private static Task ShowErrorAsync(string title, DatabaseException ex) =>
            ex.InnerException == null
                ? Dialogs.Current.AlertAsync(title, ex.Message)
                : Dialogs.Current.ErrorAsync(title, ex.Message, ex);
    }
}
