using System;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Ukrainian names for the fixed lists of IGDB, keyed by IGDB id (ids do not change when IGDB renames an entry).
    /// Genres match the initial genres of the database; themes and game modes become tags.
    /// </summary>
    public static class IgdbTaxonomy
    {
        private static readonly Dictionary<long, string> Genres = new()
        {
            [31] = "Пригоди",                           // Adventure
            [33] = "Аркада",                            // Arcade
            [35] = "Карткова й настільна гра",          // Card & Board Game
            [4] = "Файтинг",                            // Fighting
            [25] = "Слешер",                            // Hack and slash/Beat 'em up
            [32] = "Інді",                              // Indie
            [36] = "MOBA",                              // MOBA
            [7] = "Музична гра",                        // Music
            [30] = "Пінбол",                            // Pinball
            [8] = "Платформер",                         // Platform
            [2] = "Квест (point-and-click)",            // Point-and-click
            [9] = "Головоломка",                        // Puzzle
            [26] = "Вікторина",                         // Quiz/Trivia
            [10] = "Перегони",                          // Racing
            [11] = "Стратегія в реальному часі (RTS)",  // Real Time Strategy (RTS)
            [12] = "Рольова гра (RPG)",                 // Role-playing (RPG)
            [5] = "Шутер",                              // Shooter
            [13] = "Симулятор",                         // Simulator
            [14] = "Спортивна гра",                     // Sport
            [15] = "Стратегія",                         // Strategy
            [24] = "Тактика",                           // Tactical
            [16] = "Покрокова стратегія (TBS)",         // Turn-based strategy (TBS)
            [34] = "Візуальна новела"                   // Visual Novel
        };

        private static readonly Dictionary<long, string> Themes = new()
        {
            [1] = "Екшн",                               // Action
            [17] = "Фентезі",                           // Fantasy
            [18] = "Наукова фантастика",                // Science fiction
            [19] = "Хорор",                             // Horror
            [20] = "Трилер",                            // Thriller
            [21] = "Виживання",                         // Survival
            [22] = "Історична",                         // Historical
            [23] = "Стелс",                             // Stealth
            [27] = "Комедія",                           // Comedy
            [28] = "Бізнес",                            // Business
            [31] = "Драма",                             // Drama
            [32] = "Документальна",                     // Non-fiction
            [33] = "Пісочниця",                         // Sandbox
            [34] = "Освітня",                           // Educational
            [35] = "Дитяча",                            // Kids
            [38] = "Відкритий світ",                    // Open world
            [39] = "Війна",                             // Warfare
            [40] = "Для компанії",                      // Party
            [41] = "4X",                                // 4X
            [42] = "Для дорослих",                      // Erotic
            [43] = "Детектив",                          // Mystery
            [44] = "Романтика"                          // Romance
        };

        private static readonly Dictionary<long, string> GameModes = new()
        {
            [1] = "Одиночна гра",                       // Single player
            [2] = "Мультиплеєр",                        // Multiplayer
            [3] = "Кооператив",                         // Co-operative
            [4] = "Розділений екран",                   // Split screen
            [5] = "MMO",                                // Massively Multiplayer Online (MMO)
            [6] = "Королівська битва"                   // Battle Royale
        };

        /// <summary> Kinds of IGDB entries, keyed by the type name with spaces and underscores removed. </summary>
        private static readonly Dictionary<string, string> GameTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["dlc"] = "DLC",                            // DLC
            ["dlcaddon"] = "DLC",                       // DLC / Add-on
            ["expansion"] = "Доповнення",               // Expansion
            ["bundle"] = "Набір",                       // Bundle
            ["standaloneexpansion"] = "Самостійне доповнення", // Standalone Expansion
            ["mod"] = "Мод",                            // Mod
            ["episode"] = "Епізод",                     // Episode
            ["season"] = "Сезон",                       // Season
            ["remake"] = "Ремейк",                      // Remake
            ["remaster"] = "Ремастер",                  // Remaster
            ["expandedgame"] = "Розширене видання",     // Expanded Game
            ["port"] = "Порт",                          // Port
            ["fork"] = "Відгалуження",                  // Fork
            ["pack"] = "Пак",                           // Pack
            ["packaddon"] = "Пак",                      // Pack / Addon
            ["update"] = "Оновлення"                    // Update
        };

        /// <summary>
        /// Ukrainian label for the kind of an IGDB entry; null for a main game.
        /// The type is matched by name, not by id; an unknown type is shown as IGDB names it.
        /// </summary>
        public static string? GameTypeLabel(string? type)
        {
            if (string.IsNullOrWhiteSpace(type)) return null;

            var key = type.Replace(" ", "").Replace("_", "").Replace("/", "").Replace("-", "");
            if (key.Equals("maingame", StringComparison.OrdinalIgnoreCase)) return null;
            return GameTypes.TryGetValue(key, out var label) ? label : type.Trim();
        }

        /// <summary> Our genre names for the IGDB genre ids; unknown ids are skipped. </summary>
        public static List<string> GenreNames(IEnumerable<long>? ids) => Translate(Genres, ids);

        /// <summary> Tag names for the IGDB themes and game modes; unknown ids are skipped. </summary>
        public static List<string> TagNames(IEnumerable<long>? themeIds, IEnumerable<long>? gameModeIds) =>
            Translate(Themes, themeIds).Concat(Translate(GameModes, gameModeIds)).ToList();

        private static List<string> Translate(Dictionary<long, string> names, IEnumerable<long>? ids) =>
            ids == null
                ? new List<string>()
                : ids.Where(names.ContainsKey).Select(id => names[id]).Distinct().ToList();
    }
}
