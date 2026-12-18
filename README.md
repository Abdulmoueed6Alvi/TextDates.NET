# TextDates

Find natural-language dates in any text, and get back **where** each one was found.

```csharp
using TextDates;

var reference = new DateTime(2027, 3, 3, 10, 0, 0); // a Wednesday; leave it out to use DateTime.Now
foreach (var m in DateParser.Parse("Can we meet tomorrow at 5pm, or next Friday morning?", reference))
    Console.WriteLine($"{m.Index} \"{m.Text}\" {m.Start:s}");

// 12 "tomorrow at 5pm" 2027-03-04T17:00:00
// 32 "next Friday morning" 2027-03-12T09:00:00
```

.NET has had one big option for this, Microsoft.Recognizers.Text, which came with the Bot Framework that Microsoft has
since retired. It is large and no longer moves forward. JavaScript has chrono-node, and Python now has
[textdates](https://pypi.org/project/textdates/). **TextDates** brings the same small, focused parser to .NET:

- Every match has `Index` and `Length`, so you can highlight, replace or link it.
- Ranges come back as one match with `Start` and `End` ("March 5-7", "3-5pm", "Monday to Friday").
- No dependencies. Targets .NET Standard 2.0 and .NET 8, so it runs on .NET Framework 4.6.1+, .NET Core, .NET 5-11, Unity and Xamarin.
- Culture-independent: results are the same on every machine.

## Install

```
dotnet add package TextDates
```

## What it understands

| Kind | Examples |
| --- | --- |
| Casual | `now`, `today`, `tonight`, `tomorrow`, `yesterday`, `the day after tomorrow`, `last night`, `this morning` |
| Weekdays | `Friday`, `on Wed`, `next Monday`, `last Friday`, `this Thursday`, `coming Tuesday` |
| Month names | `March 5`, `Mar. 5th, 2029`, `5 March`, `the 21st of June 2026`, `Mon, Jan 4 2027`, `December 2027` |
| Numeric | `2027-04-01`, `2027-04-01T09:30:00Z`, `04/05/2027`, `4/5/27`, `4.5.2027` |
| Times | `5pm`, `5:30 a.m.`, `17:45`, `noon`, `midnight`, `7 o'clock`, `tomorrow morning`, `Friday evening` |
| Durations | `in 2 hours`, `in half an hour`, `in 2 hours and 15 minutes`, `3 days ago`, `a month from now`, `a couple of hours later` |
| Relative | `next week`, `last month`, `next year` |
| Ranges | `March 5-7`, `5 to 8 April`, `Friday 3-5pm`, `tomorrow from 9am to 11:30am`, `between 3pm and 5pm on Friday`, `Dec 30 - Jan 2` |

## API

```csharp
IReadOnlyList<DateMatch> DateParser.Parse(string text, DateParserOptions? options = null);
IReadOnlyList<DateMatch> DateParser.Parse(string text, DateTime reference);
DateTime? DateParser.ParseDate(string text, DateParserOptions? options = null);   // first match's Start
DateTime? DateParser.ParseDate(string text, DateTime reference);
```

`DateParserOptions`:

| Option | Meaning |
| --- | --- |
| `Reference` | The moment "today" and "in 2 hours" are counted from. Default: `DateTime.Now`. |
| `DayFirst` | Read `05/03/2027` as 5 March instead of May 3. A first number above 12 is always the day. |
| `PreferFuture` | For a date without a year, or a time without a date, choose the next one instead of the nearest one. |

`DateMatch`:

| Property | Meaning |
| --- | --- |
| `Text`, `Index`, `Length` | What was matched and where: `text.Substring(Index, Length) == Text` |
| `Start` | The `DateTime` it refers to |
| `End` | The end of a range, otherwise `null` |
| `HasTime` | `false` when only a day was given; `Start` is then at midnight |
| `Offset`, `StartOffset` | The UTC offset when the text gave one (`Z`, `+05:00`), otherwise `null` |

## Rules worth knowing

- A weekday on its own ("Friday", "on Friday", "this Friday") is the next one, today included.
- "next Friday" is the Friday of next week (weeks start on Monday). "last Friday" is the most recent one before today.
- A date without a year gets the year that puts it nearest to the reference, unless `PreferFuture` is set.
- Parts of the day: morning 9:00, afternoon 15:00, evening 18:00, night and tonight 20:00. They only count next to a day ("tomorrow morning"), so "the morning was cold" finds nothing.
- Durations of a day or more give a day ("3 days ago"). Durations with hours, minutes or seconds give an exact time ("in 2 hours").
- English only for now.

## License

MIT, by Abdul Moueed Alvi.
