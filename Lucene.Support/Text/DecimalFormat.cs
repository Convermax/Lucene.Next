using System.Globalization;
using System.Numerics;
using System.Text;

namespace Lucene.Support;

public class DecimalFormat : NumberFormat
{
    private static readonly BigInteger MaxDecimalUnscaled = (BigInteger.One << 96) - 1;
    private readonly string format;
    private readonly string displayFormat;
    private readonly CultureInfo culture;
    private readonly int minIntegerDigits;
    private readonly int minFractionDigits;
    private readonly int maxFractionDigits;
    private readonly bool groupingUsed;
    private bool parseBigDecimal;

    public DecimalFormat(string v, object value)
    {
        format = v;
        culture = value is DecimalFormatSymbols sym ? sym.Culture : value as CultureInfo ?? CultureInfo.InvariantCulture;
        groupingUsed = v.Contains(',');
        (minIntegerDigits, minFractionDigits, maxFractionDigits, displayFormat) = AnalyzePattern(v);
    }

    private static (int MinInt, int MinFrac, int MaxFrac, string DisplayFormat) AnalyzePattern(string pattern)
    {
        int dot = pattern.IndexOf('.');
        string intPart = dot >= 0 ? pattern[..dot] : pattern;
        string fracPart = dot >= 0 ? pattern[(dot + 1)..] : "";

        int minInt = 0;
        int lastHash = -1;
        for (int i = 0; i < intPart.Length; i++)
        {
            if (intPart[i] == '0')
                minInt++;
            else if (intPart[i] == '#')
                lastHash = i;
        }

        int minFrac = 0;
        int maxFrac = 0;
        for (int i = 0; i < fracPart.Length; i++)
        {
            if (fracPart[i] == '0')
            {
                minFrac++;
                maxFrac++;
            }
            else if (fracPart[i] == '#')
            {
                maxFrac++;
            }
            else
            {
                break;
            }
        }

        string normalized = pattern;
        if (minInt == 0 && minFrac == 0 && lastHash >= 0)
        {
            minInt = 1;
            normalized = pattern[..lastHash] + "0" + pattern[(lastHash + 1)..];
        }

        return (minInt, minFrac, maxFrac, normalized);
    }

    private static string FormatExactScaled(BigInteger absMantissa, int exponent, bool negative, string pattern, CultureInfo culture, int maxFracDigits)
    {
        var (minInt, minFrac, _, normalized) = AnalyzePattern(pattern);
        int shift = exponent + maxFracDigits;
        BigInteger scaled;
        if (shift >= 0)
        {
            scaled = absMantissa * BigInteger.Pow(10, shift);
        }
        else
        {
            BigInteger denom = BigInteger.Pow(10, -shift);
            scaled = BigInteger.DivRem(absMantissa, denom, out BigInteger rem);
            BigInteger twice = rem << 1;
            int cmp = twice.CompareTo(denom);
            if (cmp > 0 || (cmp == 0 && !scaled.IsEven))
                scaled += 1;
        }

        BigInteger scalePow = BigInteger.Pow(10, maxFracDigits);
        BigInteger intPartVal = BigInteger.DivRem(scaled, scalePow, out BigInteger fracPartVal);
        string intDigits = intPartVal.ToString(CultureInfo.InvariantCulture);
        if (intPartVal.IsZero && minInt == 0)
            intDigits = "";
        else if (intDigits.Length < minInt)
            intDigits = intDigits.PadLeft(minInt, '0');

        string fracDigits = maxFracDigits == 0 ? "" : fracPartVal.ToString(CultureInfo.InvariantCulture).PadLeft(maxFracDigits, '0');
        int end = fracDigits.Length;
        while (end > minFrac && fracDigits[end - 1] == '0')
            end--;
        fracDigits = fracDigits[..end];

        StringBuilder sb = new();
        if (negative)
            sb.Append(culture.NumberFormat.NegativeSign);

        bool useGroup = normalized.Contains(',');
        int groupSize = 3;
        if (useGroup)
        {
            int dot = normalized.IndexOf('.');
            string intPat = dot >= 0 ? normalized[..dot] : normalized;
            int lastComma = intPat.LastIndexOf(',');
            if (lastComma >= 0)
            {
                int sz = 0;
                for (int i = lastComma + 1; i < intPat.Length; i++)
                {
                    if (intPat[i] is '0' or '#')
                        sz++;
                }
                if (sz > 0)
                    groupSize = sz;
            }
        }

        if (useGroup && intDigits.Length > groupSize)
        {
            string sep = culture.NumberFormat.NumberGroupSeparator;
            int first = intDigits.Length % groupSize;
            if (first > 0)
            {
                sb.Append(intDigits, 0, first);
                sb.Append(sep);
            }
            for (int i = first; i < intDigits.Length; i += groupSize)
            {
                if (i > first)
                    sb.Append(sep);
                sb.Append(intDigits, i, groupSize);
            }
        }
        else
        {
            sb.Append(intDigits);
        }

        if (fracDigits.Length > 0)
        {
            sb.Append(culture.NumberFormat.NumberDecimalSeparator);
            sb.Append(fracDigits);
        }

        return sb.ToString();
    }

    private static string FormatDouble(double v, string pattern, CultureInfo culture, int maxFracDigits)
    {
        if (double.IsNaN(v))
            return "NaN";
        if (double.IsPositiveInfinity(v))
            return "\u221E";
        if (double.IsNegativeInfinity(v))
            return culture.NumberFormat.NegativeSign + "\u221E";

        bool negative = double.IsNegative(v);
        long bits = BitConverter.DoubleToInt64Bits(v);
        int exp = (int)((bits >> 52) & 0x7FFL);
        long sig = exp == 0 ? (bits & 0xFFFFFFFFFFFFFL) << 1 : (bits & 0xFFFFFFFFFFFFFL) | (1L << 52);
        exp -= 1075;
        if (sig == 0)
            return FormatExactScaled(BigInteger.Zero, 0, negative, pattern, culture, maxFracDigits);

        while ((sig & 1L) == 0)
        {
            sig >>= 1;
            exp++;
        }

        BigInteger mantissa = new(sig);
        if (exp >= 0)
            return FormatExactScaled(mantissa << exp, 0, negative, pattern, culture, maxFracDigits);
        return FormatExactScaled(mantissa * BigInteger.Pow(5, -exp), exp, negative, pattern, culture, maxFracDigits);
    }

    internal static string Format(Number number, string pattern, int maxFracDigits, CultureInfo culture)
    {
        return number.Value switch
        {
            int i => FormatExactScaled(BigInteger.Abs(i), 0, i < 0, pattern, culture, maxFracDigits),
            long l => FormatExactScaled(BigInteger.Abs(l), 0, l < 0, pattern, culture, maxFracDigits),
            float f => FormatDouble(f, pattern, culture, maxFracDigits),
            double d => FormatDouble(d, pattern, culture, maxFracDigits),
            decimal m => FormatExactScaled(GetDecimalAbsUnscaled(m, out int decScale, out bool decNeg), -decScale, decNeg, pattern, culture, maxFracDigits),
            BigInteger b => FormatExactScaled(BigInteger.Abs(b), 0, b.Sign < 0, pattern, culture, maxFracDigits),
            _ => throw new NotImplementedException(number.Value.GetType().Name),
        };
    }

    private static BigInteger GetDecimalAbsUnscaled(decimal value, out int scale, out bool negative)
    {
        int[] bits = decimal.GetBits(value);
        negative = (bits[3] & unchecked((int)0x80000000)) != 0;
        scale = (bits[3] >> 16) & 0x7F;
        return (new BigInteger((uint)bits[2]) << 64)
            | (new BigInteger((uint)bits[1]) << 32)
            | (uint)bits[0];
    }

    public override string Format(Number number)
    {
        return Format(number, displayFormat, maxFractionDigits, culture);
    }

    public override Number Parse(string v)
    {
        return ParseCore(v, culture, groupingUsed, parseIntegerOnly: false, parseBigDecimal);
    }

    internal static Number ParseCore(string source, CultureInfo culture, bool groupingUsed, bool parseIntegerOnly, bool parseBigDecimal)
    {
        if (source is null)
            throw new NullReferenceException();

        NumberFormatInfo nfi = culture.NumberFormat;
        string minusSign = nfi.NegativeSign;
        string decimalSep = nfi.NumberDecimalSeparator;
        string groupSep = nfi.NumberGroupSeparator;

        if (source.StartsWith("NaN", StringComparison.Ordinal))
            return double.NaN;

        int pos = 0;
        bool isNegative = false;
        if (minusSign.Length > 0 && source.AsSpan(pos).StartsWith(minusSign, StringComparison.Ordinal))
        {
            isNegative = true;
            pos += minusSign.Length;
        }

        if (source.AsSpan(pos).StartsWith("\u221E", StringComparison.Ordinal))
            return isNegative ? double.NegativeInfinity : double.PositiveInfinity;

        StringBuilder digits = new();
        int decimalAt = -1;
        bool sawDecimal = false;
        bool sawDigit = false;
        int exponent = 0;
        bool expOverflow = false;
        bool expNeg = false;

        while (pos < source.Length)
        {
            char c = source[pos];
            if (c >= '0' && c <= '9')
            {
                sawDigit = true;
                digits.Append(c);
                pos++;
            }
            else if (groupingUsed && !sawDecimal && groupSep.Length > 0 && source.AsSpan(pos).StartsWith(groupSep, StringComparison.Ordinal))
            {
                pos += groupSep.Length;
            }
            else if (!sawDecimal && decimalSep.Length > 0 && source.AsSpan(pos).StartsWith(decimalSep, StringComparison.Ordinal))
            {
                if (parseIntegerOnly)
                    break;
                sawDecimal = true;
                decimalAt = digits.Length;
                pos += decimalSep.Length;
            }
            else if (c == 'E' && sawDigit)
            {
                int expPos = pos + 1;
                bool neg = false;
                if (expPos < source.Length && minusSign.Length > 0 && source.AsSpan(expPos).StartsWith(minusSign, StringComparison.Ordinal))
                {
                    neg = true;
                    expPos += minusSign.Length;
                }

                if (expPos < source.Length && source[expPos] >= '0' && source[expPos] <= '9')
                {
                    long expVal = 0;
                    bool overflow = false;
                    while (expPos < source.Length && source[expPos] >= '0' && source[expPos] <= '9')
                    {
                        if (!overflow)
                        {
                            expVal = expVal * 10 + (source[expPos] - '0');
                            if (expVal > 1_000_000_000L)
                            {
                                expVal = 1_000_000_000L;
                                overflow = true;
                            }
                        }
                        expPos++;
                    }
                    expNeg = neg;
                    expOverflow = overflow;
                    exponent = (int)(neg ? -expVal : expVal);
                }
                break;
            }
            else
            {
                break;
            }
        }

        if (!sawDigit)
            throw new ParseException(source, 0);

        if (!sawDecimal)
            decimalAt = digits.Length;

        if (parseBigDecimal)
        {
            int fracDigits = digits.Length - decimalAt;
            long scaleLong = (long)fracDigits - exponent;
            BigInteger unscaled = BigInteger.Parse(digits.ToString(), CultureInfo.InvariantCulture);
            if (unscaled.IsZero)
            {
                if (scaleLong == 0 || expOverflow)
                    return BigInteger.Zero;
                if (scaleLong > 0 && scaleLong <= 28)
                    return new decimal(0, 0, 0, false, (byte)scaleLong);
                return BigInteger.Zero;
            }

            if (scaleLong == 0)
                return isNegative ? -unscaled : unscaled;

            if (scaleLong > 0 && scaleLong <= 28 && unscaled <= MaxDecimalUnscaled)
            {
                byte[] bytes = unscaled.ToByteArray(isUnsigned: true, isBigEndian: false);
                Span<byte> buf = stackalloc byte[12];
                bytes.CopyTo(buf);
                int lo = BitConverter.ToInt32(buf[0..4]);
                int mid = BitConverter.ToInt32(buf[4..8]);
                int hi = BitConverter.ToInt32(buf[8..12]);
                return new decimal(lo, mid, hi, isNegative, (byte)scaleLong);
            }

            if (scaleLong < 0 && -scaleLong <= 10_000)
            {
                BigInteger scaled = unscaled * BigInteger.Pow(10, (int)-scaleLong);
                return isNegative ? -scaled : scaled;
            }

            if (scaleLong > 28)
            {
                string dblText = (isNegative ? "-" : "") + digits + "E" + (exponent - fracDigits).ToString(CultureInfo.InvariantCulture);
                return double.Parse(dblText, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            return isNegative ? double.NegativeInfinity : double.PositiveInfinity;
        }

        int start = 0;
        while (start < digits.Length && digits[start] == '0')
            start++;

        int end = digits.Length;
        while (end > start && digits[end - 1] == '0')
            end--;

        int count = end - start;
        if (count == 0)
            return (isNegative && !parseIntegerOnly) ? (Number)(-0.0) : (Number)0L;

        long adjustedDecimalAt = (long)decimalAt - start + exponent;
        if (!expOverflow && adjustedDecimalAt >= count && adjustedDecimalAt <= 19)
        {
            ulong mag = 0;
            bool fits = true;
            ulong limit = isNegative ? 9223372036854775808UL : (ulong)long.MaxValue;
            for (int i = 0; i < (int)adjustedDecimalAt; i++)
            {
                uint d = (i < count) ? (uint)(digits[start + i] - '0') : 0u;
                if (mag > (limit - d) / 10UL)
                {
                    fits = false;
                    break;
                }
                mag = mag * 10UL + d;
            }

            if (fits)
            {
                if (isNegative)
                    return mag == 9223372036854775808UL ? long.MinValue : -(long)mag;
                return (long)mag;
            }
        }

        if (expOverflow)
            return expNeg ? (isNegative ? (Number)(-0.0) : (Number)0.0) : (isNegative ? double.NegativeInfinity : double.PositiveInfinity);
        if (adjustedDecimalAt > 310)
            return isNegative ? double.NegativeInfinity : double.PositiveInfinity;
        if (adjustedDecimalAt < -326)
            return isNegative ? -0.0 : 0.0;

        string sig = digits.ToString(start, count);
        long pow10 = adjustedDecimalAt - count;
        string canonical = (isNegative ? "-" : "") + sig + "E" + pow10.ToString(CultureInfo.InvariantCulture);
        return double.Parse(canonical, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public void SetParseBigDecimal(bool v)
    {
        this.parseBigDecimal = v;
    }

    public override bool Equals(object? obj)
    {
        return obj is DecimalFormat other
            && format == other.format
            && parseBigDecimal == other.parseBigDecimal
            && Equals(culture, other.culture);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), format, culture, parseBigDecimal);
    }
}
