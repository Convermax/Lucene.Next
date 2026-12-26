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
        @out.Line("matches.cs", new Regex("01\\d+").Matcher(new StringBuilder("0199")).Matches());
        @out.Line("pattern.str", new Regex("ab+c").Pattern());
        @out.Count(10);

        Matcher m = new Regex("(a)(b)?").Matcher("ab a ");
        @out.Line("groupCount", m.GroupCount);
        @out.Line("beforeMatch.group", @out.Catch(() => m.Group()));
        @out.Line("beforeMatch.start", @out.Catch(() => _ = m.Start));
        @out.Line("beforeMatch.end", @out.Catch(() => _ = m.End));
        var trace = new StringBuilder();
        while (m.Find())
        {
            trace.Append(m.Start).Append('-').Append(m.End).Append(':').Append(m.Group())
                 .Append('(').Append(m.GetStart(1)).Append(',').Append(m.GetEnd(1)).Append(',').Append(m.Group(1))
                 .Append(';').Append(m.GetStart(2)).Append(',').Append(m.GetEnd(2)).Append(',').Append(m.Group(2) ?? "null").Append(")|");
            @out.Count();
        }
        @out.Line("find.optGroups", trace.ToString());
        @out.Line("group.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.Group(3); }));
        @out.Line("start.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.GetStart(-1); }));
        @out.Line("end.oob", @out.Catch(() => { m.Reset("ab"); m.Find(); m.GetEnd(3); }));

        Matcher zm = new Regex("a*").Matcher("aba");
        var zt = new StringBuilder();
        while (zm.Find())
        {
            zt.Append(zm.Start).Append('-').Append(zm.End).Append(':').Append(zm.Group()).Append('|');
            @out.Count();
        }
        @out.Line("find.zeroLen", zt.ToString());

        Matcher ze = new Regex("a*").Matcher("");
        var zet = new StringBuilder();
        while (ze.Find())
        {
            zet.Append(ze.Start).Append('-').Append(ze.End).Append('|');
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
        var root = Locale.Root;
        var us = Locale.Us;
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
        var root = Locale.Root;
        var us = Locale.Us;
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

        CultureInfo de = CultureInfo.GetCultureInfo("de");
        CultureInfo[] nfLocales = [root, us, de];
        string[] allPatterns =
        [
            "000000", "0000000000000000000", "00000000000000000000",
            "000000000", "000", "0.00", "0.000000", "0.000000000",
            "#,##0.##", "0.###", "###,###.###", "#,###.00",
        ];
        long[] fmtLongs = [0L, 1L, -1L, 42L, 1234567L, long.MaxValue, long.MinValue];
        double[] fmtDbls = [0.0, -0.0, 0.5, 1.5, 2.5, 3.5, -2.5, 1.235, 1234.5678, 1.005, double.NaN, double.PositiveInfinity, double.NegativeInfinity];
        foreach (CultureInfo loc in nfLocales)
        {
            DecimalFormatSymbols sym = DecimalFormatSymbols.GetInstance(loc);
            foreach (string pat in allPatterns)
            {
                NumberFormat df = new DecimalFormat(pat, sym);
                foreach (long lv in fmtLongs)
                {
                    @out.Mix(df.Format(lv));
                    @out.Count();
                }
                foreach (double dv in fmtDbls)
                {
                    @out.Mix(df.Format(dv));
                    @out.Count();
                }
            }
        }
        @out.DigestLine("df.allPatterns");

        foreach (CultureInfo loc in nfLocales)
        {
            foreach (NumberFormat nf in new[] { NumberFormat.GetInstance(loc), NumberFormat.GetNumberInstance(loc), NumberFormat.GetIntegerInstance(loc) })
            {
                foreach (long lv in fmtLongs)
                {
                    @out.Mix(nf.Format(lv));
                    @out.Count();
                }
                foreach (double dv in fmtDbls)
                {
                    @out.Mix(nf.Format(dv));
                    @out.Count();
                }
            }
        }
        @out.DigestLine("nf.allLocales");

        string[] specialTexts =
        [
            "12abc", " 12", "12 ", "\t12", "1.9", "1,9",
            "1e3", "1E3", "1E-3", "1E+3", "1E", "1E-", "1E+", "1E0", "1E00", "1E999", "1E-999",
            "-0", "-0.0", "+0", "0", "-0abc", ".5", "5.", "-.5", "-5.",
            ".", ",", "-", "+", "", " ", "abc",
            "NaN", "NaNx", "\u221E", "-\u221E", "\u221Ex", "Infinity", "-Infinity",
            "9223372036854775807", "9223372036854775808", "-9223372036854775808", "-9223372036854775809",
            "9999999999999999999", "1,234.56", "1.234,56", "1,2,3", "1,,2", "1,234", "1,23", "1234,", ",123",
            "000123", "-000123", "00000000000000000042", "-00000000000000000042",
            "1.2.3", "--1", "++1", "+-1", "-+1", "12345678901234567890123",
            "1.000", "-1.000", "0.0", "1.5E2", "1.5E-2", "1.5e2",
            "12.34,56", "12,34.56", "1,234E2", "1,234.5E2", "-1,234.56abc",
            "+12", "12+3", "12-3", "0E0", "-0E0", "1E-0", "1E+0", "000", "-000",
            "9223372036854775806.9", "9223372036854775807.0", "-9223372036854775808.0", "9223372036854775807.5",
            "18446744073709551615", "1.7976931348623157E308", "1.7976931348623157E309", "4.9E-324",
            "0.000000000000000000001", "1.234567890123456789",
            "-NaN", ",-1", ",.5", "1,.5", "1.,5", "1.E2", ".E2", "0E-999", "-0E-999", "-1E-999",
        ];
        (string Label, NumberFormat Nf)[] parseTargets =
        [
            ("inst.root", NumberFormat.GetInstance(root)),
            ("num.root", NumberFormat.GetNumberInstance(root)),
            ("int.root", NumberFormat.GetIntegerInstance(root)),
            ("inst.us", NumberFormat.GetInstance(us)),
            ("num.us", NumberFormat.GetNumberInstance(us)),
            ("int.us", NumberFormat.GetIntegerInstance(us)),
            ("inst.de", NumberFormat.GetInstance(de)),
            ("num.de", NumberFormat.GetNumberInstance(de)),
            ("int.de", NumberFormat.GetIntegerInstance(de)),
            ("df.000000", new DecimalFormat("000000", rootSym)),
            ("df.0.00", new DecimalFormat("0.00", rootSym)),
            ("df.grp", new DecimalFormat("###,###.###", rootSym)),
            ("df.us", new DecimalFormat("#,###.00", DecimalFormatSymbols.GetInstance(us))),
            ("df.de", new DecimalFormat("#,###.00", DecimalFormatSymbols.GetInstance(de))),
        ];
        static string FmtParsed(Number n)
        {
            Type t = n.UnderlyingType;
            if (t == typeof(long) || t == typeof(int))
                return "L:" + n.LongValue.ToString(CultureInfo.InvariantCulture);
            if (t == typeof(double) || t == typeof(float))
            {
                double d = n.DoubleValue;
                return "D:" + (double.IsNaN(d) ? 0x7FF8000000000000L : BitConverter.DoubleToInt64Bits(d)).ToString("x16", CultureInfo.InvariantCulture);
            }
            if (t == typeof(decimal) || t == typeof(BigInteger))
                return "BD:" + ((BigDecimal)n).ToString();
            return t.Name + ":" + n.ToString();
        }
        foreach (var (label, nf) in parseTargets)
        {
            foreach (string text in specialTexts)
            {
                @out.Mix(@out.CatchVal(() => nf.Parse(text), FmtParsed));
            }
            @out.DigestLine("parse." + label);
        }

        string[] keySpecial = ["12abc", " 12", "1.9", "1e3", "1E3", "-0", "-0.0", "1,234.56", "1.234,56", "9223372036854775807", "9223372036854775808", "-9223372036854775808", "NaN", "\u221E", "-\u221E"];
        foreach (var (label, nf) in new[] { parseTargets[0], parseTargets[2], parseTargets[3], parseTargets[5], parseTargets[6], parseTargets[8] })
        {
            foreach (string text in keySpecial)
            {
                @out.Line($"sp.{label}.{text}", @out.CatchVal(() => nf.Parse(text), FmtParsed));
            }
        }

        var dfBd1 = new DecimalFormat("00000000000000000000", rootSym);
        dfBd1.SetParseBigDecimal(true);
        var dfBd2 = new DecimalFormat("#,##0.##", rootSym);
        dfBd2.SetParseBigDecimal(true);
        foreach (string text in new[] { "0", "-0", "-0.0", "12abc", " 12", "1.90", "1e3", "12345678901234567890123", "1,234.56", "1E-3", "NaN", "\u221E" })
        {
            @out.Line($"bd1.{text}", @out.CatchVal(() => dfBd1.Parse(text), FmtParsed));
            @out.Line($"bd2.{text}", @out.CatchVal(() => dfBd2.Parse(text), FmtParsed));
        }
        @out.Line("bd1.1E3.exact", @out.CatchVal(() => ((BigDecimal)dfBd1.Parse("1E3")).ToBigIntegerExact(), bi => bi.ToString(CultureInfo.InvariantCulture)));
        @out.Line("bd2.1E3.exact", @out.CatchVal(() => ((BigDecimal)dfBd2.Parse("1E3")).ToBigIntegerExact(), bi => bi.ToString(CultureInfo.InvariantCulture)));

        var nfRng = new Rng(0x4141_0020L);
        const string alphabet = "0123456789.,+-Ee ab";
        string[] randTexts = new string[1000];
        for (int i = 0; i < randTexts.Length; i++)
        {
            int len = nfRng.NextInt(13);
            char[] chars = new char[len];
            for (int j = 0; j < len; j++)
                chars[j] = alphabet[nfRng.NextInt(alphabet.Length)];
            randTexts[i] = new string(chars);
        }
        foreach (var (label, nf) in new[] { parseTargets[0], parseTargets[1], parseTargets[2], parseTargets[3], parseTargets[4], parseTargets[5], parseTargets[6], parseTargets[7], parseTargets[8], parseTargets[9], parseTargets[10], parseTargets[11] })
        {
            foreach (string text in randTexts)
            {
                @out.Mix(@out.CatchVal(() => nf.Parse(text), FmtParsed));
            }
            @out.DigestLine("rand." + label);
        }

        @out.EndSection("DecimalNumberFormat");
    }

    private static void CheckDateCalendar(CheckOut @out)
    {
        @out.Section("DateCalendar");
        TimeZoneInfo gmt = TimeZoneInfo.FindSystemTimeZoneById("GMT");
        TimeZoneInfo p2 = TimeZoneInfo.CreateCustomTimeZone("GMT+02:00", TimeSpan.FromHours(2), "GMT+02:00", "GMT+02:00");

        var sdfGmt = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.Root);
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

        var sdfMs = new SimpleDateFormat("yyyyMMddHHmmssfff", Locale.Root);
        sdfMs.SetTimeZone(gmt);
        @out.Line("sdf.msFmt", sdfMs.Format(1075846136333L.AsMsDateTime()));
        @out.Count(4);

        Calendar cal = Calendar.GetInstance(gmt, Locale.Root);
        cal.Clear();
        @out.Line("cal.clear", cal.TimeInMillis);
        cal.Set(2024, 2, 31, 14, 15, 16);
        cal[Calendar.Millisecond] = 789;
        @out.Line("cal.set", cal.TimeInMillis);
        cal[Calendar.Month] = 1;
        @out.Line("cal.rolloverFeb", cal.TimeInMillis);
        cal[Calendar.DayOfMonth] = 1;
        @out.Line("cal.day1", cal.TimeInMillis);
        @out.Count(4);

        var rng = new Rng(0x4141_0002L);
        long maxMs = 4102444800000L;
        for (int i = 0; i < 1000; i++)
        {
            long t = Math.Abs(rng.NextLong() % maxMs);
            cal.TimeInMillis = t;
            cal[Calendar.Millisecond] = 0;
            @out.Mix(cal.TimeInMillis);
            cal[Calendar.Second] = 0;
            @out.Mix(cal.TimeInMillis);
            cal[Calendar.Minute] = 0;
            @out.Mix(cal.TimeInMillis);
            cal[Calendar.HourOfDay] = 0;
            @out.Mix(cal.TimeInMillis);
            cal[Calendar.DayOfMonth] = 1;
            @out.Mix(cal.TimeInMillis);
            cal[Calendar.Month] = 0;
            @out.Mix(cal.TimeInMillis);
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

        CultureInfo[] dfLocales = [Locale.Root, Locale.Us];
        string[] dfLocaleNames = ["root", "us"];
        int[] dfStyles = [DateFormat.Full, DateFormat.Long, DateFormat.Medium, DateFormat.Short];
        long[] sampleTimes = [1700000000000L, 1075846136333L, 946684800000L, 0L, 1577836800000L];
        var dfRng = new Rng(0x4141_0021L);
        long[] randTimes = new long[100];
        for (int i = 0; i < randTimes.Length; i++)
            randTimes[i] = Math.Abs(dfRng.NextLong() % maxMs);

        for (int li = 0; li < dfLocales.Length; li++)
        {
            foreach (int style in dfStyles)
            {
                DateFormat df = DateFormat.GetDateInstance(style, dfLocales[li]);
                df.SetTimeZone(gmt);
                foreach (long t in sampleTimes)
                {
                    DateTime dt = t.AsMsDateTime();
                    string formatted = df.Format(dt);
                    @out.Line($"df.{dfLocaleNames[li]}.{style}.{t}", formatted);
                    @out.Mix(@out.CatchVal(() => df.Parse(formatted), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
                }
                foreach (long t in randTimes)
                {
                    string formatted = df.Format(t.AsMsDateTime());
                    @out.Mix(formatted);
                    @out.Mix(@out.CatchVal(() => df.Parse(formatted), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
                    @out.Count();
                }
            }
        }
        @out.DigestLine("df.fmtRound");

        DateFormat usShort = DateFormat.GetDateInstance(DateFormat.Short, Locale.Us);
        usShort.SetTimeZone(gmt);
        string[] usShortTexts =
        [
            "1/32/24", "2/30/24", "2/30/23", "13/1/24", "0/1/24", "1/0/24", "1/-5/24", "1/366/24",
            "1/1/24abc", " 1/1/24", "1/1/2024", "01/05/99", "12/31/00", "1/1/70", "1/1/1999", "1/1/24 12:34",
        ];
        foreach (string text in usShortTexts)
        {
            usShort.SetLenient(true);
            @out.Line($"usS.L.{text}", @out.CatchVal(() => usShort.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            usShort.SetLenient(false);
            @out.Line($"usS.S.{text}", @out.CatchVal(() => usShort.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }

        usShort.SetLenient(false);
        DateFormat usShortClone = (DateFormat)usShort.Clone();
        @out.Line("df.cloneLenient", @out.CatchVal(() => usShortClone.Parse("1/32/24"), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        usShortClone.SetLenient(true);
        @out.Line("df.cloneIndep", @out.CatchVal(() => usShort.Parse("1/32/24"), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));

        DateFormat usFull = DateFormat.GetDateInstance(DateFormat.Full, Locale.Us);
        usFull.SetTimeZone(gmt);
        string[] usFullTexts =
        [
            "Tuesday, November 14, 2023", "Wednesday, November 14, 2023", "tuesday, november 14, 2023", "Tuesday, November 32, 2023",
        ];
        foreach (string text in usFullTexts)
        {
            usFull.SetLenient(true);
            @out.Line($"usF.L.{text}", @out.CatchVal(() => usFull.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            usFull.SetLenient(false);
            @out.Line($"usF.S.{text}", @out.CatchVal(() => usFull.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }

        DateFormat rootShort = DateFormat.GetDateInstance(DateFormat.Short, Locale.Root);
        rootShort.SetTimeZone(gmt);
        string[] rootShortTexts =
        [
            " 2023-11-14", "2023- 11-14", "2023-11-14abc", "2023-13-01", "2023-02-29",
            "2024-02-29", "2023-00-01", "2023-01-00", "2023-01-32", "2023-01--5", "07-9-17",
        ];
        foreach (string text in rootShortTexts)
        {
            rootShort.SetLenient(true);
            @out.Line($"rtS.L.{text}", @out.CatchVal(() => rootShort.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            rootShort.SetLenient(false);
            @out.Line($"rtS.S.{text}", @out.CatchVal(() => rootShort.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }

        foreach (int style in new[] { DateFormat.Full, DateFormat.Long, DateFormat.Medium })
        {
            DateFormat rf = DateFormat.GetDateInstance(style, Locale.Root);
            rf.SetTimeZone(gmt);
            string formatted = rf.Format(d0);
            rf.SetLenient(true);
            @out.Line($"rt.{style}.L", @out.CatchVal(() => rf.Parse(formatted), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            rf.SetLenient(false);
            @out.Line($"rt.{style}.S", @out.CatchVal(() => rf.Parse(formatted), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }

        foreach (string text in new[] { "20040203220856333", "20040230220856333", "20040203" })
        {
            sdfMs.SetLenient(true);
            @out.Line($"dt.L.{text}", @out.CatchVal(() => sdfMs.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            sdfMs.SetLenient(false);
            @out.Line($"dt.S.{text}", @out.CatchVal(() => sdfMs.Parse(text), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }

        for (int i = 0; i < 200; i++)
        {
            int y = dfRng.NextInt(100) < 50 ? 1970 + dfRng.NextInt(130) : 10 + dfRng.NextInt(90);
            int m = dfRng.NextInt(18) - 2;
            int day = dfRng.NextInt(39) - 3;
            string pre = dfRng.NextInt(4) == 0 ? " " : "";
            string suf = dfRng.NextInt(4) == 0 ? "xyz" : "";
            string s1 = pre + m + "/" + day + "/" + y + suf;
            string s2 = pre + y + "-" + m + "-" + day + suf;
            usShort.SetLenient(true);
            @out.Mix(@out.CatchVal(() => usShort.Parse(s1), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            usShort.SetLenient(false);
            @out.Mix(@out.CatchVal(() => usShort.Parse(s1), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            rootShort.SetLenient(true);
            @out.Mix(@out.CatchVal(() => rootShort.Parse(s2), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
            rootShort.SetLenient(false);
            @out.Mix(@out.CatchVal(() => rootShort.Parse(s2), d => d.GetTime().ToString(CultureInfo.InvariantCulture)));
        }
        @out.DigestLine("df.randParse");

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
            TimeUnit.Nanoseconds, TimeUnit.Milliseconds, TimeUnit.Seconds,
            TimeUnit.Minutes, TimeUnit.Hours, TimeUnit.Days,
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
        @out.Line("tu.nullSrc", @out.Catch(() => TimeUnit.Seconds.Convert(1, null!)));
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
        @out.Line("loc.us", new Locale(Locale.Us).ToString());
        @out.Line("loc.root", new Locale(Locale.Root).ToString());
        @out.Count(11);

        @out.EndSection("DurationTimeUnit");
    }

    private sealed class SimpleCharIter(string s) : CharacterIterator
    {
        private int idx;
        public override char Current => idx >= s.Length ? Done : s[idx];
        public override char First() { idx = 0; return s.Length == 0 ? Done : s[0]; }
        public override char Last() { idx = s.Length == 0 ? 0 : s.Length - 1; return Current; }
        public override char Next() { if (idx < s.Length - 1) { idx++; return s[idx]; } idx = s.Length; return Done; }
        public override char Previous() { if (idx > 0) { idx--; return s[idx]; } return Done; }
        public override char SetIndex(int position) { if (position < 0 || position > s.Length) throw new ArgumentException("Invalid index"); idx = position; return Current; }
        public override int BeginIndex => 0;
        public override int EndIndex => s.Length;
        public override int Index => idx;
    }

    private static string DumpBreaks(BreakIterator bi, string text)
    {
        bi.SetText(text);
        var sb = new StringBuilder();
        sb.Append(bi.Current);
        for (int b = bi.Next(); b != BreakIterator.Done; b = bi.Next())
            sb.Append(',').Append(b);
        return sb.ToString();
    }

    private static void CheckBreakIterator(CheckOut @out)
    {
        @out.Section("BreakIterator");
        BreakIterator sent = BreakIterator.GetSentenceInstance(Locale.Root);
        BreakIterator word = BreakIterator.GetWordInstance(Locale.Root);
        BreakIterator line = BreakIterator.GetLineInstance(Locale.Root);
        BreakIterator[] modes = [word, sent, line];
        string[] modeNames = ["word", "sent", "line"];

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
        @out.Line("sent.afterDone", sent.Current);
        @out.Line("sent.last", sent.Last());
        @out.Line("sent.following0", sent.Following(0));
        @out.Line("sent.isBoundary0", sent.IsBoundary(0));
        @out.Line("sent.isBoundaryNeg", @out.Catch(() => sent.IsBoundary(-1)));
        @out.Line("sent.followingOob", @out.Catch(() => sent.Following(999)));
        @out.Line("sent.precedingOob", @out.Catch(() => sent.Preceding(-1)));
        @out.Line("sent.setNull", @out.Catch(() => sent.SetText((string)null!)));

        sent.SetText("First. Second.");
        var sentClone = (BreakIterator)sent.Clone();
        sent.Next();
        @out.Line("sent.cloneIndep", sent.Current + ":" + sentClone.Current);
        @out.Line("sent.textIndex", sent.GetText().Index + ":" + sentClone.GetText().Index);
        @out.Line("sent.next2", sent.Next(2) + ":" + sent.Current);
        @out.Line("sent.nextNeg1", sent.Next(-1) + ":" + sent.Current);
        @out.Line("sent.next0", sent.Next(0) + ":" + sent.Current);
        @out.Line("sent.preceding5", sent.Preceding(5) + ":" + sent.Current);
        @out.Line("sent.preceding0", sent.Preceding(0) + ":" + sent.Current);
        @out.Line("sent.isBoundary3", (sent.IsBoundary(3) ? "true" : "false") + ":" + sent.Current);
        @out.Line("sent.isBoundary7", (sent.IsBoundary(7) ? "true" : "false") + ":" + sent.Current);
        @out.Line("sent.isBoundaryEnd", (sent.IsBoundary(14) ? "true" : "false") + ":" + sent.Current);
        @out.Line("sent.followingEnd", sent.Following(14) + ":" + sent.Current);

        sent.SetText(new SimpleCharIter("A. B."));
        var cib = new StringBuilder();
        cib.Append(sent.Current);
        for (int b = sent.Next(); b != BreakIterator.Done; b = sent.Next()) cib.Append(',').Append(b);
        @out.Line("sent.charIter", cib.ToString());

        var slice = new StringCharacterIterator("XX First. Second. YY", 3, 17, 5);
        @out.Line("sci.bounds", slice.BeginIndex + ":" + slice.EndIndex + ":" + slice.Index + ":" + slice.Current);
        @out.Line("sci.firstLast", slice.First() + ":" + slice.Last() + ":" + slice.Next() + ":" + slice.Previous());
        @out.Line("sci.setOob", @out.Catch(() => slice.SetIndex(2)));
        @out.Line("sci.emptySlice", new StringCharacterIterator("abc", 1, 1, 1).Current == CharacterIterator.Done);
        @out.Line("sci.eq", slice.Equals(slice.Clone()));
        sent.SetText(slice);
        var sliceBreaks = new StringBuilder();
        sliceBreaks.Append(sent.Current);
        for (int b = sent.Next(); b != BreakIterator.Done; b = sent.Next()) sliceBreaks.Append(',').Append(b);
        @out.Line("sent.slice", sliceBreaks.ToString());
        @out.Line("sent.sliceTextIdx", sent.GetText().Index);
        @out.Line("sent.slicePrev", sent.Previous() + "," + sent.Previous() + "," + sent.Previous());

        string[] wTests = ["", "hello world", "foo123 bar!", "a+b=c\r\nd"];
        for (int i = 0; i < wTests.Length; i++)
        {
            @out.Line("word." + i, DumpBreaks(word, wTests[i]));
            @out.Count();
        }

        string[] corpus =
        [
            "Apache Lucene(TM) is a high-performance, full-featured text search engine library written entirely in Java."
                + "\nIt is a technology suitable for nearly any application that requires\n"
                + "full-text search, especially cross-platform. \nApache Lucene is an open source project available for free download.",
            "Dr. Smith went to U.S.A. on Jan. 5, 2025! He paid $3.14 for didn't-miss v2.1 items.\n"
                + "next line lower.\n\nNew para! \"Quoted.\" (Parens.) foo_bar 1,000.50; end?\r\nDone.",
            "Привет, мир! Это тест интернет-магазин и т.д. Цена 12.5 руб. или 1,000 руб.\n"
                + "вторая строка с маленькой буквы.\n\nНовый абзац! «Цитата.» (Скобки.) Проверка.",
            "こんにちは世界。これはテストです！カタカナと漢字と123.45とABC。\n\n新しい段落です。東京タワーに行きました。",
        ];
        string[] corpusNames = ["scanner", "edges", "ru", "ja"];
        for (int c = 0; c < corpus.Length; c++)
        {
            for (int m = 0; m < modes.Length; m++)
            {
                @out.Line($"corpus.{corpusNames[c]}.{modeNames[m]}", DumpBreaks(modes[m], corpus[c]));
                @out.Count();
            }
        }

        string[] tokens =
        [
            "hello", "world", "Test", "UPPER", "café", "Été", "привет", "Мир", "αβγ", "Ωmega",
            "שלום", "مرحبا", "こんにちは", "カタカナ", "東京", "한국어", "e\u0300", "a\u0301b", "か\u3099",
            "\uD83D\uDE00", "\uD835\uDC00a", "\uD840\uDC00",
            "0", "42", "1,000", "3.14", "1,000.50", "$3.14", "€99", "£5.00", "-42", "50%",
            "v2.1", "foo-bar", "foo_bar", "don't", "Dr.", "U.S.A.", "\uD835\uDFCE",
        ];
        string[] wrapOpen = ["(", "[", "{", "\"", "'", "«", "\u201C"];
        string[] wrapClose = [")", "]", "}", "\"", "'", "»", "\u201D"];
        string[] seps =
        [
            " ", "  ", "\t", "\u00A0", ", ", ". ", "! ", "? ", "; ", ": ", "... ",
            "\n", "\r\n", "\n\n", "\r", " - ", "/", "。", "、", "！", "",
        ];
        var rng = new Rng(0x4141_0004L);
        var rev = new List<int>();
        var fwd = new List<int>();
        for (int t = 0; t < 2500; t++)
        {
            int n = rng.NextInt(9) + 4;
            var sb = new StringBuilder();
            for (int k = 0; k < n; k++)
            {
                if (k > 0) sb.Append(seps[rng.NextInt(seps.Length)]);
                string tok = tokens[rng.NextInt(tokens.Length)];
                if (rng.NextInt(6) == 0)
                {
                    int w = rng.NextInt(wrapOpen.Length);
                    sb.Append(wrapOpen[w]).Append(tok).Append(wrapClose[w]);
                }
                else
                {
                    sb.Append(tok);
                }
            }
            string s = sb.ToString();
            for (int m = 0; m < modes.Length; m++)
            {
                BreakIterator bi = modes[m];
                bi.SetText(s);
                fwd.Clear();
                fwd.Add(bi.Current);
                @out.Mix(bi.Current);
                for (int b = bi.Next(); b != BreakIterator.Done; b = bi.Next())
                {
                    fwd.Add(b);
                    @out.Mix(b);
                }
                if (t < 200)
                {
                    rev.Clear();
                    bi.Last();
                    rev.Add(bi.Current);
                    for (int b = bi.Previous(); b != BreakIterator.Done; b = bi.Previous())
                        rev.Add(b);
                    if (m != 1)
                    {
                        for (int r = rev.Count - 1; r >= 0; r--)
                            @out.Mix(rev[r]);
                    }
                    else
                    {
                        if (rev.Count != fwd.Count)
                            throw new InvalidOperationException($"sent.Previous count mismatch at t={t}: {rev.Count} vs {fwd.Count}");
                        for (int r = 0; r < fwd.Count; r++)
                        {
                            if (rev[rev.Count - 1 - r] != fwd[r])
                                throw new InvalidOperationException($"sent.Previous mismatch at t={t}");
                        }
                    }
                }
                if (t < 50)
                {
                    for (int q = 0; q < 4; q++)
                    {
                        int off = rng.NextInt(s.Length + 1);
                        @out.Mix(bi.Following(off));
                        if (m != 1)
                        {
                            @out.Mix(bi.Preceding(off));
                        }
                        else
                        {
                            int gotPrec = bi.Preceding(off);
                            int expPrec = BreakIterator.Done;
                            foreach (int b in fwd)
                            {
                                if (b < off) expPrec = b;
                                else break;
                            }
                            if (gotPrec != expPrec)
                                throw new InvalidOperationException($"sent.Preceding({off})={gotPrec}, expected {expPrec}");
                        }
                    }
                }
                @out.Count();
            }
        }
        @out.DigestLine("random.2500");
        @out.Count(6);

        CheckEveryWay(modes, modeNames);
        @out.EndSection("BreakIterator");
    }

    // Backwards and from anywhere the same boundaries come out as with Next(), in texts of everything that the rules tell apart
    private static void CheckEveryWay(BreakIterator[] modes, string[] names)
    {
        string[] parts =
        [
            "a", "B", "é", "я", "7", "42", ",", ".", "!", "?", "-", "'", "\"", "$", "€", "%", "/", "(", ")", "«", "»", " ", "  ", "\t", "\n", "\r", "\u000B", "\u0085", "\u00A0", "\u202F",
            "\u0301", "\u200B", "\u00AD", "\u0964", "\u2028", "\u2029", "\u3099", "カ", "ぁ", "漢", "한", "。", "\uD83D\uDE00", "\uD835\uDFCE", "\uD804\uDC01", "\uD800",
        ];
        var random = new Random(4);
        for (int t = 0; t < 20000; t++)
        {
            string text = string.Concat(Enumerable.Range(0, random.Next(1, 14)).Select(_ => parts[random.Next(parts.Length)]));
            for (int m = 0; m < modes.Length; m++)
            {
                BreakIterator bi = modes[m];
                bi.SetText(text);
                List<int> all = [bi.First()];
                while (bi.Next() != BreakIterator.Done) all.Add(bi.Current);
                List<int> back = [bi.Last()];
                while (bi.Previous() != BreakIterator.Done) back.Add(bi.Current);
                back.Reverse();
                Same("Previous", 0, string.Join(",", all), string.Join(",", back));
                for (int q = 0; q < 12; q++)
                {
                    int at = random.Next(text.Length + 1);
                    switch (random.Next(5))
                    {
                        case 0: Same("Following", at, all.Find(b => b > at) is > 0 and var next ? next : BreakIterator.Done, bi.Following(at)); break;
                        case 1: Same("Preceding", at, at == 0 ? BreakIterator.Done : all.FindLast(b => b < at), bi.Preceding(at)); break;
                        case 2: Same("IsBoundary", at, all.Contains(at), bi.IsBoundary(at)); break;
                        case 3: at = bi.Current; Same("Next", at, at == text.Length ? BreakIterator.Done : all.Find(b => b > at), bi.Next()); break;
                        default: at = bi.Current; Same("Previous", at, at == 0 ? BreakIterator.Done : all.FindLast(b => b < at), bi.Previous()); break;
                    }
                }

                void Same<T>(string call, int at, T expected, T found)
                {
                    if (!Equals(expected, found))
                        throw new InvalidOperationException($"{names[m]}.{call}({at}) in \"{string.Concat(text.Select(c => c is > ' ' and < '\u007F' ? $"{c}" : $"\\u{(int)c:X4}"))}\": {found} instead of {expected}, all are {string.Join(",", all)}");
                }
            }
        }
    }
}
