using System;

namespace Game_Catalog.Models
{
    /// <summary>
    /// Row of the "Activity for a period" report: a finished session of a game that is not archived, or the part of it
    /// that falls on one day when the session goes past midnight.
    /// Every row also carries the totals of its day and of the whole period, counted by the database.
    /// </summary>
    public class ActivityReportRow
    {
        /// <summary> Title of the game. </summary>
        public string GameTitle { get; set; } = string.Empty;

        /// <summary> When the session started, or midnight for the part of a session that continues from the previous day. </summary>
        public DateTime StartTime { get; set; }

        /// <summary> Length of the session, or of its part on this day, in seconds. </summary>
        public int DurationSeconds { get; set; }

        /// <summary> How the session was added. </summary>
        public EntryMethod EntryMethod { get; set; }

        /// <summary> Number of sessions played on the day of this row, whole or in part. </summary>
        public int DaySessionCount { get; set; }

        /// <summary> Time played on the day of this row, in seconds. </summary>
        public int DayTotalSeconds { get; set; }

        /// <summary> Number of sessions in the whole period, each counted once even if it covers several days. </summary>
        public int PeriodSessionCount { get; set; }

        /// <summary> Total length of the sessions in the whole period, in seconds. </summary>
        public int PeriodTotalSeconds { get; set; }
    }
}
