using System;

namespace TextDates
{
    /// <summary>One date, time or date range found in a piece of text.</summary>
    public sealed class DateMatch : IEquatable<DateMatch>
    {
        internal DateMatch(string text, int index, DateTime start, DateTime? end, bool hasTime, TimeSpan? offset)
        {
            Text = text;
            Index = index;
            Start = start;
            End = end;
            HasTime = hasTime;
            Offset = offset;
        }

        /// <summary>The exact part of the input that was matched.</summary>
        public string Text { get; }

        /// <summary>Position of the first character of <see cref="Text"/> in the input.</summary>
        public int Index { get; }

        /// <summary>Number of characters matched. <c>input.Substring(Index, Length) == Text</c>.</summary>
        public int Length => Text.Length;

        /// <summary>The date and time the text refers to.</summary>
        public DateTime Start { get; }

        /// <summary>The end of a range ("March 5 to March 7", "3-5pm"), otherwise <c>null</c>.</summary>
        public DateTime? End { get; }

        /// <summary>
        /// <c>true</c> when the text gave a time of day ("5pm", "noon", "in 2 hours").
        /// When <c>false</c>, <see cref="Start"/> is at midnight and only its date matters.
        /// </summary>
        public bool HasTime { get; }

        /// <summary>
        /// The UTC offset written in the text ("2027-04-01T09:00Z", "+05:00"), otherwise <c>null</c>.
        /// When set, <see cref="Start"/> is the clock time in that offset.
        /// </summary>
        public TimeSpan? Offset { get; }

        /// <summary><see cref="Start"/> with its <see cref="Offset"/>, or <c>null</c> when the text gave none.</summary>
        public DateTimeOffset? StartOffset => Offset.HasValue ? new DateTimeOffset(DateTime.SpecifyKind(Start, DateTimeKind.Unspecified), Offset.Value) : (DateTimeOffset?)null;

        /// <inheritdoc />
        public bool Equals(DateMatch? other) =>
            other is not null && Text == other.Text && Index == other.Index && Start == other.Start &&
            End == other.End && HasTime == other.HasTime && Offset == other.Offset;

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as DateMatch);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int h = Text.GetHashCode();
                h = h * 31 + Index;
                h = h * 31 + Start.GetHashCode();
                h = h * 31 + End.GetHashCode();
                return h;
            }
        }

        /// <inheritdoc />
        public override string ToString() =>
            End.HasValue ? $"\"{Text}\" @{Index}: {Start:s} .. {End:s}" : $"\"{Text}\" @{Index}: {Start:s}";
    }
}
