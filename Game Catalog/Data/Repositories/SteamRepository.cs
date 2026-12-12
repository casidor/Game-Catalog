using Dapper;
using Game_Catalog.Models;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Game_Catalog.Data.Repositories
{
    /// <summary> Games linked to Steam: matching the Steam library with the catalog, linking and importing games. </summary>
    public static class SteamRepository
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        /// <summary> Returns all main games (not DLC) with their Steam and IGDB ids, if any. </summary>
        public static List<GameLinkRef> GetMainGameLinks() =>
            Db.Run("Не вдалося завантажити ігри бібліотеки", () =>
            {
                using var connection = Db.Open();
                return connection.Query<GameLinkRef>(@"
                    SELECT g.game_id, g.game_title,
                           s.external_id AS steam_app_id,
                           i.external_id AS igdb_id
                    FROM Game g
                    LEFT JOIN GameExternalId s ON s.game_id = g.game_id AND s.provider_name = 'Steam'
                    LEFT JOIN GameExternalId i ON i.game_id = g.game_id AND i.provider_name = 'IGDB'
                    WHERE g.parent_game_id IS NULL").AsList();
            });

        /// <summary> Links an existing game to its Steam app; the game itself is not changed. </summary>
        public static void LinkGame(int gameId, string appId, string pageUrl, int playtimeMinutes) =>
            Db.Run("Не вдалося прив'язати гру до Steam", () =>
            {
                using var connection = Db.Open();
                InsertLink(connection, null, gameId, "Steam", appId, pageUrl, playtimeMinutes);
            });

        /// <summary> Returns the stored achievements of the game with their icons and whether they are unlocked. </summary>
        public static List<StoredAchievementIcon> GetAchievementIcons(int gameId) =>
            Db.Run("Не вдалося завантажити досягнення гри", () =>
            {
                using var connection = Db.Open();
                return connection.Query<StoredAchievementIcon>(@"
                    SELECT steam_achievement_code AS code,
                           achievement_icon_path AS icon_path,
                           unlocked_at IS NOT NULL AS is_unlocked
                    FROM Achievement
                    WHERE game_id = @gameId", new { gameId }).AsList();
            });

        /// <summary>
        /// Writes what was taken from Steam in one transaction: the play time, the time of the sync and the achievements.
        /// Achievements are matched by their code; those Steam no longer gives are removed.
        /// </summary>
        public static void SaveSync(int gameId, int playtimeMinutes, IReadOnlyList<SyncedAchievement> achievements) =>
            Db.InTransaction("Не вдалося зберегти дані зі Steam", (connection, tx) =>
            {
                connection.Execute(@"
                    UPDATE GameExternalId
                    SET source_playtime_minutes = @playtimeMinutes, last_synced_at = @syncedAt
                    WHERE game_id = @gameId AND provider_name = 'Steam'",
                    new
                    {
                        gameId,
                        playtimeMinutes,
                        syncedAt = DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture)
                    }, tx);

                connection.Execute(@"
                    DELETE FROM Achievement
                    WHERE game_id = @gameId AND steam_achievement_code NOT IN @codes",
                    new { gameId, codes = achievements.Select(a => a.Code).ToList() }, tx);

                connection.Execute(@"
                    INSERT INTO Achievement (game_id, steam_achievement_code, achievement_name, achievement_description,
                                             unlocked_at, achievement_icon_path, global_unlock_percent)
                    VALUES (@gameId, trim(@Code), trim(@Name), NULLIF(trim(@Description), ''),
                            @UnlockedAt, @IconPath, @GlobalPercent)
                    ON CONFLICT (game_id, steam_achievement_code) DO UPDATE SET
                        achievement_name        = excluded.achievement_name,
                        achievement_description = excluded.achievement_description,
                        unlocked_at             = excluded.unlocked_at,
                        achievement_icon_path   = excluded.achievement_icon_path,
                        global_unlock_percent   = excluded.global_unlock_percent",
                    achievements.Select(a => new
                    {
                        gameId,
                        a.Code,
                        a.Name,
                        a.Description,
                        UnlockedAt = a.UnlockedAt?.ToString(DateFormat, CultureInfo.InvariantCulture),
                        a.IconPath,
                        a.GlobalPercent
                    }), tx);
            });

        /// <summary>
        /// Writes a new game with its studio, genres, tags, platforms and both links in one transaction
        /// and returns its id. Missing studio and dictionary items are created; images are written later.
        /// </summary>
        public static int ImportGame(ImportedGame game)
        {
            var gameId = 0;
            Db.InTransaction($"Не вдалося імпортувати гру «{game.Title}»", (connection, tx) =>
            {
                var studioId = EnsureStudio(connection, tx, game.Studio, game.ReleaseYear);

                gameId = connection.ExecuteScalar<int>(@"
                    INSERT INTO Game (developer_id, game_title, game_description, release_year, game_status)
                    VALUES (@studioId, trim(@Title), NULLIF(trim(@Description), ''), @ReleaseYear, @Status);
                    SELECT last_insert_rowid();",
                    new { studioId, game.Title, game.Description, game.ReleaseYear, Status = game.Status.ToString() }, tx);

                foreach (var name in game.Genres)
                    connection.Execute("INSERT OR IGNORE INTO GameGenre (game_id, genre_id) VALUES (@gameId, @itemId)",
                        new { gameId, itemId = EnsureGenre(connection, tx, name) }, tx);

                foreach (var name in game.Tags)
                    connection.Execute("INSERT OR IGNORE INTO GameTag (game_id, tag_id) VALUES (@gameId, @itemId)",
                        new { gameId, itemId = EnsureTag(connection, tx, name) }, tx);

                foreach (var name in game.Platforms)
                    connection.Execute("INSERT OR IGNORE INTO GamePlatform (game_id, platform_id) VALUES (@gameId, @itemId)",
                        new { gameId, itemId = EnsurePlatform(connection, tx, name) }, tx);

                InsertLink(connection, tx, gameId, "Steam", game.SteamAppId, game.SteamPageUrl, game.SteamPlaytimeMinutes);
                InsertLink(connection, tx, gameId, "IGDB", game.IgdbId, game.IgdbPageUrl, null);
            });
            return gameId;
        }

        /// <summary> Adds a record of the game in a source, marked as synced now. </summary>
        private static void InsertLink(SqliteConnection connection, SqliteTransaction? tx, int gameId,
            string provider, string externalId, string? pageUrl, int? playtimeMinutes) =>
            connection.Execute(@"
                INSERT INTO GameExternalId (game_id, provider_name, external_id, last_synced_at,
                                            page_url, source_playtime_minutes)
                VALUES (@gameId, @provider, trim(@externalId), @syncedAt, NULLIF(trim(@pageUrl), ''), @playtimeMinutes)",
                new
                {
                    gameId,
                    provider,
                    externalId,
                    syncedAt = DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture),
                    pageUrl,
                    playtimeMinutes
                }, tx);

        /// <summary>
        /// Returns the studio with this name, creating it when there is none.
        /// A foundation year after the release would make the database reject the game, so it is not kept then.
        /// </summary>
        private static int EnsureStudio(SqliteConnection connection, SqliteTransaction tx, ImportedStudio studio,
            int? releaseYear)
        {
            var existing = connection.ExecuteScalar<int?>(
                "SELECT studio_id FROM Studio WHERE studio_name = trim(@Name)", new { studio.Name }, tx);
            if (existing is { } id) return id;

            var foundationYear = studio.FoundationYear > releaseYear ? null : studio.FoundationYear;
            return connection.ExecuteScalar<int>(@"
                INSERT INTO Studio (studio_name, country, foundation_year, website)
                VALUES (trim(@Name), NULLIF(trim(@Country), ''), @foundationYear, NULLIF(trim(@Website), ''));
                SELECT last_insert_rowid();",
                new { studio.Name, studio.Country, foundationYear, studio.Website }, tx);
        }

        /// <summary> Returns the genre with this name (case ignored), creating it with the name only when there is none. </summary>
        private static int EnsureGenre(SqliteConnection connection, SqliteTransaction tx, string name)
        {
            connection.Execute("INSERT INTO Genre (genre_name) VALUES (trim(@name)) ON CONFLICT (genre_name) DO NOTHING",
                new { name }, tx);
            return connection.ExecuteScalar<int>("SELECT genre_id FROM Genre WHERE genre_name = trim(@name)", new { name }, tx);
        }

        /// <summary> Returns the tag with this name (case ignored), creating it without a color when there is none. </summary>
        private static int EnsureTag(SqliteConnection connection, SqliteTransaction tx, string name)
        {
            connection.Execute("INSERT INTO Tag (tag_name) VALUES (trim(@name)) ON CONFLICT (tag_name) DO NOTHING",
                new { name }, tx);
            return connection.ExecuteScalar<int>("SELECT tag_id FROM Tag WHERE tag_name = trim(@name)", new { name }, tx);
        }

        /// <summary> Returns the platform with this name (case ignored), creating it with the name only when there is none. </summary>
        private static int EnsurePlatform(SqliteConnection connection, SqliteTransaction tx, string name)
        {
            connection.Execute("INSERT INTO Platform (platform_name) VALUES (trim(@name)) ON CONFLICT (platform_name) DO NOTHING",
                new { name }, tx);
            return connection.ExecuteScalar<int>("SELECT platform_id FROM Platform WHERE platform_name = trim(@name)",
                new { name }, tx);
        }
    }
}
