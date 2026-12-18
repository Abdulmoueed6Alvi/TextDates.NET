using System;

namespace TextDates
{
    /// <summary>Options for <see cref="DateParser"/>.</summary>
    public sealed class DateParserOptions
    {
        /// <summary>
        /// The moment that "today", "tomorrow" and "in 2 hours" are counted from.
        /// Defaults to <see cref="DateTime.Now"/> at the time of the call.
        /// </summary>
        public DateTime? Reference { get; set; }

        /// <summary>Read <c>05/03/2027</c> as 5 March instead of May 3.</summary>
        public bool DayFirst { get; set; }

        /// <summary>
        /// For a date written without a year, or a time without a date,
        /// choose the next one instead of the nearest one.
        /// </summary>
        public bool PreferFuture { get; set; }
    }
}
