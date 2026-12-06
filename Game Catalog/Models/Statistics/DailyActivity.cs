using System;

namespace Game_Catalog.Models
{
    /// <summary> Row of the "activity for a period" statistic: play activity of one day. </summary>
    public class DailyActivity
    {
        /// <summary> The day. A session that goes past midnight counts in every day it covers. </summary>
        public DateTime ActivityDate { get; set; }

        /// <summary> Number of finished sessions played on that day, whole or in part. </summary>
        public int SessionCount { get; set; }

        /// <summary> Time played on that day in seconds: only the part of each session that falls on that day. </summary>
        public int TotalSeconds { get; set; }
    }
}
