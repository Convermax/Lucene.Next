using System.Globalization;
using System.Text;

namespace Lucene.Support;

public class SimpleDateFormat : DateFormat
{
    private readonly string format;
    private readonly CultureInfo culture;
    private readonly List<PatternToken> tokens;
    private TimeZoneInfo tz = TimeZoneInfo.Local;
    private DateTime defaultCenturyStartUtc;

    private readonly record struct PatternToken(bool IsField, char FieldChar, int Length, string Literal);

    public SimpleDateFormat(string format, IFormatProvider? provider)
    {
        this.format = format;
        this.culture = provider as CultureInfo ?? CultureInfo.CurrentCulture;
        this.tokens = Tokenize(format);
        this.defaultCenturyStartUtc = DateTime.UtcNow.AddYears(-80);
    }

    public override object Clone()
    {
        var res = new SimpleDateFormat(format, culture)
        {
            tz = this.tz,
            IsLenient = this.IsLenient,
            defaultCenturyStartUtc = this.defaultCenturyStartUtc,
        };
        return res;
    }

    public override string Format(DateTime date)
    {
        DateTime utc = date.Kind == DateTimeKind.Utc ? date : date.ToUniversalTime();
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        bool hasSingleY = false;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].IsField && tokens[i].FieldChar == 'y' && tokens[i].Length == 1)
            {
                hasSingleY = true;
                break;
            }
        }
        if (!hasSingleY)
            return local.ToString(format, culture);

        StringBuilder sb = new();
        for (int i = 0; i < tokens.Count; i++)
        {
            PatternToken tok = tokens[i];
            if (!tok.IsField)
            {
                sb.Append(tok.Literal);
            }
            else if (tok.FieldChar == 'y' && tok.Length == 1)
            {
                sb.Append(local.Year.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                string pat = tok.Length == 1 ? "%" + tok.FieldChar : new string(tok.FieldChar, tok.Length);
                sb.Append(local.ToString(pat, culture));
            }
        }
        return sb.ToString();
    }

    public override DateTime Parse(string dateString)
    {
        if (dateString is null)
            throw new NullReferenceException();

        return TryParse(dateString, out DateTime date, out int errorOffset) ? date : throw new ParseException($"Unparseable date: \"{dateString}\"", errorOffset);
    }

    public override bool TryParse(string? dateString, out DateTime date)
    {
        date = default;
        return dateString is not null && TryParse(dateString, out date, out _);
    }

    // pos is where the error is if it returns false
    private bool TryParse(string dateString, out DateTime date, out int pos)
    {
        date = default;
        pos = 0;
        bool hasYear = false;
        bool ambiguousTwoDigitYear = false;
        int year = 1970;
        int month = 1;
        int day = 1;
        int hour = 0;
        bool hasHour12 = false;
        int hour12 = 0;
        int amPm = -1;
        int minute = 0;
        int second = 0;
        int millisecond = 0;
        DayOfWeek? parsedWeekday = null;
        DateTimeFormatInfo dtfi = culture.DateTimeFormat;

        for (int ti = 0; ti < tokens.Count; ti++)
        {
            PatternToken tok = tokens[ti];
            if (!tok.IsField)
            {
                if (!dateString.AsSpan(pos).StartsWith(tok.Literal, StringComparison.Ordinal))
                    return false;
                pos += tok.Literal.Length;
                continue;
            }

            while (pos < dateString.Length && (dateString[pos] == ' ' || dateString[pos] == '\t'))
                pos++;

            int maxDigits = -1;
            if (ti + 1 < tokens.Count && tokens[ti + 1].IsField && IsNumericField(tokens[ti + 1]))
                maxDigits = tok.Length;

            switch (tok.FieldChar)
            {
                case 'y':
                    {
                        if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out int val, out int digitCount, out bool hadSign))
                            return false;
                        hasYear = true;
                        year = val;
                        if (tok.Length <= 2 && digitCount == 2 && !hadSign && val >= 0)
                            ambiguousTwoDigitYear = true;
                        break;
                    }
                case 'M':
                    {
                        if (tok.Length >= 3)
                        {
                            month = MatchName(dateString, ref pos, GetMonthCandidates(dtfi));
                            if (month <= 0)
                                return false;
                        }
                        else
                        {
                            if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out month, out _, out _))
                                return false;
                        }
                        break;
                    }
                case 'd':
                    {
                        if (tok.Length >= 3)
                        {
                            int wd = MatchName(dateString, ref pos, GetWeekdayCandidates(dtfi));
                            if (wd < 0)
                                return false;
                            parsedWeekday = (DayOfWeek)wd;
                        }
                        else
                        {
                            if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out day, out _, out _))
                                return false;
                        }
                        break;
                    }
                case 'E':
                    {
                        int wd = MatchName(dateString, ref pos, GetWeekdayCandidates(dtfi));
                        if (wd < 0)
                            return false;
                        parsedWeekday = (DayOfWeek)wd;
                        break;
                    }
                case 'H':
                    if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out hour, out _, out _))
                        return false;
                    break;
                case 'h':
                    if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out hour12, out _, out _))
                        return false;
                    hasHour12 = true;
                    break;
                case 'm':
                    if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out minute, out _, out _))
                        return false;
                    break;
                case 's':
                    if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out second, out _, out _))
                        return false;
                    break;
                case 'f':
                case 'S':
                    if (!TryReadInt(dateString, ref pos, maxDigits, IsLenient, out millisecond, out _, out _))
                        return false;
                    break;
                case 't':
                    {
                        int ap = MatchName(dateString, ref pos, [
                            (0, dtfi.AMDesignator),
                            (1, dtfi.PMDesignator),
                        ]);
                        if (ap < 0)
                            return false;
                        amPm = ap;
                        break;
                    }
                default:
                    throw new ParseException($"Unsupported format field '{tok.FieldChar}'", pos);
            }
        }

        if (hasHour12)
        {
            if (!IsLenient && (hour12 < 1 || hour12 > 12))
                return false;
            hour = (hour12 % 12) + (amPm == 1 ? 12 : 0);
        }

        if (ambiguousTwoDigitYear && hasYear)
        {
            DateTime startLocal = TimeZoneInfo.ConvertTimeFromUtc(defaultCenturyStartUtc, tz);
            int baseCentury = (startLocal.Year / 100) * 100;
            year = baseCentury + year;
            if (TryBuildDate(year, month, day, hour, minute, second, millisecond, IsLenient, out DateTime probe) && probe < startLocal)
                year += 100;
        }

        if (!IsLenient)
        {
            if (year < 1 || year > 9999 || month < 1 || month > 12)
                return false;
            if (day < 1 || day > DateTime.DaysInMonth(year, month))
                return false;
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59 || second < 0 || second > 59 || millisecond < 0 || millisecond > 999)
                return false;
            DateTime strictDt = new(year, month, day, hour, minute, second, millisecond, DateTimeKind.Unspecified);
            if (parsedWeekday.HasValue && strictDt.DayOfWeek != parsedWeekday.Value)
                return false;
            if (tz.IsInvalidTime(strictDt))
                return false;
            date = TimeZoneInfo.ConvertTimeToUtc(strictDt, tz);
            return true;
        }

        if (!TryBuildDate(year, month, day, hour, minute, second, millisecond, lenient: true, out DateTime dt))
            return false;

        if (tz.IsInvalidTime(dt))
            dt = dt.AddHours(1);
        date = TimeZoneInfo.ConvertTimeToUtc(dt, tz);
        return true;
    }

    private static bool TryBuildDate(int year, int month, int day, int hour, int minute, int second, int millisecond, bool lenient, out DateTime result)
    {
        result = default;
        try
        {
            if (!lenient)
            {
                result = new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Unspecified);
                return true;
            }

            long totalMonths = (long)year * 12L + (month - 1);
            long y = Math.DivRem(totalMonths, 12L, out long m0);
            if (m0 < 0)
            {
                m0 += 12;
                y--;
            }
            if (y < 1 || y > 9999)
                return false;

            DateTime baseDate = new((int)y, (int)m0 + 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            result = baseDate
                .AddDays(day - 1)
                .AddHours(hour)
                .AddMinutes(minute)
                .AddSeconds(second)
                .AddMilliseconds(millisecond);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool IsNumericField(PatternToken token)
    {
        return token.FieldChar switch
        {
            'y' or 'H' or 'h' or 'm' or 's' or 'f' or 'S' => true,
            'M' or 'd' => token.Length < 3,
            _ => false,
        };
    }

    private static bool TryReadInt(string text, ref int pos, int maxDigits, bool allowNegative, out int value, out int digitCount, out bool hadSign)
    {
        int start = pos;
        hadSign = false;
        bool negative = false;
        if (allowNegative && pos < text.Length && text[pos] == '-' && (maxDigits < 0 || maxDigits > 1))
        {
            negative = true;
            hadSign = true;
            pos++;
        }

        value = 0;
        digitCount = 0;
        while (pos < text.Length && text[pos] >= '0' && text[pos] <= '9')
        {
            if (maxDigits > 0 && digitCount >= maxDigits)
                break;
            value = unchecked(value * 10 + (text[pos] - '0'));
            digitCount++;
            pos++;
        }

        if (digitCount == 0)
        {
            pos = start;
            return false;
        }

        if (negative)
            value = -value;
        return true;
    }

    private static (int Value, string Name)[] GetMonthCandidates(DateTimeFormatInfo dtfi)
    {
        List<(int, string)> list = new(36);
        for (int i = 0; i < 12; i++)
        {
            if (!string.IsNullOrEmpty(dtfi.MonthNames[i]))
                list.Add((i + 1, dtfi.MonthNames[i]));
            if (!string.IsNullOrEmpty(dtfi.MonthGenitiveNames[i]))
                list.Add((i + 1, dtfi.MonthGenitiveNames[i]));
            if (!string.IsNullOrEmpty(dtfi.AbbreviatedMonthNames[i]))
                list.Add((i + 1, dtfi.AbbreviatedMonthNames[i]));
        }
        return list.ToArray();
    }

    private static (int Value, string Name)[] GetWeekdayCandidates(DateTimeFormatInfo dtfi)
    {
        List<(int, string)> list = new(14);
        for (int i = 0; i < 7; i++)
        {
            if (!string.IsNullOrEmpty(dtfi.DayNames[i]))
                list.Add((i, dtfi.DayNames[i]));
            if (!string.IsNullOrEmpty(dtfi.AbbreviatedDayNames[i]))
                list.Add((i, dtfi.AbbreviatedDayNames[i]));
        }
        return list.ToArray();
    }

    private static int MatchName(string text, ref int pos, (int Value, string Name)[] candidates)
    {
        int bestLen = -1;
        int bestVal = -1;
        ReadOnlySpan<char> rest = text.AsSpan(pos);
        foreach (var (value, name) in candidates)
        {
            if (name.Length > bestLen && rest.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                bestLen = name.Length;
                bestVal = value;
            }
        }

        if (bestLen > 0)
            pos += bestLen;
        return bestVal;
    }

    private static List<PatternToken> Tokenize(string pattern)
    {
        List<PatternToken> list = new();
        StringBuilder literal = new();
        int i = 0;
        while (i < pattern.Length)
        {
            char c = pattern[i];
            if (c == '\'')
            {
                i++;
                if (i < pattern.Length && pattern[i] == '\'')
                {
                    literal.Append('\'');
                    i++;
                }
                else
                {
                    while (i < pattern.Length)
                    {
                        if (pattern[i] == '\'')
                        {
                            if (i + 1 < pattern.Length && pattern[i + 1] == '\'')
                            {
                                literal.Append('\'');
                                i += 2;
                            }
                            else
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            literal.Append(pattern[i++]);
                        }
                    }
                }
            }
            else if (c == '\\' && i + 1 < pattern.Length)
            {
                literal.Append(pattern[i + 1]);
                i += 2;
            }
            else if (c is 'y' or 'M' or 'd' or 'E' or 'H' or 'h' or 'm' or 's' or 'f' or 'S' or 't')
            {
                if (literal.Length > 0)
                {
                    list.Add(new PatternToken(false, '\0', 0, literal.ToString()));
                    literal.Clear();
                }

                int start = i;
                while (i < pattern.Length && pattern[i] == c)
                    i++;
                list.Add(new PatternToken(true, c, i - start, ""));
            }
            else
            {
                literal.Append(c);
                i++;
            }
        }

        if (literal.Length > 0)
            list.Add(new PatternToken(false, '\0', 0, literal.ToString()));

        return list;
    }

    public override void SetTimeZone(TimeZoneInfo tz)
    {
        this.tz = tz;
    }

    public override bool Equals(object? obj)
    {
        return obj is SimpleDateFormat other
            && format == other.format
            && IsLenient == other.IsLenient
            && Equals(culture, other.culture)
            && Equals(tz, other.tz);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), format, culture, tz, IsLenient);
    }
}
