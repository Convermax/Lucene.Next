using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Analysis.Hunspell;
[SuppressSysoutChecks(bugUrl: "prints important memory utilization stats per dictionary")]
public class TestAllDictionaries : LuceneTestCase
{
    internal static Stream<System.IO.DirectoryInfo> FindAllAffixFiles()
    {
        string dicDir = DummySystem.GetProperty("hunspell.dictionaries");
        Assume.AssumeFalse("Requires Hunspell dictionaries at -Dhunspell.dictionaries=...", dicDir == null);
        System.IO.DirectoryInfo dicPath = new DirectoryInfo(dicDir);
        return Files.Walk(dicPath).Filter(((f) => f.ToString().EndsWith(".aff"))).Sorted();
    }

    internal static Dictionary LoadDictionary(System.IO.DirectoryInfo aff)
    {
        string affPath = aff.ToString();
        System.IO.DirectoryInfo dic = new DirectoryInfo(affPath.Substring(0, affPath.Length - 4) + ".dic");
        if (Asserts.Enabled && !(Files.Exists(dic)))
            throw new InvalidOperationException(dic.ToString());
        using (System.IO.Stream dictionary = Files.NewInputStream(dic))
        using (System.IO.Stream affix = Files.NewInputStream(aff))
        {
            return new AnonymousDictionary(affix, new List<Stream> { dictionary }, false, SortingStrategy.InMemory());
        }
    }

    private sealed class AnonymousDictionary : Dictionary
    {
        public AnonymousDictionary(Stream affix, IList<Stream> dictionaries, bool ignoreCase, SortingStrategy sortingStrategy) : base(affix, dictionaries, ignoreCase, sortingStrategy)
        {
        }

        protected override bool TolerateAffixRuleCountMismatches()
        {
            return true;
        }

        protected override bool TolerateRepRuleCountMismatches()
        {
            return true;
        }
    }

    /// <summary>
    /// Hack ByteArrayInputStream to expose current position.
    /// </summary>
    private class ExposePosition : System.IO.MemoryStream
    {
        public ExposePosition(byte[] buf) : base(buf)
        {
        }

        public virtual long Position()
        {
            return base.Position;
        }
    }

    [SkippableFact]
    public virtual void TestMaxPrologueNeeded()
    {
        AtomicBoolean failTest = new AtomicBoolean();
        Dictionary<string, IList<long>> global = new LinkedHashMap<string, IList<long>>();
        foreach (System.IO.DirectoryInfo aff in FindAllAffixFiles().ToList())
        {
            Dictionary<string, IList<long>> local = new LinkedHashMap<string, IList<long>>();
            System.IO.MemoryStream baos = new System.IO.MemoryStream();
            using (ExposePosition @is = new ExposePosition(Files.ReadAllBytes(aff)))
            {
                int chr;
                while ((chr = @is.Read()) >= 0)
                {
                    baos.Write(chr);
                    if (chr == '\n')
                    {
                        string line = baos.ToString(StandardCharsets.ISO_8859_1);
                        if (!line.IsBlank())
                        {
                            string firstWord = line.SplitRegex("\\s")[0];
                            switch (firstWord)
                            {
                                case "SET":
                                case "FLAG":
                                    local.ComputeIfAbsent(firstWord, ((_) => new List<long>())).Add(@is.Position());
                                    global.ComputeIfAbsent(firstWord, ((_) => new List<long>())).Add(@is.Position());
                                    break;
                            }
                        }

                        baos.Reset();
                    }
                }
            }

            local.ForEach(((flag, positions) =>
            {
                if (positions.Count > 1)
                {
                    DummySystem.@out.Format(Locale.ROOT, "Flag %s at more than one position in %s: %s%n", flag, aff, positions);
                    failTest.Set(true);
                }
            }));
        }

        global.ForEach(((flag, positions) =>
        {
            long max = positions.Stream().MapToLong(((v) => v)).Max().OrElse(0);
            DummySystem.@out.Printf(Locale.ROOT, "Flag %s at maximum offset %s%n", flag, max);
            DummyAssert.AssertTrue("Flags beyond max prologue scan window: " + max, max < Dictionary.MAX_PROLOGUE_SCAN_WINDOW);
        }));
        if (failTest.Get())
        {
            throw new InvalidOperationException("Duplicate flags were present in at least one .aff file.");
        }
    }

    public virtual void TestDictionariesLoadSuccessfully()
    {
        AtomicInt64 memoryWithCache = new AtomicInt64();
        AtomicInt64 totalMemory = new AtomicInt64();
        AtomicInt64 totalWords = new AtomicInt64();
        int threads = Runtime.GetRuntime().AvailableProcessors();
        ExecutorService executor = Executors.NewFixedThreadPool(threads, new NamedThreadFactory("dictCheck-"));
        IList<System.IO.DirectoryInfo> failures = Collections.SynchronizedList(new List<DirectoryInfo>());
        Func<System.IO.DirectoryInfo, DummyVoid> process = ((System.IO.DirectoryInfo aff) =>
        {
            try
            {
                Dictionary dic = LoadDictionary(aff);
                new Hunspell(dic).Spell("aaaa");
                Suggester suggester = new Suggester(dic).WithSuggestibleEntryCache();
                try
                {
                    suggester.SuggestWithTimeout("aaaaaaaaaa", Hunspell.SUGGEST_TIME_LIMIT, (() =>
                    {
                    }));
                }
                catch (SuggestionTimeoutException _)
                {
                }

                totalMemory.AddAndGet(RamUsageTester.RamUsed(dic));
                memoryWithCache.AddAndGet(RamUsageTester.RamUsed(suggester));
                totalWords.AddAndGet(RamUsageTester.RamUsed(dic.words));
                DummySystem.@out.Println(aff + "\t" + MemoryUsageSummary(dic));
            }
            catch (Exception e)
            {
                failures.Add(aff);
                DummySystem.err.Println("While checking " + aff + ":");
                e.PrintStackTrace();
            }

            return null;
        });
        IList<Func<DummyVoid>> tasks = FindAllAffixFiles().Map(((aff) => (Func<DummyVoid>)((() => process.Apply(aff))))).ToList();
        try
        {
            foreach (Future<object> future in executor.InvokeAll<DummyVoid>(tasks))
            {
                future.Get();
            }

            if (!failures.IsEmpty())
            {
                throw new InvalidOperationException("Certain dictionaries failed to parse:\n  - " + failures.Stream().Map(((path) => path.ToAbsolutePath().ToString())).Collect(Collectors.Joining("\n  - ")));
            }
        }
        finally
        {
            executor.Shutdown();
            AssertTrue(executor.AwaitTermination(1, TimeUnit.MINUTES));
        }

        DummySystem.@out.Println("Total dictionaries loaded: " + tasks.Count);
        DummySystem.@out.Println("Total memory: " + RamUsageEstimator.HumanReadableUnits(totalMemory.Get()));
        DummySystem.@out.Println("Total memory for word storage: " + RamUsageEstimator.HumanReadableUnits(totalWords.Get()));
        DummySystem.@out.Println("Additional memory if withSuggestibleEntryCache is enabled: " + RamUsageEstimator.HumanReadableUnits(memoryWithCache.Get() - totalMemory.Get()));
    }

    private static string MemoryUsageSummary(Dictionary dic)
    {
        return RamUsageTester.HumanSizeOf(dic) + "\t(" + ("words=" + RamUsageTester.HumanSizeOf(dic.words) + ", ") + ("flags=" + RamUsageTester.HumanSizeOf(dic.flagLookup) + ", ") + ("strips=" + RamUsageTester.HumanSizeOf(dic.stripData) + ", ") + ("conditions=" + RamUsageTester.HumanSizeOf(dic.patterns) + ", ") + ("affixData=" + RamUsageTester.HumanSizeOf(dic.affixData) + ", ") + ("morphData=" + RamUsageTester.HumanSizeOf(dic.morphData) + ", ") + ("prefixes=" + RamUsageTester.HumanSizeOf(dic.prefixes) + ", ") + ("suffixes=" + RamUsageTester.HumanSizeOf(dic.suffixes) + ")");
    }
}