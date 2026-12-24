import java.io.ByteArrayOutputStream;
import java.io.PrintStream;
import java.math.BigDecimal;
import java.math.BigInteger;
import java.nio.charset.StandardCharsets;
import java.text.BreakIterator;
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
        out.line("sent.setNull", out.catchEx(() -> sent.setText((String)null)));

        sent.setText("First. Second.");
        BreakIterator sentClone = (BreakIterator)sent.clone();
        sent.next();
        out.line("sent.cloneIndep", sent.current() + ":" + sentClone.current());

        sent.setText(new StringCharacterIterator("A. B."));
        StringBuilder cib = new StringBuilder();
        cib.append(sent.current());
        for (int b = sent.next(); b != BreakIterator.DONE; b = sent.next()) cib.append(',').append(b);
        out.line("sent.charIter", cib.toString());

        String[] wTests = { "", "hello world", "foo123 bar!", "a+b=c\r\nd" };
        for (int i = 0; i < wTests.length; i++) {
            out.line("word." + i, dumpBreaks(word, wTests[i]));
            out.count();
        }
        out.count(6);

        out.endSection("BreakIterator");
    }
}
