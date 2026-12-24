using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Support;
using Calendar = Lucene.Support.Calendar;

namespace SupportCheck;

internal static class Group4TextsTime
{
    public static void Run(CheckOut @out)
    {
        CheckMatcherRegex(@out);
        CheckStringUtilsFormat(@out);
        CheckDecimalNumberFormat(@out);
        CheckDateCalendar(@out);
        CheckDurationTimeUnit(@out);
        CheckBreakIterator(@out);
    }

    public static void BenchHotPaths()
    {
        string ascii = "the quick brown fox jumps over the lazy dog 0123456789 ";
        string mixed = "a\uD83D\uDE00b\u0130c\u00DFd \u00A0 e\u3000f ";
        byte[] asciiBytes = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(ascii, 20)));
        byte[] nonAsciiBytes = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("héllo wörld ", 20)));
        string longMixed = string.Concat(Enumerable.Repeat(mixed, 40));
        string ws = "  \t\n  hello world  \r\n\u3000  ";
        string csv = "a,b,c,d,e,f,g,,,";
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        long sink = 0;

        long Measure(Action fn, int warmup, int iters)
        {
            for (int i = 0; i < warmup; i++) fn();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iters; i++) fn();
            return sw.ElapsedMilliseconds;
        }

        long codePointsMs = Measure(() => { foreach (int cp in longMixed.CodePoints()) sink += cp; }, 200, 10_000);
        long caseMs = Measure(() => { sink += longMixed.ToLowerCase(tr).Length + longMixed.ToUpperCase(CultureInfo.InvariantCulture).Length; }, 200, 5_000);
        long splitRxMs = Measure(() => { sink += csv.SplitRegex(",").Length; }, 200, 20_000);
        long splitLitMs = Measure(() => { sink += csv.SplitJava(",").Length; }, 200, 20_000);
        long stripMs = Measure(() => { sink += ws.Strip().Length + (ws.IsBlank() ? 1 : 0); }, 200, 200_000);
        long repeatMs = Measure(() => { sink += "abc".Repeat(20).Length; }, 200, 50_000);
        long plainAsciiMs = Measure(() => { sink += TextUtils.PlainText(asciiBytes)?.Length ?? 0; }, 200, 50_000);
        long plainNonAsciiMs = Measure(() => { sink += TextUtils.PlainText(nonAsciiBytes)?.Length ?? 0; }, 200, 50_000);
        long regionMs = Measure(() => { sink += ascii.RegionMatches(10, "brown fox", 0, 9, StringComparison.Ordinal) ? 1 : 0; }, 200, 500_000);
        var sb = new StringBuilder();
        long appendCpMs = Measure(() => { sb.Clear(); for (int i = 0; i < 64; i++) sb.AppendCodePoint(i % 2 == 0 ? 'a' : 0x1F600); sink += sb.Length; }, 200, 20_000);
        var revSb = new StringBuilder(longMixed);
        long reverseMs = Measure(() => { revSb.Reverse(); sink += revSb.Length; }, 200, 5_000);

        Console.WriteLine($"StringUtils: codePoints={codePointsMs}ms case={caseMs}ms splitRx={splitRxMs}ms splitLit={splitLitMs}ms stripBlank={stripMs}ms repeat={repeatMs}ms");
        Console.WriteLine($"TextUtils: plainAscii={plainAsciiMs}ms plainNonAscii={plainNonAsciiMs}ms region={regionMs}ms appendCp={appendCpMs}ms reverse={reverseMs}ms (sink={sink})");
    }

    private static string FmtArr(string[] arr) => "[" + string.Join('|', arr) + "]";

    private static string FmtPrintf(CultureInfo loc, string fmt, params object?[] args)
    {
        using var sw = new StringWriter(loc);
        sw.Printf(loc, fmt, args!);
        return sw.ToString().Replace("\r\n", "\\n", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static void CheckMatcherRegex(CheckOut @out)
    {
        @out.Section("MatcherRegex");

        @out.Line("matches.alt", new Regex("a|ab").Matcher("ab").Matches());
        @out.Line("matches.lazy", new Regex("a+?").Matcher("aaa").Matches());
        @out.Line("matches.partial", new Regex("bc").Matcher("abcd").Matches());
        @out.Line("matches.full", new Regex("abcd").Matcher("abcd").Matches());
        @out.Line("matches.empty", new Regex("").Matcher("").Matches());
        @out.Line("matches.nlFail", new Regex("a.b").Matcher("a\nb").Matches());
        @out.Line("matches.str", "123".Matches("\\d+"));
        @out.Line("matches.strPart", "x123".Matches("\\d+"));
        @out.Line("matches.cs", "01\\d+".Matches(CharBuffer.Wrap(new StringBuilder("0199"))));
        @out.Line("pattern.str", new Regex("ab+c").Pattern());
        @out.Count(10);

        Matcher m = new Regex("(a)(b)?").Matcher("ab a ");
        @out.Line("groupCount", m.GroupCount());
        @out.Line("beforeMatch.group", @out.Catch(() => m.Group()));
        @out.Line("beforeMatch.start", @out.Catch(() => m.Start()));
        @out.Line("beforeMatch.end", @out.Catch(() => m.End()));
        var trace = new StringBuilder();
        while (m.Find())
        {
            trace.Append(m.Start()).Append('-').Append(m.End()).Append(':').Append(m.Group())
                 .Append('(').Append(m.Start(1)).Append(',').Append(m.End(1)).Append(',').Append(m.Group(1))
                 .Append(';').Append(m.Start(2)).Append(',').Append(m.End(2)).Append(',').Append(m.Group(2) ?? "null").Append(")|");
            @out.Count();
        }
        @out.Line("find.optGroups", trace.ToString());
        @out.Line("group.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.Group(3); }));
        @out.Line("start.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.Start(-1); }));
        @out.Line("end.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.End(3); }));

        Matcher zm = new Regex("a*").Matcher("aba");
        var zt = new StringBuilder();
        while (zm.Find())
        {
            zt.Append(zm.Start()).Append('-').Append(zm.End()).Append(':').Append(zm.Group()).Append('|');
            @out.Count();
        }
        @out.Line("find.zeroLen", zt.ToString());

        Matcher ze = new Regex("a*").Matcher("");
        var zet = new StringBuilder();
        while (ze.Find())
        {
            zet.Append(ze.Start()).Append('-').Append(ze.End()).Append('|');
            @out.Count();
        }
        @out.Line("find.zeroEmpty", zet.ToString());

        Matcher mr = new Regex("(?<word>[a-z]+)(\\d+)?").Matcher("foo12 bar baz3");
        var sb = new StringBuilder();
        while (mr.Find())
        {
            mr.AppendReplacement(sb, "[$0|${word}|$2|\\$\\\\]");
            @out.Count();
        }
        mr.AppendTail(sb);
        @out.Line("appendRepl", sb.ToString());

        Matcher mr12 = new Regex("(x)").Matcher("x");
        mr12.Find();
        var sb12 = new StringBuilder();
        mr12.AppendReplacement(sb12, "$12");
        mr12.AppendTail(sb12);
        @out.Line("appendRepl.multiDigit", sb12.ToString());
        @out.Line("appendRepl.badGroup", @out.Catch(() =>
        {
            Matcher mb = new Regex("(x)").Matcher("x");
            mb.Find();
            mb.AppendReplacement(new StringBuilder(), "$9");
        }));
        @out.Line("appendRepl.trailSlash", @out.Catch(() =>
        {
            Matcher mb = new Regex("(x)").Matcher("x");
            mb.Find();
            mb.AppendReplacement(new StringBuilder(), "abc\\");
        }));
        @out.Line("appendRepl.trailDollar", @out.Catch(() =>
        {
            Matcher mb = new Regex("(x)").Matcher("x");
            mb.Find();
            mb.AppendReplacement(new StringBuilder(), "abc$");
        }));

        @out.Line("replaceAll", new Regex("\\d+").Matcher("a1b22c333").ReplaceAll("#$0#"));
        @out.Line("replaceFirst", new Regex("\\d+").Matcher("a1b22c333").ReplaceFirst("#$0#"));

        var mut = new StringBuilder("abc");
        Matcher mm = new Regex("b+").Matcher(mut);
        @out.Line("resetSb.before", mm.Find());
        mut.Clear();
        mut.Append("bbb");
        mm.Reset();
        @out.Line("resetSb.after", mm.Find().ToString().ToLowerInvariant() + ":" + mm.Group());
        mm.Reset("xyz");
        @out.Line("resetStr", mm.Find());
        mm.Reset(new StringBuilder("bb"));
        @out.Line("resetSbArg", mm.Find().ToString().ToLowerInvariant() + ":" + mm.Group());
        @out.Count(6);

        @out.EndSection("MatcherRegex");
    }

    private static void CheckStringUtilsFormat(CheckOut @out)
    {
        @out.Section("StringUtilsFormat");
        var root = Locale.ROOT;
        var us = Locale.US;
        var tr = CultureInfo.GetCultureInfo("tr-TR");

        string[][] eqPairs =
        [
            ["abc", "ABC"], ["Straße", "STRASSE"], ["ß", "ss"],
            ["\u0130", "i"], ["\u0131", "I"], ["k", "\u212A"], ["ab", "abc"],
        ];
        foreach (string[] p in eqPairs)
        {
            @out.Mix(p[0].EqualsIgnoreCase(p[1]));
            @out.Count();
        }
        @out.DigestLine("eqIgnoreCase");

        string[] caseSamples = ["HELLO", "hello", "I", "i", "\u0130", "\u0131", "ß", "Σ", "ΣΑ", "ΑΟΣ", "İSTANBUL", "istanbul"];
        foreach (CultureInfo loc in new[] { root, us, tr })
        {
            foreach (string s in caseSamples)
            {
                @out.Mix(s.ToLowerCase(loc));
                @out.Mix(s.ToUpperCase(loc));
                @out.Count(2);
            }
        }
        @out.DigestLine("case.locales");

        @out.Line("str.replaceAll", "a1b2c".ReplaceAll("\\d", "[$0]"));
        @out.Line("str.replaceFirst", "a1b2c".ReplaceFirst("\\d", "[$0]"));
        @out.Count(2);

        @out.Line("splitRx.capGroup", FmtArr("a,b,c".SplitRegex("(,)")));
        @out.Line("splitRx.trail", FmtArr(",a,,".SplitRegex(",")));
        @out.Line("splitRx.allDelim", FmtArr(",,,".SplitRegex(",")));
        @out.Line("splitRx.empty", FmtArr("".SplitRegex(",")));
        @out.Line("splitRx.noMatch", FmtArr("abc".SplitRegex(",")));
        @out.Line("splitRx.emptyRx", FmtArr("abc".SplitRegex("")));
        @out.Line("splitRx.emptyBoth", FmtArr("".SplitRegex("")));
        @out.Count(7);

        @out.Line("splitLit.trail", FmtArr(",a,,".SplitJava(",")));
        @out.Line("splitLit.allDelim", FmtArr(",,,".SplitJava(",")));
        @out.Line("splitLit.empty", FmtArr("".SplitJava(",")));
        @out.Line("splitLit.noMatch", FmtArr("abc".SplitJava(",")));
        @out.Line("splitLit.emptySep", FmtArr("abc".SplitJava("")));
        @out.Count(5);

        string[] cpInputs = ["", "abc", "a\uD83D\uDE00b", "\uD83D", "\uDE00", "\uD83Da\uDE00", "\uD83D\uD83D\uDE00"];
        foreach (string s in cpInputs)
        {
            try
            {
                int[] cps = s.CodePoints().ToArray();
                @out.Mix(cps.Length);
                foreach (int cp in cps) @out.Mix(cp);
            }
            catch (Exception e)
            {
                @out.Mix(CheckOut.TagException(e));
            }
            @out.Count();
        }
        @out.DigestLine("codePoints");

        char[] dst = new char[8];
        "abcdef".GetChars(1, 4, dst, 2);
        @out.Line("getChars.str", new string(dst, 2, 3));
        @out.Line("getChars.strNeg", @out.Catch(() => "abc".GetChars(-1, 1, dst, 0)));
        @out.Line("getChars.strSwap", @out.Catch(() => "abc".GetChars(2, 1, dst, 0)));
        @out.Line("getChars.strOob", @out.Catch(() => "abc".GetChars(0, 4, dst, 0)));
        @out.Line("getChars.strNull", @out.Catch(() => "abc".GetChars(0, 1, null!, 0)));
        var sb0 = new StringBuilder("abcdef");
        sb0.GetChars(1, 4, dst, 0);
        @out.Line("getChars.sb", new string(dst, 0, 3));
        @out.Line("getChars.sbOob", @out.Catch(() => sb0.GetChars(0, 7, dst, 0)));
        @out.Count(2);

        string[] wsSamples =
        [
            "", " ", "\t\n\r\u000B\f", "\u001C\u001D\u001E\u001F",
            "\u00A0", "\u2007", "\u202F", "\u2000\u200A", "\u3000",
            " \u00A0hi\u3000 ", "\u001Chi\u001F",
        ];
        foreach (string s in wsSamples)
        {
            @out.Mix(s.Strip());
            @out.Mix(s.IsBlank());
            @out.Count(2);
        }
        @out.DigestLine("stripBlank");

        @out.Line("repeat.0", "ab".Repeat(0));
        @out.Line("repeat.1", "ab".Repeat(1));
        @out.Line("repeat.4", "ab".Repeat(4));
        @out.Line("repeat.empty", "".Repeat(5));
        @out.Line("repeat.neg", @out.Catch(() => "a".Repeat(-1)));
        @out.Line("substr", "abcdef".SubstringFromTo(2, 5));
        @out.Line("sb.substr", new StringBuilder("abcdef").Substring(2, 5));
        @out.Line("sb.substrSwap", @out.Catch(() => new StringBuilder("abc").Substring(2, 1)));
        @out.Line("sb.delAtEnd", @out.Catch(() => new StringBuilder("abc").DeleteCharAt(3)));
        @out.Line("sb.setAtEnd", @out.Catch(() => new StringBuilder("abc").SetCharAt(3, 'x')));
        @out.Line("enc.utf8", Encoding.UTF8.Name());
        @out.Count(7);

        @out.Line("fmt.sFloat", FmtPrintf(root, "%s|%s|%s|%s", 3.0, -0.0, double.NaN, double.PositiveInfinity));
        @out.Line("fmt.sBool", FmtPrintf(root, "%s|%S|%b|%B|%b", true, false, null, "x", false));
        @out.Line("fmt.c", FmtPrintf(root, "%c|%C", 'a', 0x1F600));
        @out.Line("fmt.d", FmtPrintf(root, "%d|%+d|% d|%05d|%-5d|%(d|%,d", 42, 42, 42, -7, 7, -42, 1234567));
        @out.Line("fmt.ox", FmtPrintf(root, "%o|%#o|%x|%X|%#x|%#X", 255, 255, 255, 255, 255, 0));
        @out.Line("fmt.dBig", FmtPrintf(root, "%d|%x|%o", BigInteger.Parse("-123456789012345678901234", CultureInfo.InvariantCulture), new BigInteger(255), new BigInteger(64)));
        @out.Line("fmt.f", FmtPrintf(root, "%.2f|%+.0f|%#.0f|%,.2f|%(f|%08.2f", 3.14159, 3.0, 3.0, 1234.5, -1.25, -1.25));
        @out.Line("fmt.e", FmtPrintf(root, "%.2e|%.2E|%.3e", 1.234e-5, 1.234e105, 0.0));
        @out.Line("fmt.g", FmtPrintf(root, "%g|%G|%.3g|%.2g|%.2g", 1234.5, 1.23e-5, 12345.0, 0.000123, 0.0));
        @out.Line("fmt.idx", FmtPrintf(root, "%2$s-%1$d-%<d-%%", 7, "hi"));
        @out.Line("fmt.us", FmtPrintf(us, "%,.2f|%,d", 12345.678, 9876543));
        string nlFmt = FmtPrintf(root, "a%nb");
        @out.Line("fmt.n", nlFmt == "a" + Environment.NewLine.Replace("\n", "\\n").Replace("\r", "\\r") + "b" ? "OK" : "DIFF:" + nlFmt);
        @out.Count(12);

        var rng = new Rng(0x4141_0001L);
        double[] dBorders =
        [
            0.0, -0.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity,
            double.Epsilon, double.MaxValue, BitConverter.Int64BitsToDouble(0x0010000000000000L),
            1e-4, 1e-3, 9.999999e6, 1e7, 3.0, -1.5e-7, 0.1, 0.3, 1.0 / 3.0,
        ];
        foreach (double d in dBorders)
        {
            @out.Mix(JavaText.Format(d));
            @out.Count();
        }
        float[] fBorders =
        [
            0.0f, -0.0f, float.NaN, float.PositiveInfinity, float.NegativeInfinity,
            float.Epsilon, float.MaxValue, BitConverter.Int32BitsToSingle(0x00800000),
            1e-4f, 1e-3f, 9999999.0f, 1e7f, 3.0f, -1.5e-7f, 0.1f,
        ];
        foreach (float f in fBorders)
        {
            @out.Mix(JavaText.Format(f));
            @out.Count();
        }
        for (int i = 0; i < 2500; i++)
        {
            double d = BitConverter.Int64BitsToDouble(rng.NextLong());
            @out.Mix(JavaText.Format(d));
            float f = BitConverter.Int32BitsToSingle(rng.NextInt());
            @out.Mix(JavaText.Format(f));
            @out.Count(2);
        }
        @out.DigestLine("javaText");

        @out.Line("jt.int", JavaText.Format(5));
        @out.Line("jt.intMin", JavaText.Format(int.MinValue));
        @out.Line("jt.long", JavaText.Format(1024L));
        @out.Line("jt.longMin", JavaText.Format(long.MinValue));
        @out.Line("jt.longMax", JavaText.Format(long.MaxValue));
        @out.Line("jt.short", JavaText.Format((short)-123));
        @out.Line("jt.byte", JavaText.Format((byte)5));
        @out.Line("jt.sbyte", JavaText.Format((sbyte)-5));
        @out.Line("jt.char", JavaText.Format('a'));
        @out.Line("jt.charUni", JavaText.Format('\u03B1'));
        @out.Line("jt.bool", JavaText.Format(true));
        @out.Line("jt.boxedInt", JavaText.Format((object)5));
        @out.Line("jt.boxedChar", JavaText.Format((object)'a'));
        @out.Line("jt.null", JavaText.Format(null));
        @out.Count(14);

        @out.EndSection("StringUtilsFormat");
    }

    private static void CheckDecimalNumberFormat(CheckOut @out)
    {
        @out.Section("DecimalNumberFormat");
        var root = Locale.ROOT;
        var us = Locale.US;
        DecimalFormatSymbols rootSym = DecimalFormatSymbols.GetInstance(root);

        string[] patterns = ["000000", "00000000000000000000", "0.00", "#,##0.##", "0.###"];
        foreach (string pat in patterns)
        {
            var df = new DecimalFormat(pat, rootSym);
            int[] ints = [0, 1, -1, 42, 1234567];
            foreach (int v in ints)
            {
                @out.Mix(df.Format(v));
                @out.Count();
            }
            double[] dbls = [0.0, -0.0, 0.5, 1.5, 2.5, 3.5, -2.5, 1.235, 1234.56, double.NaN, double.PositiveInfinity, double.NegativeInfinity];
            foreach (double d in dbls)
            {
                @out.Mix(df.Format(d));
                @out.Count();
            }
            @out.Mix(df.Format((Number)BigInteger.Parse("12345678901234567890", CultureInfo.InvariantCulture)));
            @out.Count();
        }
        @out.DigestLine("df.format");

        var dfP = new DecimalFormat("00000000000000000000", rootSym);
        dfP.SetParseBigDecimal(true);
        @out.Line("df.parseBD", @out.CatchVal(() => ((BigDecimal)dfP.Parse("00000000000000000042")).ToBigIntegerExact(), bi => bi.ToString(CultureInfo.InvariantCulture)));
        @out.Line("df.parseBDNeg", @out.CatchVal(() => ((BigDecimal)dfP.Parse("-00000000000000000042")).ToBigIntegerExact(), bi => bi.ToString(CultureInfo.InvariantCulture)));
        @out.Line("df.parseBDBig", @out.CatchVal(() => ((BigDecimal)dfP.Parse("12345678901234567890123")).ToBigIntegerExact(), bi => bi.ToString(CultureInfo.InvariantCulture)));
        @out.Line("df.parseBad", @out.Catch(() => dfP.Parse("not-a-number")));

        var dfN = new DecimalFormat("000000", rootSym);
        @out.Line("df.parseInt", @out.CatchVal(() => dfN.Parse("000123"), n => n.ToString() ?? "null"));
        @out.Line("df.parseLong", @out.CatchVal(() => dfN.Parse("99999999999"), n => n.ToString() ?? "null"));

        NumberFormat nfRoot = NumberFormat.GetInstance(root);
        NumberFormat nfUs = NumberFormat.GetInstance(us);
        foreach (NumberFormat nf in new[] { nfRoot, nfUs })
        {
            @out.Mix(nf.Format(0));
            @out.Mix(nf.Format(1234567));
            @out.Mix(nf.Format(-98765));
            @out.Mix(nf.Format(1234.5678));
            @out.Mix(nf.Format(1.005));
            @out.Mix(nf.Format(2.5));
            @out.Count(6);
        }
        @out.DigestLine("nf.format");

        @out.EndSection("DecimalNumberFormat");
    }

    private static void CheckDateCalendar(CheckOut @out)
    {
        @out.Section("DateCalendar");
        TimeZoneInfo gmt = TimeZoneInfo.FindSystemTimeZoneById("GMT");
        TimeZoneInfo p2 = TimeZoneInfo.CreateCustomTimeZone("GMT+02:00", TimeSpan.FromHours(2), "GMT+02:00", "GMT+02:00");

        var sdfGmt = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT);
        sdfGmt.SetTimeZone(gmt);
        DateTime d0 = 1700000000000L.AsMsDateTime();
        @out.Line("sdf.gmtFmt", sdfGmt.Format(d0));
        @out.Line("sdf.gmtParse", @out.CatchVal(() => sdfGmt.Parse("2023-11-14 22:13:20"), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        @out.Line("sdf.badParse", @out.Catch(() => sdfGmt.Parse("nope")));

        var sdfClone = (SimpleDateFormat)sdfGmt.Clone();
        sdfClone.SetTimeZone(p2);
        @out.Line("sdf.p2Fmt", sdfClone.Format(d0));
        @out.Line("sdf.p2Parse", @out.CatchVal(() => sdfClone.Parse("2023-11-15 00:13:20"), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        @out.Line("sdf.origUnchanged", sdfGmt.Format(d0));

        var sdfMs = new SimpleDateFormat("yyyyMMddHHmmssfff", Locale.ROOT);
        sdfMs.SetTimeZone(gmt);
        @out.Line("sdf.msFmt", sdfMs.Format(1075846136333L.AsMsDateTime()));
        @out.Count(4);

        Calendar cal = Calendar.GetInstance(gmt, Locale.ROOT);
        cal.Clear();
        @out.Line("cal.clear", cal.GetTimeInMillis());
        cal.Set(2024, 2, 31, 14, 15, 16);
        cal[Calendar.MILLISECOND] = 789;
        @out.Line("cal.set", cal.GetTimeInMillis());
        cal[Calendar.MONTH] = 1;
        @out.Line("cal.rolloverFeb", cal.GetTimeInMillis());
        cal[Calendar.DAY_OF_MONTH] = 1;
        @out.Line("cal.day1", cal.GetTimeInMillis());
        @out.Count(4);

        var rng = new Rng(0x4141_0002L);
        long maxMs = 4102444800000L;
        for (int i = 0; i < 1000; i++)
        {
            long t = Math.Abs(rng.NextLong() % maxMs);
            cal.SetTimeInMillis(t);
            cal[Calendar.MILLISECOND] = 0;
            @out.Mix(cal.GetTimeInMillis());
            cal[Calendar.SECOND] = 0;
            @out.Mix(cal.GetTimeInMillis());
            cal[Calendar.MINUTE] = 0;
            @out.Mix(cal.GetTimeInMillis());
            cal[Calendar.HOUR_OF_DAY] = 0;
            @out.Mix(cal.GetTimeInMillis());
            cal[Calendar.DAY_OF_MONTH] = 1;
            @out.Mix(cal.GetTimeInMillis());
            cal[Calendar.MONTH] = 0;
            @out.Mix(cal.GetTimeInMillis());
            @out.Count(6);
        }
        @out.DigestLine("cal.roundRand");

        long[] ts = [-86400000L, -1L, 0L, 1L, 1075846136333L, 1700000000999L];
        foreach (long t in ts)
        {
            @out.Mix(t.AsMsDateTime().GetTime());
            @out.Count();
        }
        @out.DigestLine("dateTimeUtils");

        @out.EndSection("DateCalendar");
    }

    private static void CheckDurationTimeUnit(CheckOut @out)
    {
        @out.Section("DurationTimeUnit");
        var rng = new Rng(0x4141_0003L);

        long[] millisVals =
        [
            0L, 1L, -1L, 500L, -500L, 999L, -999L, 1000L, -1000L, -1001L,
            59999L, 60000L, -60000L, 61500L, -61500L, 3600000L, 3661005L, -3661005L,
            86400000L, long.MaxValue, long.MinValue,
        ];
        foreach (long ms in millisVals)
        {
            Duration d = Duration.OfMillis(ms);
            @out.Mix(d.ToString());
            @out.Mix(@out.CatchVal(() => d.ToMillis(), l => l.ToString(CultureInfo.InvariantCulture)));
            @out.Mix(@out.CatchVal(() => d.ToNanos(), l => l.ToString(CultureInfo.InvariantCulture)));
            @out.Count();
        }
        foreach (long s in new[] { 0L, 1L, -1L, 60L, 3600L, -3661L, long.MaxValue, long.MinValue })
        {
            Duration d = Duration.OfSeconds(s);
            @out.Mix(d.ToString());
            @out.Mix(@out.CatchVal(() => d.ToMillis(), l => l.ToString(CultureInfo.InvariantCulture)));
            @out.Mix(@out.CatchVal(() => d.ToNanos(), l => l.ToString(CultureInfo.InvariantCulture)));
            @out.Count();
        }
        @out.Line("dur.eq", Duration.OfSeconds(2).Equals(Duration.OfMillis(2000)));
        @out.Line("dur.hashEq", Duration.OfSeconds(2).GetHashCode() == Duration.OfMillis(2000).GetHashCode());
        for (int i = 0; i < 2000; i++)
        {
            long ms = rng.NextLong() % 100_000_000_000L;
            Duration d = Duration.OfMillis(ms);
            @out.Mix(d.ToString());
            @out.Mix(d.ToMillis());
            @out.Mix(d.ToNanos());
            @out.Count();
        }
        @out.DigestLine("duration");

        TimeUnit[] units =
        [
            TimeUnit.NANOSECONDS, TimeUnit.MILLISECONDS, TimeUnit.SECONDS,
            TimeUnit.MINUTES, TimeUnit.HOURS, TimeUnit.DAYS,
        ];
        long[] edges =
        [
            0L, 1L, -1L, 999L, -999L, 1000L, -1000L,
            long.MaxValue, long.MinValue,
            long.MaxValue / 1_000_000L, long.MaxValue / 1_000_000L + 1,
            -(long.MaxValue / 1_000_000L), -(long.MaxValue / 1_000_000L) - 1,
            long.MaxValue / 1_000_000_000L, long.MaxValue / 1_000_000_000L + 1,
            long.MinValue / 1_000_000_000L, long.MinValue / 1_000_000_000L - 1,
        ];
        foreach (TimeUnit dst in units)
        {
            foreach (TimeUnit src in units)
            {
                foreach (long v in edges)
                {
                    @out.Mix(dst.Convert(v, src));
                    @out.Count();
                }
            }
            foreach (long v in edges)
            {
                @out.Mix(dst.ToMillis(v));
                @out.Mix(dst.ToNanos(v));
                @out.Mix(dst.ToSeconds(v));
                @out.Count(3);
            }
        }
        for (int i = 0; i < 2000; i++)
        {
            TimeUnit src = units[rng.NextInt(units.Length)];
            TimeUnit dst = units[rng.NextInt(units.Length)];
            @out.Mix(dst.Convert(rng.NextLong(), src));
            @out.Count();
        }
        @out.Line("tu.nullSrc", @out.Catch(() => TimeUnit.SECONDS.Convert(1, null!)));
        @out.DigestLine("timeUnit");

        @out.Line("tu.str", string.Join(",", units.Select(u => u.ToString())));
        @out.Line("inst.epoch", new Instant(DateTime.UnixEpoch).ToString());
        @out.Line("inst.ms", new Instant(DateTimeOffset.FromUnixTimeMilliseconds(1700000000123L).UtcDateTime).ToString());
        @out.Line("inst.ns", new Instant(DateTimeOffset.FromUnixTimeSeconds(1700000000L).UtcDateTime.AddTicks(1234567)).ToString());
        @out.Line("ft.epoch", new FileTime(DateTime.UnixEpoch).ToString());
        @out.Line("ft.trim1", new FileTime(DateTimeOffset.FromUnixTimeMilliseconds(1700000000100L).UtcDateTime).ToString());
        @out.Line("ft.trim2", new FileTime(DateTimeOffset.FromUnixTimeMilliseconds(1700000000120L).UtcDateTime).ToString());
        @out.Line("ft.ns", new FileTime(DateTimeOffset.FromUnixTimeSeconds(1700000000L).UtcDateTime.AddTicks(1234567)).ToString());
        @out.Line("cs.utf8", new Charset(Encoding.UTF8).ToString());
        @out.Line("loc.us", new Locale(Locale.US).ToString());
        @out.Line("loc.root", new Locale(Locale.ROOT).ToString());
        @out.Count(11);

        @out.EndSection("DurationTimeUnit");
    }

    private sealed class SimpleCharIter(string s) : CharacterIterator
    {
        private int idx;
        public override char Current() => idx >= s.Length ? DONE : s[idx];
        public override char First() { idx = 0; return s.Length == 0 ? DONE : s[0]; }
        public override char Next() { idx++; return idx >= s.Length ? DONE : s[idx]; }
        public override int GetBeginIndex() => 0;
        public override int GetEndIndex() => s.Length;
    }

    private static string DumpBreaks(BreakIterator bi, string text)
    {
        bi.SetText(text);
        var sb = new StringBuilder();
        sb.Append(bi.Current());
        for (int b = bi.Next(); b != BreakIterator.DONE; b = bi.Next())
            sb.Append(',').Append(b);
        return sb.ToString();
    }

    private static void CheckBreakIterator(CheckOut @out)
    {
        @out.Section("BreakIterator");
        BreakIterator sent = BreakIterator.GetSentenceInstance(Locale.ROOT);
        BreakIterator word = BreakIterator.GetWordInstance(Locale.ROOT);

        string[] sTests =
        [
            "",
            "Hello world.",
            "Hello world. How are you? Fine!",
            "Line one.\r\nLine two.\nLine three.",
            "Wait... What? \"Yes!\" Next sentence.",
        ];
        for (int i = 0; i < sTests.Length; i++)
        {
            @out.Line("sent." + i, DumpBreaks(sent, sTests[i]));
            @out.Count();
        }
        @out.Line("sent.afterDone", sent.Current());
        @out.Line("sent.last", sent.Last());
        @out.Line("sent.following0", sent.Following(0));
        @out.Line("sent.isBoundary0", sent.IsBoundary(0));
        @out.Line("sent.isBoundaryNeg", @out.Catch(() => sent.IsBoundary(-1)));
        @out.Line("sent.followingOob", @out.Catch(() => sent.Following(999)));
        @out.Line("sent.setNull", @out.Catch(() => sent.SetText((string)null!)));

        sent.SetText("First. Second.");
        var sentClone = (BreakIterator)sent.Clone();
        sent.Next();
        @out.Line("sent.cloneIndep", sent.Current() + ":" + sentClone.Current());

        sent.SetText(new SimpleCharIter("A. B."));
        var cib = new StringBuilder();
        cib.Append(sent.Current());
        for (int b = sent.Next(); b != BreakIterator.DONE; b = sent.Next()) cib.Append(',').Append(b);
        @out.Line("sent.charIter", cib.ToString());

        string[] wTests = ["", "hello world", "foo123 bar!", "a+b=c\r\nd"];
        for (int i = 0; i < wTests.Length; i++)
        {
            @out.Line("word." + i, DumpBreaks(word, wTests[i]));
            @out.Count();
        }
        @out.Count(6);

        @out.EndSection("BreakIterator");
    }
}
