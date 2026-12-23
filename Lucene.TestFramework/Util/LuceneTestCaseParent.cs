using static Lucene.Search.DocIdSetIterator;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.Bitvectors;
using Lucene.Codecs.Hnsw;
using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Search;
using Lucene.Tests.Store;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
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
public abstract class LuceneTestCaseParent : DummyAssert, IDisposable
{
    private static readonly TestRuleMarkFailure defaultSuiteFailureMarker = new TestRuleMarkFailure();
    private static readonly FieldToType defaultFieldToType = new FieldToType();
    private static TestFrameworkInfra? defaultTestFrameworkInfra;
    private static readonly object defaultInfraLock = new object();

    private static TestFrameworkInfra GetDefaultTestFrameworkInfra()
    {
        if (defaultTestFrameworkInfra is null)
        {
            lock (defaultInfraLock)
            {
                if (defaultTestFrameworkInfra is null)
                {
                    var classEnv = new SetupAndRestoreStaticEnv(
                        () => RandomizedContext.Current().GetRandom(),
                        () => RandomizedContext.Current().GetTargetClass());
                    var tempFiles = new TemporaryFilesSupplier(
                        defaultSuiteFailureMarker,
                        () => RandomizedContext.Current().GetRandom(),
                        () => RandomizedContext.Current().GetTargetClass());
                    classEnv.Before();
                    tempFiles.Before();
                    defaultTestFrameworkInfra = new DefaultTestFrameworkInfra(classEnv, tempFiles);
                }
            }
        }
        return defaultTestFrameworkInfra;
    }

    private sealed class DefaultTestFrameworkInfra : TestFrameworkInfra
    {
        private readonly SetupAndRestoreStaticEnv classEnv;
        private readonly TemporaryFilesSupplier tempFiles;

        public DefaultTestFrameworkInfra(SetupAndRestoreStaticEnv classEnv, TemporaryFilesSupplier tempFiles)
        {
            this.classEnv = classEnv;
            this.tempFiles = tempFiles;
        }

        public Random ThreadRandom() => RandomizedContext.Current().GetRandom();
        public SetupAndRestoreStaticEnv GetClassEnv() => classEnv;
        public TemporaryFilesSupplier GetTempFilesSupplier() => tempFiles;
        public SuiteFailureState GetSuiteFailureState() => defaultSuiteFailureMarker;
        public Lucene.Document.Field NewField(Random random, string name, object value, FieldType type) =>
            defaultFieldToType.NewField(random, name, value, type);
    }

    public static int RandomIntBetween(int min, int max) => RandomNumbers.RandomIntBetween(Random(), min, max);
    public static int RandomIntBetween(Random r, int min, int max) => RandomNumbers.RandomIntBetween(r, min, max);
    public static long RandomLongBetween(long min, long max) => RandomNumbers.RandomLongBetween(Random(), min, max);
    public static long RandomLongBetween(Random r, long min, long max) => RandomNumbers.RandomLongBetween(r, min, max);

    public static float RandomFloat() => Random().NextFloat();

    protected LuceneTestCaseParent(ITestOutputHelper? helper = default)
    {
        if (helper is not null)
        {
            TestRuleLimitSysouts.AttachTestCapture(helper);
        }
        SetUp();
    }

    public virtual void SetUp()
    {
        OverrideClassDefaultQueryCache();
        OverrideTestDefaultQueryCache();
        SetupCPUCoreCount();
        SetUpExecutorService();
    }

    private bool tearDownCalled;

    public virtual void TearDown()
    {
    }

    public virtual void Dispose()
    {
        try
        {
            if (!tearDownCalled)
            {
                tearDownCalled = true;
                TearDown();
            }
        }
        finally
        {
            if (Volatile.Read(ref testFrameworkInfra) is ClassTestFrameworkInfra classInfra)
                classInfra.ResetFieldToType();
            else
                defaultFieldToType.Reset();
            RestoreIndexWriterMaxDocs();
            TestRuleLimitSysouts.DetachTestCapture();
            ShutdownExecutorService();
            ResetTestDefaultQueryCache();
            ResetClassDefaultQueryCache();
            RandomizedContext.Current().TriggerClose();
        }
    }

    public const string SYSPROP_NIGHTLY = "tests.nightly";
    public const string SYSPROP_WEEKLY = "tests.weekly";
    public const string SYSPROP_MONSTER = "tests.monster";
    public const string SYSPROP_AWAITSFIX = "tests.awaitsfix";
    public static readonly string SYSPROP_MAXFAILURES = "tests.maxfailures";
    public static readonly string SYSPROP_FAILFAST = "tests.failfast";
    /// <summary>
    /// True if and only if tests are run in verbose mode. If this flag is false tests are not expected
    /// to print any messages. Enforced with {@link TestRuleLimitSysouts}.
    /// </summary>
    public static readonly bool VERBOSE = DummySystem.SystemPropertyAsBoolean("tests.verbose", false);
    /// <summary>
    /// Enables or disables dumping of {@link InfoStream} messages.
    /// </summary>
    public static readonly bool INFOSTREAM = DummySystem.SystemPropertyAsBoolean("tests.infostream", VERBOSE);
    /// <summary>
    /// True if {@code tests.asserts} is enabled (either explicitly via the build option or, if not
    /// present, by the default assertion status on this class).
    /// </summary>
    // The asserts of the port are always on: they throw InvalidOperationException in every configuration.
    public static readonly bool TEST_ASSERTS_ENABLED = true;
    /// <summary>
    /// The default (embedded resource) lines file.
    /// </summary>
    /// <remarks>@see#TEST_LINE_DOCS_FILE</remarks>
    public static readonly string DEFAULT_LINE_DOCS_FILE = "europarl.lines.txt.gz";
    /// <summary>
    /// Random sample from enwiki used in tests. See {@code help/tests.txt}. gradle task downloading
    /// this data set: {@code gradlew getEnWikiRandomLines}.
    /// </summary>
    public static readonly string JENKINS_LARGE_LINE_DOCS_FILE = "enwiki.random.lines.txt";
    /// <summary>
    /// Gets the codec to run tests with.
    /// </summary>
    public static readonly string TEST_CODEC = DummySystem.GetProperty("tests.codec", "random");
    /// <summary>
    /// Gets the postingsFormat to run tests with.
    /// </summary>
    public static readonly string TEST_POSTINGSFORMAT = DummySystem.GetProperty("tests.postingsformat", "random");
    /// <summary>
    /// Gets the docValuesFormat to run tests with
    /// </summary>
    public static readonly string TEST_DOCVALUESFORMAT = DummySystem.GetProperty("tests.docvaluesformat", "random");
    /// <summary>
    /// Gets the directory to run tests with
    /// </summary>
    public static readonly string TEST_DIRECTORY = DummySystem.GetProperty("tests.directory", "random");
    /// <summary>
    /// The line file used in tests (by {@link LineFileDocs}).
    /// </summary>
    public static readonly string TEST_LINE_DOCS_FILE = DummySystem.GetProperty("tests.linedocsfile", DEFAULT_LINE_DOCS_FILE);
    /// <summary>
    /// Whether or not {@link LuceneTestCase.Nightly} tests should run.
    /// </summary>
    public static readonly bool TEST_NIGHTLY = DummySystem.SystemPropertyAsBoolean(SYSPROP_NIGHTLY, typeof(LuceneTestCase.NightlyAttribute).GetAnnotation<TestGroup>(typeof(TestGroup))?.Enabled ?? false);
    /// <summary>
    /// Whether or not {@link LuceneTestCase.Weekly} tests should run.
    /// </summary>
    public static readonly bool TEST_WEEKLY = DummySystem.SystemPropertyAsBoolean(SYSPROP_WEEKLY, typeof(LuceneTestCase.WeeklyAttribute).GetAnnotation<TestGroup>(typeof(TestGroup))?.Enabled ?? false);
    /// <summary>
    /// Whether or not {@link LuceneTestCase.Monster} tests should run.
    /// </summary>
    public static readonly bool TEST_MONSTER = DummySystem.SystemPropertyAsBoolean(SYSPROP_MONSTER, typeof(LuceneTestCase.MonsterAttribute).GetAnnotation<TestGroup>(typeof(TestGroup))?.Enabled ?? false);
    /// <summary>
    /// Whether or not {@link LuceneTestCase.AwaitsFix} tests should run.
    /// </summary>
    public static readonly bool TEST_AWAITSFIX = DummySystem.SystemPropertyAsBoolean(SYSPROP_AWAITSFIX, typeof(LuceneTestCase.AwaitsFixAttribute).GetAnnotation<TestGroup>(typeof(TestGroup))?.Enabled ?? false);
    /// <summary>
    /// Throttling, see {@link MockDirectoryWrapper#setThrottling(MockDirectoryWrapper.Throttling)}.
    /// </summary>
    public static readonly MockDirectoryWrapper.Throttling TEST_THROTTLING = TEST_NIGHTLY ? MockDirectoryWrapper.Throttling.SOMETIMES : MockDirectoryWrapper.Throttling.NEVER;
    /// <summary>
    /// A random multiplier which you should use when writing random tests: multiply it by the number
    /// of iterations to scale your tests (for nightly builds).
    /// </summary>
    public static readonly int RANDOM_MULTIPLIER = DummySystem.SystemPropertyAsInt("tests.multiplier", DefaultRandomMultiplier());
    /// <summary>
    /// Compute the default value of the random multiplier (based on {@link #TEST_NIGHTLY}).
    /// </summary>
    internal static int DefaultRandomMultiplier()
    {
        return TEST_NIGHTLY ? 2 : 1;
    }

    /// <summary>
    /// Leave temporary files on disk, even on successful runs.
    /// </summary>
    public static readonly bool LEAVE_TEMPORARY;
    static LuceneTestCaseParent()
    {
        bool defaultValue = false;
        foreach (string property in DummyArrays.AsList("tests.leaveTemporary", "tests.leavetemporary", "tests.leavetmpdir"))
        {
            defaultValue |= DummySystem.SystemPropertyAsBoolean(property, false);
        }

        LEAVE_TEMPORARY = defaultValue;
        CORE_DIRECTORIES = new List<string>(FS_DIRECTORIES);
        CORE_DIRECTORIES.Add(typeof(ByteBuffersDirectory).GetSimpleName());
    }

    /// <summary>
    /// Filesystem-based {@link Directory} implementations.
    /// </summary>
    protected static readonly IList<string> FS_DIRECTORIES = DummyArrays.AsList("NIOFSDirectory", "MMapDirectory");
    /// <summary>
    /// All {@link Directory} implementations.
    /// </summary>
    protected static readonly IList<string> CORE_DIRECTORIES;

    /// <summary>
    /// If specified, limits the number of method calls to each individual instance returned by {@link
    /// #random()}.
    /// </summary>
    public static readonly string SYSPROP_RANDOM_MAXCALLS = "tests.random.maxcalls";
    /// <summary>
    /// If specified, limits the number of calls {@link #random()} itself.
    /// </summary>
    public static readonly string SYSPROP_RANDOM_MAXACQUIRES = "tests.random.maxacquires";
    /// <summary>
    /// Returns a Random instance based on the current state of another Random. The returned instance
    /// should be faster for thousands of consecutive calls because it doesn't assert that it isn't
    /// shared between threads or used within the correct {@link RandomizedContext}.
    /// 
    /// <p>Use this method for local tight loops that generate a lot of random data.
    /// </summary>
    public static Random NonAssertingRandom(Random rnd)
    {
        return new Xoroshiro128PlusRandom(rnd.NextLong());
    }

    // -----------------------------------------------------------------
    // This bit is for supporting all the static method calls we have all over the place.
    // In order for both junit4 and junit5 to work, we need to make sure that each class
    // runs in isolation (so no concurrent tests at the moment) and that it provides
    // test-framework-dependent "infrastructure" like Random suppliers, test class names, etc.
    // to this class.
    // -----------------------------------------------------------------
    /// <summary>
    /// Junit4/Junit5-dependent implementations.
    /// </summary>
    protected interface TestFrameworkInfra
    {
        Random ThreadRandom();
        SetupAndRestoreStaticEnv GetClassEnv();
        TemporaryFilesSupplier GetTempFilesSupplier();
        SuiteFailureState GetSuiteFailureState();
        Lucene.Document.Field NewField(Random random, string name, object value, FieldType type);
    }

    private static TestFrameworkInfra? testFrameworkInfra;
    protected static void SetTestFrameworkInfra(TestFrameworkInfra expected, TestFrameworkInfra newInfra)
    {
        TestFrameworkInfra prev;
        if ((prev = Interlocked.CompareExchange(ref testFrameworkInfra, newInfra, expected)) != expected)
        {
            throw new Exception("Test framework infrastructure is not set to the expected value: " + prev + ", expected: " + expected);
        }
    }

    internal static IDisposable EnterClassScope(TestRuleMarkFailure failureMarker, SetupAndRestoreStaticEnv classEnv, TemporaryFilesSupplier tempFiles)
    {
        var infra = new ClassTestFrameworkInfra(failureMarker, classEnv, tempFiles);
        var prev = Interlocked.Exchange(ref testFrameworkInfra, infra);
        return new ActionDisposable(() => Interlocked.Exchange(ref testFrameworkInfra, prev));
    }

    private sealed class ClassTestFrameworkInfra : TestFrameworkInfra
    {
        private readonly TestRuleMarkFailure failureMarker;
        private readonly SetupAndRestoreStaticEnv classEnv;
        private readonly TemporaryFilesSupplier tempFiles;
        private readonly FieldToType fieldToType = new FieldToType();

        public ClassTestFrameworkInfra(TestRuleMarkFailure failureMarker, SetupAndRestoreStaticEnv classEnv, TemporaryFilesSupplier tempFiles)
        {
            this.failureMarker = failureMarker;
            this.classEnv = classEnv;
            this.tempFiles = tempFiles;
        }

        public Random ThreadRandom() => RandomizedContext.Current().GetRandom();
        public void ResetFieldToType() => fieldToType.Reset();
        public SetupAndRestoreStaticEnv GetClassEnv() => classEnv;
        public TemporaryFilesSupplier GetTempFilesSupplier() => tempFiles;
        public SuiteFailureState GetSuiteFailureState() => failureMarker;
        public Lucene.Document.Field NewField(Random random, string name, object value, FieldType type) =>
            fieldToType.NewField(random, name, value, type);
    }

    protected static TestFrameworkInfra GetTestFrameworkInfra()
    {
        return Volatile.Read(ref testFrameworkInfra) ?? GetDefaultTestFrameworkInfra();
    }

    // -----------------------------------------------------------------
    // Truly immutable fields and constants, initialized once and valid
    // for all suites ever since.
    // -----------------------------------------------------------------
    /// <summary>
    /// A {@link org.apache.lucene.search.QueryCachingPolicy} that randomly caches.
    /// </summary>
    public static readonly QueryCachingPolicy MAYBE_CACHE_POLICY = new AnonymousQueryCachingPolicy();
    private sealed class AnonymousQueryCachingPolicy : QueryCachingPolicy
    {
        public void OnUse(Query query)
        {
        }

        public bool ShouldCache(Query query)
        {
            return GetTestFrameworkInfra().ThreadRandom().NextBoolean();
        }
    }

    public static Random Random()
    {
        return (Volatile.Read(ref testFrameworkInfra) ?? GetDefaultTestFrameworkInfra()).ThreadRandom();
    }

    /// <summary>
    /// Gets a resource from the test's classpath as {@link InputStream}.
    /// </summary>
    protected virtual System.IO.Stream GetDataInputStream(string name)
    {
        return IOUtils.RequireResourceNonNull(this.GetType().GetResourceAsStream(name), name);
    }

    // these hide the deprecated DummyAssert.assertThat method
    public static void AssertThat<T, U>(T actual, Matcher<U> matcher) where T : U
    {
        MatcherAssert.AssertThat(actual, matcher);
    }

    public static void AssertThat<T, U>(string reason, T actual, Matcher<U> matcher) where T : U
    {
        MatcherAssert.AssertThat(reason, actual, matcher);
    }

    public virtual void AssertReaderEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        AssertReaderStatisticsEquals(info, leftReader, rightReader);
        AssertTermsEquals(info, leftReader, rightReader, true);
        AssertNormsEquals(info, leftReader, rightReader);
        AssertStoredFieldsEquals(info, leftReader, rightReader);
        AssertTermVectorsEquals(info, leftReader, rightReader);
        AssertDocValuesEquals(info, leftReader, rightReader);
        AssertDeletedDocsEquals(info, leftReader, rightReader);
        AssertFieldInfosEquals(info, leftReader, rightReader);
        AssertPointsEquals(info, leftReader, rightReader);
    }

    /// <summary>
    /// checks that reader-level statistics are the same
    /// </summary>
    public virtual void AssertReaderStatisticsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        // Somewhat redundant: we never delete docs
        AssertEquals(info, leftReader.MaxDoc(), rightReader.MaxDoc());
        AssertEquals(info, leftReader.NumDocs(), rightReader.NumDocs());
        AssertEquals(info, leftReader.NumDeletedDocs(), rightReader.NumDeletedDocs());
        AssertEquals(info, leftReader.HasDeletions(), rightReader.HasDeletions());
    }

    /// <summary>
    /// Fields api equivalency
    /// </summary>
    public virtual void AssertTermsEquals(string info, IndexReader leftReader, IndexReader rightReader, bool deep)
    {
        HashSet<string> leftFields = new HashSet<string>(FieldInfos.GetIndexedFields(leftReader));
        HashSet<string> rightFields = new HashSet<string>(FieldInfos.GetIndexedFields(rightReader));
        AssertEquals(info, leftFields, rightFields);
        foreach (string field in leftFields)
        {
            AssertTermsEquals(info, leftReader, MultiTerms.GetTerms(leftReader, field), MultiTerms.GetTerms(rightReader, field), deep);
        }
    }

    /// <summary>
    /// Terms api equivalency
    /// </summary>
    public virtual void AssertTermsEquals(string info, IndexReader leftReader, Terms leftTerms, Terms rightTerms, bool deep)
    {
        if (leftTerms == null || rightTerms == null)
        {
            AssertNull(info, leftTerms);
            AssertNull(info, rightTerms);
            return;
        }

        AssertTermsStatisticsEquals(info, leftTerms, rightTerms);
        AssertEquals("hasOffsets", leftTerms.HasOffsets(), rightTerms.HasOffsets());
        AssertEquals("hasPositions", leftTerms.HasPositions(), rightTerms.HasPositions());
        AssertEquals("hasPayloads", leftTerms.HasPayloads(), rightTerms.HasPayloads());
        Lucene.Index.TermsEnum leftTermsEnum = leftTerms.GetEnumerator();
        Lucene.Index.TermsEnum rightTermsEnum = rightTerms.GetEnumerator();
        AssertTermsEnumEquals(info, leftReader, leftTermsEnum, rightTermsEnum, true);
        AssertTermsSeekingEquals(info, leftTerms, rightTerms);
        if (deep)
        {
            int numIntersections = AtLeast(3);
            for (int i = 0; i < numIntersections; i++)
            {
                string re = AutomatonTestUtil.RandomRegexp(Random());
                Lucene.Util.Automaton.Automaton a = new RegExp(re, RegExp.NONE).ToAutomaton();
                a = Operations.Determinize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
                CompiledAutomaton automaton = new CompiledAutomaton(a);
                if (automaton.type == CompiledAutomaton.AUTOMATON_TYPE.NORMAL)
                {
                    // TODO: test start term too
                    Lucene.Index.TermsEnum leftIntersection = leftTerms.Intersect(automaton, null);
                    Lucene.Index.TermsEnum rightIntersection = rightTerms.Intersect(automaton, null);
                    AssertTermsEnumEquals(info, leftReader, leftIntersection, rightIntersection, Rarely());
                }
            }
        }
    }

    /// <summary>
    /// checks collection-level statistics on Terms
    /// </summary>
    public virtual void AssertTermsStatisticsEquals(string info, Terms leftTerms, Terms rightTerms)
    {
        AssertEquals(info, leftTerms.GetDocCount(), rightTerms.GetDocCount());
        AssertEquals(info, leftTerms.GetSumDocFreq(), rightTerms.GetSumDocFreq());
        AssertEquals(info, leftTerms.GetSumTotalTermFreq(), rightTerms.GetSumTotalTermFreq());
        if (leftTerms.Size() != -1 && rightTerms.Size() != -1)
        {
            AssertEquals(info, leftTerms.Size(), rightTerms.Size());
        }
    }

    /// <summary>
    /// checks the terms enum sequentially if deep is false, it does a 'shallow' test that doesnt go
    /// down to the docsenums
    /// </summary>
    public virtual void AssertTermsEnumEquals(string info, IndexReader leftReader, Lucene.Index.TermsEnum leftTermsEnum, Lucene.Index.TermsEnum rightTermsEnum, bool deep)
    {
        BytesRef term;
        PostingsEnum leftPositions = null;
        PostingsEnum rightPositions = null;
        PostingsEnum leftDocs = null;
        PostingsEnum rightDocs = null;
        while ((term = leftTermsEnum.Next()) != null)
        {
            AssertEquals(info, term, rightTermsEnum.Next());
            AssertTermStatsEquals(info, leftTermsEnum, rightTermsEnum);
            if (deep)
            {
                AssertDocsAndPositionsEnumEquals(info, leftPositions = leftTermsEnum.Postings(leftPositions, PostingsEnum.ALL), rightPositions = rightTermsEnum.Postings(rightPositions, PostingsEnum.ALL));
                AssertPositionsSkippingEquals(info, leftReader, leftTermsEnum.DocFreq(), leftPositions = leftTermsEnum.Postings(leftPositions, PostingsEnum.ALL), rightPositions = rightTermsEnum.Postings(rightPositions, PostingsEnum.ALL));
                // with freqs:
                AssertDocsEnumEquals(info, leftDocs = leftTermsEnum.Postings(leftDocs), rightDocs = rightTermsEnum.Postings(rightDocs), true);
                // w/o freqs:
                AssertDocsEnumEquals(info, leftDocs = leftTermsEnum.Postings(leftDocs, PostingsEnum.NONE), rightDocs = rightTermsEnum.Postings(rightDocs, PostingsEnum.NONE), false);
                // with freqs:
                AssertDocsSkippingEquals(info, leftReader, leftTermsEnum.DocFreq(), leftDocs = leftTermsEnum.Postings(leftDocs), rightDocs = rightTermsEnum.Postings(rightDocs), true);
                // w/o freqs:
                AssertDocsSkippingEquals(info, leftReader, leftTermsEnum.DocFreq(), leftDocs = leftTermsEnum.Postings(leftDocs, PostingsEnum.NONE), rightDocs = rightTermsEnum.Postings(rightDocs, PostingsEnum.NONE), false);
            }
        }

        AssertNull(info, rightTermsEnum.Next());
    }

    /// <summary>
    /// checks docs + freqs + positions + payloads, sequentially
    /// </summary>
    public virtual void AssertDocsAndPositionsEnumEquals(string info, PostingsEnum leftDocs, PostingsEnum rightDocs)
    {
        AssertNotNull(leftDocs);
        AssertNotNull(rightDocs);
        AssertEquals(info, -1, leftDocs.DocID());
        AssertEquals(info, -1, rightDocs.DocID());
        int docid;
        while ((docid = leftDocs.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(info, docid, rightDocs.NextDoc());
            int freq = leftDocs.Freq();
            AssertEquals(info, freq, rightDocs.Freq());
            for (int i = 0; i < freq; i++)
            {
                AssertEquals(info, leftDocs.NextPosition(), rightDocs.NextPosition());
                AssertEquals(info, leftDocs.GetPayload(), rightDocs.GetPayload());
                AssertEquals(info, leftDocs.StartOffset(), rightDocs.StartOffset());
                AssertEquals(info, leftDocs.EndOffset(), rightDocs.EndOffset());
            }
        }

        AssertEquals(info, DocIdSetIterator.NO_MORE_DOCS, rightDocs.NextDoc());
    }

    /// <summary>
    /// checks docs + freqs, sequentially
    /// </summary>
    public virtual void AssertDocsEnumEquals(string info, PostingsEnum leftDocs, PostingsEnum rightDocs, bool hasFreqs)
    {
        if (leftDocs == null)
        {
            AssertNull(rightDocs);
            return;
        }

        AssertEquals(info, -1, leftDocs.DocID());
        AssertEquals(info, -1, rightDocs.DocID());
        int docid;
        while ((docid = leftDocs.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(info, docid, rightDocs.NextDoc());
            if (hasFreqs)
            {
                AssertEquals(info, leftDocs.Freq(), rightDocs.Freq());
            }
        }

        AssertEquals(info, DocIdSetIterator.NO_MORE_DOCS, rightDocs.NextDoc());
    }

    /// <summary>
    /// checks advancing docs
    /// </summary>
    public virtual void AssertDocsSkippingEquals(string info, IndexReader leftReader, int docFreq, PostingsEnum leftDocs, PostingsEnum rightDocs, bool hasFreqs)
    {
        if (leftDocs == null)
        {
            AssertNull(rightDocs);
            return;
        }

        int docid = -1;
        int averageGap = leftReader.MaxDoc() / (1 + docFreq);
        int skipInterval = 16;
        while (true)
        {
            if (Random().NextBoolean())
            {
                // nextDoc()
                docid = leftDocs.NextDoc();
                AssertEquals(info, docid, rightDocs.NextDoc());
            }
            else
            {
                // advance()
                int skip = docid + (int)(Math.Ceiling(Math.Abs(skipInterval + Random().NextGaussian() * averageGap)));
                docid = leftDocs.Advance(skip);
                AssertEquals(info, docid, rightDocs.Advance(skip));
            }

            if (docid == DocIdSetIterator.NO_MORE_DOCS)
            {
                return;
            }

            if (hasFreqs)
            {
                AssertEquals(info, leftDocs.Freq(), rightDocs.Freq());
            }
        }
    }

    /// <summary>
    /// checks advancing docs + positions
    /// </summary>
    public virtual void AssertPositionsSkippingEquals(string info, IndexReader leftReader, int docFreq, PostingsEnum leftDocs, PostingsEnum rightDocs)
    {
        if (leftDocs == null || rightDocs == null)
        {
            AssertNull(leftDocs);
            AssertNull(rightDocs);
            return;
        }

        int docid = -1;
        int averageGap = leftReader.MaxDoc() / (1 + docFreq);
        int skipInterval = 16;
        while (true)
        {
            if (Random().NextBoolean())
            {
                // nextDoc()
                docid = leftDocs.NextDoc();
                AssertEquals(info, docid, rightDocs.NextDoc());
            }
            else
            {
                // advance()
                int skip = docid + (int)(Math.Ceiling(Math.Abs(skipInterval + Random().NextGaussian() * averageGap)));
                docid = leftDocs.Advance(skip);
                AssertEquals(info, docid, rightDocs.Advance(skip));
            }

            if (docid == DocIdSetIterator.NO_MORE_DOCS)
            {
                return;
            }

            int freq = leftDocs.Freq();
            AssertEquals(info, freq, rightDocs.Freq());
            for (int i = 0; i < freq; i++)
            {
                AssertEquals(info, leftDocs.NextPosition(), rightDocs.NextPosition());
                AssertEquals(info, leftDocs.GetPayload(), rightDocs.GetPayload());
            }
        }
    }

    private void AssertTermsSeekingEquals(string info, Terms leftTerms, Terms rightTerms)
    {
        // just an upper bound
        int numTests = AtLeast(20);
        Random random = Random();
        Lucene.Index.TermsEnum leftEnum = null;
        // collect this number of terms from the left side
        HashSet<BytesRef> tests = new HashSet<BytesRef>();
        int numPasses = 0;
        while (numPasses < 10 && tests.Count < numTests)
        {
            leftEnum = leftTerms.GetEnumerator();
            BytesRef term;
            while ((term = leftEnum.Next()) != null)
            {
                int code = random.NextInt(10);
                if (code == 0)
                {
                    // the term
                    tests.Add(BytesRef.DeepCopyOf(term));
                }
                else if (code == 1)
                {
                    // truncated subsequence of term
                    term = BytesRef.DeepCopyOf(term);
                    if (term.length > 0)
                    {
                        // truncate it
                        term.length = random.NextInt(term.length);
                    }
                }
                else if (code == 2)
                {
                    // term, but ensure a non-zero offset
                    byte[] newbytes = new byte[term.length + 5];
                    Array.Copy(term.bytes, term.offset, newbytes, 5, term.length);
                    tests.Add(new BytesRef(newbytes, 5, term.length));
                }
                else if (code == 3)
                {
                    switch (Random().NextInt(3))
                    {
                        case 0:
                            // before the first term
                            tests.Add(new BytesRef());
                            break;
                        case 1:
                            // past the last term
                            tests.Add(new BytesRef(new byte[] { (byte)(0xFF), (byte)(0xFF) }));
                            break;
                        case 2:
                            // random term
                            tests.Add(new BytesRef(TestUtil.RandomSimpleString(Random())));
                            break;
                        default:
                            throw new InvalidOperationException();
                            break;
                    }
                }
            }

            numPasses++;
        }

        Lucene.Index.TermsEnum rightEnum = rightTerms.GetEnumerator();
        List<BytesRef> shuffledTests = new List<BytesRef>(tests);
        Collections.Shuffle(shuffledTests, random);
        foreach (BytesRef b in shuffledTests)
        {
            if (Rarely())
            {
                // make new enums
                leftEnum = leftTerms.GetEnumerator();
                rightEnum = rightTerms.GetEnumerator();
            }

            bool seekExact = Random().NextBoolean();
            if (seekExact)
            {
                AssertEquals(info, leftEnum.SeekExact(b), rightEnum.SeekExact(b));
            }
            else
            {
                TermsEnum.SeekStatus leftStatus = leftEnum.SeekCeil(b);
                TermsEnum.SeekStatus rightStatus = rightEnum.SeekCeil(b);
                AssertEquals(info, leftStatus, rightStatus);
                if (leftStatus != TermsEnum.SeekStatus.END)
                {
                    AssertEquals(info, leftEnum.Term(), rightEnum.Term());
                    AssertTermStatsEquals(info, leftEnum, rightEnum);
                }
            }
        }
    }

    /// <summary>
    /// checks term-level statistics
    /// </summary>
    public virtual void AssertTermStatsEquals(string info, Lucene.Index.TermsEnum leftTermsEnum, Lucene.Index.TermsEnum rightTermsEnum)
    {
        AssertEquals(info, leftTermsEnum.DocFreq(), rightTermsEnum.DocFreq());
        AssertEquals(info, leftTermsEnum.TotalTermFreq(), rightTermsEnum.TotalTermFreq());
    }

    /// <summary>
    /// checks that norms are the same across all fields
    /// </summary>
    public virtual void AssertNormsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        HashSet<string> leftFields = new HashSet<string>(FieldInfos.GetIndexedFields(leftReader));
        HashSet<string> rightFields = new HashSet<string>(FieldInfos.GetIndexedFields(rightReader));
        AssertEquals(info, leftFields, rightFields);
        foreach (string field in leftFields)
        {
            NumericDocValues leftNorms = MultiDocValues.GetNormValues(leftReader, field);
            NumericDocValues rightNorms = MultiDocValues.GetNormValues(rightReader, field);
            if (leftNorms != null && rightNorms != null)
            {
                AssertDocValuesEquals(info, leftReader.MaxDoc(), leftNorms, rightNorms);
            }
            else
            {
                AssertNull(info, leftNorms);
                AssertNull(info, rightNorms);
            }
        }
    }

    /// <summary>
    /// checks that stored fields of all documents are the same
    /// </summary>
    public virtual void AssertStoredFieldsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        if (!(leftReader.MaxDoc() == rightReader.MaxDoc()))
            throw new InvalidOperationException("leftReader.MaxDoc()==rightReader.MaxDoc()");
        StoredFields leftStoredFields = leftReader.StoredFields();
        StoredFields rightStoredFields = rightReader.StoredFields();
        for (int i = 0; i < leftReader.MaxDoc(); i++)
        {
            Lucene.Document.Document leftDoc = leftStoredFields.Document(i);
            Lucene.Document.Document rightDoc = rightStoredFields.Document(i);
            // TODO: I think this is bogus because we don't document what the order should be
            // from these iterators, etc. I think the codec/IndexReader should be free to order this stuff
            // in whatever way it wants (e.g. maybe it packs related fields together or something)
            // To fix this, we sort the fields in both documents by name, but
            // we still assume that all instances with same name are in order:
            IComparer<IndexableField> comp = Comparator.Comparing<IndexableField, string>(f => f.Name());
            IList<IndexableField> leftFields = new List<IndexableField>(leftDoc.GetFields());
            IList<IndexableField> rightFields = new List<IndexableField>(rightDoc.GetFields());
            leftFields.Sort(comp);
            rightFields.Sort(comp);
            using IEnumerator<IndexableField> leftIterator = leftFields.GetEnumerator();
            using IEnumerator<IndexableField> rightIterator = rightFields.GetEnumerator();
            while (leftIterator.MoveNext())
            {
                AssertTrue(info, rightIterator.MoveNext());
                AssertStoredFieldEquals(info, leftIterator.Current, rightIterator.Current);
            }

            AssertFalse(info, rightIterator.MoveNext());
        }
    }

    /// <summary>
    /// checks that two stored fields are equivalent
    /// </summary>
    public virtual void AssertStoredFieldEquals(string info, IndexableField leftField, IndexableField rightField)
    {
        AssertEquals(info, leftField.Name(), rightField.Name());
        AssertEquals(info, leftField.BinaryValue(), rightField.BinaryValue());
        AssertEquals(info, leftField.StringValue(), rightField.StringValue());
        AssertEquals(info, leftField.NumericValue(), rightField.NumericValue()); // TODO: should we check the FT at all?
    }

    /// <summary>
    /// checks that term vectors across all fields are equivalent
    /// </summary>
    public virtual void AssertTermVectorsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        if (!(leftReader.MaxDoc() == rightReader.MaxDoc()))
            throw new InvalidOperationException("leftReader.MaxDoc()==rightReader.MaxDoc()");
        TermVectors leftVectors = leftReader.TermVectors();
        TermVectors rightVectors = rightReader.TermVectors();
        for (int i = 0; i < leftReader.MaxDoc(); i++)
        {
            Fields leftFields = leftVectors[i];
            Fields rightFields = rightVectors[i];
            // Fields could be null if there are no postings,
            // but then it must be null for both
            if (leftFields == null || rightFields == null)
            {
                AssertNull(info, leftFields);
                AssertNull(info, rightFields);
                return;
            }

            if (leftFields.Size() != -1 && rightFields.Size() != -1)
            {
                AssertEquals(info, leftFields.Size(), rightFields.Size());
            }

            using IEnumerator<string> leftEnum = leftFields.GetEnumerator();
            using IEnumerator<string> rightEnum = rightFields.GetEnumerator();
            while (leftEnum.MoveNext())
            {
                string field = leftEnum.Current;
                AssertTrue(info, rightEnum.MoveNext());
                AssertEquals(info, field, rightEnum.Current);
                AssertTermsEquals(info, leftReader, leftFields.Terms(field), rightFields.Terms(field), Rarely());
            }

            AssertFalse(rightEnum.MoveNext());
        }
    }

    private static HashSet<string> GetDVFields(IndexReader reader)
    {
        HashSet<string> fields = new HashSet<string>();
        foreach (FieldInfo fi in FieldInfos.GetMergedFieldInfos(reader))
        {
            if (fi.GetDocValuesType() != DocValuesType.NONE)
            {
                fields.Add(fi.name);
            }
        }

        return fields;
    }

    /// <summary>
    /// checks that docvalues across all fields are equivalent
    /// </summary>
    public virtual void AssertDocValuesEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        HashSet<string> leftFields = GetDVFields(leftReader);
        HashSet<string> rightFields = GetDVFields(rightReader);
        AssertEquals(info, leftFields, rightFields);
        foreach (string field in leftFields)
        {
            // TODO: clean this up... very messy
            {
                NumericDocValues leftValues = MultiDocValues.GetNumericValues(leftReader, field);
                NumericDocValues rightValues = MultiDocValues.GetNumericValues(rightReader, field);
                if (leftValues != null && rightValues != null)
                {
                    AssertDocValuesEquals(info, leftReader.MaxDoc(), leftValues, rightValues);
                }
                else
                {
                    AssertTrue(info + ": left numeric doc values for field=\"" + field + "\" are not null", leftValues == null || leftValues.NextDoc() == NO_MORE_DOCS);
                    AssertTrue(info + ": right numeric doc values for field=\"" + field + "\" are not null", rightValues == null || rightValues.NextDoc() == NO_MORE_DOCS);
                }
            }

            {
                BinaryDocValues leftValues = MultiDocValues.GetBinaryValues(leftReader, field);
                BinaryDocValues rightValues = MultiDocValues.GetBinaryValues(rightReader, field);
                if (leftValues != null && rightValues != null)
                {
                    while (true)
                    {
                        int docID = leftValues.NextDoc();
                        AssertEquals(docID, rightValues.NextDoc());
                        if (docID == NO_MORE_DOCS)
                        {
                            break;
                        }

                        AssertEquals(leftValues.BinaryValue(), rightValues.BinaryValue());
                    }
                }
                else
                {
                    AssertTrue(info, leftValues == null || leftValues.NextDoc() == NO_MORE_DOCS);
                    AssertTrue(info, rightValues == null || rightValues.NextDoc() == NO_MORE_DOCS);
                }
            }

            {
                SortedDocValues leftValues = MultiDocValues.GetSortedValues(leftReader, field);
                SortedDocValues rightValues = MultiDocValues.GetSortedValues(rightReader, field);
                if (leftValues != null && rightValues != null)
                {
                    // numOrds
                    AssertEquals(info, leftValues.GetValueCount(), rightValues.GetValueCount());
                    // ords
                    for (int i = 0; i < leftValues.GetValueCount(); i++)
                    {
                        BytesRef left = BytesRef.DeepCopyOf(leftValues.LookupOrd(i));
                        BytesRef right = rightValues.LookupOrd(i);
                        AssertEquals(info, left, right);
                    }

                    // bytes
                    while (true)
                    {
                        int docID = leftValues.NextDoc();
                        AssertEquals(docID, rightValues.NextDoc());
                        if (docID == NO_MORE_DOCS)
                        {
                            break;
                        }

                        BytesRef left = BytesRef.DeepCopyOf(leftValues.LookupOrd(leftValues.OrdValue()));
                        BytesRef right = rightValues.LookupOrd(rightValues.OrdValue());
                        AssertEquals(info, left, right);
                    }
                }
                else
                {
                    AssertNull(info, leftValues);
                    AssertNull(info, rightValues);
                }
            }

            {
                SortedSetDocValues leftValues = MultiDocValues.GetSortedSetValues(leftReader, field);
                SortedSetDocValues rightValues = MultiDocValues.GetSortedSetValues(rightReader, field);
                if (leftValues != null && rightValues != null)
                {
                    // numOrds
                    AssertEquals(info, leftValues.GetValueCount(), rightValues.GetValueCount());
                    // ords
                    for (int i = 0; i < leftValues.GetValueCount(); i++)
                    {
                        BytesRef left = BytesRef.DeepCopyOf(leftValues.LookupOrd(i));
                        BytesRef right = rightValues.LookupOrd(i);
                        AssertEquals(info, left, right);
                    }

                    // ord lists
                    while (true)
                    {
                        int docID = leftValues.NextDoc();
                        AssertEquals(docID, rightValues.NextDoc());
                        if (docID == NO_MORE_DOCS)
                        {
                            break;
                        }

                        AssertEquals(info, leftValues.DocValueCount(), rightValues.DocValueCount());
                        for (int i = 0; i < leftValues.DocValueCount(); i++)
                        {
                            AssertEquals(info, leftValues.NextOrd(), rightValues.NextOrd());
                        }
                    }
                }
                else
                {
                    AssertNull(info, leftValues);
                    AssertNull(info, rightValues);
                }
            }

            {
                SortedNumericDocValues leftValues = MultiDocValues.GetSortedNumericValues(leftReader, field);
                SortedNumericDocValues rightValues = MultiDocValues.GetSortedNumericValues(rightReader, field);
                if (leftValues != null && rightValues != null)
                {
                    while (true)
                    {
                        int docID = leftValues.NextDoc();
                        AssertEquals(docID, rightValues.NextDoc());
                        if (docID == NO_MORE_DOCS)
                        {
                            break;
                        }

                        AssertEquals(info, leftValues.DocValueCount(), rightValues.DocValueCount());
                        for (int j = 0; j < leftValues.DocValueCount(); j++)
                        {
                            AssertEquals(info, leftValues.NextValue(), rightValues.NextValue());
                        }
                    }
                }
                else
                {
                    AssertNull(info, leftValues);
                    AssertNull(info, rightValues);
                }
            }
        }
    }

    public virtual void AssertDocValuesEquals(string info, int num, NumericDocValues leftDocValues, NumericDocValues rightDocValues)
    {
        AssertNotNull(info, leftDocValues);
        AssertNotNull(info, rightDocValues);
        while (true)
        {
            int leftDocID = leftDocValues.NextDoc();
            int rightDocID = rightDocValues.NextDoc();
            AssertEquals(leftDocID, rightDocID);
            if (leftDocID == NO_MORE_DOCS)
            {
                return;
            }

            AssertEquals(leftDocValues.LongValue(), rightDocValues.LongValue());
        }
    }

    // TODO: this is kinda stupid, we don't delete documents in the test.
    public virtual void AssertDeletedDocsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        if (!(leftReader.NumDeletedDocs() == rightReader.NumDeletedDocs()))
            throw new InvalidOperationException("leftReader.NumDeletedDocs()==rightReader.NumDeletedDocs()");
        Bits leftBits = MultiBits.GetLiveDocs(leftReader);
        Bits rightBits = MultiBits.GetLiveDocs(rightReader);
        if (leftBits == null || rightBits == null)
        {
            AssertNull(info, leftBits);
            AssertNull(info, rightBits);
            return;
        }

        if (!(leftReader.MaxDoc() == rightReader.MaxDoc()))
            throw new InvalidOperationException("leftReader.MaxDoc()==rightReader.MaxDoc()");
        AssertEquals(info, leftBits.Length(), rightBits.Length());
        for (int i = 0; i < leftReader.MaxDoc(); i++)
        {
            AssertEquals(info, leftBits[i], rightBits[i]);
        }
    }

    public virtual void AssertFieldInfosEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        FieldInfos leftInfos = FieldInfos.GetMergedFieldInfos(leftReader);
        FieldInfos rightInfos = FieldInfos.GetMergedFieldInfos(rightReader);
        // TODO: would be great to verify more than just the names of the fields!
        TreeSet<string> left = new TreeSet<string>();
        TreeSet<string> right = new TreeSet<string>();
        foreach (FieldInfo fi in leftInfos)
        {
            left.Add(fi.name);
        }

        foreach (FieldInfo fi in rightInfos)
        {
            right.Add(fi.name);
        }

        AssertEquals(info, left, right);
    }

    // naive silly memory heavy uninversion!!  maps docID -> packed values (a Set because a given doc
    // can be multi-valued)
    private Dictionary<int, HashSet<BytesRef>> Uninvert(string fieldName, IndexReader reader)
    {
        Dictionary<int, HashSet<BytesRef>> docValues = new Dictionary<int, HashSet<BytesRef>>();
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            PointValues points = ctx.Reader().GetPointValues(fieldName);
            if (points == null)
            {
                continue;
            }

            points.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor(ctx, docValues));
        }

        return docValues;
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : PointValues.IntersectVisitor
    {
        private readonly LeafReaderContext ctx;
        private readonly Dictionary<int, HashSet<BytesRef>> docValues;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(LeafReaderContext ctx, Dictionary<int, HashSet<BytesRef>> docValues)
        {
            this.ctx = ctx;
            this.docValues = docValues;
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            int topDocID = ctx.docBase + docID;
            if (docValues.ContainsKey(topDocID) == false)
            {
                docValues.Put(topDocID, new HashSet<BytesRef>());
            }

            docValues[topDocID].Add(new BytesRef((byte[])packedValue.Clone()));
        }

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            // We pretend our query shape is so hairy that it crosses every single cell:
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }
    }

    public virtual void AssertPointsEquals(string info, IndexReader leftReader, IndexReader rightReader)
    {
        FieldInfos fieldInfos1 = FieldInfos.GetMergedFieldInfos(leftReader);
        FieldInfos fieldInfos2 = FieldInfos.GetMergedFieldInfos(rightReader);
        foreach (FieldInfo fieldInfo1 in fieldInfos1)
        {
            if (fieldInfo1.GetPointDimensionCount() != 0)
            {
                FieldInfo fieldInfo2 = fieldInfos2.FieldInfo(fieldInfo1.name);
                // same data dimension count?
                AssertEquals(info, fieldInfo2.GetPointDimensionCount(), fieldInfo2.GetPointDimensionCount());
                // same index dimension count?
                AssertEquals(info, fieldInfo2.GetPointIndexDimensionCount(), fieldInfo2.GetPointIndexDimensionCount());
                // same bytes per dimension?
                AssertEquals(info, fieldInfo2.GetPointNumBytes(), fieldInfo2.GetPointNumBytes());
                AssertEquals(info + " field=" + fieldInfo1.name, Uninvert(fieldInfo1.name, leftReader), Uninvert(fieldInfo1.name, rightReader));
            }
        }

        // make sure FieldInfos2 doesn't have any point fields that FieldInfo1 didn't have
        foreach (FieldInfo fieldInfo2 in fieldInfos2)
        {
            if (fieldInfo2.GetPointDimensionCount() != 0)
            {
                FieldInfo fieldInfo1 = fieldInfos1.FieldInfo(fieldInfo2.name);
                // same data dimension count?
                AssertEquals(info, fieldInfo2.GetPointDimensionCount(), fieldInfo1.GetPointDimensionCount());
                // same index dimension count?
                AssertEquals(info, fieldInfo2.GetPointIndexDimensionCount(), fieldInfo1.GetPointIndexDimensionCount());
                // same bytes per dimension?
                AssertEquals(info, fieldInfo2.GetPointNumBytes(), fieldInfo1.GetPointNumBytes()); // we don't need to uninvert and compare here ... we did that in the first loop above
            }
        }
    }

    /// <summary>
    /// Creates leaf slices according to the concurrency argument, that optionally leverage
    /// intra-segment concurrency by splitting segments into multiple partitions according to the
    /// maxDocsPerSlice argument.
    /// </summary>
    protected static IndexSearcher.LeafSlice[] Slices(IList<LeafReaderContext> leaves, int maxDocsPerSlice, int maxSegmentsPerSlice, LuceneTestCase.Concurrency concurrency)
    {
        if (!(concurrency != Concurrency.NONE))
            throw new InvalidOperationException("concurrency!=Concurrency.NONE");
        // Rarely test slices without partitions even though intra-segment concurrency is supported
        return IndexSearcher.Slices(leaves, maxDocsPerSlice, maxSegmentsPerSlice, concurrency == Concurrency.INTRA_SEGMENT && Frequently());
    }

    /// <summary>
    /// Gets a resource from the test's classpath as {@link Path}. This method should only be used, if
    /// a real file is needed. To get a stream, code should prefer {@link #getDataInputStream(String)}.
    /// </summary>
    protected virtual System.IO.DirectoryInfo GetDataPath(string name)
    {
        try
        {
            return new System.IO.DirectoryInfo(IOUtils.RequireResourceNonNull(this.GetType().GetResource(name), name).LocalPath);
        }
        catch (URISyntaxException e)
        {
            throw new InvalidOperationException("Invalid resource URI", e);
        }
    }

    /// <summary>
    /// Creates a {@link BytesRef} holding UTF-8 bytes for the incoming String, that sometimes uses a
    /// non-zero {@code offset}, and non-zero end-padding, to tickle latent bugs that fail to look at
    /// {@code BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef(string s)
    {
        return NewBytesRef(s.GetBytes(Encoding.UTF8));
    }

    /// <summary>
    /// Creates a copy of the incoming {@link BytesRef} that sometimes uses a non-zero {@code offset},
    /// and non-zero end-padding, to tickle latent bugs that fail to look at {@code BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef(BytesRef b)
    {
        if (!(b.IsValid()))
            throw new InvalidOperationException("b.IsValid()");
        return NewBytesRef(b.bytes, b.offset, b.length);
    }

    /// <summary>
    /// Creates a random BytesRef from the incoming bytes that sometimes uses a non-zero {@code
    /// offset}, and non-zero end-padding, to tickle latent bugs that fail to look at {@code
    /// BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef(byte[] b)
    {
        return NewBytesRef(b, 0, b.Length);
    }

    /// <summary>
    /// Creates a random empty BytesRef that sometimes uses a non-zero {@code offset}, and non-zero
    /// end-padding, to tickle latent bugs that fail to look at {@code BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef()
    {
        return NewBytesRef(new byte[0], 0, 0);
    }

    /// <summary>
    /// Creates a random empty BytesRef, with at least the requested length of bytes free, that
    /// sometimes uses a non-zero {@code offset}, and non-zero end-padding, to tickle latent bugs that
    /// fail to look at {@code BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef(int byteLength)
    {
        return NewBytesRef(new byte[byteLength], 0, byteLength);
    }

    /// <summary>
    /// Creates a copy of the incoming bytes slice that sometimes uses a non-zero {@code offset}, and
    /// non-zero end-padding, to tickle latent bugs that fail to look at {@code BytesRef.offset}.
    /// </summary>
    public static BytesRef NewBytesRef(byte[] bytesIn, int offset, int length)
    {
        if (!(bytesIn.Length >= offset + length))
            throw new InvalidOperationException("got offset=" + offset + " length=" + length + " bytesIn.length=" + bytesIn.Length);
        // randomly set a non-zero offset
        int startOffset;
        if (Random().NextBoolean())
        {
            startOffset = RandomNumbers.RandomIntBetween(Random(), 1, 20);
        }
        else
        {
            startOffset = 0;
        }

        // also randomly set an end padding:
        int endPadding;
        if (Random().NextBoolean())
        {
            endPadding = RandomNumbers.RandomIntBetween(Random(), 1, 20);
        }
        else
        {
            endPadding = 0;
        }

        byte[] bytes = new byte[startOffset + length + endPadding];
        Array.Copy(bytesIn, offset, bytes, startOffset, length);
        BytesRef it = new BytesRef(bytes, startOffset, length);
        if (!(it.IsValid()))
            throw new InvalidOperationException("it.IsValid()");
        if (RandomNumbers.RandomIntBetween(Random(), 1, 17) == 7)
        {
            // try to ferret out bugs in this method too!
            return NewBytesRef(it.bytes, it.offset, it.length);
        }

        return it;
    }

    /// <summary>
    /// Returns a set of JVM arguments to fork a JVM with the same class or module path (including any
    /// associated JVM options). The returned value may be empty. This method may throw an assertion
    /// error if fork options cannot be reliably acquired (at the moment they are collected and passed
    /// as an external file in gradle scripts).
    /// 
    /// <p><b>JVM forking is strongly discouraged as it makes test slower and more resource-hungry.
    /// Consider all alternatives first.</b>
    /// </summary>
    public static IList<string> GetJvmForkArguments()
    {
        string forkArgsFile = DummySystem.GetProperty("tests.jvmForkArgsFile");
        System.IO.DirectoryInfo forkArgsPath;
        if (forkArgsFile == null || !Files.IsRegularFile(forkArgsPath = new System.IO.DirectoryInfo(forkArgsFile)))
        {
            throw new InvalidOperationException("JVM fork arguments are not present.");
        }

        return Files.ReadAllLines(forkArgsPath, StandardCharsets.UTF_8);
    }

    /// <summary>
    /// Compares two strings with a collator, also looking to see if the strings are impacted by jdk
    /// bugs. may not avoid all jdk bugs in tests. see https://bugs.openjdk.java.net/browse/JDK-8071862
    /// </summary>
    [SuppressForbidden(reason: "dodges JDK-8071862")]
    public static int Collate(Collator collator, string s1, string s2)
    {
        int v1 = collator.Compare(s1, s2);
        int v2 = collator.GetCollationKey(s1).CompareTo(collator.GetCollationKey(s2));
        // if collation keys don't really respect collation order, things are screwed.
        AssumeTrue("hit JDK collator bug", Integer.Signum(v1) == Integer.Signum(v2));
        return v1;
    }

    /// <summary>
    /// Returns a number of at least <code>i</code>
    /// 
    /// <p>The actual number returned will be influenced by whether {@link #TEST_NIGHTLY} is active and
    /// {@link #RANDOM_MULTIPLIER}, but also with some random fudge.
    /// </summary>
    public static int AtLeast(Random random, int i)
    {
        int min = i * RANDOM_MULTIPLIER;
        int max = min + (min / 2);
        return TestUtil.NextInt(random, min, max);
    }

    public static int AtLeast(int i)
    {
        return AtLeast(Random(), i);
    }

    /// <summary>
    /// Returns true if something should happen rarely,
    /// 
    /// <p>The actual number returned will be influenced by whether {@link #TEST_NIGHTLY} is active and
    /// {@link #RANDOM_MULTIPLIER}.
    /// </summary>
    public static bool Rarely(Random random)
    {
        int p = TEST_NIGHTLY ? 5 : 1;
        p += (int)(p * Math.Log(RANDOM_MULTIPLIER));
        // never more than 20
        int min = 100 - Math.Min(p, 20);
        return random.NextInt(100) >= min;
    }

    public static bool Rarely()
    {
        return Rarely(Random());
    }

    public static bool Usually(Random random)
    {
        return !Rarely(random);
    }

    public static bool Usually()
    {
        return Usually(Random());
    }

    public static void AssumeTrue(string msg, bool condition)
    {
        RandomizedTest.AssumeTrue(msg, condition);
    }

    public static void AssumeFalse(string msg, bool condition)
    {
        RandomizedTest.AssumeFalse(msg, condition);
    }

    public static void AssumeNoException(string msg, Exception e)
    {
        RandomizedTest.AssumeNoException(msg, e);
    }

    public static void AssertFloatUlpEquals(float x, float y, short maxUlps)
    {
        AssertTrue(x + " and " + y + " are not within " + maxUlps + " ULPs of each other", TestUtil.FloatUlpEquals(x, y, maxUlps));
    }

    public static void AssertDoubleUlpEquals(double x, double y, int maxUlps)
    {
        AssertTrue(x + " and " + y + " are not within " + maxUlps + " ULPs of each other", TestUtil.DoubleUlpEquals(x, y, maxUlps));
    }

    /// <summary>
    /// Return <code>args</code> as a {@link Set} instance. The order of elements is not preserved in
    /// iterators.
    /// </summary>
    [SafeVarargs]
    public static HashSet<T> AsSet<T>(params T[] args)
    {
        return new HashSet<T>(DummyArrays.AsList(args));
    }

    /// <summary>
    /// Convenience method for logging an iterator.
    /// </summary>
    /// <param name = "label">String logged before/after the items in the iterator</param>
    /// <param name = "iter">Each next() is toString()ed and logged on its own line. If iter is null this is
    ///     logged differently then an empty iterator.</param>
    /// <param name = "stream">Stream to log messages to.</param>
    public static void DumpIterator(string label, IEnumerator<object> iter, System.IO.Stream stream)
    {
        stream.Println("*** BEGIN " + label + " ***");
        if (null == iter)
        {
            stream.Println(" ... NULL ...");
        }
        else
        {
            while (iter.MoveNext())
            {
                stream.Println(iter.Current.ToString());
            }
        }

        stream.Println("*** END " + label + " ***");
    }

    /// <summary>
    /// Convenience method for logging an array. Wraps the array in an iterator and delegates
    /// </summary>
    /// <remarks>@see#dumpIterator(String, Iterator, PrintStream)</remarks>
    public static void DumpArray(string label, object[] objs, System.IO.Stream stream)
    {
        IEnumerator<object> iter = (null == objs) ? null : DummyArrays.AsList(objs).GetEnumerator();
        DumpIterator(label, iter, stream);
    }

    /// <summary>
    /// Returns true if the file exists (can be opened), false if it cannot be opened, and (unlike
    /// Java's File.exists) throws IOException if there's some unexpected error.
    /// </summary>
    public static bool SlowFileExists(Lucene.Store.Directory dir, string fileName)
    {
        try
        {
            dir.OpenInput(fileName, IOContext.READONCE).Dispose();
            return true;
        }
        catch (System.IO.FileNotFoundException _)
        {
            return false;
        }
    }

    /// <summary>
    /// A runnable that can throw any checked exception.
    /// </summary>
    public delegate void ThrowingRunnable();

    /// <summary>
    /// A {@link java.util.function.Consumer} that can throw any checked exception.
    /// </summary>
    public delegate void ThrowingConsumer<T>(T t);

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static Exception ExpectThrows(Type expectedType, ThrowingRunnable runnable)
    {
        return ExpectThrows<Exception>(expectedType, runnable);
    }

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static Exception ExpectThrows(Type expectedType, string noExceptionMessage, ThrowingRunnable runnable)
    {
        return ExpectThrows<Exception>(expectedType, noExceptionMessage, runnable);
    }

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static Exception ExpectThrowsAnyOf(IList<Type> expectedTypes, ThrowingRunnable runnable)
    {
        return ExpectThrowsAnyOf<Exception>(expectedTypes, runnable);
    }

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static T ExpectThrows<T>(Type expectedType, ThrowingRunnable runnable)
        where T : Exception
    {
        return ExpectThrows<T>(expectedType, "Expected exception " + expectedType.GetSimpleName() + " but no exception was thrown", runnable);
    }

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static T ExpectThrows<T>(Type expectedType, string noExceptionMessage, ThrowingRunnable runnable)
        where T : Exception
    {
        Exception thrown = _expectThrows(Collections.SingletonList(expectedType), runnable);
        if (expectedType.IsInstance(thrown))
        {
            return expectedType.Cast<T>(thrown);
        }

        if (null == thrown)
        {
            throw new AssertionFailedError(noExceptionMessage);
        }

        AssertionFailedError assertion = new AssertionFailedError("Unexpected exception type, expected " + expectedType.GetSimpleName() + " but got " + thrown);
        assertion.InitCause(thrown);
        throw assertion;
    }

    /// <summary>
    /// Checks a specific exception class is thrown by the given runnable, and returns it.
    /// </summary>
    public static T ExpectThrowsAnyOf<T>(IList<Type> expectedTypes, ThrowingRunnable runnable)
        where T : Exception
    {
        if (expectedTypes.IsEmpty())
        {
            throw new InvalidOperationException("At least one expected exception type is required?");
        }

        Exception thrown = _expectThrows(expectedTypes, runnable);
        if (null != thrown)
        {
            foreach (Type expectedType in expectedTypes)
            {
                if (expectedType.IsInstance(thrown))
                {
                    return expectedType.Cast<T>(thrown);
                }
            }
        }

        IList<string> exceptionTypes = expectedTypes.Stream().Map(t => t.GetSimpleName()).ToList();
        if (thrown != null)
        {
            AssertionFailedError assertion = new AssertionFailedError("Unexpected exception type, expected any of " + exceptionTypes + " but got: " + thrown);
            assertion.InitCause(thrown);
            throw assertion;
        }
        else
        {
            throw new AssertionFailedError("Expected any of the following exception types: " + exceptionTypes + " but no exception was thrown.");
        }
    }

    /// <summary>
    /// Checks that specific wrapped and outer exception classes are thrown by the given runnable, and
    /// returns the wrapped exception.
    /// </summary>
    public static TW ExpectThrows<TO, TW>(Type expectedOuterType, Type expectedWrappedType, ThrowingRunnable runnable)
        where TO : Exception where TW : Exception
    {
        Exception thrown = _expectThrows(Collections.SingletonList(expectedOuterType), runnable);
        if (null == thrown)
        {
            throw new AssertionFailedError("Expected outer exception " + expectedOuterType.GetSimpleName() + " but no exception was thrown.");
        }

        if (expectedOuterType.IsInstance(thrown))
        {
            Exception cause = thrown.GetCause();
            if (expectedWrappedType.IsInstance(cause))
            {
                return expectedWrappedType.Cast<TW>(cause);
            }
            else
            {
                AssertionFailedError wrappedAssertion = new AssertionFailedError("Unexpected wrapped exception type, expected " + expectedWrappedType.GetSimpleName() + " but got: " + cause);
                wrappedAssertion.InitCause(thrown);
                throw wrappedAssertion;
            }
        }

        AssertionFailedError outerAssertion = new AssertionFailedError("Unexpected outer exception type, expected " + expectedOuterType.GetSimpleName() + " but got: " + thrown);
        outerAssertion.InitCause(thrown);
        throw outerAssertion;
    }

    /// <summary>
    /// Checks that one of the specified wrapped and outer exception classes are thrown by the given
    /// runnable, and returns the outer exception.
    /// 
    /// <p>This method accepts outer exceptions with no wrapped exception; an empty list of expected
    /// wrapped exception types indicates no wrapped exception.
    /// </summary>
    public static TO ExpectThrowsAnyOf<TO, TW>(LinkedHashMap<Type, IList<Type>> expectedOuterToWrappedTypes, ThrowingRunnable runnable)
        where TO : Exception where TW : Exception
    {
        IList<Type> outerClasses = new List<Type>(expectedOuterToWrappedTypes.KeySet());
        Exception thrown = _expectThrows(outerClasses, runnable);
        if (null == thrown)
        {
            IList<string> missingOuterTypes = outerClasses.Stream().Map(t => t.GetSimpleName()).ToList();
            throw new AssertionFailedError("Expected any of the following outer exception types: " + missingOuterTypes + " but no exception was thrown.");
        }

        foreach (KeyValuePair<Type, IList<Type>> entry in expectedOuterToWrappedTypes.EntrySet())
        {
            Type expectedOuterType = entry.GetKey();
            IList<Type> expectedWrappedTypes = entry.GetValue();
            Exception cause = thrown.GetCause();
            if (expectedOuterType.IsInstance(thrown))
            {
                if (expectedWrappedTypes.IsEmpty())
                {
                    // no wrapped exception
                    return null;
                }
                else
                {
                    foreach (Type expectedWrappedType in expectedWrappedTypes)
                    {
                        if (expectedWrappedType.IsInstance(cause))
                        {
                            return expectedOuterType.Cast<TO>(thrown);
                        }
                    }

                    IList<string> wrappedTypes = expectedWrappedTypes.Stream().Map(t => t.GetSimpleName()).ToList();
                    AssertionFailedError wrappedAssertion = new AssertionFailedError("Unexpected wrapped exception type, expected one of " + wrappedTypes + " but got: " + cause);
                    wrappedAssertion.InitCause(thrown);
                    throw wrappedAssertion;
                }
            }
        }

        IList<string> outerTypes = outerClasses.Stream().Map(t => t.GetSimpleName()).ToList();
        AssertionFailedError outerAssertion = new AssertionFailedError("Unexpected outer exception type, expected one of " + outerTypes + " but got: " + thrown);
        outerAssertion.InitCause(thrown);
        throw outerAssertion;
    }

    /// <summary>
    /// Helper method for {@link #expectThrows} and {@link #expectThrowsAnyOf} that takes care of
    /// propagating any {@link AssertionError} or {@link AssumptionViolatedException} instances thrown
    /// if and only if they are super classes of the <code>expectedTypes</code>. Otherwise simply
    /// returns any {@link Throwable} thrown, regardless of type, or null if the <code>runnable</code>
    /// completed w/o error.
    /// </summary>
    private static Exception _expectThrows(IList<Type> expectedTypes, ThrowingRunnable runnable)
    {
        try
        {
            runnable();
        }
        catch (Xunit.Sdk.XunitException ae)
        {
            foreach (Type expectedType in expectedTypes)
            {
                if (expectedType.IsInstance(ae))
                {
                    // user is expecting this type explicitly
                    return ae;
                }
            }

            throw;
        }
        catch (Exception ae) when (ae is AssumptionViolatedException || ae is Xunit.Sdk.SkipException)
        {
            foreach (Type expectedType in expectedTypes)
            {
                if (expectedType.IsInstance(ae))
                {
                    // user is expecting this type explicitly
                    return ae;
                }
            }

            throw;
        }
        catch (Exception e)
        {
            return e;
        }

        return null;
    }

    private static readonly StackWalker SW_NO_METHODS = StackWalker.GetInstance(StackWalker.Option.SHOW_REFLECT_FRAMES), SW_WITH_METHODS = StackWalker.GetInstance();
    /// <summary>
    /// Inspects stack trace to figure out if a method of a specific class called us.
    /// </summary>
    public static bool CallStackContains(Type clazz, string methodName)
    {
        string className = clazz.GetName();
        return SW_WITH_METHODS.Walk(((s) => s.Skip(1).AnyMatch(((f) => className.Equals(f.GetClassName()) && methodName.Equals(f.GetMethodName())))));
    }

    /// <summary>
    /// Inspects stack trace to figure out if one of the given method names (no class restriction)
    /// called us.
    /// </summary>
    public static bool CallStackContainsAnyOf(params string[] methodNames)
    {
        var names = new HashSet<string>(methodNames);
        return SW_WITH_METHODS.Walk(((s) => s.Skip(1).Map(f => f.GetMethodName()).AnyMatch(m => names.Contains(m))));
    }

    /// <summary>
    /// Inspects stack trace if the given class called us.
    /// </summary>
    public static bool CallStackContains(Type clazz)
    {
        return SW_NO_METHODS.Walk(((s) => s.Skip(1).Map(f => f.GetClassName()).AnyMatch(c => clazz.GetName().Equals(c))));
    }

    /// <summary>
    /// Tells {@link IndexWriter} to enforce the specified limit as the maximum number of documents in
    /// one index; call {@link #restoreIndexWriterMaxDocs} once your test is done.
    /// </summary>
    public virtual void SetIndexWriterMaxDocs(int limit)
    {
        INDEX_PACKAGE_ACCESS.SetIndexWriterMaxDocs(limit);
    }

    /// <summary>
    /// Returns to the default {@link IndexWriter#MAX_DOCS} limit.
    /// </summary>
    public virtual void RestoreIndexWriterMaxDocs()
    {
        INDEX_PACKAGE_ACCESS.SetIndexWriterMaxDocs(IndexWriter.MAX_DOCS);
    }

    private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    private static void ConfigureRandomCompoundFormat(Random r, CompoundFormat compoundFormat)
    {
        compoundFormat.SetShouldUseCompoundFile(r.NextBoolean());
        if (Rarely(r))
        {
            compoundFormat.SetMaxCFSSegmentSizeMB(0.2 + r.NextDouble() * 2.0);
        }
        else
        {
            compoundFormat.SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
        }
    }

    /// <summary>
    /// Some tests expect the directory to contain a single segment, and want to do tests on that
    /// segment's reader. This is an utility method to help them.
    /// </summary>
    public static LeafReader GetOnlyLeafReader(IndexReader reader)
    {
        IList<LeafReaderContext> subReaders = reader.Leaves();
        if (subReaders.Count != 1)
        {
            throw new ArgumentException(reader + " has " + subReaders.Count + " segments instead of exactly one");
        }

        return subReaders[0].Reader();
    }

    /// <summary>
    /// create a new index writer config with a snapshot deletion policy
    /// </summary>
    public static Lucene.Index.IndexWriterConfig NewSnapshotIndexWriterConfig(Analyzer analyzer)
    {
        Lucene.Index.IndexWriterConfig c = NewIndexWriterConfig(analyzer);
        c.SetIndexDeletionPolicy(new SnapshotDeletionPolicy(NoDeletionPolicy.INSTANCE));
        return c;
    }

    /// <summary>
    /// create a new index writer config with random defaults
    /// </summary>
    public static Lucene.Index.IndexWriterConfig NewIndexWriterConfig()
    {
        return NewIndexWriterConfig(new MockAnalyzer(Random()));
    }

    /// <summary>
    /// create a new index writer config with random defaults
    /// </summary>
    public static Lucene.Index.IndexWriterConfig NewIndexWriterConfig(Analyzer a)
    {
        return NewIndexWriterConfig(Random(), a);
    }

    /// <summary>
    /// create a new index writer config with random defaults using the specified random
    /// </summary>
    public static Lucene.Index.IndexWriterConfig NewIndexWriterConfig(Random r, Analyzer a)
    {
        Lucene.Index.IndexWriterConfig c = new Lucene.Index.IndexWriterConfig(a);
        ConfigureRandomCompoundFormat(r, c.GetCodec().CompoundFormat());
        c.SetSimilarity(GetTestFrameworkInfra().GetClassEnv().similarity);
        if (INFOSTREAM)
        {
            // Even though TestRuleSetupAndRestoreClassEnv calls
            // InfoStream.setDefault, we do it again here so that
            // the PrintStreamInfoStream.messageID increments so
            // that when there are separate instances of
            // IndexWriter created we see "IW 0", "IW 1", "IW 2",
            // ... instead of just always "IW 0":
            c.SetInfoStream(new SetupAndRestoreStaticEnv.ThreadNameFixingPrintStreamInfoStream(DummySystem.@out));
        }

        if (Rarely(r))
        {
            c.SetMergeScheduler(new SerialMergeScheduler());
        }
        else if (Rarely(r))
        {
            ConcurrentMergeScheduler cms;
            if (r.NextBoolean())
            {
                cms = new IntraMergeConcurrentMergeScheduler();
            }
            else
            {
                cms = new AnonymousIntraMergeConcurrentMergeScheduler();
            }

            int maxThreadCount = TestUtil.NextInt(r, 1, 4);
            int maxMergeCount = TestUtil.NextInt(r, maxThreadCount, maxThreadCount + 4);
            cms.SetMaxMergesAndThreads(maxMergeCount, maxThreadCount);
            if (r.NextBoolean())
            {
                cms.DisableAutoIOThrottle();
                AssertFalse(cms.GetAutoIOThrottle());
            }

            cms.SetForceMergeMBPerSec(10 + 10 * r.NextDouble());
            c.SetMergeScheduler(cms);
        }
        else
        {
            // Always use consistent settings, else CMS's dynamic (SSD or not)
            // defaults can change, hurting reproducibility:
            ConcurrentMergeScheduler cms = r.NextBoolean() ? new IntraMergeConcurrentMergeScheduler() : new ConcurrentMergeScheduler();
            // Only 1 thread can run at once (should maybe help reproducibility),
            // with up to 3 pending merges before segment-producing threads are
            // stalled:
            cms.SetMaxMergesAndThreads(3, 1);
            c.SetMergeScheduler(cms);
        }

        if (r.NextBoolean())
        {
            if (Rarely(r))
            {
                // crazy value
                c.SetMaxBufferedDocs(TestUtil.NextInt(r, 2, 15));
            }
            else
            {
                // reasonable value
                c.SetMaxBufferedDocs(TestUtil.NextInt(r, 16, 1000));
            }
        }

        c.SetMergePolicy(NewMergePolicy(r));
        if (Rarely(r))
        {
            c.SetMergedSegmentWarmer(new SimpleMergedSegmentWarmer(c.GetInfoStream()).Warm);
        }

        c.SetUseCompoundFile(r.NextBoolean());
        c.SetReaderPooling(r.NextBoolean());
        if (Rarely(r))
        {
            c.SetCheckPendingFlushUpdate(false);
        }

        if (Rarely(r))
        {
            c.SetIndexWriterEventListener(new MockIndexWriterEventListener());
        }

        switch (r.NextInt(3))
        {
            case 0:
                // Disable merge on refresh
                c.SetMaxFullFlushMergeWaitMillis(0L);
                break;
            case 1:
                // Very low timeout, merges will likely not be able to run in time
                c.SetMaxFullFlushMergeWaitMillis(1L);
                break;
            default:
                // Very long timeout, merges will almost always be able to run in time
                c.SetMaxFullFlushMergeWaitMillis(1000L);
                break;
        }

        c.SetMaxFullFlushMergeWaitMillis(Rarely(r) ? AtLeast(r, 1000) : AtLeast(r, 200));
        return c;
    }

    private sealed class AnonymousIntraMergeConcurrentMergeScheduler : IntraMergeConcurrentMergeScheduler
    {
        protected override bool MaybeStall(MergeSource mergeSource)
        {
            lock (this)
            {
                return true;
            }
        }
    }

    public static MergePolicy NewMergePolicy(Random r)
    {
        return NewMergePolicy(r, true);
    }

    public static MergePolicy NewMergePolicy(Random r, bool includeMockMP)
    {
        if (includeMockMP && Rarely(r))
        {
            return new MockRandomMergePolicy(r);
        }
        else if (r.NextBoolean())
        {
            return NewTieredMergePolicy(r);
        }
        else if (Rarely(r))
        {
            return NewAlcoholicMergePolicy(r, GetTestFrameworkInfra().GetClassEnv().timeZone);
        }

        return NewLogMergePolicy(r);
    }

    public static MergePolicy NewMergePolicy()
    {
        return NewMergePolicy(Random());
    }

    public static LogMergePolicy NewLogMergePolicy()
    {
        return NewLogMergePolicy(Random());
    }

    public static TieredMergePolicy NewTieredMergePolicy()
    {
        return NewTieredMergePolicy(Random());
    }

    public static AlcoholicMergePolicy NewAlcoholicMergePolicy()
    {
        return NewAlcoholicMergePolicy(Random(), GetTestFrameworkInfra().GetClassEnv().timeZone);
    }

    public static AlcoholicMergePolicy NewAlcoholicMergePolicy(Random r, TimeZoneInfo tz)
    {
        return new AlcoholicMergePolicy(tz, new Random((int)r.NextLong()));
    }

    public static LogMergePolicy NewLogMergePolicy(Random r)
    {
        LogMergePolicy logmp = r.NextBoolean() ? new LogDocMergePolicy() : new LogByteSizeMergePolicy();
        logmp.SetCalibrateSizeByDeletes(r.NextBoolean());
        logmp.SetTargetSearchConcurrency(TestUtil.NextInt(r, 1, 16));
        if (Rarely(r))
        {
            logmp.SetMergeFactor(TestUtil.NextInt(r, 2, 9));
        }
        else
        {
            logmp.SetMergeFactor(TestUtil.NextInt(r, 10, 50));
        }

        return logmp;
    }

    public static TieredMergePolicy NewTieredMergePolicy(Random r)
    {
        TieredMergePolicy tmp = new TieredMergePolicy();
        if (Rarely(r))
        {
            tmp.SetMaxMergedSegmentMB(0.2 + r.NextDouble() * 2.0);
        }
        else
        {
            tmp.SetMaxMergedSegmentMB(10 + r.NextDouble() * 100);
        }

        tmp.SetFloorSegmentMB(0.2 + r.NextDouble() * 2.0);
        tmp.SetForceMergeDeletesPctAllowed(0.0 + r.NextDouble() * 30.0);
        if (Rarely(r))
        {
            tmp.SetSegmentsPerTier(TestUtil.NextInt(r, 2, 20));
        }
        else
        {
            tmp.SetSegmentsPerTier(TestUtil.NextInt(r, 10, 50));
        }

        if (Rarely(r))
        {
            tmp.SetTargetSearchConcurrency(TestUtil.NextInt(r, 10, 50));
        }
        else
        {
            tmp.SetTargetSearchConcurrency(TestUtil.NextInt(r, 2, 20));
        }

        tmp.SetDeletesPctAllowed(20 + r.NextDouble() * 30);
        return tmp;
    }

    public static LogMergePolicy NewLogMergePolicy(int mergeFactor)
    {
        LogMergePolicy logmp = NewLogMergePolicy();
        logmp.SetMergeFactor(mergeFactor);
        return logmp;
    }

    internal enum LiveIWCFlushMode
    {
        BY_RAM,
        BY_DOCS,
        EITHER
    }

    // if you want it in LiveIndexWriterConfig: it must and will be tested here.
    public static void MaybeChangeLiveIndexWriterConfig(Random r, LiveIndexWriterConfig c)
    {
        bool didChange = false;
        string previous = c.ToString();
        if (Rarely(r))
        {
            // change flush parameters:
            // this is complicated because the api requires you "invoke setters in a magical order!"
            // LUCENE-5661: workaround for race conditions in the API
            lock (c)
            {
                bool flushByRAM;
                switch (GetTestFrameworkInfra().GetClassEnv().GetLiveIWCFlushMode())
                {
                    case LiveIWCFlushMode.BY_RAM:
                        flushByRAM = true;
                        break;
                    case LiveIWCFlushMode.BY_DOCS:
                        flushByRAM = false;
                        break;
                    case LiveIWCFlushMode.EITHER:
                        flushByRAM = r.NextBoolean();
                        break;
                    default:
                        throw new InvalidOperationException();
                }

                if (flushByRAM)
                {
                    c.SetRAMBufferSizeMB(TestUtil.NextInt(r, 1, 10));
                    c.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
                }
                else
                {
                    if (Rarely(r))
                    {
                        // crazy value
                        c.SetMaxBufferedDocs(TestUtil.NextInt(r, 2, 15));
                    }
                    else
                    {
                        // reasonable value
                        c.SetMaxBufferedDocs(TestUtil.NextInt(r, 16, 1000));
                    }

                    c.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
                }
            }

            didChange = true;
        }

        if (Rarely(r))
        {
            IndexWriter.IndexReaderWarmer curWarmer = c.GetMergedSegmentWarmer();
            if (curWarmer == null || curWarmer is SimpleMergedSegmentWarmer)
            {
                // change warmer parameters
                if (r.NextBoolean())
                {
                    c.SetMergedSegmentWarmer(new SimpleMergedSegmentWarmer(c.GetInfoStream()).Warm);
                }
                else
                {
                    c.SetMergedSegmentWarmer(null);
                }
            }

            didChange = true;
        }

        if (Rarely(r))
        {
            // change CFS flush parameters
            c.SetUseCompoundFile(r.NextBoolean());
            didChange = true;
        }

        if (Rarely(r))
        {
            // change CMS merge parameters
            MergeScheduler ms = c.GetMergeScheduler();
            if (ms is ConcurrentMergeScheduler cms)
            {
                int maxThreadCount = TestUtil.NextInt(r, 1, 4);
                int maxMergeCount = TestUtil.NextInt(r, maxThreadCount, maxThreadCount + 4);
                bool enableAutoIOThrottle = r.NextBoolean();
                if (enableAutoIOThrottle)
                {
                    cms.EnableAutoIOThrottle();
                }
                else
                {
                    cms.DisableAutoIOThrottle();
                }

                cms.SetMaxMergesAndThreads(maxMergeCount, maxThreadCount);
                didChange = true;
            }
        }

        if (Rarely(r))
        {
            MergePolicy mp = c.GetMergePolicy();
            ConfigureRandomCompoundFormat(r, c.GetCodec().CompoundFormat());
            if (mp is LogMergePolicy logmp)
            {
                logmp.SetCalibrateSizeByDeletes(r.NextBoolean());
                if (Rarely(r))
                {
                    logmp.SetMergeFactor(TestUtil.NextInt(r, 2, 9));
                }
                else
                {
                    logmp.SetMergeFactor(TestUtil.NextInt(r, 10, 50));
                }
            }
            else if (mp is TieredMergePolicy tmp)
            {
                if (Rarely(r))
                {
                    tmp.SetMaxMergedSegmentMB(0.2 + r.NextDouble() * 2.0);
                }
                else
                {
                    tmp.SetMaxMergedSegmentMB(r.NextDouble() * 100);
                }

                tmp.SetFloorSegmentMB(0.2 + r.NextDouble() * 2.0);
                tmp.SetForceMergeDeletesPctAllowed(0.0 + r.NextDouble() * 30.0);
                if (Rarely(r))
                {
                    tmp.SetSegmentsPerTier(TestUtil.NextInt(r, 2, 20));
                }
                else
                {
                    tmp.SetSegmentsPerTier(TestUtil.NextInt(r, 10, 50));
                }

                ConfigureRandomCompoundFormat(r, c.GetCodec().CompoundFormat());
                tmp.SetDeletesPctAllowed(20 + r.NextDouble() * 30);
            }

            didChange = true;
        }

        if (VERBOSE && didChange)
        {
            string current = c.ToString();
            string[] previousLines = previous.Split("\n");
            string[] currentLines = current.Split("\n");
            StringBuilder diff = new StringBuilder();
            // this should always be the case, diff each line
            if (previousLines.Length == currentLines.Length)
            {
                for (int i = 0; i < previousLines.Length; i++)
                {
                    if (!previousLines[i].Equals(currentLines[i]))
                    {
                        diff.Append("- ").Append(previousLines[i]).Append("\n");
                        diff.Append("+ ").Append(currentLines[i]).Append("\n");
                    }
                }
            }
            else
            {
                // but just in case of something ridiculous...
                diff.Append(current);
            }

            // its possible to be empty, if we "change" a value to what it had before.
            if (diff.Length > 0)
            {
                DummySystem.@out.Println("NOTE: LuceneTestCase: randomly changed IWC's live settings:");
                DummySystem.@out.Println(diff);
            }
        }
    }

    public static Lucene.Document.Field NewStringField(string name, string value, Lucene.Document.Field.Store stored)
    {
        return NewField(Random(), name, value, stored == Lucene.Document.Field.Store.YES ? StringField.TYPE_STORED : StringField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewStringField(string name, BytesRef value, Lucene.Document.Field.Store stored)
    {
        return NewField(Random(), name, value, stored == Lucene.Document.Field.Store.YES ? StringField.TYPE_STORED : StringField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewTextField(string name, string value, Lucene.Document.Field.Store stored)
    {
        return NewField(Random(), name, value, stored == Lucene.Document.Field.Store.YES ? TextField.TYPE_STORED : TextField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewStringField(Random random, string name, string value, Lucene.Document.Field.Store stored)
    {
        return NewField(random, name, value, stored == Lucene.Document.Field.Store.YES ? StringField.TYPE_STORED : StringField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewStringField(Random random, string name, BytesRef value, Lucene.Document.Field.Store stored)
    {
        return NewField(random, name, value, stored == Lucene.Document.Field.Store.YES ? StringField.TYPE_STORED : StringField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewTextField(Random random, string name, string value, Lucene.Document.Field.Store stored)
    {
        return NewField(random, name, value, stored == Lucene.Document.Field.Store.YES ? TextField.TYPE_STORED : TextField.TYPE_NOT_STORED);
    }

    public static Lucene.Document.Field NewField(string name, string value, FieldType type)
    {
        return NewField(Random(), name, value, type);
    }

    public static Lucene.Document.Field NewField(Random random, string name, object value, FieldType type)
    {
        // TODO: if we can pull out the "make term vector options
        // consistent across all instances of the same field name"
        // write-once schema sort of helper class then we can
        // remove the sync here.  We can also fold the random
        // "enable norms" (now commented out, below) into that:
        return GetTestFrameworkInfra().NewField(random, name, value, type);
    }

    private static readonly string[] availableLanguageTags = Locale.GetAvailableLocales().Select(l => l.ToLanguageTag()).OrderBy(x => x, StringComparer.Ordinal).Distinct().ToArray();
    /// <summary>
    /// Return a random Locale from the available locales on the system.
    /// </summary>
    /// <remarks>@see<a href="http://issues.apache.org/jira/browse/LUCENE-4020">LUCENE-4020</a></remarks>
    public static Locale RandomLocale(Random random)
    {
        return LocaleForLanguageTag(availableLanguageTags[random.NextInt(availableLanguageTags.Length)]);
    }

    /// <summary>
    /// Time zone IDs that cause a deprecation warning in JDK 25.
    /// </summary>
    private static readonly HashSet<string> DEPRECATED_TIME_ZONE_IDS_JDK25 = Set.Of("ACT", "AET", "AGT", "ART", "AST", "BET", "BST", "CAT", "CNT", "CST", "CTT", "EAT", "ECT", "EST", "HST", "IET", "IST", "JST", "MIT", "MST", "NET", "NST", "PLT", "PNT", "PRT", "PST", "SST", "VST");
    /// <summary>
    /// Return a random TimeZone from the available timezones on the system
    /// </summary>
    /// <remarks>@see<a href="http://issues.apache.org/jira/browse/LUCENE-4020">LUCENE-4020</a></remarks>
    public static TimeZoneInfo RandomTimeZone(Random random)
    {
        var tzs = TimeZoneInfo.GetSystemTimeZones();
        return tzs[random.NextInt(tzs.Count)];
    }

    /// <summary>
    /// return a Locale object equivalent to its programmatic name
    /// </summary>
    public static Locale LocaleForLanguageTag(string languageTag)
    {
        return new Locale.Builder().SetLanguageTag(languageTag).Build();
    }

    /// <summary>
    /// Returns a new Directory instance. Use this when the test does not care about the specific
    /// Directory implementation (most tests).
    /// 
    /// <p>The Directory is wrapped with {@link BaseDirectoryWrapper}. this means usually it will be
    /// picky, such as ensuring that you properly close it and all open files in your test. It will
    /// emulate some features of Windows, such as not allowing open files to be overwritten.
    /// </summary>
    public static BaseDirectoryWrapper NewDirectory()
    {
        return NewDirectory(Random());
    }

    /// <summary>
    /// Like {@link #newDirectory} except randomly the {@link VirusCheckingFS} may be installed
    /// </summary>
    public static BaseDirectoryWrapper NewMaybeVirusCheckingDirectory()
    {
        if (Random().NextInt(5) == 4)
        {
            System.IO.FileSystemInfo path = AddVirusChecker(CreateTempDir());
            return NewFSDirectory(path);
        }
        else
        {
            return NewDirectory(Random());
        }
    }

    /// <summary>
    /// Returns a new Directory instance, using the specified random. See {@link #newDirectory()} for
    /// more information.
    /// </summary>
    public static BaseDirectoryWrapper NewDirectory(Random r)
    {
        return WrapDirectory(r, NewDirectoryImpl(r, TEST_DIRECTORY), Rarely(r), false);
    }

    /// <summary>
    /// Returns a new Directory instance, using the specified random. See {@link #newDirectory()} for
    /// more information.
    /// </summary>
    public static BaseDirectoryWrapper NewDirectory(Random r, LockFactory lf)
    {
        return WrapDirectory(r, NewDirectoryImpl(r, TEST_DIRECTORY, lf), Rarely(r), false);
    }

    public static MockDirectoryWrapper NewMockDirectory()
    {
        return NewMockDirectory(Random());
    }

    public static MockDirectoryWrapper NewMockDirectory(Random r)
    {
        return (MockDirectoryWrapper)(WrapDirectory(r, NewDirectoryImpl(r, TEST_DIRECTORY), false, false));
    }

    public static MockDirectoryWrapper NewMockDirectory(Random r, LockFactory lf)
    {
        return (MockDirectoryWrapper)(WrapDirectory(r, NewDirectoryImpl(r, TEST_DIRECTORY, lf), false, false));
    }

    public static MockDirectoryWrapper NewMockFSDirectory(System.IO.FileSystemInfo f)
    {
        return (MockDirectoryWrapper)(NewFSDirectory(f, FSLockFactory.GetDefault(), false));
    }

    public static MockDirectoryWrapper NewMockFSDirectory(System.IO.FileSystemInfo f, LockFactory lf)
    {
        return (MockDirectoryWrapper)(NewFSDirectory(f, lf, false));
    }

    public static System.IO.FileSystemInfo AddVirusChecker(System.IO.FileSystemInfo path)
    {
        if (TestUtil.HasVirusChecker(path) == false)
        {
            VirusCheckingFS fs = new VirusCheckingFS(path.GetFileSystem(), Random().NextLong());
            path = fs.WrapPath(path);
        }

        return path;
    }

    /// <summary>
    /// Returns a new Directory instance, with contents copied from the provided directory. See {@link
    /// #newDirectory()} for more information.
    /// </summary>
    public static BaseDirectoryWrapper NewDirectory(Lucene.Store.Directory d)
    {
        return NewDirectory(Random(), d);
    }

    /// <summary>
    /// Returns a new FSDirectory instance over the given file, which must be a folder.
    /// </summary>
    public static BaseDirectoryWrapper NewFSDirectory(System.IO.FileSystemInfo f)
    {
        return NewFSDirectory(f, FSLockFactory.GetDefault());
    }

    /// <summary>
    /// Like {@link #newFSDirectory(Path)}, but randomly insert {@link VirusCheckingFS}
    /// </summary>
    public static BaseDirectoryWrapper NewMaybeVirusCheckingFSDirectory(System.IO.FileSystemInfo f)
    {
        if (Random().NextInt(5) == 4)
        {
            f = AddVirusChecker(f);
        }

        return NewFSDirectory(f, FSLockFactory.GetDefault());
    }

    /// <summary>
    /// Returns a new FSDirectory instance over the given file, which must be a folder.
    /// </summary>
    public static BaseDirectoryWrapper NewFSDirectory(System.IO.FileSystemInfo f, LockFactory lf)
    {
        return NewFSDirectory(f, lf, Rarely());
    }

    private static BaseDirectoryWrapper NewFSDirectory(System.IO.FileSystemInfo f, LockFactory lf, bool bare)
    {
        string fsdirClass = TEST_DIRECTORY;
        if (fsdirClass.Equals("random"))
        {
            fsdirClass = RandomPicks.RandomFrom(Random(), FS_DIRECTORIES);
        }

        Type clazz;
        try
        {
            try
            {
                clazz = CommandLineUtil.LoadFSDirectoryClass(fsdirClass);
            }
            catch (InvalidCastException _)
            {
                // TEST_DIRECTORY is not a sub-class of FSDirectory, so draw one at random
                fsdirClass = RandomPicks.RandomFrom(Random(), FS_DIRECTORIES);
                clazz = CommandLineUtil.LoadFSDirectoryClass(fsdirClass);
            }

            Lucene.Store.Directory fsdir = NewFSDirectoryImpl(clazz, f, lf);
            return WrapDirectory(Random(), fsdir, bare, true);
        }
        catch (Exception e)
        {
            Rethrow.DoRethrow(e);
            // dummy to prevent compiler failure
            throw null;
        }
    }

    private static Lucene.Store.Directory NewFileSwitchDirectory(Random random, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2)
    {
        IList<string> fileExtensions = DummyArrays.AsList("fdt", "fdx", "tim", "tip", "si", "fnm", "pos", "dii", "dim", "nvm", "nvd", "dvm", "dvd");
        Collections.Shuffle(fileExtensions, random);
        fileExtensions = fileExtensions.SubList(0, 1 + random.NextInt(fileExtensions.Count));
        return new FileSwitchDirectory(new HashSet<string>(fileExtensions), dir1, dir2, true);
    }

    /// <summary>
    /// Returns a new Directory instance, using the specified random with contents copied from the
    /// provided directory. See {@link #newDirectory()} for more information.
    /// </summary>
    public static BaseDirectoryWrapper NewDirectory(Random r, Lucene.Store.Directory d)
    {
        Lucene.Store.Directory impl = NewDirectoryImpl(r, TEST_DIRECTORY);
        foreach (string file in d.ListAll())
        {
            if (file.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) || IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches())
            {
                impl.CopyFrom(d, file, file, NewIOContext(r));
            }
        }

        return WrapDirectory(r, impl, Rarely(r), false);
    }

    private static BaseDirectoryWrapper WrapDirectory(Random random, Lucene.Store.Directory directory, bool bare, bool filesystem)
    {
        // IOContext randomization might make NRTCachingDirectory make bad decisions, so avoid
        // using it if the user requested a filesystem directory.
        if (Rarely(random) && !bare && filesystem == false)
        {
            directory = new NRTCachingDirectory(directory, random.NextDouble(), random.NextDouble());
        }

        BaseDirectoryWrapper dir;
        if (bare)
        {
            dir = new RawDirectoryWrapper(directory);
        }
        else
        {
            MockDirectoryWrapper mock = new MockDirectoryWrapper(random, directory);
            mock.SetThrottling(TEST_THROTTLING);
            dir = mock;
        }

        GetTestFrameworkInfra().GetTempFilesSupplier().RegisterToCloseAfterSuite(new AssertDirectoryClosed(dir, GetTestFrameworkInfra().GetSuiteFailureState()));
        return dir;
    }

    private static Lucene.Store.Directory NewFSDirectoryImpl(Type clazz, System.IO.FileSystemInfo path, LockFactory lf)
    {
        FSDirectory d = null;
        try
        {
            d = CommandLineUtil.NewFSDirectory(clazz, path, lf);
        }
        catch (ReflectiveOperationException e)
        {
            Rethrow.DoRethrow(e);
        }

        return d;
    }

    internal static Lucene.Store.Directory NewDirectoryImpl(Random random, string clazzName)
    {
        return NewDirectoryImpl(random, clazzName, FSLockFactory.GetDefault());
    }

    internal static Lucene.Store.Directory NewDirectoryImpl(Random random, string clazzName, LockFactory lf)
    {
        if (clazzName.Equals("random"))
        {
            if (Rarely(random))
            {
                clazzName = RandomPicks.RandomFrom(random, CORE_DIRECTORIES);
            }
            else if (Rarely(random))
            {
                string clazzName1 = Rarely(random) ? RandomPicks.RandomFrom(random, CORE_DIRECTORIES) : typeof(ByteBuffersDirectory).GetName();
                string clazzName2 = Rarely(random) ? RandomPicks.RandomFrom(random, CORE_DIRECTORIES) : typeof(ByteBuffersDirectory).GetName();
                return NewFileSwitchDirectory(random, NewDirectoryImpl(random, clazzName1, lf), NewDirectoryImpl(random, clazzName2, lf));
            }
            else
            {
                clazzName = typeof(ByteBuffersDirectory).GetName();
            }
        }

        try
        {
            Type clazz = CommandLineUtil.LoadDirectoryClass(clazzName);
            // If it is a FSDirectory type, try its ctor(Path)
            if (typeof(FSDirectory).IsAssignableFrom(clazz))
            {
                System.IO.FileSystemInfo dir = CreateTempDir("index-" + clazzName);
                return NewFSDirectoryImpl(clazz.AsSubclass(typeof(FSDirectory)), dir, lf);
            }

            // See if it has a Path/LockFactory ctor even though it's not an
            // FSDir subclass:
            try
            {
                System.Reflection.ConstructorInfo pathCtor = clazz.GetConstructor(typeof(System.IO.FileSystemInfo), typeof(LockFactory));
                System.IO.FileSystemInfo dir = CreateTempDir("index");
                return pathCtor.NewInstance<Lucene.Store.Directory>(dir, lf);
            }
            catch (NoSuchMethodException _)
            {
            }

            // the remaining dirs are no longer filesystem based, so we must check that the
            // passedLockFactory is not file based:
            if (!(lf is FSLockFactory))
            {
                // try ctor with only LockFactory
                try
                {
                    return clazz.GetConstructor(typeof(LockFactory)).NewInstance<Lucene.Store.Directory>(lf);
                }
                catch (NoSuchMethodException _)
                {
                }
            }

            // try empty ctor
            return clazz.GetConstructor().NewInstance<Lucene.Store.Directory>();
        }
        catch (Exception e)
        {
            Rethrow.DoRethrow(e);
            // dummy to prevent compiler failure
            throw null;
        }
    }

    public static IndexReader WrapReader(IndexReader r)
    {
        Random random = Random();
        for (int i = 0, c = random.NextInt(6) + 1; i < c; i++)
        {
            switch (random.NextInt(5))
            {
                case 0:
                    // will create no FC insanity in atomic case, as ParallelLeafReader has own cache key:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("NOTE: LuceneTestCase.wrapReader: wrapping previous reader=" + r + " with ParallelLeaf/CompositeReader");
                    }

                    r = (r is LeafReader) ? new ParallelLeafReader((LeafReader)(r)) : new ParallelCompositeReader((CompositeReader)(r));
                    break;
                case 1:
                    if (r is LeafReader ar)
                    {
                        IList<string> allFields = new List<string>();
                        foreach (FieldInfo fi in ar.GetFieldInfos())
                        {
                            allFields.Add(fi.name);
                        }

                        Collections.Shuffle(allFields, random);
                        int end = allFields.IsEmpty() ? 0 : random.NextInt(allFields.Count);
                        HashSet<string> fields = new HashSet<string>(allFields.SubList(0, end));
                        // will create no FC insanity as ParallelLeafReader has own cache key:
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("NOTE: LuceneTestCase.wrapReader: wrapping previous reader=" + r + " with ParallelLeafReader");
                        }

                        r = new ParallelLeafReader(new FieldFilterLeafReader(ar, fields, false), new FieldFilterLeafReader(ar, fields, true));
                    }

                    break;
                case 2:
                    // Häckidy-Hick-Hack: a standard Reader will cause FC insanity, so we use
                    // QueryUtils' reader with a fake cache key, so insanity checker cannot walk
                    // along our reader:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("NOTE: LuceneTestCase.wrapReader: wrapping previous reader=" + r + " with AssertingLeaf/DirectoryReader");
                    }

                    if (r is LeafReader)
                    {
                        r = new AssertingLeafReader((LeafReader)(r));
                    }
                    else if (r is Lucene.Index.DirectoryReader)
                    {
                        r = new AssertingDirectoryReader((Lucene.Index.DirectoryReader)(r));
                    }

                    break;
                case 3:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("NOTE: LuceneTestCase.wrapReader: wrapping previous reader=" + r + " with MismatchedLeaf/Directory/CodecReader");
                    }

                    if (r is LeafReader)
                    {
                        r = new MismatchedLeafReader((LeafReader)(r), random);
                    }
                    else if (r is Lucene.Index.DirectoryReader)
                    {
                        r = new MismatchedDirectoryReader((Lucene.Index.DirectoryReader)(r), random);
                    }
                    else if (r is CodecReader)
                    {
                        r = new MismatchedCodecReader((CodecReader)(r), random);
                    }

                    break;
                case 4:
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("NOTE: LuceneTestCase.wrapReader: wrapping previous reader=" + r + " with MergingCodecReader");
                    }

                    if (r is CodecReader)
                    {
                        r = new MergingCodecReader((CodecReader)(r));
                    }
                    else if (r is Lucene.Index.DirectoryReader)
                    {
                        bool allLeavesAreCodecReaders = true;
                        foreach (LeafReaderContext ctx in r.Leaves())
                        {
                            if (ctx.Reader() is CodecReader == false)
                            {
                                allLeavesAreCodecReaders = false;
                                break;
                            }
                        }

                        if (allLeavesAreCodecReaders)
                        {
                            r = new MergingDirectoryReaderWrapper((Lucene.Index.DirectoryReader)(r));
                        }
                    }

                    break;
                default:
                    Fail("should not get here");
                    break;
            }
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("wrapReader wrapped: " + r);
        }

        return r;
    }

    /// <summary>
    /// Sometimes wrap the IndexReader as slow, parallel or filter reader (or combinations of that)
    /// </summary>
    public static IndexReader MaybeWrapReader(IndexReader r)
    {
        if (Rarely())
        {
            r = WrapReader(r);
        }

        return r;
    }

    /// <summary>
    /// TODO: javadoc
    /// </summary>
    public static Lucene.Store.IOContext NewIOContext(Random random)
    {
        return NewIOContext(random, IOContext.DEFAULT);
    }

    /// <summary>
    /// TODO: javadoc
    /// </summary>
    public static Lucene.Store.IOContext NewIOContext(Random random, Lucene.Store.IOContext oldContext)
    {
        if (oldContext.Hints().Contains(ReadOnceHint.INSTANCE))
        {
            // just return as-is
            return oldContext;
        }

        int randomNumDocs = random.NextInt(4192);
        int size = random.NextInt(512) * randomNumDocs;
        if (oldContext.FlushInfo() != null)
        {
            // Always return at least the estimatedSegmentSize of
            // the incoming IOContext:
            return IOContext.Flush(new FlushInfo(randomNumDocs, Math.Max(oldContext.FlushInfo().estimatedSegmentSize, size)));
        }
        else if (oldContext.MergeInfo() != null)
        {
            // Always return at least the estimatedMergeBytes of
            // the incoming IOContext:
            return IOContext.Merge(new MergeInfo(randomNumDocs, Math.Max(oldContext.MergeInfo().estimatedMergeBytes, size), random.NextBoolean(), TestUtil.NextInt(random, 1, 100)));
        }
        else
        {
            // Make a totally random IOContext
            Lucene.Store.IOContext context;
            switch (random.NextInt(3))
            {
                case 0:
                    context = IOContext.DEFAULT;
                    break;
                case 1:
                    context = IOContext.Merge(new MergeInfo(randomNumDocs, size, true, -1));
                    break;
                case 2:
                    context = IOContext.Flush(new FlushInfo(randomNumDocs, size));
                    break;
                default:
                    context = IOContext.DEFAULT;
                    break;
            }

            return context;
        }
    }

    private static readonly QueryCache DEFAULT_QUERY_CACHE = IndexSearcher.GetDefaultQueryCache();
    private static readonly QueryCachingPolicy DEFAULT_CACHING_POLICY = IndexSearcher.GetDefaultQueryCachingPolicy();
    private static LRUQueryCache classQueryCache;

    private static LRUQueryCache CreateAndOverrideDefaultQueryCache()
    {
        LRUQueryCache lruQueryCache = new LRUQueryCache(10000, 1 << 25, ((_) => true), float.PositiveInfinity);
        IndexSearcher.SetDefaultQueryCache(lruQueryCache);
        IndexSearcher.SetDefaultQueryCachingPolicy(MAYBE_CACHE_POLICY);
        return lruQueryCache;
    }

    [BeforeClass]
    public static void OverrideClassDefaultQueryCache()
    {
        // we need to reset the query cache in an @BeforeClass so that tests that
        // instantiate an IndexSearcher in an @BeforeClass method use a fresh new cache
        classQueryCache = CreateAndOverrideDefaultQueryCache();
    }

    [AfterClass]
    public static void ResetClassDefaultQueryCache()
    {
        IndexSearcher.SetDefaultQueryCache(DEFAULT_QUERY_CACHE);
        IndexSearcher.SetDefaultQueryCachingPolicy(DEFAULT_CACHING_POLICY);
        if (classQueryCache != null)
        {
            classQueryCache.Clear();
        }

        IOUtils.Dispose(classQueryCache);
        classQueryCache = null;
    }

    private LRUQueryCache methodQueryCache;

    [Before]
    public virtual void OverrideTestDefaultQueryCache()
    {
        methodQueryCache = CreateAndOverrideDefaultQueryCache();
    }

    [After]
    public virtual void ResetTestDefaultQueryCache()
    {
        // Restore the class-level cache so TestRules and @AfterClass still see a
        // test-scoped cache rather than the process-wide production default.
        IndexSearcher.SetDefaultQueryCache(classQueryCache);
        IndexSearcher.SetDefaultQueryCachingPolicy(MAYBE_CACHE_POLICY);
        if (methodQueryCache != null)
        {
            methodQueryCache.Clear();
        }

        IOUtils.Dispose(methodQueryCache);
        methodQueryCache = null;
    }

    [BeforeClass]
    public static void SetupCPUCoreCount()
    {
        // Randomize core count so CMS varies its dynamic defaults, and this also "fixes" core
        // count from the master seed so it will always be the same on reproduce:
        int numCores = TestUtil.NextInt(Random(), 1, 4);
        DummySystem.SetProperty(ConcurrentMergeScheduler.DEFAULT_CPU_CORE_COUNT_PROPERTY, Convert.ToString(numCores));
    }

    [AfterClass]
    public static void RestoreCPUCoreCount()
    {
        DummySystem.ClearProperty(ConcurrentMergeScheduler.DEFAULT_CPU_CORE_COUNT_PROPERTY);
    }

    private static ExecutorService executor;
    [BeforeClass]
    public static void SetUpExecutorService()
    {
        if (executor != null)
        {
            ShutdownExecutorService();
        }
        int threads = TestUtil.NextInt(Random(), 1, 2);
        executor = new ThreadPoolExecutor(threads, threads, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), new NamedThreadFactory("LuceneTestCase"));
        // uncomment to intensify LUCENE-3840
        // executor.prestartAllCoreThreads();
        if (VERBOSE)
        {
            DummySystem.@out.Println("NOTE: Created shared ExecutorService with " + threads + " threads");
        }
    }

    [AfterClass]
    public static void ShutdownExecutorService()
    {
        var ex = executor;
        executor = null;
        TestUtil.ShutdownExecutorService(ex);
    }

    /// <summary>
    /// Create a new searcher over the reader. This searcher might randomly use threads.
    /// </summary>
    public static IndexSearcher NewSearcher(IndexReader r)
    {
        return NewSearcher(r, true);
    }

    /// <summary>
    /// Create a new searcher over the reader. This searcher might randomly use threads.
    /// </summary>
    public static IndexSearcher NewSearcher(IndexReader r, bool maybeWrap)
    {
        return NewSearcher(r, maybeWrap, true);
    }

    /// <summary>
    /// Create a new searcher over the reader. This searcher might randomly use threads. if <code>
    /// maybeWrap</code> is true, this searcher might wrap the reader with one that returns null for
    /// getSequentialSubReaders. If <code>wrapWithAssertions</code> is true, this searcher might be an
    /// {@link AssertingIndexSearcher} instance.
    /// </summary>
    public static IndexSearcher NewSearcher(IndexReader r, bool maybeWrap, bool wrapWithAssertions)
    {
        return NewSearcher(r, maybeWrap, wrapWithAssertions, Random().NextBoolean());
    }

    /// <summary>
    /// Create a new searcher over the reader. If <code>
    /// maybeWrap</code> is true, this searcher might wrap the reader with one that returns null for
    /// getSequentialSubReaders. If <code>wrapWithAssertions</code> is true, this searcher might be an
    /// {@link AssertingIndexSearcher} instance. The searcher will use threads if <code>useThreads
    /// </code> is set to true.
    /// </summary>
    public static IndexSearcher NewSearcher(IndexReader r, bool maybeWrap, bool wrapWithAssertions, bool useThreads)
    {
        if (useThreads)
        {
            return NewSearcher(r, maybeWrap, wrapWithAssertions, Concurrency.INTRA_SEGMENT);
        }

        return NewSearcher(r, maybeWrap, wrapWithAssertions, Concurrency.NONE);
    }

    /// <summary>
    /// What level of concurrency is supported by the searcher being created
    /// </summary>
    public enum Concurrency
    {
        /// <summary>
        /// No concurrency, meaning an executor won't be provided to the searcher
        /// </summary>
        NONE,
        /// <summary>
        /// Inter-segment concurrency, meaning an executor will be provided to the searcher and slices
        /// will be randomly created to concurrently search entire segments
        /// </summary>
        INTER_SEGMENT,
        /// <summary>
        /// Intra-segment concurrency, meaning an executor will be provided to the searcher and slices
        /// will be randomly created to concurrently search segment partitions
        /// </summary>
        INTRA_SEGMENT
    }

    public static IndexSearcher NewSearcher(IndexReader r, bool maybeWrap, bool wrapWithAssertions, Concurrency concurrency)
    {
        Random random = Random();
        if (concurrency == Concurrency.NONE)
        {
            if (maybeWrap)
            {
                try
                {
                    r = MaybeWrapReader(r);
                }
                catch (System.IO.IOException e)
                {
                    Rethrow.DoRethrow(e);
                }
            }

            // TODO: this whole check is a coverage hack, we should move it to tests for various
            // filterreaders.
            // ultimately whatever you do will be checkIndex'd at the end anyway.
            if (random.NextInt(500) == 0 && r is LeafReader)
            {
                // TODO: not useful to check DirectoryReader (redundant with checkindex)
                // but maybe sometimes run this on the other crazy readers maybeWrapReader creates?
                try
                {
                    TestUtil.CheckReader(r);
                }
                catch (System.IO.IOException e)
                {
                    Rethrow.DoRethrow(e);
                }
            }

            IndexSearcher ret;
            if (wrapWithAssertions)
            {
                ret = random.NextBoolean() ? new AssertingIndexSearcher(random, r) : new AssertingIndexSearcher(random, r.GetContext());
            }
            else
            {
                ret = random.NextBoolean() ? new IndexSearcher(r) : new IndexSearcher(r.GetContext());
            }

            if (random.NextBoolean())
            {
                ret.SetQueryCache(new LRUQueryCache(100, 1024 * 1024, ((_) => true), 1F));
                ret.SetQueryCachingPolicy(MAYBE_CACHE_POLICY);
            }

            ret.SetSimilarity(GetTestFrameworkInfra().GetClassEnv().similarity);
            return ret;
        }
        else
        {
            ExecutorService ex;
            if (random.NextBoolean())
            {
                ex = null;
            }
            else
            {
                ex = executor;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("NOTE: newSearcher using shared ExecutorService");
                }
            }

            IndexSearcher ret;
            int maxDocPerSlice = random.NextBoolean() ? 1 : 1 + random.NextInt(1000);
            int maxSegmentsPerSlice = random.NextBoolean() ? 1 : 1 + random.NextInt(10);
            if (wrapWithAssertions)
            {
                if (random.NextBoolean())
                {
                    ret = new AnonymousAssertingIndexSearcher(random, r, ex, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
                }
                else
                {
                    ret = new AnonymousAssertingIndexSearcher1(random, r.GetContext(), ex, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
                }
            }
            else
            {
                ret = new AnonymousIndexSearcher(r, ex, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
            }

            ret.SetSimilarity(GetTestFrameworkInfra().GetClassEnv().similarity);
            if (random.NextBoolean())
            {
                ret.SetQueryCache(new LRUQueryCache(100, 1024 * 1024, ((_) => true), 1F));
                ret.SetQueryCachingPolicy(MAYBE_CACHE_POLICY);
            }

            if (Random().NextBoolean())
            {
                ret.SetTimeout((() => false));
            }

            return ret;
        }
    }

    private sealed class AnonymousAssertingIndexSearcher : AssertingIndexSearcher
    {
        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return LuceneTestCaseParent.Slices(leaves, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
        }

        private readonly Random random;
        private readonly IndexReader r;
        private readonly ExecutorService ex;
        private readonly int maxDocPerSlice;
        private readonly int maxSegmentsPerSlice;
        private readonly Concurrency concurrency;
        public AnonymousAssertingIndexSearcher(Random random, IndexReader r, ExecutorService ex, int maxDocPerSlice, int maxSegmentsPerSlice, Concurrency concurrency) : base(random, r, ex)
        {
            this.random = random;
            this.r = r;
            this.ex = ex;
            this.maxDocPerSlice = maxDocPerSlice;
            this.maxSegmentsPerSlice = maxSegmentsPerSlice;
            this.concurrency = concurrency;
        }
    }

    private sealed class AnonymousAssertingIndexSearcher1 : AssertingIndexSearcher
    {
        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return LuceneTestCaseParent.Slices(leaves, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
        }

        private readonly Random random;
        private readonly IndexReaderContext arg1;
        private readonly ExecutorService ex;
        private readonly int maxDocPerSlice;
        private readonly int maxSegmentsPerSlice;
        private readonly Concurrency concurrency;
        public AnonymousAssertingIndexSearcher1(Random random, IndexReaderContext arg1, ExecutorService ex, int maxDocPerSlice, int maxSegmentsPerSlice, Concurrency concurrency) : base(random, arg1, ex)
        {
            this.random = random;
            this.arg1 = arg1;
            this.ex = ex;
            this.maxDocPerSlice = maxDocPerSlice;
            this.maxSegmentsPerSlice = maxSegmentsPerSlice;
            this.concurrency = concurrency;
        }
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return LuceneTestCaseParent.Slices(leaves, maxDocPerSlice, maxSegmentsPerSlice, concurrency);
        }

        private readonly IndexReader r;
        private readonly ExecutorService ex;
        private readonly int maxDocPerSlice;
        private readonly int maxSegmentsPerSlice;
        private readonly Concurrency concurrency;
        public AnonymousIndexSearcher(IndexReader r, ExecutorService ex, int maxDocPerSlice, int maxSegmentsPerSlice, Concurrency concurrency) : base(r, ex)
        {
            this.r = r;
            this.ex = ex;
            this.maxDocPerSlice = maxDocPerSlice;
            this.maxSegmentsPerSlice = maxSegmentsPerSlice;
            this.concurrency = concurrency;
        }
    }

    /// <summary>
    /// Creates an empty, temporary folder (when the name of the folder is of no importance).
    /// </summary>
    /// <remarks>@see#createTempDir(String)</remarks>
    public static System.IO.FileSystemInfo CreateTempDir()
    {
        return CreateTempDir("tempDir");
    }

    /// <summary>
    /// Creates an empty temporary file.
    /// </summary>
    /// <remarks>@see#createTempFile(String, String)</remarks>
    public static System.IO.FileSystemInfo CreateTempFile()
    {
        return CreateTempFile("tempFile", ".tmp");
    }

    /// <summary>
    /// Ensures that the MergePolicy has sane values for tests that test with lots of documents.
    /// </summary>
    protected static Lucene.Index.IndexWriterConfig EnsureSaneIWCOnNightly(Lucene.Index.IndexWriterConfig conf)
    {
        if (LuceneTestCase.TEST_NIGHTLY)
        {
            // newIWConfig makes smallish max seg size, which
            // results in tons and tons of segments for this test
            // when run nightly:
            MergePolicy mp = conf.GetMergePolicy();
            if (mp is TieredMergePolicy)
            {
                ((TieredMergePolicy)(mp)).SetMaxMergedSegmentMB(5000.0);
            }
            else if (mp is LogByteSizeMergePolicy)
            {
                ((LogByteSizeMergePolicy)(mp)).SetMaxMergeMB(1000.0);
            }
            else if (mp is LogMergePolicy)
            {
                ((LogMergePolicy)(mp)).SetMaxMergeDocs(100000);
            }

            // when running nightly, merging can still have crazy parameters,
            // and might use many per-field codecs. turn on CFS for IW flushes
            // and ensure CFS ratio is reasonable to keep it contained.
            conf.SetUseCompoundFile(true);
        }

        return conf;
    }

    private static bool SupportsVectorEncoding(KnnVectorsFormat format, VectorEncoding vectorEncoding)
    {
        if (format is HnswBitVectorsFormat)
        {
            // special case, this only supports BYTE
            return vectorEncoding == VectorEncoding.BYTE;
        }

        return true;
    }

    private static bool SupportsVectorSearch(KnnVectorsFormat format)
    {
        return (format is FlatVectorsFormat) == false;
    }

    protected static KnnVectorsFormat RandomVectorFormat(VectorEncoding vectorEncoding)
    {
        IList<KnnVectorsFormat> availableFormats = KnnVectorsFormat.AvailableKnnVectorsFormats().Where(n => !n.Equals("SimpleTextKnnVectorsFormat", StringComparison.Ordinal)).Select(n => KnnVectorsFormat.ForName(n)).Where(format => SupportsVectorEncoding(format, vectorEncoding) && SupportsVectorSearch(format)).ToList();
        return RandomPicks.RandomFrom(Random(), availableFormats);
    }

    /// <summary>
    /// This is a test merge scheduler that will always use the intra merge executor to ensure we test
    /// it.
    /// </summary>
    private class IntraMergeConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        public override Executor GetIntraMergeExecutor(MergePolicy.OneMerge merge)
        {
            if (!(intraMergeExecutor != null))
                throw new InvalidOperationException("scaledExecutor is not initialized");
            // Always do the intra merge executor to ensure we test it
            return intraMergeExecutor;
        }
    }

    /// <summary>
    /// Creates an empty, temporary folder with the given name prefix.
    /// 
    /// <p>The folder will be automatically removed after the test class completes successfully. The
    /// test should close any file handles that would prevent the folder from being removed.
    /// </summary>
    public static System.IO.FileSystemInfo CreateTempDir(string prefix)
    {
        return GetTestFrameworkInfra().GetTempFilesSupplier().CreateTempDir(prefix);
    }

    /// <summary>
    /// Creates an empty file with the given prefix and suffix.
    /// 
    /// <p>The file will be automatically removed after the test class completes successfully. The test
    /// should close any file handles that would prevent the folder from being removed.
    /// </summary>
    public static System.IO.FileSystemInfo CreateTempFile(string prefix, string suffix)
    {
        return GetTestFrameworkInfra().GetTempFilesSupplier().CreateTempFile(prefix, suffix);
    }
}
