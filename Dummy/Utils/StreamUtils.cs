using J2N.Globalization;
using J2N.IO;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace J2N;

public static class StreamUtils
{
    public static void Println(this TextWriter stream, string val)
    {
        stream.WriteLine(val);
    }
    public static void Println(this TextWriter stream, object val)
    {
        stream.WriteLine(val.ToString());
    }
    public static void Println(this TextWriter stream, int val)
    {
        stream.WriteLine(val);
    }
    public static void Println(this Stream stream, string val)
    {
        stream.Write(Encoding.UTF8.GetBytes((val ?? "null") + Environment.NewLine));
        stream.Flush();
    }
    public static void Println(this Stream stream)
    {
        stream.Write(Encoding.UTF8.GetBytes(Environment.NewLine));
        stream.Flush();
    }
    public static void Println(this TextWriter stream)
    {
        stream.WriteLine();
    }
    public static string ToString(this MemoryStream stream, Encoding enc)
    {
        return enc.GetString(stream.ToArray());
    }
    public static long Skip(this Stream stream, long toSkip)
    {
        var buffer = new byte[Math.Min(8192, Math.Max(0, toSkip))];
        long skipped = 0;
        while (skipped < toSkip)
        {
            int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, toSkip - skipped));
            if (read == 0)
                break;
            skipped += read;
        }
        return skipped;
    }
    public static void Printf(this Stream stream, string val, params object[] args)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(FormatJava(CultureInfo.CurrentCulture, val, args));
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }
    public static void Printf(this Stream stream, IFormatProvider loc, string val, params object[] args)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(FormatJava(loc, val, args));
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }
    public static void Printf(this TextWriter stream, CultureInfo loc, string val, params object[] args)
    {
        stream.Write(FormatJava(loc, val, args));
    }
    public static void Printf(this TextWriter stream, string val, params object[] args)
    {
        stream.Write(FormatJava(CultureInfo.CurrentCulture, val, args));
    }
    public static void Print(this Stream stream, string val)
    {
        throw new NotImplementedException();
    }
    public static void Write(this Stream stream, int val)
    {
        stream.WriteByte((byte)val);
    }
    public static void Mark(this Stream stream, int readlimit)
    {
        throw new NotImplementedException();
    }
    public static void Reset(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static byte[] ReadNBytes(this Stream stream, int count)
    {
        var res = new byte[count];
        int read = stream.ReadAtLeast(res, count, throwOnEndOfStream: false);
        return res[..read];
    }
    public static bool MarkSupported(this Stream stream)
    {
        throw new NotImplementedException();
    }
    public static void Print(this TextWriter stream, string val)
    {
        stream.Write(val);
    }
    public static void Print(this TextWriter stream, int val)
    {
        stream.Print(val.ToString(CultureInfo.InvariantCulture));
    }
    public static void Format(this TextWriter stream, CultureInfo info, string val, params object[] args)
    {
        stream.Write(FormatJava(info, val, args));
    }

    private static string FormatJava(IFormatProvider? provider, string format, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(format);
        var culture = provider ?? CultureInfo.CurrentCulture;
        var sb = new StringBuilder(format.Length + 16);
        int nextArg = 0;
        int lastArg = -1;
        int i = 0;
        while (i < format.Length)
        {
            int pct = format.IndexOf('%', i);
            if (pct < 0)
            {
                sb.Append(format, i, format.Length - i);
                break;
            }
            sb.Append(format, i, pct - i);
            int p = pct + 1;
            if (p >= format.Length)
                throw new FormatException($"Trailing '%' in format string: {format}");

            int explicitIndex = -1;
            bool reuseLast = false;
            if (format[p] == '<')
            {
                reuseLast = true;
                p++;
            }
            else
            {
                int digitEnd = p;
                while (digitEnd < format.Length && format[digitEnd] >= '0' && format[digitEnd] <= '9')
                    digitEnd++;
                if (digitEnd > p && digitEnd < format.Length && format[digitEnd] == '$')
                {
                    explicitIndex = int.Parse(format.AsSpan(p, digitEnd - p), CultureInfo.InvariantCulture) - 1;
                    p = digitEnd + 1;
                }
            }

            bool leftAlign = false, alwaysSign = false, spaceSign = false, zeroPad = false, grouping = false, parenNeg = false, altForm = false;
            while (p < format.Length)
            {
                switch (format[p])
                {
                    case '-': leftAlign = true; p++; continue;
                    case '+': alwaysSign = true; p++; continue;
                    case ' ': spaceSign = true; p++; continue;
                    case '0': zeroPad = true; p++; continue;
                    case ',': grouping = true; p++; continue;
                    case '(': parenNeg = true; p++; continue;
                    case '#': altForm = true; p++; continue;
                }
                break;
            }

            int width = -1;
            if (p < format.Length && format[p] >= '0' && format[p] <= '9')
            {
                int ws = p;
                while (p < format.Length && format[p] >= '0' && format[p] <= '9')
                    p++;
                width = int.Parse(format.AsSpan(ws, p - ws), CultureInfo.InvariantCulture);
            }

            int precision = -1;
            if (p < format.Length && format[p] == '.')
            {
                p++;
                int ps = p;
                while (p < format.Length && format[p] >= '0' && format[p] <= '9')
                    p++;
                if (p == ps)
                    throw new FormatException($"Missing precision in format string: {format}");
                precision = int.Parse(format.AsSpan(ps, p - ps), CultureInfo.InvariantCulture);
            }

            if (p >= format.Length)
                throw new FormatException($"Incomplete format specifier in: {format}");

            char conv = format[p++];
            if (conv == '%')
            {
                sb.Append('%');
                i = p;
                continue;
            }
            if (conv == 'n')
            {
                sb.Append(Environment.NewLine);
                i = p;
                continue;
            }

            int argIdx = reuseLast ? lastArg : explicitIndex >= 0 ? explicitIndex : nextArg++;
            if (argIdx < 0 || argIdx >= args.Length)
                throw new FormatException($"Argument index {argIdx} out of bounds for format: {format}");
            lastArg = argIdx;
            object? raw = args[argIdx];
            if (raw is DummyNumber dn)
                raw = dn.Value;

            bool upper = char.IsUpper(conv);
            char lower = char.ToLowerInvariant(conv);
            string formatted;
            string prefix = "";
            string suffix = "";
            bool numeric = false;

            if (lower == 'b')
            {
                formatted = raw switch
                {
                    null => "false",
                    bool b => b ? "true" : "false",
                    _ => "true",
                };
                if (upper)
                    formatted = formatted.ToUpperInvariant();
            }
            else if (lower == 's')
            {
                formatted = raw is null ? "null" : raw is bool b ? JavaText.Format(b) : Convert.ToString(raw, culture) ?? "null";
                if (precision >= 0 && formatted.Length > precision)
                    formatted = formatted.Substring(0, precision);
                if (upper)
                    formatted = formatted.ToUpperInvariant();
            }
            else if (raw is null)
            {
                formatted = upper ? "NULL" : "null";
            }
            else if (lower == 'c')
            {
                int cp = raw switch
                {
                    char ch => ch,
                    sbyte sbv => sbv,
                    byte bv => bv,
                    short sv => sv,
                    ushort usv => usv,
                    int iv => iv,
                    _ => Convert.ToInt32(raw, CultureInfo.InvariantCulture),
                };
                formatted = char.ConvertFromUtf32(cp);
                if (upper)
                    formatted = formatted.ToUpper(culture is CultureInfo ci ? ci : CultureInfo.InvariantCulture);
            }
            else if (lower == 'd')
            {
                numeric = true;
                bool neg;
                string digits;
                if (raw is System.Numerics.BigInteger bi)
                {
                    neg = bi.Sign < 0;
                    var abs = neg ? System.Numerics.BigInteger.Negate(bi) : bi;
                    digits = abs.ToString(grouping ? "N0" : "D", culture);
                }
                else
                {
                    long val = raw switch
                    {
                        sbyte v => v,
                        byte v => v,
                        short v => v,
                        ushort v => v,
                        int v => v,
                        uint v => v,
                        long v => v,
                        ulong v => unchecked((long)v),
                        J2N.Numerics.Number jn => jn.ToInt64(),
                        _ => Convert.ToInt64(raw, CultureInfo.InvariantCulture),
                    };
                    if (raw is ulong ul)
                    {
                        neg = false;
                        digits = ul.ToString(grouping ? "N0" : "D", culture);
                    }
                    else
                    {
                        neg = val < 0;
                        ulong abs = neg ? unchecked((ulong)(-val)) : (ulong)val;
                        digits = abs.ToString(grouping ? "N0" : "D", culture);
                    }
                }
                if (neg)
                {
                    prefix = parenNeg ? "(" : "-";
                    suffix = parenNeg ? ")" : "";
                }
                else if (alwaysSign)
                {
                    prefix = "+";
                }
                else if (spaceSign)
                {
                    prefix = " ";
                }
                formatted = digits;
            }
            else if (lower == 'o' || lower == 'x')
            {
                numeric = true;
                int b = lower == 'o' ? 8 : 16;
                string digits;
                if (raw is System.Numerics.BigInteger bi)
                {
                    bool neg = bi.Sign < 0;
                    var abs = neg ? System.Numerics.BigInteger.Negate(bi) : bi;
                    if (neg)
                        prefix = "-";
                    if (lower == 'x')
                        digits = abs.ToString(upper ? "X" : "x", CultureInfo.InvariantCulture).TrimStart('0');
                    else
                        digits = ToOctal(abs);
                    if (digits.Length == 0)
                        digits = "0";
                }
                else
                {
                    ulong uval = raw switch
                    {
                        sbyte v => (byte)v,
                        byte v => v,
                        short v => (ushort)v,
                        ushort v => v,
                        int v => (uint)v,
                        uint v => v,
                        long v => (ulong)v,
                        ulong v => v,
                        J2N.Numerics.Number jn => (ulong)jn.ToInt64(),
                        _ => (ulong)Convert.ToInt64(raw, CultureInfo.InvariantCulture),
                    };
                    digits = Convert.ToString(unchecked((long)uval), b);
                    if (upper)
                        digits = digits.ToUpperInvariant();
                }
                if (altForm)
                {
                    if (lower == 'x')
                        prefix += upper ? "0X" : "0x";
                    else if (!digits.StartsWith('0'))
                        prefix += "0";
                }
                formatted = digits;
            }
            else if (lower == 'f' || lower == 'e' || lower == 'g')
            {
                numeric = true;
                double dval = raw switch
                {
                    float fv => fv,
                    double dv => dv,
                    decimal mv => (double)mv,
                    J2N.Numerics.Number jn => jn.ToDouble(),
                    _ => Convert.ToDouble(raw, CultureInfo.InvariantCulture),
                };
                if (double.IsNaN(dval))
                {
                    formatted = "NaN";
                    numeric = false;
                }
                else if (double.IsInfinity(dval))
                {
                    bool neg = double.IsNegativeInfinity(dval);
                    prefix = neg ? (parenNeg ? "(" : "-") : alwaysSign ? "+" : spaceSign ? " " : "";
                    suffix = neg && parenNeg ? ")" : "";
                    formatted = "Infinity";
                    numeric = false;
                }
                else
                {
                    bool neg = double.IsNegative(dval);
                    double abs = Math.Abs(dval);
                    int prec = precision >= 0 ? precision : 6;
                    if (lower == 'g' && prec == 0)
                        prec = 1;
                    string spec = lower switch
                    {
                        'f' => (grouping ? "N" : "F") + prec.ToString(CultureInfo.InvariantCulture),
                        'e' => (upper ? "E" : "e") + prec.ToString(CultureInfo.InvariantCulture),
                        _ => (upper ? "G" : "g") + prec.ToString(CultureInfo.InvariantCulture),
                    };
                    string numStr = abs.ToString(spec, culture);
                    if (lower == 'e')
                    {
                        int ei = numStr.IndexOf(upper ? 'E' : 'e');
                        if (ei >= 0 && numStr.Length - ei == 5 && numStr[ei + 2] == '0')
                            numStr = numStr.Remove(ei + 2, 1);
                    }
                    if (altForm && lower == 'f' && prec == 0)
                    {
                        var nfi = NumberFormatInfo.GetInstance(culture);
                        if (!numStr.Contains(nfi.NumberDecimalSeparator, StringComparison.Ordinal))
                            numStr += nfi.NumberDecimalSeparator;
                    }
                    if (neg)
                    {
                        prefix = parenNeg ? "(" : "-";
                        suffix = parenNeg ? ")" : "";
                    }
                    else if (alwaysSign)
                    {
                        prefix = "+";
                    }
                    else if (spaceSign)
                    {
                        prefix = " ";
                    }
                    formatted = numStr;
                }
            }
            else
            {
                throw new FormatException($"Unsupported format conversion '%{conv}' in: {format}");
            }

            int contentLen = prefix.Length + formatted.Length + suffix.Length;
            int pad = width > contentLen ? width - contentLen : 0;
            if (leftAlign)
            {
                sb.Append(prefix).Append(formatted).Append(suffix);
                if (pad > 0)
                    sb.Append(' ', pad);
            }
            else if (zeroPad && numeric)
            {
                sb.Append(prefix);
                if (pad > 0)
                    sb.Append('0', pad);
                sb.Append(formatted).Append(suffix);
            }
            else
            {
                if (pad > 0)
                    sb.Append(' ', pad);
                sb.Append(prefix).Append(formatted).Append(suffix);
            }
            i = p;
        }
        return sb.ToString();
    }

    private static string ToOctal(System.Numerics.BigInteger value)
    {
        if (value.IsZero)
            return "0";
        var sb = new StringBuilder();
        var v = value;
        while (!v.IsZero)
        {
            v = System.Numerics.BigInteger.DivRem(v, 8, out var rem);
            sb.Append((char)('0' + (int)rem));
        }
        for (int a = 0, b = sb.Length - 1; a < b; a++, b--)
            (sb[a], sb[b]) = (sb[b], sb[a]);
        return sb.ToString();
    }
    public static long ReadVLong(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static int ReadVInt(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static byte ReadByte(this TextReader stream)
    {
        throw new NotImplementedException();
    }
    public static List<string> Lines(this TextReader stream)
    {
        var result = new List<string>();
        string line = null;
        while((line = stream.ReadLine()) != null)
        {
            result.Add(line);
        }
        return result;
    }
    public static int Read(this Stream stream)
    {
        return stream.ReadByte();
    }
    public static int Available(this Stream stream)
    {
        return (int)stream.Length;
    }
    public static StreamWriter WithFlush(this StreamWriter stream)
    {
        stream.AutoFlush = true;
        return stream;
    }
    public static long ReadLong(this DataInputStream stream)
    {
        // DataInputStream.ReadInt64 is big-endian, as in Java, and throws at end of stream.
        return stream.ReadInt64();
    }
    public static void TransferTo(this TextReader src, TextWriter dst)
    {
        dst.Write(src.ReadToEnd());
    }
}
