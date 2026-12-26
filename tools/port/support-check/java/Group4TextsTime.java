import java.io.ByteArrayOutputStream;
import java.io.PrintStream;
import java.math.BigDecimal;
import java.math.BigInteger;
import java.nio.charset.StandardCharsets;
import java.text.BreakIterator;
import java.text.DateFormat;
import java.text.DecimalFormat;
import java.text.DecimalFormatSymbols;
import java.text.NumberFormat;
import java.text.SimpleDateFormat;
import java.text.StringCharacterIterator;
import java.time.Duration;
import java.util.Arrays;
import java.util.Calendar;
import java.util.Date;
import java.util.Locale;
import java.util.TimeZone;
import java.util.concurrent.TimeUnit;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class Group4TextsTime {
    static void run(CheckOut out) {
        checkMatcherRegex(out);
        checkStringUtilsFormat(out);
        checkDecimalNumberFormat(out);
        checkDateCalendar(out);
        checkDurationTimeUnit(out);
        checkBreakIterator(out);
    }

    private static String fmtArr(String[] arr) {
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append('|');
            sb.append(arr[i]);
        }
        return sb.append(']').toString();
    }

    private static String fmtPrintf(Locale loc, String fmt, Object... args) {
        ByteArrayOutputStream bos = new ByteArrayOutputStream();
        try (PrintStream ps = new PrintStream(bos, true, StandardCharsets.UTF_8)) {
            ps.printf(loc, fmt, args);
        }
        return bos.toString(StandardCharsets.UTF_8).replace("\r\n", "\\n").replace("\n", "\\n");
    }

    private static void checkMatcherRegex(CheckOut out) {
        out.section("MatcherRegex");

        out.line("matches.alt", Pattern.compile("a|ab").matcher("ab").matches());
        out.line("matches.lazy", Pattern.compile("a+?").matcher("aaa").matches());
        out.line("matches.partial", Pattern.compile("bc").matcher("abcd").matches());
        out.line("matches.full", Pattern.compile("abcd").matcher("abcd").matches());
        out.line("matches.empty", Pattern.compile("").matcher("").matches());
        out.line("matches.nlFail", Pattern.compile("a.b").matcher("a\nb").matches());
        out.line("matches.str", "123".matches("\\d+"));
        out.line("matches.strPart", "x123".matches("\\d+"));
        out.line("matches.cs", Pattern.compile("01\\d+").matcher(new StringBuilder("0199")).matches());
        out.line("pattern.str", Pattern.compile("ab+c").pattern());
        out.count(10);

        Matcher m = Pattern.compile("(a)(b)?").matcher("ab a ");
        out.line("groupCount", m.groupCount());
        out.line("beforeMatch.group", out.catchEx(m::group));
        out.line("beforeMatch.start", out.catchEx(m::start));
        out.line("beforeMatch.end", out.catchEx(m::end));
        StringBuilder trace = new StringBuilder();
        while (m.find()) {
            trace.append(m.start()).append('-').append(m.end()).append(':').append(m.group())
                 .append('(').append(m.start(1)).append(',').append(m.end(1)).append(',').append(m.group(1))
                 .append(';').append(m.start(2)).append(',').append(m.end(2)).append(',').append(m.group(2)).append(")|");
            out.count();
        }
        out.line("find.optGroups", trace.toString());
        out.line("group.oob", out.catchEx(() -> { m.reset("ab"); m.find(); m.group(3); }));
        out.line("start.oob", out.catchEx(() -> { m.reset("ab"); m.find(); m.start(-1); }));
        out.line("end.oob", out.catchEx(() -> { m.reset("ab"); m.find(); m.end(3); }));

        Matcher zm = Pattern.compile("a*").matcher("aba");
        StringBuilder zt = new StringBuilder();
        while (zm.find()) {
            zt.append(zm.start()).append('-').append(zm.end()).append(':').append(zm.group()).append('|');
            out.count();
        }
        out.line("find.zeroLen", zt.toString());

        Matcher ze = Pattern.compile("a*").matcher("");
        StringBuilder zet = new StringBuilder();
        while (ze.find()) {
            zet.append(ze.start()).append('-').append(ze.end()).append('|');
            out.count();
        }
        out.line("find.zeroEmpty", zet.toString());

        // AppendReplacement / AppendTail / escapes / named group / multi-digit ref
        Matcher mr = Pattern.compile("(?<word>[a-z]+)(\\d+)?").matcher("foo12 bar baz3");
        StringBuilder sb = new StringBuilder();
        while (mr.find()) {
            mr.appendReplacement(sb, "[$0|${word}|$2|\\$\\\\]");
            out.count();
        }
        mr.appendTail(sb);
        out.line("appendRepl", sb.toString());

        Matcher mr12 = Pattern.compile("(x)").matcher("x");
        mr12.find();
        StringBuilder sb12 = new StringBuilder();
        mr12.appendReplacement(sb12, "$12");
        mr12.appendTail(sb12);
        out.line("appendRepl.multiDigit", sb12.toString());
        out.line("appendRepl.badGroup", out.catchEx(() -> {
            Matcher mb = Pattern.compile("(x)").matcher("x");
            mb.find();
            mb.appendReplacement(new StringBuilder(), "$9");
        }));
        out.line("appendRepl.trailSlash", out.catchEx(() -> {
            Matcher mb = Pattern.compile("(x)").matcher("x");
            mb.find();
            mb.appendReplacement(new StringBuilder(), "abc\\");
        }));
        out.line("appendRepl.trailDollar", out.catchEx(() -> {
            Matcher mb = Pattern.compile("(x)").matcher("x");
            mb.find();
            mb.appendReplacement(new StringBuilder(), "abc$");
        }));

        out.line("replaceAll", Pattern.compile("\\d+").matcher("a1b22c333").replaceAll("#$0#"));
        out.line("replaceFirst", Pattern.compile("\\d+").matcher("a1b22c333").replaceFirst("#$0#"));

        StringBuilder mut = new StringBuilder("abc");
        Matcher mm = Pattern.compile("b+").matcher(mut);
        out.line("resetSb.before", mm.find());
        mut.setLength(0);
        mut.append("bbb");
        mm.reset();
        out.line("resetSb.after", mm.find() + ":" + mm.group());
        mm.reset("xyz");
        out.line("resetStr", mm.find());
        mm.reset(new StringBuilder("bb"));
        out.line("resetSbArg", mm.find() + ":" + mm.group());
        out.count(6);

        out.endSection("MatcherRegex");
    }

    private static void checkStringUtilsFormat(CheckOut out) {
        out.section("StringUtilsFormat");
        Locale root = Locale.ROOT;
        Locale us = Locale.US;
        Locale tr = Locale.forLanguageTag("tr-TR");

        // EqualsIgnoreCase
        String[][] eqPairs = {
            { "abc", "ABC" }, { "Straße", "STRASSE" }, { "ß", "ss" },
            { "\u0130", "i" }, { "\u0131", "I" }, { "k", "\u212A" }, { "ab", "abc" },
        };
        for (String[] p : eqPairs) {
            out.mix(p[0].equalsIgnoreCase(p[1]));
            out.count();
        }
        out.digestLine("eqIgnoreCase");

        // ToLowerCase / ToUpperCase across ROOT, en-US, tr-TR
        String[] caseSamples = { "HELLO", "hello", "I", "i", "\u0130", "\u0131", "ß", "Σ", "ΣΑ", "ΑΟΣ", "İSTANBUL", "istanbul" };
        for (Locale loc : new Locale[] { root, us, tr }) {
            for (String s : caseSamples) {
                out.mix(s.toLowerCase(loc));
                out.mix(s.toUpperCase(loc));
                out.count(2);
            }
        }
        out.digestLine("case.locales");

        // ReplaceAll / ReplaceFirst
        out.line("str.replaceAll", "a1b2c".replaceAll("\\d", "[$0]"));
        out.line("str.replaceFirst", "a1b2c".replaceFirst("\\d", "[$0]"));
        out.count(2);

        // SplitRegex (capturing groups, trailing empties, all delims, empty input, empty regex)
        out.line("splitRx.capGroup", fmtArr("a,b,c".split("(,)")));
        out.line("splitRx.trail", fmtArr(",a,,".split(",")));
        out.line("splitRx.allDelim", fmtArr(",,,".split(",")));
        out.line("splitRx.empty", fmtArr("".split(",")));
        out.line("splitRx.noMatch", fmtArr("abc".split(",")));
        out.line("splitRx.emptyRx", fmtArr("abc".split("")));
        out.line("splitRx.emptyBoth", fmtArr("".split("")));
        out.count(7);

        // SplitJava literal
        out.line("splitLit.trail", fmtArr(",a,,".split(",")));
        out.line("splitLit.allDelim", fmtArr(",,,".split(",")));
        out.line("splitLit.empty", fmtArr("".split(",")));
        out.line("splitLit.noMatch", fmtArr("abc".split(",")));
        out.line("splitLit.emptySep", fmtArr("abc".split("")));
        out.count(5);

        // CodePoints incl. surrogate pairs and unpaired surrogates
        String[] cpInputs = { "", "abc", "a\uD83D\uDE00b", "\uD83D", "\uDE00", "\uD83Da\uDE00", "\uD83D\uD83D\uDE00" };
        for (String s : cpInputs) {
            int[] cps = s.codePoints().toArray();
            out.mix(cps.length);
            for (int cp : cps) out.mix(cp);
            out.count();
        }
        out.digestLine("codePoints");

        // GetChars bounds
        char[] dst = new char[8];
        "abcdef".getChars(1, 4, dst, 2);
        out.line("getChars.str", new String(dst, 2, 3));
        out.line("getChars.strNeg", out.catchEx(() -> "abc".getChars(-1, 1, dst, 0)));
        out.line("getChars.strSwap", out.catchEx(() -> "abc".getChars(2, 1, dst, 0)));
        out.line("getChars.strOob", out.catchEx(() -> "abc".getChars(0, 4, dst, 0)));
        out.line("getChars.strNull", out.catchEx(() -> "abc".getChars(0, 1, null, 0)));
        StringBuilder sb0 = new StringBuilder("abcdef");
        sb0.getChars(1, 4, dst, 0);
        out.line("getChars.sb", new String(dst, 0, 3));
        out.line("getChars.sbOob", out.catchEx(() -> sb0.getChars(0, 7, dst, 0)));
        out.count(2);

        // Strip / IsBlank (incl. NBSP, \u2007, \u202F, \u001C..\u001F, \u3000)
        String[] wsSamples = {
            "", " ", "\t\n\r\u000B\f", "\u001C\u001D\u001E\u001F",
            "\u00A0", "\u2007", "\u202F", "\u2000\u200A", "\u3000",
            " \u00A0hi\u3000 ", "\u001Chi\u001F",
        };
        for (String s : wsSamples) {
            out.mix(s.strip());
            out.mix(s.isBlank());
            out.count(2);
        }
        out.digestLine("stripBlank");

        // Repeat / SubstringFromTo / StringBuilder helpers / Encoding.Name
        out.line("repeat.0", "ab".repeat(0));
        out.line("repeat.1", "ab".repeat(1));
        out.line("repeat.4", "ab".repeat(4));
        out.line("repeat.empty", "".repeat(5));
        out.line("repeat.neg", out.catchEx(() -> "a".repeat(-1)));
        out.line("substr", "abcdef".substring(2, 5));
        out.line("sb.substr", new StringBuilder("abcdef").substring(2, 5));
        out.line("sb.substrSwap", out.catchEx(() -> new StringBuilder("abc").substring(2, 1)));
        out.line("sb.delAtEnd", out.catchEx(() -> new StringBuilder("abc").deleteCharAt(3)));
        out.line("sb.setAtEnd", out.catchEx(() -> new StringBuilder("abc").setCharAt(3, 'x')));
        out.line("enc.utf8", StandardCharsets.UTF_8.name());
        out.count(7);

        // StreamUtils.Format / Printf
        out.line("fmt.sFloat", fmtPrintf(root, "%s|%s|%s|%s", 3.0, -0.0, Double.NaN, Double.POSITIVE_INFINITY));
        out.line("fmt.sBool", fmtPrintf(root, "%s|%S|%b|%B|%b", true, false, null, "x", false));
        out.line("fmt.c", fmtPrintf(root, "%c|%C", 'a', 0x1F600));
        out.line("fmt.d", fmtPrintf(root, "%d|%+d|% d|%05d|%-5d|%(d|%,d", 42, 42, 42, -7, 7, -42, 1234567));
        out.line("fmt.ox", fmtPrintf(root, "%o|%#o|%x|%X|%#x|%#X", 255, 255, 255, 255, 255, 0));
        out.line("fmt.dBig", fmtPrintf(root, "%d|%x|%o", new BigInteger("-123456789012345678901234"), new BigInteger("255"), new BigInteger("64")));
        out.line("fmt.f", fmtPrintf(root, "%.2f|%+.0f|%#.0f|%,.2f|%(f|%08.2f", 3.14159, 3.0, 3.0, 1234.5, -1.25, -1.25));
        out.line("fmt.e", fmtPrintf(root, "%.2e|%.2E|%.3e", 1.234e-5, 1.234e105, 0.0));
        out.line("fmt.g", fmtPrintf(root, "%g|%G|%.3g|%.2g|%.2g", 1234.5, 1.23e-5, 12345.0, 0.000123, 0.0));
        out.line("fmt.idx", fmtPrintf(root, "%2$s-%1$d-%<d-%%", 7, "hi"));
        out.line("fmt.us", fmtPrintf(us, "%,.2f|%,d", 12345.678, 9876543));
        out.line("fmt.n", fmtPrintf(root, "a%nb").equals("a" + System.lineSeparator().replace("\n", "\\n").replace("\r", "\\r") + "b") ? "OK" : "DIFF:" + fmtPrintf(root, "a%nb"));
        out.count(12);

        // JavaText.Format (Double.toString / Float.toString)
        Rng rng = new Rng(0x4141_0001L);
        double[] dBorders = {
            0.0, -0.0, Double.NaN, Double.POSITIVE_INFINITY, Double.NEGATIVE_INFINITY,
            Double.MIN_VALUE, Double.MAX_VALUE, Double.MIN_NORMAL,
            1e-4, 1e-3, 9.999999e6, 1e7, 3.0, -1.5e-7, 0.1, 0.3, 1.0 / 3.0,
        };
        for (double d : dBorders) {
            out.mix(Double.toString(d));
            out.count();
        }
        float[] fBorders = {
            0.0f, -0.0f, Float.NaN, Float.POSITIVE_INFINITY, Float.NEGATIVE_INFINITY,
            Float.MIN_VALUE, Float.MAX_VALUE, Float.MIN_NORMAL,
            1e-4f, 1e-3f, 9999999.0f, 1e7f, 3.0f, -1.5e-7f, 0.1f,
        };
        for (float f : fBorders) {
            out.mix(Float.toString(f));
            out.count();
        }
        for (int i = 0; i < 2500; i++) {
            double d = Double.longBitsToDouble(rng.nextLong());
            out.mix(Double.toString(d));
            float f = Float.intBitsToFloat(rng.nextInt());
            out.mix(Float.toString(f));
            out.count(2);
        }
        out.digestLine("javaText");

        out.line("jt.int", String.valueOf(5));
        out.line("jt.intMin", Integer.toString(Integer.MIN_VALUE));
        out.line("jt.long", Long.toString(1024L));
        out.line("jt.longMin", Long.toString(Long.MIN_VALUE));
        out.line("jt.longMax", Long.toString(Long.MAX_VALUE));
        out.line("jt.short", String.valueOf((short) -123));
        out.line("jt.byte", String.valueOf((byte) 5));
        out.line("jt.sbyte", String.valueOf((byte) -5));
        out.line("jt.char", String.valueOf('a'));
        out.line("jt.charUni", String.valueOf('\u03B1'));
        out.line("jt.bool", String.valueOf(true));
        out.line("jt.boxedInt", String.valueOf((Object) 5));
        out.line("jt.boxedChar", String.valueOf((Object) 'a'));
        out.line("jt.null", String.valueOf((Object) null));
        out.count(14);

        out.endSection("StringUtilsFormat");
    }

    private static void checkDecimalNumberFormat(CheckOut out) {
        out.section("DecimalNumberFormat");
        Locale root = Locale.ROOT;
        Locale us = Locale.US;
        DecimalFormatSymbols rootSym = DecimalFormatSymbols.getInstance(root);

        String[] patterns = { "000000", "00000000000000000000", "0.00", "#,##0.##", "0.###" };
        for (String pat : patterns) {
            DecimalFormat df = new DecimalFormat(pat, rootSym);
            int[] ints = { 0, 1, -1, 42, 1234567 };
            for (int v : ints) {
                out.mix(df.format(v));
                out.count();
            }
            double[] dbls = { 0.0, -0.0, 0.5, 1.5, 2.5, 3.5, -2.5, 1.235, 1234.56, Double.NaN, Double.POSITIVE_INFINITY, Double.NEGATIVE_INFINITY };
            for (double d : dbls) {
                out.mix(df.format(d));
                out.count();
            }
            out.mix(df.format(new BigInteger("12345678901234567890")));
            out.count();
        }
        out.digestLine("df.format");

        DecimalFormat dfP = new DecimalFormat("00000000000000000000", rootSym);
        dfP.setParseBigDecimal(true);
        out.line("df.parseBD", out.catchVal(() -> ((BigDecimal)dfP.parse("00000000000000000042")).toBigIntegerExact(), BigInteger::toString));
        out.line("df.parseBDNeg", out.catchVal(() -> ((BigDecimal)dfP.parse("-00000000000000000042")).toBigIntegerExact(), BigInteger::toString));
        out.line("df.parseBDBig", out.catchVal(() -> ((BigDecimal)dfP.parse("12345678901234567890123")).toBigIntegerExact(), BigInteger::toString));
        out.line("df.parseBad", out.catchEx(() -> dfP.parse("not-a-number")));

        DecimalFormat dfN = new DecimalFormat("000000", rootSym);
        out.line("df.parseInt", out.catchVal(() -> dfN.parse("000123"), Object::toString));
        out.line("df.parseLong", out.catchVal(() -> dfN.parse("99999999999"), Object::toString));

        NumberFormat nfRoot = NumberFormat.getInstance(root);
        NumberFormat nfUs = NumberFormat.getInstance(us);
        for (NumberFormat nf : new NumberFormat[] { nfRoot, nfUs }) {
            out.mix(nf.format(0));
            out.mix(nf.format(1234567));
            out.mix(nf.format(-98765));
            out.mix(nf.format(1234.5678));
            out.mix(nf.format(1.005));
            out.mix(nf.format(2.5));
            out.count(6);
        }
        out.digestLine("nf.format");

        Locale de = Locale.GERMAN;
        Locale[] nfLocales = { root, us, de };
        String[] allPatterns = {
            "000000", "0000000000000000000", "00000000000000000000",
            "000000000", "000", "0.00", "0.000000", "0.000000000",
            "#,##0.##", "0.###", "###,###.###", "#,###.00",
        };
        long[] fmtLongs = { 0L, 1L, -1L, 42L, 1234567L, Long.MAX_VALUE, Long.MIN_VALUE };
        double[] fmtDbls = { 0.0, -0.0, 0.5, 1.5, 2.5, 3.5, -2.5, 1.235, 1234.5678, 1.005, Double.NaN, Double.POSITIVE_INFINITY, Double.NEGATIVE_INFINITY };
        for (Locale loc : nfLocales) {
            DecimalFormatSymbols sym = DecimalFormatSymbols.getInstance(loc);
            for (String pat : allPatterns) {
                NumberFormat df = new DecimalFormat(pat, sym);
                for (long lv : fmtLongs) {
                    out.mix(df.format(lv));
                    out.count();
                }
                for (double dv : fmtDbls) {
                    out.mix(df.format(dv));
                    out.count();
                }
            }
        }
        out.digestLine("df.allPatterns");

        for (Locale loc : nfLocales) {
            for (NumberFormat nf : new NumberFormat[] { NumberFormat.getInstance(loc), NumberFormat.getNumberInstance(loc), NumberFormat.getIntegerInstance(loc) }) {
                for (long lv : fmtLongs) {
                    out.mix(nf.format(lv));
                    out.count();
                }
                for (double dv : fmtDbls) {
                    out.mix(nf.format(dv));
                    out.count();
                }
            }
        }
        out.digestLine("nf.allLocales");

        String[] specialTexts = {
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
        };
        String[] parseLabels = {
            "inst.root", "num.root", "int.root",
            "inst.us", "num.us", "int.us",
            "inst.de", "num.de", "int.de",
            "df.000000", "df.0.00", "df.grp", "df.us", "df.de",
        };
        NumberFormat[] parseTargets = {
            NumberFormat.getInstance(root),
            NumberFormat.getNumberInstance(root),
            NumberFormat.getIntegerInstance(root),
            NumberFormat.getInstance(us),
            NumberFormat.getNumberInstance(us),
            NumberFormat.getIntegerInstance(us),
            NumberFormat.getInstance(de),
            NumberFormat.getNumberInstance(de),
            NumberFormat.getIntegerInstance(de),
            new DecimalFormat("000000", rootSym),
            new DecimalFormat("0.00", rootSym),
            new DecimalFormat("###,###.###", rootSym),
            new DecimalFormat("#,###.00", DecimalFormatSymbols.getInstance(us)),
            new DecimalFormat("#,###.00", DecimalFormatSymbols.getInstance(de)),
        };
        CheckOut.Formatter<Number> fmtParsed = n -> {
            if (n instanceof Long l) return "L:" + Long.toString(l);
            if (n instanceof Integer i) return "L:" + Long.toString(i.longValue());
            if (n instanceof Double d) return "D:" + String.format("%016x", Double.isNaN(d) ? 0x7FF8000000000000L : Double.doubleToRawLongBits(d));
            if (n instanceof BigDecimal bd) return "BD:" + bd.toString();
            if (n instanceof BigInteger bi) return "BD:" + bi.toString();
            return n.getClass().getSimpleName() + ":" + n.toString();
        };
        for (int t = 0; t < parseTargets.length; t++) {
            NumberFormat nf = parseTargets[t];
            for (String text : specialTexts) {
                out.mix(out.catchVal(() -> nf.parse(text), fmtParsed));
            }
            out.digestLine("parse." + parseLabels[t]);
        }

        String[] keySpecial = { "12abc", " 12", "1.9", "1e3", "1E3", "-0", "-0.0", "1,234.56", "1.234,56", "9223372036854775807", "9223372036854775808", "-9223372036854775808", "NaN", "\u221E", "-\u221E" };
        for (int t : new int[] { 0, 2, 3, 5, 6, 8 }) {
            NumberFormat nf = parseTargets[t];
            String label = parseLabels[t];
            for (String text : keySpecial) {
                out.line("sp." + label + "." + text, out.catchVal(() -> nf.parse(text), fmtParsed));
            }
        }

        DecimalFormat dfBd1 = new DecimalFormat("00000000000000000000", rootSym);
        dfBd1.setParseBigDecimal(true);
        DecimalFormat dfBd2 = new DecimalFormat("#,##0.##", rootSym);
        dfBd2.setParseBigDecimal(true);
        for (String text : new String[] { "0", "-0", "-0.0", "12abc", " 12", "1.90", "1e3", "12345678901234567890123", "1,234.56", "1E-3", "NaN", "\u221E" }) {
            out.line("bd1." + text, out.catchVal(() -> dfBd1.parse(text), fmtParsed));
            out.line("bd2." + text, out.catchVal(() -> dfBd2.parse(text), fmtParsed));
        }
        out.line("bd1.1E3.exact", out.catchVal(() -> ((BigDecimal)dfBd1.parse("1E3")).toBigIntegerExact(), BigInteger::toString));
        out.line("bd2.1E3.exact", out.catchVal(() -> ((BigDecimal)dfBd2.parse("1E3")).toBigIntegerExact(), BigInteger::toString));

        Rng nfRng = new Rng(0x4141_0020L);
        String alphabet = "0123456789.,+-Ee ab";
        String[] randTexts = new String[1000];
        for (int i = 0; i < randTexts.length; i++) {
            int len = nfRng.nextInt(13);
            char[] chars = new char[len];
            for (int j = 0; j < len; j++) {
                chars[j] = alphabet.charAt(nfRng.nextInt(alphabet.length()));
            }
            randTexts[i] = new String(chars);
        }
        for (int t : new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }) {
            NumberFormat nf = parseTargets[t];
            String label = parseLabels[t];
            for (String text : randTexts) {
                out.mix(out.catchVal(() -> nf.parse(text), fmtParsed));
            }
            out.digestLine("rand." + label);
        }

        out.endSection("DecimalNumberFormat");
    }

    private static void checkDateCalendar(CheckOut out) {
        out.section("DateCalendar");
        TimeZone gmt = TimeZone.getTimeZone("GMT");
        TimeZone p2 = TimeZone.getTimeZone("GMT+02:00");

        SimpleDateFormat sdfGmt = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT);
        sdfGmt.setTimeZone(gmt);
        Date d0 = new Date(1700000000000L);
        out.line("sdf.gmtFmt", sdfGmt.format(d0));
        out.line("sdf.gmtParse", out.catchVal(() -> sdfGmt.parse("2023-11-14 22:13:20"), d -> Long.toString(d.getTime())));
        out.line("sdf.badParse", out.catchEx(() -> sdfGmt.parse("nope")));

        SimpleDateFormat sdfClone = (SimpleDateFormat)sdfGmt.clone();
        sdfClone.setTimeZone(p2);
        out.line("sdf.p2Fmt", sdfClone.format(d0));
        out.line("sdf.p2Parse", out.catchVal(() -> sdfClone.parse("2023-11-15 00:13:20"), d -> Long.toString(d.getTime())));
        out.line("sdf.origUnchanged", sdfGmt.format(d0));

        SimpleDateFormat sdfMs = new SimpleDateFormat("yyyyMMddHHmmssSSS", Locale.ROOT);
        sdfMs.setTimeZone(gmt);
        out.line("sdf.msFmt", sdfMs.format(new Date(1075846136333L)));
        out.count(4);

        Calendar cal = Calendar.getInstance(gmt, Locale.ROOT);
        cal.clear();
        out.line("cal.clear", cal.getTimeInMillis());
        cal.set(2024, 2, 31, 14, 15, 16);
        cal.set(Calendar.MILLISECOND, 789);
        out.line("cal.set", cal.getTimeInMillis());
        cal.set(Calendar.MONTH, 1);
        out.line("cal.rolloverFeb", cal.getTimeInMillis());
        cal.set(Calendar.DAY_OF_MONTH, 1);
        out.line("cal.day1", cal.getTimeInMillis());
        out.count(4);

        // DateTools.round sequence over 1,000 random timestamps (1970..2100)
        Rng rng = new Rng(0x4141_0002L);
        long maxMs = 4102444800000L;
        for (int i = 0; i < 1000; i++) {
            long t = Math.abs(rng.nextLong() % maxMs);
            cal.setTimeInMillis(t);
            cal.set(Calendar.MILLISECOND, 0);
            out.mix(cal.getTimeInMillis());
            cal.set(Calendar.SECOND, 0);
            out.mix(cal.getTimeInMillis());
            cal.set(Calendar.MINUTE, 0);
            out.mix(cal.getTimeInMillis());
            cal.set(Calendar.HOUR_OF_DAY, 0);
            out.mix(cal.getTimeInMillis());
            cal.set(Calendar.DAY_OF_MONTH, 1);
            out.mix(cal.getTimeInMillis());
            cal.set(Calendar.MONTH, 0);
            out.mix(cal.getTimeInMillis());
            out.count(6);
        }
        out.digestLine("cal.roundRand");

        // DateTimeUtils round-trip across negative & positive timestamps
        long[] ts = { -86400000L, -1L, 0L, 1L, 1075846136333L, 1700000000999L };
        for (long t : ts) {
            out.mix(new Date(t).getTime());
            out.count();
        }
        out.digestLine("dateTimeUtils");

        Locale[] dfLocales = { Locale.ROOT, Locale.US };
        String[] dfLocaleNames = { "root", "us" };
        int[] dfStyles = { DateFormat.FULL, DateFormat.LONG, DateFormat.MEDIUM, DateFormat.SHORT };
        long[] sampleTimes = { 1700000000000L, 1075846136333L, 946684800000L, 0L, 1577836800000L };
        Rng dfRng = new Rng(0x4141_0021L);
        long[] randTimes = new long[100];
        for (int i = 0; i < randTimes.length; i++) {
            randTimes[i] = Math.abs(dfRng.nextLong() % maxMs);
        }

        for (int li = 0; li < dfLocales.length; li++) {
            for (int style : dfStyles) {
                DateFormat df = DateFormat.getDateInstance(style, dfLocales[li]);
                df.setTimeZone(gmt);
                for (long t : sampleTimes) {
                    Date dt = new Date(t);
                    String formatted = df.format(dt);
                    out.line("df." + dfLocaleNames[li] + "." + style + "." + t, formatted);
                    out.mix(out.catchVal(() -> df.parse(formatted), d -> Long.toString(d.getTime())));
                }
                for (long t : randTimes) {
                    String formatted = df.format(new Date(t));
                    out.mix(formatted);
                    out.mix(out.catchVal(() -> df.parse(formatted), d -> Long.toString(d.getTime())));
                    out.count();
                }
            }
        }
        out.digestLine("df.fmtRound");

        DateFormat usShort = DateFormat.getDateInstance(DateFormat.SHORT, Locale.US);
        usShort.setTimeZone(gmt);
        String[] usShortTexts = {
            "1/32/24", "2/30/24", "2/30/23", "13/1/24", "0/1/24", "1/0/24", "1/-5/24", "1/366/24",
            "1/1/24abc", " 1/1/24", "1/1/2024", "01/05/99", "12/31/00", "1/1/70", "1/1/1999", "1/1/24 12:34",
        };
        for (String text : usShortTexts) {
            usShort.setLenient(true);
            out.line("usS.L." + text, out.catchVal(() -> usShort.parse(text), d -> Long.toString(d.getTime())));
            usShort.setLenient(false);
            out.line("usS.S." + text, out.catchVal(() -> usShort.parse(text), d -> Long.toString(d.getTime())));
        }

        usShort.setLenient(false);
        DateFormat usShortClone = (DateFormat)usShort.clone();
        out.line("df.cloneLenient", out.catchVal(() -> usShortClone.parse("1/32/24"), d -> Long.toString(d.getTime())));
        usShortClone.setLenient(true);
        out.line("df.cloneIndep", out.catchVal(() -> usShort.parse("1/32/24"), d -> Long.toString(d.getTime())));

        DateFormat usFull = DateFormat.getDateInstance(DateFormat.FULL, Locale.US);
        usFull.setTimeZone(gmt);
        String[] usFullTexts = {
            "Tuesday, November 14, 2023", "Wednesday, November 14, 2023", "tuesday, november 14, 2023", "Tuesday, November 32, 2023",
        };
        for (String text : usFullTexts) {
            usFull.setLenient(true);
            out.line("usF.L." + text, out.catchVal(() -> usFull.parse(text), d -> Long.toString(d.getTime())));
            usFull.setLenient(false);
            out.line("usF.S." + text, out.catchVal(() -> usFull.parse(text), d -> Long.toString(d.getTime())));
        }

        DateFormat rootShort = DateFormat.getDateInstance(DateFormat.SHORT, Locale.ROOT);
        rootShort.setTimeZone(gmt);
        String[] rootShortTexts = {
            " 2023-11-14", "2023- 11-14", "2023-11-14abc", "2023-13-01", "2023-02-29",
            "2024-02-29", "2023-00-01", "2023-01-00", "2023-01-32", "2023-01--5", "07-9-17",
        };
        for (String text : rootShortTexts) {
            rootShort.setLenient(true);
            out.line("rtS.L." + text, out.catchVal(() -> rootShort.parse(text), d -> Long.toString(d.getTime())));
            rootShort.setLenient(false);
            out.line("rtS.S." + text, out.catchVal(() -> rootShort.parse(text), d -> Long.toString(d.getTime())));
        }

        for (int style : new int[] { DateFormat.FULL, DateFormat.LONG, DateFormat.MEDIUM }) {
            DateFormat rf = DateFormat.getDateInstance(style, Locale.ROOT);
            rf.setTimeZone(gmt);
            String formatted = rf.format(d0);
            rf.setLenient(true);
            out.line("rt." + style + ".L", out.catchVal(() -> rf.parse(formatted), d -> Long.toString(d.getTime())));
            rf.setLenient(false);
            out.line("rt." + style + ".S", out.catchVal(() -> rf.parse(formatted), d -> Long.toString(d.getTime())));
        }

        for (String text : new String[] { "20040203220856333", "20040230220856333", "20040203" }) {
            sdfMs.setLenient(true);
            out.line("dt.L." + text, out.catchVal(() -> sdfMs.parse(text), d -> Long.toString(d.getTime())));
            sdfMs.setLenient(false);
            out.line("dt.S." + text, out.catchVal(() -> sdfMs.parse(text), d -> Long.toString(d.getTime())));
        }

        for (int i = 0; i < 200; i++) {
            int y = dfRng.nextInt(100) < 50 ? 1970 + dfRng.nextInt(130) : 10 + dfRng.nextInt(90);
            int m = dfRng.nextInt(18) - 2;
            int day = dfRng.nextInt(39) - 3;
            String pre = dfRng.nextInt(4) == 0 ? " " : "";
            String suf = dfRng.nextInt(4) == 0 ? "xyz" : "";
            String s1 = pre + m + "/" + day + "/" + y + suf;
            String s2 = pre + y + "-" + m + "-" + day + suf;
            usShort.setLenient(true);
            out.mix(out.catchVal(() -> usShort.parse(s1), d -> Long.toString(d.getTime())));
            usShort.setLenient(false);
            out.mix(out.catchVal(() -> usShort.parse(s1), d -> Long.toString(d.getTime())));
            rootShort.setLenient(true);
            out.mix(out.catchVal(() -> rootShort.parse(s2), d -> Long.toString(d.getTime())));
            rootShort.setLenient(false);
            out.mix(out.catchVal(() -> rootShort.parse(s2), d -> Long.toString(d.getTime())));
        }
        out.digestLine("df.randParse");

        out.endSection("DateCalendar");
    }

    private static void checkDurationTimeUnit(CheckOut out) {
        out.section("DurationTimeUnit");
        Rng rng = new Rng(0x4141_0003L);

        long[] millisVals = {
            0L, 1L, -1L, 500L, -500L, 999L, -999L, 1000L, -1000L, -1001L,
            59999L, 60000L, -60000L, 61500L, -61500L, 3600000L, 3661005L, -3661005L,
            86400000L, Long.MAX_VALUE, Long.MIN_VALUE,
        };
        for (long ms : millisVals) {
            Duration d = Duration.ofMillis(ms);
            out.mix(d.toString());
            out.mix(out.catchVal(d::toMillis, l -> Long.toString(l)));
            out.mix(out.catchVal(d::toNanos, l -> Long.toString(l)));
            out.count();
        }
        for (long s : new long[] { 0L, 1L, -1L, 60L, 3600L, -3661L, Long.MAX_VALUE, Long.MIN_VALUE }) {
            Duration d = Duration.ofSeconds(s);
            out.mix(d.toString());
            out.mix(out.catchVal(d::toMillis, l -> Long.toString(l)));
            out.mix(out.catchVal(d::toNanos, l -> Long.toString(l)));
            out.count();
        }
        out.line("dur.eq", Duration.ofSeconds(2).equals(Duration.ofMillis(2000)));
        out.line("dur.hashEq", Duration.ofSeconds(2).hashCode() == Duration.ofMillis(2000).hashCode());
        for (int i = 0; i < 2000; i++) {
            long ms = rng.nextLong() % 100_000_000_000L;
            Duration d = Duration.ofMillis(ms);
            out.mix(d.toString());
            out.mix(d.toMillis());
            out.mix(d.toNanos());
            out.count();
        }
        out.digestLine("duration");

        TimeUnit[] units = {
            TimeUnit.NANOSECONDS, TimeUnit.MILLISECONDS, TimeUnit.SECONDS,
            TimeUnit.MINUTES, TimeUnit.HOURS, TimeUnit.DAYS,
        };
        long[] edges = {
            0L, 1L, -1L, 999L, -999L, 1000L, -1000L,
            Long.MAX_VALUE, Long.MIN_VALUE,
            Long.MAX_VALUE / 1_000_000L, Long.MAX_VALUE / 1_000_000L + 1,
            -(Long.MAX_VALUE / 1_000_000L), -(Long.MAX_VALUE / 1_000_000L) - 1,
            Long.MAX_VALUE / 1_000_000_000L, Long.MAX_VALUE / 1_000_000_000L + 1,
            Long.MIN_VALUE / 1_000_000_000L, Long.MIN_VALUE / 1_000_000_000L - 1,
        };
        for (TimeUnit dst : units) {
            for (TimeUnit src : units) {
                for (long v : edges) {
                    out.mix(dst.convert(v, src));
                    out.count();
                }
            }
            for (long v : edges) {
                out.mix(dst.toMillis(v));
                out.mix(dst.toNanos(v));
                out.mix(dst.toSeconds(v));
                out.count(3);
            }
        }
        for (int i = 0; i < 2000; i++) {
            TimeUnit src = units[rng.nextInt(units.length)];
            TimeUnit dst = units[rng.nextInt(units.length)];
            out.mix(dst.convert(rng.nextLong(), src));
            out.count();
        }
        out.line("tu.nullSrc", out.catchEx(() -> TimeUnit.SECONDS.convert(1, null)));
        out.digestLine("timeUnit");

        StringBuilder tuStr = new StringBuilder();
        for (int i = 0; i < units.length; i++) {
            if (i > 0) tuStr.append(',');
            tuStr.append(units[i].toString());
        }
        out.line("tu.str", tuStr.toString());
        out.line("inst.epoch", java.time.Instant.ofEpochMilli(0).toString());
        out.line("inst.ms", java.time.Instant.ofEpochMilli(1700000000123L).toString());
        out.line("inst.ns", java.time.Instant.ofEpochSecond(1700000000L, 123456700).toString());
        out.line("ft.epoch", java.nio.file.attribute.FileTime.fromMillis(0).toString());
        out.line("ft.trim1", java.nio.file.attribute.FileTime.fromMillis(1700000000100L).toString());
        out.line("ft.trim2", java.nio.file.attribute.FileTime.fromMillis(1700000000120L).toString());
        out.line("ft.ns", java.nio.file.attribute.FileTime.from(java.time.Instant.ofEpochSecond(1700000000L, 123456700)).toString());
        out.line("cs.utf8", java.nio.charset.StandardCharsets.UTF_8.toString());
        out.line("loc.us", Locale.US.toString());
        out.line("loc.root", Locale.ROOT.toString());
        out.count(11);

        out.endSection("DurationTimeUnit");
    }

    private static String dumpBreaks(BreakIterator bi, String text) {
        bi.setText(text);
        StringBuilder sb = new StringBuilder();
        sb.append(bi.current());
        for (int b = bi.next(); b != BreakIterator.DONE; b = bi.next()) {
            sb.append(',').append(b);
        }
        return sb.toString();
    }

    private static void checkBreakIterator(CheckOut out) {
        out.section("BreakIterator");
        BreakIterator sent = BreakIterator.getSentenceInstance(Locale.ROOT);
        BreakIterator word = BreakIterator.getWordInstance(Locale.ROOT);
        BreakIterator line = BreakIterator.getLineInstance(Locale.ROOT);
        BreakIterator[] modes = { word, sent, line };
        String[] modeNames = { "word", "sent", "line" };

        String[] sTests = {
            "",
            "Hello world.",
            "Hello world. How are you? Fine!",
            "Line one.\r\nLine two.\nLine three.",
            "Wait... What? \"Yes!\" Next sentence.",
        };
        for (int i = 0; i < sTests.length; i++) {
            out.line("sent." + i, dumpBreaks(sent, sTests[i]));
            out.count();
        }
        out.line("sent.afterDone", sent.current());
        out.line("sent.last", sent.last());
        out.line("sent.following0", sent.following(0));
        out.line("sent.isBoundary0", sent.isBoundary(0));
        out.line("sent.isBoundaryNeg", out.catchEx(() -> sent.isBoundary(-1)));
        out.line("sent.followingOob", out.catchEx(() -> sent.following(999)));
        out.line("sent.precedingOob", out.catchEx(() -> sent.preceding(-1)));
        out.line("sent.setNull", out.catchEx(() -> sent.setText((String)null)));

        sent.setText("First. Second.");
        BreakIterator sentClone = (BreakIterator)sent.clone();
        sent.next();
        out.line("sent.cloneIndep", sent.current() + ":" + sentClone.current());
        out.line("sent.textIndex", sent.getText().getIndex() + ":" + sentClone.getText().getIndex());
        out.line("sent.next2", sent.next(2) + ":" + sent.current());
        out.line("sent.nextNeg1", sent.next(-1) + ":" + sent.current());
        out.line("sent.next0", sent.next(0) + ":" + sent.current());
        out.line("sent.preceding5", sent.preceding(5) + ":" + sent.current());
        out.line("sent.preceding0", sent.preceding(0) + ":" + sent.current());
        out.line("sent.isBoundary3", sent.isBoundary(3) + ":" + sent.current());
        out.line("sent.isBoundary7", sent.isBoundary(7) + ":" + sent.current());
        out.line("sent.isBoundaryEnd", sent.isBoundary(14) + ":" + sent.current());
        out.line("sent.followingEnd", sent.following(14) + ":" + sent.current());

        sent.setText(new StringCharacterIterator("A. B."));
        StringBuilder cib = new StringBuilder();
        cib.append(sent.current());
        for (int b = sent.next(); b != BreakIterator.DONE; b = sent.next()) cib.append(',').append(b);
        out.line("sent.charIter", cib.toString());

        StringCharacterIterator slice = new StringCharacterIterator("XX First. Second. YY", 3, 17, 5);
        out.line("sci.bounds", slice.getBeginIndex() + ":" + slice.getEndIndex() + ":" + slice.getIndex() + ":" + slice.current());
        out.line("sci.firstLast", slice.first() + ":" + slice.last() + ":" + slice.next() + ":" + slice.previous());
        out.line("sci.setOob", out.catchEx(() -> slice.setIndex(2)));
        out.line("sci.emptySlice", new StringCharacterIterator("abc", 1, 1, 1).current() == java.text.CharacterIterator.DONE);
        out.line("sci.eq", slice.equals(slice.clone()));
        sent.setText(slice);
        StringBuilder sliceBreaks = new StringBuilder();
        sliceBreaks.append(sent.current());
        for (int b = sent.next(); b != BreakIterator.DONE; b = sent.next()) sliceBreaks.append(',').append(b);
        out.line("sent.slice", sliceBreaks.toString());
        out.line("sent.sliceTextIdx", sent.getText().getIndex());
        out.line("sent.slicePrev", sent.previous() + "," + sent.previous() + "," + sent.previous());

        String[] wTests = { "", "hello world", "foo123 bar!", "a+b=c\r\nd" };
        for (int i = 0; i < wTests.length; i++) {
            out.line("word." + i, dumpBreaks(word, wTests[i]));
            out.count();
        }

        String[] corpus = {
            "Apache Lucene(TM) is a high-performance, full-featured text search engine library written entirely in Java."
                + "\nIt is a technology suitable for nearly any application that requires\n"
                + "full-text search, especially cross-platform. \nApache Lucene is an open source project available for free download.",
            "Dr. Smith went to U.S.A. on Jan. 5, 2025! He paid $3.14 for didn't-miss v2.1 items.\n"
                + "next line lower.\n\nNew para! \"Quoted.\" (Parens.) foo_bar 1,000.50; end?\r\nDone.",
            "Привет, мир! Это тест интернет-магазин и т.д. Цена 12.5 руб. или 1,000 руб.\n"
                + "вторая строка с маленькой буквы.\n\nНовый абзац! «Цитата.» (Скобки.) Проверка.",
            "こんにちは世界。これはテストです！カタカナと漢字と123.45とABC。\n\n新しい段落です。東京タワーに行きました。",
        };
        String[] corpusNames = { "scanner", "edges", "ru", "ja" };
        for (int c = 0; c < corpus.length; c++) {
            for (int m = 0; m < modes.length; m++) {
                out.line("corpus." + corpusNames[c] + "." + modeNames[m], dumpBreaks(modes[m], corpus[c]));
                out.count();
            }
        }

        String[] tokens = {
            "hello", "world", "Test", "UPPER", "café", "Été", "привет", "Мир", "αβγ", "Ωmega",
            "שלום", "مرحبا", "こんにちは", "カタカナ", "東京", "한국어", "e\u0300", "a\u0301b", "か\u3099",
            "\uD83D\uDE00", "\uD835\uDC00a", "\uD840\uDC00",
            "0", "42", "1,000", "3.14", "1,000.50", "$3.14", "€99", "£5.00", "-42", "50%",
            "v2.1", "foo-bar", "foo_bar", "don't", "Dr.", "U.S.A.", "\uD835\uDFCE",
        };
        String[] wrapOpen = { "(", "[", "{", "\"", "'", "«", "\u201C" };
        String[] wrapClose = { ")", "]", "}", "\"", "'", "»", "\u201D" };
        String[] seps = {
            " ", "  ", "\t", "\u00A0", ", ", ". ", "! ", "? ", "; ", ": ", "... ",
            "\n", "\r\n", "\n\n", "\r", " - ", "/", "。", "、", "！", "",
        };
        Rng rng = new Rng(0x4141_0004L);
        java.util.ArrayList<Integer> rev = new java.util.ArrayList<>();
        java.util.ArrayList<Integer> fwd = new java.util.ArrayList<>();
        for (int t = 0; t < 2500; t++) {
            int n = rng.nextInt(9) + 4;
            StringBuilder sb = new StringBuilder();
            for (int k = 0; k < n; k++) {
                if (k > 0) sb.append(seps[rng.nextInt(seps.length)]);
                String tok = tokens[rng.nextInt(tokens.length)];
                if (rng.nextInt(6) == 0) {
                    int w = rng.nextInt(wrapOpen.length);
                    sb.append(wrapOpen[w]).append(tok).append(wrapClose[w]);
                } else {
                    sb.append(tok);
                }
            }
            String s = sb.toString();
            for (int m = 0; m < modes.length; m++) {
                BreakIterator bi = modes[m];
                bi.setText(s);
                fwd.clear();
                fwd.add(bi.current());
                out.mix(bi.current());
                for (int b = bi.next(); b != BreakIterator.DONE; b = bi.next()) {
                    fwd.add(b);
                    out.mix(b);
                }
                if (t < 200 && m != 1) {
                    rev.clear();
                    bi.last();
                    rev.add(bi.current());
                    for (int b = bi.previous(); b != BreakIterator.DONE; b = bi.previous()) {
                        rev.add(b);
                    }
                    for (int r = rev.size() - 1; r >= 0; r--) {
                        out.mix(rev.get(r));
                    }
                }
                if (t < 50) {
                    for (int q = 0; q < 4; q++) {
                        int off = rng.nextInt(s.length() + 1);
                        out.mix(bi.following(off));
                        if (m != 1) {
                            out.mix(bi.preceding(off));
                        }
                    }
                }
                out.count();
            }
        }
        out.digestLine("random.2500");
        out.count(6);

        out.endSection("BreakIterator");
    }
}
