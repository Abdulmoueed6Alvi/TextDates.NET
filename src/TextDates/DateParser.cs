using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TextDates
{
    /// <summary>
    /// Finds natural-language dates in text ("tomorrow at 5pm", "next Friday", "March 5-7", "in 2 hours")
    /// and tells you where each one was found.
    /// </summary>
    public static class DateParser
    {
        /// <summary>Find every date, time and date range written in <paramref name="text"/>.</summary>
        /// <param name="text">Any text, such as an email or a chat message.</param>
        /// <param name="options">Optional settings. Leave out to count from <see cref="DateTime.Now"/>.</param>
        /// <returns>The matches, in the order they appear in the text.</returns>
        public static IReadOnlyList<DateMatch> Parse(string text, DateParserOptions? options = null)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            options ??= new DateParserOptions();
            var reference = options.Reference ?? DateTime.Now;
            var ctx = new Ctx(text, reference, options.DayFirst, options.PreferFuture);

            var toks = Pick(Collect(ctx));
            toks = JoinDateTime(text, toks);
            toks = toks.Where(t => t.LonelyOk).ToList();
            toks = JoinRanges(text, toks);

            var results = new List<DateMatch>();
            foreach (var t in toks) results.AddRange(Build(ctx, t));
            return results;
        }

        /// <summary>Find every date in <paramref name="text"/>, counting from <paramref name="reference"/>.</summary>
        public static IReadOnlyList<DateMatch> Parse(string text, DateTime reference) =>
            Parse(text, new DateParserOptions { Reference = reference });

        /// <summary>The start of the first date in <paramref name="text"/>, or <c>null</c>.</summary>
        public static DateTime? ParseDate(string text, DateParserOptions? options = null)
        {
            var found = Parse(text, options);
            return found.Count > 0 ? found[0].Start : (DateTime?)null;
        }

        /// <summary>The start of the first date in <paramref name="text"/>, counting from <paramref name="reference"/>.</summary>
        public static DateTime? ParseDate(string text, DateTime reference) =>
            ParseDate(text, new DateParserOptions { Reference = reference });

        // ------------------------------------------------------------------ words

        private static readonly Dictionary<string, int> Weekdays = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["monday"] = 0, ["mon"] = 0,
            ["tuesday"] = 1, ["tue"] = 1, ["tues"] = 1,
            ["wednesday"] = 2, ["wed"] = 2,
            ["thursday"] = 3, ["thu"] = 3, ["thur"] = 3, ["thurs"] = 3,
            ["friday"] = 4, ["fri"] = 4,
            ["saturday"] = 5, ["sat"] = 5,
            ["sunday"] = 6, ["sun"] = 6,
        };

        private static readonly Dictionary<string, int> Months = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["january"] = 1, ["jan"] = 1, ["february"] = 2, ["feb"] = 2, ["march"] = 3, ["mar"] = 3,
            ["april"] = 4, ["apr"] = 4, ["may"] = 5, ["june"] = 6, ["jun"] = 6, ["july"] = 7, ["jul"] = 7,
            ["august"] = 8, ["aug"] = 8, ["september"] = 9, ["sept"] = 9, ["sep"] = 9,
            ["october"] = 10, ["oct"] = 10, ["november"] = 11, ["nov"] = 11, ["december"] = 12, ["dec"] = 12,
        };

        private static readonly Dictionary<string, int> NumberWords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["a"] = 1, ["an"] = 1, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6,
            ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12,
            ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17,
            ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40,
            ["fifty"] = 50, ["sixty"] = 60, ["couple"] = 2, ["couple of"] = 2, ["a couple of"] = 2,
            ["a few"] = 3, ["few"] = 3,
        };

        private static readonly Dictionary<string, int> PartOfDay = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["morning"] = 9, ["afternoon"] = 15, ["evening"] = 18, ["night"] = 20,
        };

        private const string FullWeekday = "(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)";
        private const string AnyWeekday = "(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday|mon|tues|tue|wed|thurs|thur|thu|fri|sat|sun)";
        private const string Month = "(?:january|february|march|april|may|june|july|august|september|october|november|december" +
                                     "|jan|feb|mar|apr|jun|jul|aug|sept|sep|oct|nov|dec)\\.?";
        private const string Num = "(?:[0-9]+(?:\\.[0-9]+)?|a\\s+couple\\s+of|couple\\s+of|a\\s+few|few|an|a|one|two|three|four|five|six|seven" +
                                   "|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen" +
                                   "|nineteen|twenty|thirty|forty|fifty|sixty)";
        private const string Unit = "(?:seconds?|secs?|minutes?|mins?|hours?|hrs?|days?|weeks?|wks?|fortnights?|months?|years?|yrs?)";
        private const string NumUnit = Num + "\\s*" + Unit;
        private const string Duration = "(?:half\\s+an\\s+hour|" + NumUnit + "(?:\\s*(?:,\\s*(?:and\\s+)?|\\s+and\\s+|\\s+)" + NumUnit + ")*)";
        private const string Ord = "(?:st|nd|rd|th)?";
        private const string Meridiem = "(am|pm|a\\.m\\.|p\\.m\\.)";

        private static Regex R(string pattern) =>
            new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex PCasual = R(
            "\\b(?:the\\s+)?(day\\s+after\\s+tomorrow|day\\s+before\\s+yesterday)\\b" +
            "|\\b(right\\s+now|now|today|tonight|tomorrow|tmrw|tmr|yesterday|last\\s+night" +
            "|this\\s+(?:morning|afternoon|evening))\\b");
        private static readonly Regex PIn = R("\\b(?:in|within)\\s+(" + Duration + ")\\b");
        private static readonly Regex PAgo = R("\\b(" + Duration + ")\\s+(ago|before\\s+now|earlier)\\b");
        private static readonly Regex PLater = R("\\b(" + Duration + ")\\s+(from\\s+now|later|hence)\\b");
        private static readonly Regex PRelUnit = R("\\b(next|last|past|previous|coming|this)\\s+(week|month|year)\\b");
        private static readonly Regex PWeekday = R(
            "\\b(?:(next|last|past|previous|coming|this|on)\\s+(" + AnyWeekday + ")|(" + FullWeekday + "))\\b");
        private static readonly Regex PMonthDay = R(
            "\\b(?:" + AnyWeekday + "\\.?,?\\s+)?(" + Month + ")\\s+([0-9]{1,2})" + Ord +
            "(?:\\s*(?:-|–|to|until|through|thru)\\s*([0-9]{1,2})" + Ord + ")?" +
            "(?:,?\\s+([0-9]{4}))?\\b(?![:./][0-9])");
        private static readonly Regex PDayMonth = R(
            "\\b(?:" + AnyWeekday + "\\.?,?\\s+)?(?:the\\s+)?([0-9]{1,2})" + Ord +
            "(?:\\s*(?:-|–|to|until|through|thru)\\s*([0-9]{1,2})" + Ord + ")?" +
            "\\s+(?:of\\s+)?(" + Month + ")(?:,?\\s+([0-9]{4}))?\\b");
        private static readonly Regex PMonthYear = R("\\b(" + Month + ")\\s+([0-9]{4})\\b");
        private static readonly Regex PIso = R(
            "\\b([0-9]{4})-([0-9]{2})-([0-9]{2})(?:[T ]([0-9]{2}):([0-9]{2})(?::([0-9]{2})(?:\\.[0-9]+)?)?(Z|[+-][0-9]{2}:?[0-9]{2})?)?(?![\\w:])");
        private static readonly Regex PSlash = R("(?<![\\w/.:-])([0-9]{1,2})([/.-])([0-9]{1,2})\\2([0-9]{4}|[0-9]{2})(?![\\w/.:-])");
        private static readonly Regex PTimeRange = R(
            "\\b([0-9]{1,2})(?::([0-9]{2}))?\\s*" + Meridiem + "?\\s*(?:-|–|to|until)\\s*" +
            "([0-9]{1,2})(?::([0-9]{2}))?\\s*" + Meridiem + "(?!\\w)");
        private static readonly Regex PTimeMeridiem = R("\\b([0-9]{1,2})(?::([0-9]{2}))?(?::([0-9]{2}))?\\s*" + Meridiem + "(?!\\w)");
        private static readonly Regex PTime24 = R("(?<![\\w:.\\-/])([0-9]{1,2}):([0-9]{2})(?::([0-9]{2}))?(?![\\w:]|\\.[0-9])");
        private static readonly Regex POClock = R("\\b([0-9]{1,2}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)\\s+o'?clock\\b");
        private static readonly Regex PNoon = R("\\b(noon|midday|midnight)\\b");
        private static readonly Regex PTod = R("\\b(?:in\\s+the\\s+)?(morning|afternoon|evening|night)\\b");
        private static readonly Regex PNumUnit = R("(" + Num + ")\\s*(" + Unit + ")");
        private static readonly Regex PHalfHour = R("^\\s*half\\s+an\\s+hour\\s*\\z");

        private static readonly Regex GapJoin = R("^\\s*(?:,\\s*)?(?:(?:at|@|on|from|by|around|about|in\\s+the)\\s*)?\\z");
        private static readonly Regex GapRange = R("^\\s*(?:-|–|—|to|until|till|til|through|thru)\\s*\\z");
        private static readonly Regex GapAnd = R("^\\s*and\\s*\\z");
        private static readonly Regex Between = R("between\\s*\\z");

        // ------------------------------------------------------------------ tokens

        private sealed class Ctx
        {
            public Ctx(string text, DateTime reference, bool dayFirst, bool preferFuture)
            {
                Text = text;
                Ref = reference;
                Today = reference.Date;
                DayFirst = dayFirst;
                PreferFuture = preferFuture;
            }

            public string Text { get; }
            public DateTime Ref { get; }
            public DateTime Today { get; }
            public bool DayFirst { get; }
            public bool PreferFuture { get; }
        }

        private sealed class Tok
        {
            public int Start;
            public int End;
            public DateTime? Day;
            public TimeSpan? Tm;
            public DateTime? EndDay;
            public TimeSpan? EndTm;
            public DateTime? Moment;
            public TimeSpan? Offset;
            public bool Tod;
            public bool LonelyOk = true;
            public Tok? Other;
            public int OwnEnd;
            public bool Weekday;
            public bool GuessedYear;

            public Tok(int start, int end)
            {
                Start = start;
                End = end;
            }

            public bool TimeOnly => Day == null && Moment == null && Tm != null;
            public bool DateOnly => Moment == null && Day != null && (Tm == null || Tod);

            public Tok Clone() => (Tok)MemberwiseClone();
        }

        private static string Low(string s) => Regex.Replace(s.ToLowerInvariant().Trim(), "\\s+", " ");

        private static double ToNumber(string word)
        {
            var w = Low(word);
            if (NumberWords.TryGetValue(w, out var n)) return n;
            return double.Parse(w, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string UnitKey(string unit)
        {
            var u = unit.ToLowerInvariant();
            if (u.StartsWith("sec", StringComparison.Ordinal)) return "seconds";
            if (u.StartsWith("min", StringComparison.Ordinal)) return "minutes";
            if (u.StartsWith("h", StringComparison.Ordinal)) return "hours";
            if (u.StartsWith("d", StringComparison.Ordinal)) return "days";
            if (u.StartsWith("f", StringComparison.Ordinal)) return "fortnights";
            if (u.StartsWith("w", StringComparison.Ordinal)) return "weeks";
            if (u.StartsWith("mo", StringComparison.Ordinal)) return "months";
            return "years";
        }

        /// <summary>Moves <paramref name="from"/> by the duration in <paramref name="text"/>.</summary>
        private static (DateTime Moment, bool Small) Shift(DateTime from, string text, int sign)
        {
            if (PHalfHour.IsMatch(text)) return (from.AddMinutes(30 * sign), true);
            var result = from;
            var small = false;
            foreach (Match m in PNumUnit.Matches(text))
            {
                var n = ToNumber(m.Groups[1].Value);
                var key = UnitKey(m.Groups[2].Value);
                if (key == "months" || key == "years")
                {
                    var months = n * (key == "years" ? 12 : 1);
                    var whole = (int)Math.Truncate(months);
                    result = result.AddMonths(sign * whole);
                    result = result.AddDays(sign * (months - whole) * 30);
                }
                else
                {
                    if (key == "seconds" || key == "minutes" || key == "hours") small = true;
                    double seconds = key switch
                    {
                        "seconds" => 1,
                        "minutes" => 60,
                        "hours" => 3600,
                        "days" => 86400,
                        "weeks" => 604800,
                        _ => 1209600,
                    };
                    result = result.AddSeconds(sign * n * seconds);
                    if (n != Math.Truncate(n) && (key == "days" || key == "weeks" || key == "fortnights")) small = true;
                }
            }
            return (result, small);
        }

        private static DateTime? SafeDate(int year, int month, int day)
        {
            if (year < 1 || year > 9999 || month < 1 || month > 12 || day < 1) return null;
            if (day > DateTime.DaysInMonth(year, month)) return null;
            return new DateTime(year, month, day);
        }

        private static DateTime? PickYear(int month, int day, DateTime today, bool preferFuture)
        {
            var options = new List<DateTime>();
            for (var year = today.Year - 1; year <= today.Year + 1; year++)
            {
                var d = SafeDate(year, month, day);
                if (d != null) options.Add(d.Value);
            }
            if (options.Count == 0) return null;
            if (preferFuture)
            {
                var future = options.Where(d => d >= today).ToList();
                return future.Count > 0 ? future.Min() : options.Max();
            }
            return options.OrderBy(d => Math.Abs((d - today).TotalDays)).ThenBy(d => d < today).First();
        }

        private static DateTime? MakeDate(Group year, int month, int day, Ctx ctx)
        {
            if (!year.Success) return PickYear(month, day, ctx.Today, ctx.PreferFuture);
            return SafeDate(int.Parse(year.Value, CultureInfo.InvariantCulture), month, day);
        }

        private static int FullYear(string y)
        {
            var v = int.Parse(y, CultureInfo.InvariantCulture);
            if (y.Length <= 2) return v < 70 ? 2000 + v : 1900 + v;
            return v;
        }

        private static int? Hour(int h, string? meridiem)
        {
            if (!string.IsNullOrEmpty(meridiem))
            {
                if (h < 1 || h > 12) return null;
                var pm = char.ToLowerInvariant(meridiem![0]) == 'p';
                if (h == 12) return pm ? 12 : 0;
                return pm ? h + 12 : h;
            }
            return h >= 0 && h <= 23 ? h : (int?)null;
        }

        private static int MonthOf(string word) => Months[word.TrimEnd('.')];

        private static int Int(Group g, int fallback = 0) =>
            g.Success ? int.Parse(g.Value, CultureInfo.InvariantCulture) : fallback;

        private static List<Tok> Collect(Ctx ctx)
        {
            var text = ctx.Text;
            var today = ctx.Today;
            var toks = new List<Tok>();

            foreach (Match m in PCasual.Matches(text))
            {
                var word = Low(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
                var t = new Tok(m.Index, m.Index + m.Length);
                switch (word)
                {
                    case "now":
                    case "right now":
                        t.Moment = ctx.Ref;
                        break;
                    case "today":
                        t.Day = today;
                        break;
                    case "tomorrow":
                    case "tmr":
                    case "tmrw":
                        t.Day = today.AddDays(1);
                        break;
                    case "yesterday":
                        t.Day = today.AddDays(-1);
                        break;
                    case "day after tomorrow":
                        t.Day = today.AddDays(2);
                        break;
                    case "day before yesterday":
                        t.Day = today.AddDays(-2);
                        break;
                    case "tonight":
                        t.Day = today;
                        t.Tm = TimeSpan.FromHours(PartOfDay["night"]);
                        t.Tod = true;
                        break;
                    case "last night":
                        t.Day = today.AddDays(-1);
                        t.Tm = TimeSpan.FromHours(PartOfDay["night"]);
                        t.Tod = true;
                        break;
                    default: // this morning / afternoon / evening
                        t.Day = today;
                        t.Tm = TimeSpan.FromHours(PartOfDay[word.Split(' ')[1]]);
                        t.Tod = true;
                        break;
                }
                toks.Add(t);
            }

            foreach (var (pattern, sign) in new[] { (PIn, 1), (PLater, 1), (PAgo, -1) })
            {
                foreach (Match m in pattern.Matches(text))
                {
                    DateTime moment;
                    bool small;
                    try
                    {
                        (moment, small) = Shift(ctx.Ref, m.Groups[1].Value, sign);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        continue; // past year 9999
                    }
                    var t = new Tok(m.Index, m.Index + m.Length);
                    if (small) t.Moment = moment;
                    else t.Day = moment.Date;
                    toks.Add(t);
                }
            }

            foreach (Match m in PRelUnit.Matches(text))
            {
                var mod = m.Groups[1].Value.ToLowerInvariant();
                var unit = m.Groups[2].Value.ToLowerInvariant();
                if (mod == "this") continue; // "this week" has no single day
                var sign = mod == "last" || mod == "past" || mod == "previous" ? -1 : 1;
                DateTime d;
                try
                {
                    d = unit switch
                    {
                        "week" => today.AddDays(7 * sign),
                        "month" => ctx.Ref.AddMonths(sign).Date,
                        _ => ctx.Ref.AddMonths(12 * sign).Date,
                    };
                }
                catch (ArgumentOutOfRangeException)
                {
                    continue;
                }
                toks.Add(new Tok(m.Index, m.Index + m.Length) { Day = d });
            }

            foreach (Match m in PWeekday.Matches(text))
            {
                var mod = m.Groups[1].Value.ToLowerInvariant();
                var target = Weekdays[m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value];
                var now = ((int)today.DayOfWeek + 6) % 7; // Monday = 0
                int delta;
                if (mod == "last" || mod == "past" || mod == "previous")
                {
                    var back = ((now - target) % 7 + 7) % 7;
                    delta = -(back == 0 ? 7 : back);
                }
                else if (mod == "next")
                {
                    delta = (7 - now) + target; // the given day in the following week
                }
                else
                {
                    delta = ((target - now) % 7 + 7) % 7;
                    if (mod == "coming" && delta == 0) delta = 7;
                }
                toks.Add(new Tok(m.Index, m.Index + m.Length) { Day = today.AddDays(delta), Weekday = true });
            }

            foreach (Match m in PMonthDay.Matches(text))
            {
                var month = MonthOf(m.Groups[1].Value);
                var d = MakeDate(m.Groups[4], month, Int(m.Groups[2]), ctx);
                if (d == null) continue;
                var t = new Tok(m.Index, m.Index + m.Length) { Day = d, GuessedYear = !m.Groups[4].Success };
                if (m.Groups[3].Success)
                {
                    t.EndDay = SafeDate(d.Value.Year, month, Int(m.Groups[3]));
                    if (t.EndDay == null || t.EndDay < d) continue;
                }
                toks.Add(t);
            }

            foreach (Match m in PDayMonth.Matches(text))
            {
                var month = MonthOf(m.Groups[3].Value);
                var d = MakeDate(m.Groups[4], month, Int(m.Groups[1]), ctx);
                if (d == null) continue;
                var t = new Tok(m.Index, m.Index + m.Length) { Day = d, GuessedYear = !m.Groups[4].Success };
                if (m.Groups[2].Success)
                {
                    t.EndDay = SafeDate(d.Value.Year, month, Int(m.Groups[2]));
                    if (t.EndDay == null || t.EndDay < d) continue;
                }
                toks.Add(t);
            }

            foreach (Match m in PMonthYear.Matches(text))
            {
                var d = SafeDate(Int(m.Groups[2]), MonthOf(m.Groups[1].Value), 1);
                if (d != null) toks.Add(new Tok(m.Index, m.Index + m.Length) { Day = d });
            }

            foreach (Match m in PIso.Matches(text))
            {
                var d = SafeDate(Int(m.Groups[1]), Int(m.Groups[2]), Int(m.Groups[3]));
                if (d == null) continue;
                var t = new Tok(m.Index, m.Index + m.Length) { Day = d };
                if (m.Groups[4].Success)
                {
                    int h = Int(m.Groups[4]), mi = Int(m.Groups[5]), s = Int(m.Groups[6]);
                    if (h > 23 || mi > 59 || s > 59) continue;
                    t.Moment = d.Value + new TimeSpan(h, mi, s);
                    t.Day = null;
                    if (m.Groups[7].Success)
                    {
                        var tz = m.Groups[7].Value;
                        if (tz.Equals("Z", StringComparison.OrdinalIgnoreCase))
                        {
                            t.Offset = TimeSpan.Zero;
                        }
                        else
                        {
                            var digits = tz.Substring(1).Replace(":", "");
                            var off = new TimeSpan(int.Parse(digits.Substring(0, 2), CultureInfo.InvariantCulture),
                                                   int.Parse(digits.Substring(2), CultureInfo.InvariantCulture), 0);
                            t.Offset = tz[0] == '+' ? off : -off;
                        }
                    }
                }
                toks.Add(t);
            }

            foreach (Match m in PSlash.Matches(text))
            {
                var sep = m.Groups[2].Value;
                if ((sep == "-" || sep == ".") && m.Groups[4].Value.Length == 2) continue; // versions, codes
                int a = Int(m.Groups[1]), b = Int(m.Groups[3]);
                var year = FullYear(m.Groups[4].Value);
                int month = ctx.DayFirst ? b : a, day = ctx.DayFirst ? a : b;
                if (month > 12 && day <= 12) (month, day) = (day, month);
                var d = SafeDate(year, month, day);
                if (d != null) toks.Add(new Tok(m.Index, m.Index + m.Length) { Day = d });
            }

            foreach (Match m in PTimeRange.Matches(text))
            {
                var endMer = m.Groups[6].Value;
                var startMer = m.Groups[3].Success ? m.Groups[3].Value : endMer;
                var h1 = Hour(Int(m.Groups[1]), startMer);
                var h2 = Hour(Int(m.Groups[4]), endMer);
                if (h1 == null || h2 == null) continue;
                if (!m.Groups[3].Success && h1 > h2 && Hour(Int(m.Groups[1]), "am") != null)
                    h1 = Hour(Int(m.Groups[1]), "am"); // "11-1pm": 11 is in the morning
                int mi1 = Int(m.Groups[2]), mi2 = Int(m.Groups[5]);
                if (mi1 > 59 || mi2 > 59) continue;
                toks.Add(new Tok(m.Index, m.Index + m.Length)
                {
                    Tm = new TimeSpan(h1.GetValueOrDefault(), mi1, 0),
                    EndTm = new TimeSpan(h2.Value, mi2, 0),
                });
            }

            foreach (Match m in PTimeMeridiem.Matches(text))
            {
                var h = Hour(Int(m.Groups[1]), m.Groups[4].Value);
                int mi = Int(m.Groups[2]), s = Int(m.Groups[3]);
                if (h == null || mi > 59 || s > 59) continue;
                toks.Add(new Tok(m.Index, m.Index + m.Length) { Tm = new TimeSpan(h.Value, mi, s) });
            }

            foreach (Match m in PTime24.Matches(text))
            {
                int h = Int(m.Groups[1]), mi = Int(m.Groups[2]), s = Int(m.Groups[3]);
                if (h > 23 || mi > 59 || s > 59) continue;
                toks.Add(new Tok(m.Index, m.Index + m.Length) { Tm = new TimeSpan(h, mi, s) });
            }

            foreach (Match m in POClock.Matches(text))
            {
                var h = (int)ToNumber(m.Groups[1].Value);
                if (h >= 0 && h <= 23) toks.Add(new Tok(m.Index, m.Index + m.Length) { Tm = TimeSpan.FromHours(h) });
            }

            foreach (Match m in PNoon.Matches(text))
            {
                var h = m.Groups[1].Value.Equals("midnight", StringComparison.OrdinalIgnoreCase) ? 0 : 12;
                toks.Add(new Tok(m.Index, m.Index + m.Length) { Tm = TimeSpan.FromHours(h) });
            }

            foreach (Match m in PTod.Matches(text))
            {
                toks.Add(new Tok(m.Index, m.Index + m.Length)
                {
                    Tm = TimeSpan.FromHours(PartOfDay[m.Groups[1].Value]),
                    Tod = true,
                    LonelyOk = false,
                });
            }

            return toks;
        }

        /// <summary>Keeps the longest matches and drops the ones that overlap them.</summary>
        private static List<Tok> Pick(List<Tok> toks)
        {
            var chosen = new List<Tok>();
            foreach (var t in toks.OrderByDescending(t => t.End - t.Start).ThenBy(t => t.Start))
            {
                if (chosen.All(c => t.End <= c.Start || t.Start >= c.End)) chosen.Add(t);
            }
            return chosen.OrderBy(t => t.Start).ToList();
        }

        /// <summary>Joins a date and a time next to each other ("tomorrow at 5pm", "5pm on Friday").</summary>
        private static List<Tok> JoinDateTime(string text, List<Tok> toks)
        {
            var output = new List<Tok>();
            var i = 0;
            while (i < toks.Count)
            {
                var a = toks[i];
                if (i + 1 < toks.Count)
                {
                    var b = toks[i + 1];
                    Tok? d = null, t = null;
                    if (a.DateOnly && b.TimeOnly) { d = a; t = b; }
                    else if (b.DateOnly && a.TimeOnly) { d = b; t = a; }
                    if (d != null && t != null && GapJoin.IsMatch(text.Substring(a.End, b.Start - a.End)) &&
                        !(d.Tm != null && t.Tod))
                    {
                        var merged = d.Clone();
                        merged.Start = a.Start;
                        merged.End = b.End;
                        merged.Tm = t.Tm;
                        merged.EndTm = t.EndTm;
                        merged.Tod = t.Tod;
                        merged.LonelyOk = true;
                        output.Add(merged);
                        i += 2;
                        continue;
                    }
                }
                output.Add(a);
                i++;
            }
            return output;
        }

        private static List<Tok> JoinRanges(string text, List<Tok> toks)
        {
            var output = new List<Tok>();
            var i = 0;
            while (i < toks.Count)
            {
                var a = toks[i];
                if (i + 1 < toks.Count && a.EndDay == null && a.EndTm == null)
                {
                    var b = toks[i + 1];
                    var gap = text.Substring(a.End, b.Start - a.End);
                    var between = Between.IsMatch(text.Substring(0, a.Start));
                    var ok = GapRange.IsMatch(gap) || (between && GapAnd.IsMatch(gap));
                    if (ok && b.EndDay == null && b.EndTm == null && a.LonelyOk && b.LonelyOk)
                    {
                        var merged = a.Clone();
                        merged.OwnEnd = a.End;
                        merged.End = b.End;
                        merged.Other = b;
                        output.Add(merged);
                        i += 2;
                        continue;
                    }
                }
                output.Add(a);
                i++;
            }
            return output;
        }

        private static (DateTime When, bool HasTime) ResolveStart(Tok t, Ctx ctx)
        {
            if (t.Moment != null) return (t.Moment.Value, true);
            if (t.Day != null)
            {
                if (t.Tm != null) return (t.Day.Value + t.Tm.Value, true);
                return (t.Day.Value, false);
            }
            var when = ctx.Today + (t.Tm ?? TimeSpan.Zero);
            if (ctx.PreferFuture && when < ctx.Ref) when = when.AddDays(1);
            return (when, true);
        }

        /// <summary>Turns a token into a match. A range whose end comes before its start is split in two.</summary>
        private static List<DateMatch> Build(Ctx ctx, Tok t)
        {
            var other = t.Other;
            if (other != null)
            {
                DateMatch? match;
                try
                {
                    match = BuildRange(ctx, t, other);
                }
                catch (ArgumentOutOfRangeException)
                {
                    match = null;
                }
                if (match != null) return new List<DateMatch> { match };
                var first = t.Clone();
                first.Other = null;
                first.End = t.OwnEnd;
                var parts = Build(ctx, first);
                parts.AddRange(Build(ctx, other));
                return parts;
            }

            var (start, hasTime) = ResolveStart(t, ctx);
            DateTime? end = null;
            if (t.EndDay != null || t.EndTm != null)
            {
                var endDay = t.EndDay ?? start.Date;
                var endTm = t.EndTm ?? (t.EndDay == null ? t.Tm : null);
                var e = endDay + (endTm ?? TimeSpan.Zero);
                if (e < start && t.EndDay == null) e = e.AddDays(1);
                end = e;
            }
            return new List<DateMatch>
            {
                new DateMatch(ctx.Text.Substring(t.Start, t.End - t.Start), t.Start, start, end, hasTime, t.Offset),
            };
        }

        private static DateMatch? BuildRange(Ctx ctx, Tok t, Tok other)
        {
            if (t.TimeOnly && other.Day != null)
            {
                // "between 3pm and 5pm on Friday": the start takes the end's day
                t = t.Clone();
                t.Day = other.Day;
            }
            if (t.Offset != other.Offset && t.Moment != null && other.Moment != null) return null;
            if ((t.Offset == null) != (other.Offset == null) && !(other.TimeOnly && other.Moment == null)) return null;

            var (start, hasTime) = ResolveStart(t, ctx);
            DateTime end;
            if (other.TimeOnly && other.Moment == null)
            {
                end = start.Date + other.Tm!.Value;
                if (end < start) end = end.AddDays(1);
            }
            else
            {
                bool endHasTime;
                (end, endHasTime) = ResolveStart(other, ctx);
                hasTime = hasTime || endHasTime;
                if (end < start && other.Weekday)
                {
                    end = end.AddDays(7); // "Monday - Friday"
                }
                else if (end < start && other.GuessedYear)
                {
                    end = end.AddYears(1); // "Dec 30 - Jan 2"
                }
                else if (t.GuessedYear && other.Day != null && !other.GuessedYear)
                {
                    // "March 5 to March 8, 2029": the start takes the end's year
                    foreach (var year in new[] { end.Year, end.Year - 1 })
                    {
                        var moved = SafeDate(year, start.Month, start.Day);
                        if (moved == null) continue;
                        var candidate = moved.Value + start.TimeOfDay;
                        if (candidate <= end)
                        {
                            start = candidate;
                            break;
                        }
                    }
                }
            }
            if (end < start) return null;
            return new DateMatch(ctx.Text.Substring(t.Start, other.End - t.Start), t.Start, start, end, hasTime, t.Offset);
        }
    }
}
