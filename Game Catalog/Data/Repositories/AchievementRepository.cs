using Dapper;
using Game_Catalog.Models;
using System.Collections.Generic;

namespace Game_Catalog.Data.Repositories
{
    /// <summary> Achievements of games, as written by the Steam sync. They are only read here. </summary>
    public static class AchievementRepository
    {
        /// <summary>
        /// Returns the achievements of the game in the order of Steam: unlocked ones first, the latest on top,
        /// then locked ones from the most to the least common.
        /// </summary>
        public static List<Achievement> GetAchievements(int gameId) =>
            Db.Run("Не вдалося завантажити досягнення гри", () =>
            {
                using var connection = Db.Open();
                return connection.Query<Achievement>(@"
                    SELECT steam_achievement_code AS code,
                           achievement_name AS name,
                           achievement_description AS description,
                           unlocked_at,
                           achievement_icon_path AS icon_path,
                           global_unlock_percent AS global_percent
                    FROM Achievement
                    WHERE game_id = @gameId
                    ORDER BY unlocked_at IS NULL,
                             unlocked_at DESC,
                             global_unlock_percent DESC NULLS LAST,
                             achievement_name", new { gameId }).AsList();
            });

        /// <summary> Returns how many achievements the game has and how many of them are unlocked. </summary>
        public static AchievementProgress GetProgress(int gameId) =>
            Db.Run("Не вдалося підрахувати досягнення гри", () =>
            {
                using var connection = Db.Open();
                return connection.QuerySingle<AchievementProgress>(@"
                    SELECT count(*) AS total,
                           count(unlocked_at) AS unlocked
                    FROM Achievement
                    WHERE game_id = @gameId", new { gameId });
            });
    }
}
