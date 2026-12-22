using static Lucene.Tests.Util.LuceneTestCaseParent;
using Lucene.Codecs;
using Lucene.Search.Similarities;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Util;
record TestEnvInfo(string codec, string similarity, string locale, string timeZone)
{
    internal static readonly string TEST_ENV_LEAD = "NOTE: test environment is:";
    internal static readonly string TEST_REPRO_LEAD = "NOTE: reproduce with:";
    internal TestEnvInfo(Codec codec, Similarity similarity, Locale locale, TimeZoneInfo timeZone) : this(Objects.ToString(codec), Objects.ToString(similarity), Optional<Locale>.OfNullable(locale).Map(l => l.ToLanguageTag()).OrElse(null), Optional<TimeZoneInfo>.OfNullable(timeZone).Map(tz => tz.Id).OrElse(null))
    {
    }

    /// <summary>
    /// print some useful debugging information about the environment
    /// </summary>
    internal virtual string GetDebuggingInformation()
    {
        System.IO.StringWriter sw = new System.IO.StringWriter();
        PrintWriter pw = new PrintWriter(sw);
        pw.Println((TEST_ENV_LEAD + " codec=" + codec) + (", sim=" + similarity) + (", locale=" + locale) + (", timezone=" + timeZone));
        pw.Println("NOTE: " + (DummySystem.GetProperty("os.name") + " ") + (DummySystem.GetProperty("os.version") + " ") + (DummySystem.GetProperty("os.arch") + "/" + DummySystem.GetProperty("java.vendor")) + (" " + DummySystem.GetProperty("java.version")) + (" " + (Constants.JRE_IS_64BIT ? "(64-bit)" : "(32-bit)") + "/" + "cpus=" + Runtime.GetRuntime().AvailableProcessors() + ",") + ("threads=" + Process.GetCurrentProcess().Threads.Count + ",") + ("free=" + Runtime.GetRuntime().FreeMemory() + ",") + ("total=" + Runtime.GetRuntime().TotalMemory()));
        pw.Flush();
        return sw.ToString();
    }

    internal virtual string GetAdditionalFailureInfo(string seed, Action<StringBuilder> extraArguments)
    {
        if (TEST_LINE_DOCS_FILE.EndsWith(JENKINS_LARGE_LINE_DOCS_FILE, StringComparison.Ordinal))
        {
            DummySystem.err.Println("NOTE: large line-docs file was used in this run. You have to download " + "it manually ('gradlew getEnWikiRandomLines') and use -P" + TEST_LINE_DOCS_FILE + "=... property to point to it.");
        }

        StringBuilder b = new StringBuilder();
        b.Append(TEST_REPRO_LEAD + " gradlew test ");
        extraArguments.Accept(b);
        // Pass the master seed.
        AddVmOpt(b, "tests.seed", seed);
        AddVmOpt(b, "tests.jvmargs", DummySystem.GetProperty("tests.jvmargs"));
        // Test groups and multipliers.
        if (RANDOM_MULTIPLIER != DefaultRandomMultiplier())
            AddVmOpt(b, "tests.multiplier", RANDOM_MULTIPLIER);
        if (TEST_NIGHTLY)
            AddVmOpt(b, SYSPROP_NIGHTLY, TEST_NIGHTLY);
        if (TEST_WEEKLY)
            AddVmOpt(b, SYSPROP_WEEKLY, TEST_WEEKLY);
        if (TEST_MONSTER)
            AddVmOpt(b, SYSPROP_MONSTER, TEST_MONSTER);
        if (TEST_AWAITSFIX)
            AddVmOpt(b, SYSPROP_AWAITSFIX, TEST_AWAITSFIX);
        // Codec, postings, directories.
        if (!TEST_CODEC.Equals("random"))
            AddVmOpt(b, "tests.codec", TEST_CODEC);
        if (!TEST_POSTINGSFORMAT.Equals("random"))
            AddVmOpt(b, "tests.postingsformat", TEST_POSTINGSFORMAT);
        if (!TEST_DOCVALUESFORMAT.Equals("random"))
            AddVmOpt(b, "tests.docvaluesformat", TEST_DOCVALUESFORMAT);
        if (!TEST_DIRECTORY.Equals("random"))
            AddVmOpt(b, "tests.directory", TEST_DIRECTORY);
        // Environment.
        if (!TEST_LINE_DOCS_FILE.Equals(DEFAULT_LINE_DOCS_FILE))
            AddVmOpt(b, "tests.linedocsfile", TEST_LINE_DOCS_FILE);
        if (locale != null)
        {
            AddVmOpt(b, "tests.locale", locale);
        }

        if (timeZone != null)
        {
            AddVmOpt(b, "tests.timezone", timeZone);
        }

        if (TEST_ASSERTS_ENABLED)
        {
            AddVmOpt(b, "tests.asserts", "true");
        }
        else
        {
            AddVmOpt(b, "tests.asserts", "false");
        }

        AddVmOpt(b, "tests.file.encoding", DummySystem.GetProperty("file.encoding"));
        return b.ToString();
    }

    /// <summary>
    /// Append a VM option (-Dkey=value) to a {@link StringBuilder}. Add quotes if spaces or other
    /// funky characters are detected.
    /// </summary>
    internal static void AddVmOpt(StringBuilder b, string key, object value)
    {
        if (value == null)
            return;
        b.Append(" -D").Append(key).Append("=");
        string v = value.ToString();
        // Add simplistic quoting. This varies a lot from system to system and between
        // shells... ANT should have some code for doing it properly.
        if (Regex.IsMatch(v, "[\\s=']"))
        {
            v = '"' + v + '"';
        }

        b.Append(v);
    }
}