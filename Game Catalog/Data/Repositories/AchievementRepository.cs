using Dapper;
using Game_Catalog.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.Data.Repositories
{
    /// <summary> Achievements of games, as written by the Steam sync. They are only read here. </summary>
    public static class AchievementRepository
    {
        /// <summary>
        /// Returns the achievements of the game the filter shows, in the order of Steam: unlocked ones first,
        /// the latest on top, then locked ones from the most to the least common.
        /// </summary>
        public static List<Achievement> GetAchievements(int gameId, AchievementFilter filter) =>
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
                      AND (@filter = 0
                           OR (@filter = 1 AND unlocked_at IS NOT NULL)
                           OR (@filter = 2 AND unlocked_at IS NULL))
                    ORDER BY unlocked_at IS NULL,
                             unlocked_at DESC,
                             global_unlock_percent DESC NULLS LAST,
                             achievement_name",
                    new { gameId, filter = (int)filter }).AsList();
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

        /// <summary>
        /// Returns codes of the achievements of the game whose name or description contains the search text,
        /// ignoring case. The match is decided by the database; an empty text matches nothing.
        /// </summary>
        public static HashSet<string> GetMatchCodes(int gameId, string? search)
        {
            var text = search?.Trim() ?? string.Empty;
            if (text.Length == 0) return new HashSet<string>(StringComparer.Ordinal);

            return Db.Run("Не вдалося виконати пошук досягнень", () =>
            {
                using var connection = Db.Open();
                return connection.Query<string>(@"
                    SELECT steam_achievement_code
                    FROM Achievement
                    WHERE game_id = @gameId
                      AND (instr(lower_ua(achievement_name), lower_ua(@Search)) > 0
                           OR instr(lower_ua(achievement_description), lower_ua(@Search)) > 0)",
                    new { gameId, Search = text }).ToHashSet(StringComparer.Ordinal);
            });
        }
    }
}
