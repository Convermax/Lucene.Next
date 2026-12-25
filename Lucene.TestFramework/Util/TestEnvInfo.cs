using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Codecs;
using Lucene.Search.Similarities;
using Lucene.Util;
using static Lucene.Tests.Util.LuceneTestCaseParent;

namespace Lucene.Tests.Util;

record TestEnvInfo(string codec, string similarity, string locale, string timeZone)
{
    internal static readonly string TestEnvLead = "NOTE: test environment is:";
    internal static readonly string TestReproLead = "NOTE: reproduce with:";
    internal TestEnvInfo(Codec codec, Similarity similarity, Locale locale, TimeZoneInfo timeZone) : this(Objects.ToString(codec), Objects.ToString(similarity), Optional<Locale>.OfNullable(locale).Map(l => l.ToLanguageTag()).OrElse(null), Optional<TimeZoneInfo>.OfNullable(timeZone).Map(tz => tz.Id).OrElse(null))
    {
    }

    /// <summary>
    /// print some useful debugging information about the environment
    /// </summary>
    internal virtual string GetDebuggingInformation()
    {
        StringWriter sw = new StringWriter();
        PrintWriter pw = new PrintWriter(sw);
        pw.Println((TestEnvLead + " codec=" + codec) + (", sim=" + similarity) + (", locale=" + locale) + (", timezone=" + timeZone));
        pw.Println("NOTE: " + (JavaSystem.GetProperty("os.name") + " ") + (JavaSystem.GetProperty("os.version") + " ") + (JavaSystem.GetProperty("os.arch") + "/" + JavaSystem.GetProperty("java.vendor")) + (" " + JavaSystem.GetProperty("java.version")) + (" " + (Constants.JreIs64bit ? "(64-bit)" : "(32-bit)") + "/" + "cpus=" + Runtime.GetRuntime().AvailableProcessors() + ",") + ("threads=" + Process.GetCurrentProcess().Threads.Count + ",") + ("free=" + Runtime.GetRuntime().FreeMemory() + ",") + ("total=" + Runtime.GetRuntime().TotalMemory()));
        pw.Flush();
        return sw.ToString();
    }

    internal virtual string GetAdditionalFailureInfo(string seed, Action<StringBuilder> extraArguments)
    {
        if (TestLineDocsFile.EndsWith(JenkinsLargeLineDocsFile, StringComparison.Ordinal))
        {
            JavaSystem.Err.Println("NOTE: large line-docs file was used in this run. You have to download " + "it manually ('gradlew getEnWikiRandomLines') and use -P" + TestLineDocsFile + "=... property to point to it.");
        }

        StringBuilder b = new StringBuilder();
        b.Append(TestReproLead + " gradlew test ");
        extraArguments.Accept(b);
        // Pass the master seed.
        AddVmOpt(b, "tests.seed", seed);
        AddVmOpt(b, "tests.jvmargs", JavaSystem.GetProperty("tests.jvmargs"));
        // Test groups and multipliers.
        if (RandomMultiplier != DefaultRandomMultiplier())
            AddVmOpt(b, "tests.multiplier", RandomMultiplier);
        if (TestNightly)
            AddVmOpt(b, SyspropNightly, TestNightly);
        if (TestWeekly)
            AddVmOpt(b, SyspropWeekly, TestWeekly);
        if (TestMonster)
            AddVmOpt(b, SyspropMonster, TestMonster);
        if (TestAwaitsfix)
            AddVmOpt(b, SyspropAwaitsfix, TestAwaitsfix);
        // Codec, postings, directories.
        if (!TestCodec.Equals("random"))
            AddVmOpt(b, "tests.codec", TestCodec);
        if (!TestPostingsformat.Equals("random"))
            AddVmOpt(b, "tests.postingsformat", TestPostingsformat);
        if (!TestDocvaluesformat.Equals("random"))
            AddVmOpt(b, "tests.docvaluesformat", TestDocvaluesformat);
        if (!TestDirectoryName.Equals("random"))
            AddVmOpt(b, "tests.directory", TestDirectoryName);
        // Environment.
        if (!TestLineDocsFile.Equals(DefaultLineDocsFile))
            AddVmOpt(b, "tests.linedocsfile", TestLineDocsFile);
        if (locale != null)
        {
            AddVmOpt(b, "tests.locale", locale);
        }

        if (timeZone != null)
        {
            AddVmOpt(b, "tests.timezone", timeZone);
        }

        if (TestAssertsEnabled)
        {
            AddVmOpt(b, "tests.asserts", "true");
        }
        else
        {
            AddVmOpt(b, "tests.asserts", "false");
        }

        AddVmOpt(b, "tests.file.encoding", JavaSystem.GetProperty("file.encoding"));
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
