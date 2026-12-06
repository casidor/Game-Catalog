using Game_Catalog.Converters;
using Game_Catalog.Data;
using Game_Catalog.Data.Repositories;
using Game_Catalog.Models;
using System.Globalization;
using System.Threading.Tasks;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Keeps the status of a game in step with what the player does. The status is the player's own
    /// judgement, so it never changes silently: the application only offers the change.
    /// </summary>
    public static class GameStatusRules
    {
        /// <summary>
        /// After a session of the game begins (play, timer or a session entered by hand), offers to mark
        /// the game as being played, unless it already is. The status is the player's own judgement:
        /// a completed game may be replayed, a planned one may only be tried, so nothing changes without asking.
        /// </summary>
        public static async Task OfferPlayingAsync(int gameId)
        {
            try
            {
                if (GameRepository.GetById(gameId) is not { } game || game.GameStatus == GameStatus.Playing)
                    return;

                if (await Dialogs.Current.ConfirmAsync("Статус гри",
                        $"Гра «{game.GameTitle}» має статус «{StatusText(game.GameStatus)}». Змінити на «Граю»?",
                        "Змінити", "Залишити"))
                    GameRepository.SetStatus(gameId, GameStatus.Playing);
            }
            catch (DatabaseException ex)
            {
                await Dialogs.Current.ErrorAsync("Не вдалося змінити статус гри", string.Empty, ex);
            }
        }

        /// <summary> After the game is marked as abandoned, offers to cancel its active goals, if it has any. </summary>
        public static async Task OfferCancelGoalsAsync(int gameId)
        {
            try
            {
                var goalIds = GoalRepository.GetActiveIds(gameId);
                if (goalIds.Count == 0)
                    return;

                if (!await Dialogs.Current.ConfirmAsync("Активні цілі",
                        $"Гру закинуто, але в неї {Plural.Count(goalIds.Count, "активна ціль", "активні цілі", "активних цілей")}. Скасувати їх?",
                        "Скасувати цілі", "Залишити"))
                    return;

                GoalRepository.Cancel(goalIds);
            }
            catch (DatabaseException ex)
            {
                await Dialogs.Current.ErrorAsync("Не вдалося скасувати цілі", string.Empty, ex);
            }
        }

        // The same texts as in the rest of the application
        private static string? StatusText(GameStatus status) =>
            GameStatusConverter.Instance.Convert(status, typeof(string), null, CultureInfo.CurrentCulture) as string;
    }
}
