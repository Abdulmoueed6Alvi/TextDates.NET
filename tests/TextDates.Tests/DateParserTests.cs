using TextDates;

namespace TextDates.Tests;

public class DateParserTests
{
    // Wednesday, 3 March 2027, 10:00
    private static readonly DateTime Ref = new(2027, 3, 3, 10, 0, 0);

    private static DateMatch One(string text, DateParserOptions? options = null)
    {
        options ??= new DateParserOptions();
        options.Reference ??= Ref;
        var found = DateParser.Parse(text, options);
        Assert.True(found.Count == 1, $"expected one match in \"{text}\", got: {string.Join(" | ", found)}");
        return found[0];
    }

    private static DateTime D(int y, int mo, int d, int h = 0, int mi = 0) => new(y, mo, d, h, mi, 0);

    public static TheoryData<string, DateTime> Dates => new()
    {
        { "today", D(2027, 3, 3) },
        { "tomorrow", D(2027, 3, 4) },
        { "tmrw", D(2027, 3, 4) },
        { "yesterday", D(2027, 3, 2) },
        { "the day after tomorrow", D(2027, 3, 5) },
        { "day before yesterday", D(2027, 3, 1) },
        { "Friday", D(2027, 3, 5) },
        { "on Wed", D(2027, 3, 3) },
        { "this Monday", D(2027, 3, 8) },
        { "next Monday", D(2027, 3, 8) },
        { "next Friday", D(2027, 3, 12) },
        { "last Monday", D(2027, 3, 1) },
        { "last Wednesday", D(2027, 2, 24) },
        { "coming Wednesday", D(2027, 3, 10) },
        { "next week", D(2027, 3, 10) },
        { "last month", D(2027, 2, 3) },
        { "next year", D(2028, 3, 3) },
        { "March 5", D(2027, 3, 5) },
        { "Mar. 5th, 2029", D(2029, 3, 5) },
        { "5 March", D(2027, 3, 5) },
        { "the 21st of June 2026", D(2026, 6, 21) },
        { "Mon, Jan 4 2027", D(2027, 1, 4) },
        { "December 2027", D(2027, 12, 1) },
        { "2027-04-01", D(2027, 4, 1) },
        { "04/05/2027", D(2027, 4, 5) },
        { "4.5.2027", D(2027, 4, 5) },
        { "4/5/27", D(2027, 4, 5) },
        { "3 days ago", D(2027, 2, 28) },
        { "in two weeks", D(2027, 3, 17) },
        { "a month from now", D(2027, 4, 3) },
        { "in 1 year", D(2028, 3, 3) },
    };

    [Theory]
    [MemberData(nameof(Dates))]
    public void FindsDates(string text, DateTime expected)
    {
        var m = One(text);
        Assert.Equal(expected, m.Start);
        Assert.False(m.HasTime);
        Assert.Null(m.End);
    }

    public static TheoryData<string, DateTime> Times => new()
    {
        { "now", Ref },
        { "5pm", D(2027, 3, 3, 17) },
        { "at 5:30 a.m.", D(2027, 3, 3, 5, 30) },
        { "12am", D(2027, 3, 3, 0) },
        { "12pm", D(2027, 3, 3, 12) },
        { "17:45", D(2027, 3, 3, 17, 45) },
        { "noon", D(2027, 3, 3, 12) },
        { "midnight", D(2027, 3, 3, 0) },
        { "7 o'clock", D(2027, 3, 3, 7) },
        { "tomorrow at 1pm", D(2027, 3, 4, 13) },
        { "1pm tomorrow", D(2027, 3, 4, 13) },
        { "noon tomorrow", D(2027, 3, 4, 12) },
        { "Friday at 3:30pm", D(2027, 3, 5, 15, 30) },
        { "3pm on Friday", D(2027, 3, 5, 15) },
        { "March 5 at 9:15", D(2027, 3, 5, 9, 15) },
        { "tomorrow morning", D(2027, 3, 4, 9) },
        { "friday evening", D(2027, 3, 5, 18) },
        { "tomorrow in the afternoon", D(2027, 3, 4, 15) },
        { "tonight", D(2027, 3, 3, 20) },
        { "tonight at 9pm", D(2027, 3, 3, 21) },
        { "last night", D(2027, 3, 2, 20) },
        { "this morning", D(2027, 3, 3, 9) },
        { "in 2 hours", D(2027, 3, 3, 12) },
        { "in 1.5 hours", D(2027, 3, 3, 11, 30) },
        { "in half an hour", D(2027, 3, 3, 10, 30) },
        { "in 2 hours and 15 minutes", D(2027, 3, 3, 12, 15) },
        { "in 1 day, 2 hours", D(2027, 3, 4, 12) },
        { "45 mins ago", D(2027, 3, 3, 9, 15) },
        { "a couple of hours later", D(2027, 3, 3, 12) },
        { "in 3 days at 5pm", D(2027, 3, 6, 17) },
        { "2027-04-01 09:30", D(2027, 4, 1, 9, 30) },
    };

    [Theory]
    [MemberData(nameof(Times))]
    public void FindsTimes(string text, DateTime expected)
    {
        var m = One(text);
        Assert.Equal(expected, m.Start);
        Assert.True(m.HasTime);
    }

    [Fact]
    public void IsoWithOffset()
    {
        var m = One("due 2027-04-01T09:00:00Z");
        Assert.Equal(D(2027, 4, 1, 9), m.Start);
        Assert.Equal(TimeSpan.Zero, m.Offset);
        Assert.Equal(new DateTimeOffset(2027, 4, 1, 9, 0, 0, TimeSpan.Zero), m.StartOffset);

        m = One("2027-04-01T09:00+05:00");
        Assert.Equal(TimeSpan.FromHours(5), m.Offset);
        m = One("2027-04-01T09:00-0330");
        Assert.Equal(-new TimeSpan(3, 30, 0), m.Offset);
        Assert.Null(One("tomorrow").Offset);
    }

    [Fact]
    public void PositionsPointBackIntoText()
    {
        const string text = "Ping me tomorrow at 5pm, or else March 9th works.";
        var found = DateParser.Parse(text, Ref);
        Assert.Equal(new[] { "tomorrow at 5pm", "March 9th" }, found.Select(m => m.Text));
        foreach (var m in found) Assert.Equal(m.Text, text.Substring(m.Index, m.Length));
    }

    public static TheoryData<string, DateTime, DateTime> Ranges => new()
    {
        { "March 5-7", D(2027, 3, 5), D(2027, 3, 7) },
        { "5 to 8 April", D(2027, 4, 5), D(2027, 4, 8) },
        { "from March 5 to March 8, 2027", D(2027, 3, 5), D(2027, 3, 8) },
        { "Monday - Friday", D(2027, 3, 8), D(2027, 3, 12) },
        { "Friday 3-5pm", D(2027, 3, 5, 15), D(2027, 3, 5, 17) },
        { "11-1pm", D(2027, 3, 3, 11), D(2027, 3, 3, 13) },
        { "tomorrow from 9am to 11:30am", D(2027, 3, 4, 9), D(2027, 3, 4, 11, 30) },
        { "between 3pm and 5pm on Friday", D(2027, 3, 5, 15), D(2027, 3, 5, 17) },
        { "10pm to 2am", D(2027, 3, 3, 22), D(2027, 3, 4, 2) },
        { "Dec 30 - Jan 2", D(2026, 12, 30), D(2027, 1, 2) },
        { "March 5 to March 8, 2029", D(2029, 3, 5), D(2029, 3, 8) },
        { "Dec 30 to Jan 2, 2029", D(2028, 12, 30), D(2029, 1, 2) },
    };

    [Theory]
    [MemberData(nameof(Ranges))]
    public void FindsRanges(string text, DateTime start, DateTime end)
    {
        var m = One(text);
        Assert.Equal(start, m.Start);
        Assert.Equal(end, m.End);
    }

    [Theory]
    [InlineData("I may go there")]
    [InlineData("march forward")]
    [InlineData("1/2 cup of sugar")]
    [InlineData("version 1.2.3")]
    [InlineData("version 1.2.33")]
    [InlineData("pi is 3.14")]
    [InlineData("the morning was cold")]
    [InlineData("it costs 5.10")]
    [InlineData("I have 3 days")]
    [InlineData("the cat sat on the mat")]
    [InlineData("room 12-05")]
    [InlineData("")]
    public void NoFalsePositives(string text) => Assert.Empty(DateParser.Parse(text, Ref));

    [Fact]
    public void DayFirst()
    {
        Assert.Equal(D(2027, 5, 4), One("04/05/2027", new DateParserOptions { DayFirst = true }).Start);
        Assert.Equal(D(2027, 12, 25), One("25/12/2027").Start);
    }

    [Fact]
    public void YearGuessNearestAndFuture()
    {
        var r = new DateTime(2027, 12, 20);
        Assert.Equal(D(2028, 1, 3), DateParser.ParseDate("Jan 3", r));
        Assert.Equal(D(2027, 12, 1), DateParser.ParseDate("Dec 1", r));
        Assert.Equal(D(2028, 12, 1), DateParser.ParseDate("Dec 1", new DateParserOptions { Reference = r, PreferFuture = true }));
    }

    [Fact]
    public void PreferFutureTime()
    {
        Assert.Equal(D(2027, 3, 3, 9), DateParser.ParseDate("9am", Ref));
        Assert.Equal(D(2027, 3, 4, 9), DateParser.ParseDate("9am", new DateParserOptions { Reference = Ref, PreferFuture = true }));
    }

    [Theory]
    [InlineData("February 30")]
    [InlineData("2027-13-01")]
    [InlineData("25:61")]
    [InlineData("13pm")]
    public void InvalidDatesAreSkipped(string text) => Assert.Empty(DateParser.Parse(text, Ref));

    [Fact]
    public void MonthEndClamping() =>
        Assert.Equal(D(2027, 2, 28), DateParser.ParseDate("in 1 month", new DateTime(2027, 1, 31)));

    [Fact]
    public void HugeDurationsAreSkipped()
    {
        Assert.Empty(DateParser.Parse("in 99999 years", Ref));
        Assert.Empty(DateParser.Parse("in 999999999999 days", Ref));
    }

    [Fact]
    public void NothingFound() => Assert.Null(DateParser.ParseDate("nothing here", Ref));

    [Fact]
    public void DefaultReferenceIsNow() =>
        Assert.Equal(DateTime.Now.Date, DateParser.Parse("today")[0].Start.Date);

    [Fact]
    public void NullTextThrows() => Assert.Throws<ArgumentNullException>(() => DateParser.Parse(null!));

    [Fact]
    public void ManyInOneText()
    {
        const string text = "Kickoff is next Monday at 10am. Reviews run March 15-17. " +
                            "The report was due 2 days ago; the demo is in 3 hours.";
        var got = DateParser.Parse(text, Ref).Select(m => (m.Text, m.Start)).ToList();
        Assert.Equal(new List<(string, DateTime)>
        {
            ("next Monday at 10am", D(2027, 3, 8, 10)),
            ("March 15-17", D(2027, 3, 15)),
            ("2 days ago", D(2027, 3, 1)),
            ("in 3 hours", D(2027, 3, 3, 13)),
        }, got);
    }

    [Fact]
    public void BackwardsRangeIsSplit() =>
        Assert.Equal(new[] { "noon", "04/05/2027" }, DateParser.Parse("noon - 04/05/2027", Ref).Select(m => m.Text));

    [Fact]
    public void MixedOffsetsAreSplit() =>
        Assert.Equal(new[] { "2027-04-01T09:00Z", "tomorrow" },
                     DateParser.Parse("2027-04-01T09:00Z to tomorrow", Ref).Select(m => m.Text));

    [Fact]
    public void IgnoresCurrentCulture()
    {
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.Equal(D(2027, 3, 3, 11, 30), DateParser.ParseDate("IN 1.5 HOURS", Ref));
            Assert.Equal(D(2027, 3, 5), DateParser.ParseDate("FRIDAY", Ref));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = old;
        }
    }

    [Fact]
    public void RandomTextNeverCrashes()
    {
        var words = new[]
        {
            "next", "last", "Friday", "March", "5th", "2027", "at", "5pm", "in", "2", "hours",
            "ago", "-", "to", "tomorrow", "noon", "12:30", "04/05/2027", "the", "of", "morning",
            "between", "and", "3-5pm", "a", "few", "days", "x", "1.5", "o'clock", ",", "on",
            "2027-04-01T09:00Z", "Dec", "31", "Feb", "29",
        };
        var rng = new Random(7);
        for (var i = 0; i < 3000; i++)
        {
            var text = string.Join(" ", Enumerable.Range(0, rng.Next(1, 13)).Select(_ => words[rng.Next(words.Length)]));
            foreach (var m in DateParser.Parse(text, Ref))
            {
                Assert.Equal(m.Text, text.Substring(m.Index, m.Length));
                Assert.True(m.End == null || m.End >= m.Start, $"{text} => {m}");
            }
        }
    }
}
