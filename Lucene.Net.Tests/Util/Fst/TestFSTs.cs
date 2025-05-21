//using Lucene.Tests.Util.Fst.FSTTester<Int64>;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Tests.Util.Fst;
using Lucene.Util;
using Lucene.Util.Automaton;
//using Lucene.Util.Fst.BytesRefFSTEnum;
//using Lucene.Util.Fst.FST;
//using Lucene.Util.Fst.PairOutputs;
using static Lucene.Util.Fst.Util;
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
using Int64 = J2N.Numerics.Int64;

namespace Lucene.Util.Fst;

[SuppressCodecs("SimpleText", "Direct")]
public class TestFSTs : LuceneTestCase
{
    private MockDirectoryWrapper dir;
    public TestFSTs(ITestOutputHelper output): base(output)
    {

    }

    public override void SetUp()
    {
        base.SetUp();
        dir = NewMockDirectory();
    }

    public override void Dispose()
    {
        // can be null if we force simpletext (funky, some kind of bug in test runner maybe)
        if (dir != null)
        {
            dir.Dispose();
        }

        base.Dispose();
    }

    public virtual void TestBasicFSA()
    {
        string[] strings = new string[]
        {
            "station",
            "commotion",
            "elation",
            "elastic",
            "plastic",
            "stop",
            "ftop",
            "ftation",
            "stat"
        };
        string[] strings2 = new string[]
        {
            "station",
            "commotion",
            "elation",
            "elastic",
            "plastic",
            "stop",
            "ftop",
            "ftation"
        };
        IntsRef[] terms = new IntsRef[strings.Length];
        IntsRef[] terms2 = new IntsRef[strings2.Length];
        for (int inputMode = 0; inputMode < 2; inputMode++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: inputMode=" + InputModeToString(inputMode));
            }

            for (int idx = 0; idx < strings.Length; idx++)
            {
                terms[idx] = FSTTester<object>.ToIntsRef(strings[idx], inputMode);
            }

            for (int idx = 0; idx < strings2.Length; idx++)
            {
                terms2[idx] = FSTTester<object>.ToIntsRef(strings2[idx], inputMode);
            }

            DummyArrays.Sort(terms2);
            DoTest(inputMode, terms);
            // Test pre-determined FST sizes to make sure we haven't lost minimality (at least on this
            // trivial set of terms):
            // FSA
            {
                Outputs<object> outputs = NoOutputs.GetSingleton();
                object NO_OUTPUT = outputs.GetNoOutput();
                IList<FSTTester<object>.InputOutput<object>> pairs = new List<FSTTester<object>.InputOutput<object>>(terms2.Length);
                foreach (IntsRef term in terms2)
                {
                    pairs.Add(new FSTTester<object>.InputOutput<object>(term, NO_OUTPUT));
                }

                FSTTester<object> tester = new FSTTester<object>(Random(), dir, inputMode, pairs, outputs);
                FST<object> fst = tester.DoTest();
                AssertNotNull(fst);
                AssertEquals(22, tester.nodeCount);
                AssertEquals(27, tester.arcCount);
            }

            // FST ord pos int
            {
                PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
                IList<FSTTester<Int64>.InputOutput<Int64>> pairs = new List<FSTTester<Int64>.InputOutput<Int64>>(terms2.Length);
                for (int idx = 0; idx < terms2.Length; idx++)
                {
                    pairs.Add(new FSTTester<Int64>.InputOutput<Int64>(terms2[idx], (long)(idx)));
                }

                FSTTester<Int64> tester = new FSTTester<Int64>(Random(), dir, inputMode, pairs, outputs);
                FST<Int64> fst = tester.DoTest();
                AssertNotNull(fst);
                AssertEquals(22, tester.nodeCount);
                AssertEquals(27, tester.arcCount);
            }

            // FST byte sequence ord
            {
                ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
                IList<FSTTester<BytesRef>.InputOutput<BytesRef>> pairs = new List<FSTTester<BytesRef>.InputOutput<BytesRef>>(terms2.Length);
                for (int idx = 0; idx < terms2.Length; idx++)
                {
                    BytesRef output = NewBytesRef(Convert.ToString(idx));
                    pairs.Add(new FSTTester<BytesRef>.InputOutput<BytesRef>(terms2[idx], output));
                }

                FSTTester<BytesRef> tester = new FSTTester<BytesRef>(Random(), dir, inputMode, pairs, outputs);
                FST<BytesRef> fst = tester.DoTest();
                AssertNotNull(fst);
                AssertEquals(24, tester.nodeCount);
                AssertEquals(30, tester.arcCount);
            }
        }
    }

    // given set of terms, test the different outputs for them
    private void DoTest(int inputMode, IntsRef[] terms)
    {
        DummyArrays.Sort(terms);
        // NoOutputs (simple FSA)
        {
            Outputs<object> outputs = NoOutputs.GetSingleton();
            object NO_OUTPUT = outputs.GetNoOutput();
            IList<FSTTester<object>.InputOutput<object>> pairs = new List<FSTTester<object>.InputOutput<object>>(terms.Length);
            foreach (IntsRef term in terms)
            {
                pairs.Add(new FSTTester<object>.InputOutput<object>(term, NO_OUTPUT));
            }

            new FSTTester<object>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // PositiveIntOutput (ord)
        {
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            IList<FSTTester<Int64>.InputOutput<Int64>> pairs = new List<FSTTester<Int64>.InputOutput<Int64>>(terms.Length);
            for (int idx = 0; idx < terms.Length; idx++)
            {
                pairs.Add(new FSTTester<Int64>.InputOutput<Int64>(terms[idx], (long)(idx)));
            }

            new FSTTester<Int64>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // PositiveIntOutput (random monotonically increasing positive number)
        {
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            IList<FSTTester<Int64>.InputOutput<Int64>> pairs = new List<FSTTester<Int64>.InputOutput<Int64>>(terms.Length);
            long lastOutput = 0;
            foreach (IntsRef term in terms)
            {
                long value = lastOutput + Tests.Util.TestUtil.NextInt(Random(), 1, 1000);
                lastOutput = value;
                pairs.Add(new FSTTester<Int64>.InputOutput<Int64>(term, value));
            }

            new FSTTester<Int64>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // PositiveIntOutput (random positive number)
        {
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            IList<FSTTester<Int64>.InputOutput<Int64>> pairs = new List<FSTTester<Int64>.InputOutput<Int64>>(terms.Length);
            foreach (IntsRef term in terms)
            {
                pairs.Add(new FSTTester<Int64>.InputOutput<Int64>(term, Tests.Util.TestUtil.NextLong(Random(), 0, long.MaxValue)));
            }

            new FSTTester<Int64>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // Pair<ord, (random monotonically increasing positive number>
        {
            PositiveIntOutputs o1 = PositiveIntOutputs.GetSingleton();
            PositiveIntOutputs o2 = PositiveIntOutputs.GetSingleton();
            PairOutputs<Int64, Int64> outputs = new PairOutputs<Int64, Int64>(o1, o2);
            IList<FSTTester<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.InputOutput<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>> pairs = new List<FSTTester<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.InputOutput<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>>(terms.Length);
            long lastOutput = 0;
            for (int idx = 0; idx < terms.Length; idx++)
            {
                long value = lastOutput + Tests.Util.TestUtil.NextInt(Random(), 1, 1000);
                lastOutput = value;
                pairs.Add(new FSTTester<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.InputOutput<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(terms[idx], outputs.NewPair((long)(idx), value)));
            }

            new FSTTester<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // Sequence-of-bytes
        {
            ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
            BytesRef NO_OUTPUT = outputs.GetNoOutput();
            IList<FSTTester<BytesRef>.InputOutput<BytesRef>> pairs = new List<FSTTester<BytesRef>.InputOutput<BytesRef>>(terms.Length);
            for (int idx = 0; idx < terms.Length; idx++)
            {
                BytesRef output = Random().NextInt(30) == 17 ? NO_OUTPUT : NewBytesRef(Convert.ToString(idx));
                pairs.Add(new FSTTester<BytesRef>.InputOutput<BytesRef>(terms[idx], output));
            }

            new FSTTester<BytesRef>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // Sequence-of-ints
        {
            IntSequenceOutputs outputs = IntSequenceOutputs.GetSingleton();
            IList<FSTTester<IntsRef>.InputOutput<IntsRef>> pairs = new List<FSTTester<IntsRef>.InputOutput<IntsRef>>(terms.Length);
            for (int idx = 0; idx < terms.Length; idx++)
            {
                string s = Convert.ToString(idx);
                IntsRef output = new IntsRef(s.Length);
                output.length = s.Length;
                for (int idx2 = 0; idx2 < output.length; idx2++)
                {
                    output.ints[idx2] = s.CharAt(idx2);
                }

                pairs.Add(new FSTTester<IntsRef>.InputOutput<IntsRef>(terms[idx], output));
            }

            new FSTTester<IntsRef>(Random(), dir, inputMode, pairs, outputs).DoTest();
        }
    }

    public virtual void TestRandomWords()
    {
        if (TEST_NIGHTLY)
        {
            TestRandomWords(1000, AtLeast(2));
        }
        else
        {
            TestRandomWords(100, 1);
        }
    }

    internal virtual string InputModeToString(int mode)
    {
        if (mode == 0)
        {
            return "utf8";
        }
        else
        {
            return "utf32";
        }
    }

    private void TestRandomWords(int maxNumWords, int numIter)
    {
        Random random = new Random(Random().NextInt());
        for (int iter = 0; iter < numIter; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter " + iter);
            }

            for (int inputMode = 0; inputMode < 2; inputMode++)
            {
                int numWords = random.NextInt(maxNumWords + 1);
                HashSet<IntsRef> termsSet = new HashSet<IntsRef>();
                while (termsSet.Count < numWords)
                {
                    string term = FSTTester<string>.GetRandomString(random);
                    termsSet.Add(FSTTester<string>.ToIntsRef(term, inputMode));
                }

                DoTest(inputMode, termsSet.ToArray<IntsRef[]>());
            }
        }
    }

    [Nightly]
    public virtual void TestBigSet()
    {
        TestRandomWords(Tests.Util.TestUtil.NextInt(Random(), 50000, 60000), 1);
    }

    // Build FST for all unique terms in the test line docs
    // file, up until a doc limit
    public virtual void TestRealTerms()
    {
        LineFileDocs docs = new LineFileDocs(Random());
        int numDocs = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(50);
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(Tests.Util.TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(-1).SetRAMBufferSizeMB(64);
        System.IO.FileSystemInfo tempDir = CreateTempDir("fstlines");
        Lucene.Store.Directory dir = NewFSDirectory(tempDir);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        Lucene.Document.Document doc;
        int docCount = 0;
        while ((doc = docs.NextDoc()) != null && docCount < numDocs)
        {
            writer.AddDocument(doc);
            docCount++;
        }

        IndexReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler.Builder<Int64> builder = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs);
        double suffixRAMLimitMB;
        if (Random().NextInt(10) == 4)
        {
            // no suffix sharing
            suffixRAMLimitMB = 0;
        }
        else if (Random().NextInt(10) == 7)
        {
            // share all suffixes (minimal FST)
            suffixRAMLimitMB = double.PositiveInfinity;
        }
        else
        {
            suffixRAMLimitMB = (Random().NextDouble() + 0.01) * 10.0;
        }

        builder.SuffixRAMLimitMB(suffixRAMLimitMB);
        FSTCompiler<Int64> fstCompiler = builder.Build();
        bool storeOrd = Random().NextBoolean();
        if (VERBOSE)
        {
            if (storeOrd)
            {
                DummySystem.@out.Println("FST stores ord");
            }
            else
            {
                DummySystem.@out.Println("FST stores docFreq");
            }
        }

        Terms terms = MultiTerms.GetTerms(r, "body");
        if (terms != null)
        {
            IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: got termsEnum=" + termsEnum);
            }

            BytesRef term;
            int ord = 0;
            Lucene.Util.Automaton.Automaton automaton = Automata.MakeAnyString();
            Lucene.Index.TermsEnum termsEnum2 = terms.Intersect(new CompiledAutomaton(automaton, false, false), null);
            while ((term = termsEnum.Next()) != null)
            {
                BytesRef term2 = termsEnum2.Next();
                AssertNotNull(term2);
                AssertEquals(term, term2);
                AssertEquals(termsEnum.DocFreq(), termsEnum2.DocFreq());
                AssertEquals(termsEnum.TotalTermFreq(), termsEnum2.TotalTermFreq());
                if (ord == 0)
                {
                    try
                    {
                        termsEnum.Ord();
                    }
                    catch (NotSupportedException _)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: codec doesn't support ord; FST stores docFreq");
                        }

                        storeOrd = false;
                    }
                }

                int output;
                if (storeOrd)
                {
                    output = ord;
                }
                else
                {
                    output = termsEnum.DocFreq();
                }

                fstCompiler.Add(Util.ToIntsRef(term, scratchIntsRef), (long)(output));
                ord++;
                if (VERBOSE && ord % 100000 == 0 && LuceneTestCase.TEST_NIGHTLY)
                {
                    DummySystem.@out.Println(ord + " terms...");
                }
            }

            FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
            if (VERBOSE)
            {
                DummySystem.@out.Println("FST: " + docCount + " docs; " + ord + " terms; " + fstCompiler.GetNodeCount() + " nodes; " + fstCompiler.GetArcCount() + " arcs;" + " " + fst.RamBytesUsed() + " bytes");
            }

            if (ord > 0)
            {
                Random random = new Random(Random().NextInt());
                // Now confirm BytesRefFSTEnum and TermsEnum act the
                // same:
                BytesRefFSTEnum<Int64> fstEnum = new BytesRefFSTEnum<Int64>(fst);
                int num = AtLeast(1000);
                for (int iter = 0; iter < num; iter++)
                {
                    BytesRef randomTerm = NewBytesRef(FSTTester<object>.GetRandomString(random));
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: seek non-exist " + randomTerm.Utf8ToString() + " " + randomTerm);
                    }

                    TermsEnum.SeekStatus seekResult = termsEnum.SeekCeil(randomTerm);
                    BytesRefFSTEnum<Int64>.InputOutput<Int64> fstSeekResult = fstEnum.SeekCeil(randomTerm);
                    if (seekResult == TermsEnum.SeekStatus.END)
                    {
                        AssertNull("got " + (fstSeekResult == null ? "null" : fstSeekResult.input.Utf8ToString()) + " but expected null", fstSeekResult);
                    }
                    else
                    {
                        AssertSame(termsEnum, fstEnum, storeOrd);
                        for (int nextIter = 0; nextIter < 10; nextIter++)
                        {
                            if (VERBOSE)
                            {
                                DummySystem.@out.Println("TEST: next");
                                if (storeOrd)
                                {
                                    DummySystem.@out.Println("  ord=" + termsEnum.Ord());
                                }
                            }

                            if (termsEnum.Next() != null)
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("  term=" + termsEnum.Term().Utf8ToString());
                                }

                                AssertNotNull(fstEnum.Next());
                                AssertSame(termsEnum, fstEnum, storeOrd);
                            }
                            else
                            {
                                if (VERBOSE)
                                {
                                    DummySystem.@out.Println("  end!");
                                }

                                BytesRefFSTEnum<Int64>.InputOutput<Int64> nextResult = fstEnum.Next();
                                if (nextResult != null)
                                {
                                    DummySystem.@out.Println("expected null but got: input=" + nextResult.input.Utf8ToString() + " output=" + outputs.OutputToString(nextResult.output));
                                    Fail();
                                }

                                break;
                            }
                        }
                    }
                }
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    private void AssertSame<T>(Lucene.Index.TermsEnum termsEnum, BytesRefFSTEnum<T> fstEnum, bool storeOrd)
        where T : class
    {
        if (termsEnum.Term() == null)
        {
            AssertNull(fstEnum.Current());
        }
        else
        {
            AssertNotNull(fstEnum.Current());
            AssertEquals(termsEnum.Term().Utf8ToString() + " != " + fstEnum.Current().input.Utf8ToString(), termsEnum.Term(), fstEnum.Current().input);
            if (storeOrd)
            {
                // fst stored the ord
                AssertEquals("term=" + termsEnum.Term().Utf8ToString() + " " + termsEnum.Term(), termsEnum.Ord(), (long)((J2N.Numerics.Int64)(object)(fstEnum.Current().output)));
            }
            else
            {
                // fst stored the docFreq
                AssertEquals("term=" + termsEnum.Term().Utf8ToString() + " " + termsEnum.Term(), termsEnum.DocFreq(), (int)((((J2N.Numerics.Int64)(object)(fstEnum.Current().output)))));
            }
        }
    }

    private abstract class VisitTerms<T>
        where T : class
    {
        private readonly System.IO.FileSystemInfo dirOut;
        private readonly System.IO.FileSystemInfo wordsFileIn;
        private readonly int inputMode;
        internal readonly Outputs<T> outputs;
        private readonly FSTCompiler<T> fstCompiler;
        public VisitTerms(System.IO.FileSystemInfo dirOut, System.IO.FileSystemInfo wordsFileIn, int inputMode, Outputs<T> outputs, bool noArcArrays)
        {
            this.dirOut = dirOut;
            this.wordsFileIn = wordsFileIn;
            this.inputMode = inputMode;
            this.outputs = outputs;
            fstCompiler = new FSTCompiler.Builder<T>(inputMode == 0 ? FST.INPUT_TYPE.BYTE1 : FST.INPUT_TYPE.BYTE4, outputs).AllowFixedLengthArcs(!noArcArrays).Build();
        }

        protected abstract T GetOutput(IntsRef input, int ord);
        public virtual void Run(int limit, bool verify)
        {
            System.IO.StreamReader @is = Files.NewBufferedReader(wordsFileIn, Encoding.UTF8);
            try
            {
                IntsRefBuilder intsRefBuilder = new IntsRefBuilder();
                long tStart = DummySystem.NanoTime();
                int ord = 0;
                while (true)
                {
                    string w = @is.ReadLine();
                    if (w == null)
                    {
                        break;
                    }

                    Tests.Util.Fst.FSTTester<T>.ToIntsRef(w, inputMode, intsRefBuilder);
                    fstCompiler.Add(intsRefBuilder.Get(), GetOutput(intsRefBuilder.Get(), ord));
                    ord++;
                    if (ord % 500000 == 0)
                    {
                        System.@out.Printf(Locale.ROOT, "%6.2fs: %9d...", (DummySystem.NanoTime() - tStart) / (double)(TimeUnit.SECONDS.ToNanos(1)), ord);
                    }

                    if (ord >= limit)
                    {
                        break;
                    }
                }

                long tMid = DummySystem.NanoTime();
                System.@out.Println(((tMid - tStart) / (double)(TimeUnit.SECONDS.ToNanos(1))) + " sec to add all terms");
                FST<T> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                long tEnd = DummySystem.NanoTime();
                System.@out.Println(((tEnd - tMid) / (double)(TimeUnit.SECONDS.ToNanos(1))) + " sec to finish/pack");
                if (dirOut == null)
                {
                    return;
                }

                DummySystem.@out.Println(ord + " terms; " + fstCompiler.GetNodeCount() + " nodes; " + fstCompiler.GetArcCount() + " arcs; tot size " + fst.RamBytesUsed());
                if (fstCompiler.GetNodeCount() < 100)
                {
                    TextWriter w = Files.NewBufferedWriter(new DirectoryInfo("out.dot"), Encoding.UTF8);
                    Util.ToDot(fst, w, false, false);
                    w.Dispose();
                    DummySystem.@out.Println("Wrote FST to out.dot");
                }

                Lucene.Store.Directory dir = FSDirectory.Open(dirOut);
                Lucene.Store.IndexOutput @out = dir.CreateOutput("fst.bin", this.pclass.IOContext.DEFAULT);
                fst.Save(@out, @out);
                @out.Dispose();
                DummySystem.@out.Println("Saved FST to fst.bin.");
                if (!verify)
                {
                    return;
                }

                DummySystem.@out.Println("\nNow verify...");
                @is.Dispose();
                @is = Files.NewBufferedReader(wordsFileIn, Encoding.UTF8);
                ord = 0;
                tStart = DummySystem.NanoTime();
                while (true)
                {
                    string w = @is.ReadLine();
                    if (w == null)
                    {
                        break;
                    }

                    Tests.Util.Fst.FSTTester<T>.ToIntsRef(w, inputMode, intsRefBuilder);
                    T expected = GetOutput(intsRefBuilder.Get(), ord);
                    T actual = Util.Get(fst, intsRefBuilder.Get());
                    if (actual == null)
                    {
                        throw new Exception("unexpected null output on input=" + w);
                    }

                    if (!actual.Equals(expected))
                    {
                        throw new Exception("wrong output (got " + outputs.OutputToString(actual) + " but expected " + outputs.OutputToString(expected) + ") on input=" + w);
                    }

                    ord++;
                    if (ord % 500000 == 0)
                    {
                        System.@out.Println((DummySystem.NanoTime() - tStart) / (double)(TimeUnit.SECONDS.ToNanos(1)) + "sec: " + ord + "...");
                    }

                    if (ord >= limit)
                    {
                        break;
                    }
                }

                double totSec = (DummySystem.NanoTime() - tStart) / (double)(TimeUnit.SECONDS.ToNanos(1));
                System.@out.Println("Verify took " + totSec + " sec + (" + (int)(((totSec * 1000000000 / ord))) + " nsec per lookup)");
            }
            finally
            {
                @is.Dispose();
            }
        }

        private readonly TestFSTs pclass;
    }

    // TODO: try experiment: reverse terms before
    // compressing -- how much smaller?
    // TODO: can FST be used to index all internal substrings,
    // mapping to term?
    // java -cp
    // ../build/codecs/classes/java:../test-framework/lib/randomizedtesting-runner-*.jar:../build/core/classes/test:../build/core/classes/test-framework:../build/core/classes/java:../build/test-framework/classes/java:../test-framework/lib/junit-4.10.jar org.apache.lucene.util.fst.TestFSTs /xold/tmp/allTerms3.txt out
    public static void Entry(string[] args)
    {
        int limit = int.MaxValue;
        // utf8
        int inputMode = 0;
        bool storeOrds = false;
        bool storeDocFreqs = false;
        bool verify = true;
        bool noArcArrays = false;
        System.IO.FileSystemInfo wordsFileIn = null;
        System.IO.FileSystemInfo dirOut = null;
        int idx = 0;
        while (idx < args.Length)
        {
            if (args[idx].Equals("-limit"))
            {
                limit = int.Parse(args[1 + idx]);
                idx++;
            }
            else if (args[idx].Equals("-utf8"))
            {
                inputMode = 0;
            }
            else if (args[idx].Equals("-utf32"))
            {
                inputMode = 1;
            }
            else if (args[idx].Equals("-docFreq"))
            {
                storeDocFreqs = true;
            }
            else if (args[idx].Equals("-noArcArrays"))
            {
                noArcArrays = true;
            }
            else if (args[idx].Equals("-ords"))
            {
                storeOrds = true;
            }
            else if (args[idx].Equals("-noverify"))
            {
                verify = false;
            }
            else if (args[idx].StartsWith("-"))
            {
                DummySystem.err.Println("Unrecognized option: " + args[idx]);
                DummySystem.Exit(-1);
            }
            else
            {
                if (wordsFileIn == null)
                {
                    wordsFileIn = new DirectoryInfo(args[idx]);
                }
                else if (dirOut == null)
                {
                    dirOut = new DirectoryInfo(args[idx]);
                }
                else
                {
                    DummySystem.err.Println("Too many arguments, expected: input [output]");
                    DummySystem.Exit(-1);
                }
            }

            idx++;
        }

        if (wordsFileIn == null)
        {
            DummySystem.err.Println("No input file.");
            DummySystem.Exit(-1);
        }

        if (storeOrds && storeDocFreqs)
        {
            // Store both ord & docFreq:
            PositiveIntOutputs o1 = PositiveIntOutputs.GetSingleton();
            PositiveIntOutputs o2 = PositiveIntOutputs.GetSingleton();
            PairOutputs<long, long> outputs = new PairOutputs(o1, o2);
            new AnonymousVisitTerms(dirOut, wordsFileIn, inputMode, outputs, noArcArrays, outputs).Run(limit, verify);
        }
        else if (storeOrds)
        {
            // Store only ords
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            new AnonymousVisitTerms1(dirOut, wordsFileIn, inputMode, outputs, noArcArrays).Run(limit, verify);
        }
        else if (storeDocFreqs)
        {
            // Store only docFreq
            PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
            new AnonymousVisitTerms2(dirOut, wordsFileIn, inputMode, outputs, noArcArrays).Run(limit, verify);
        }
        else
        {
            // Store nothing
            NoOutputs outputs = NoOutputs.GetSingleton();
            object NO_OUTPUT = outputs.GetNoOutput();
            new AnonymousVisitTerms3(dirOut, wordsFileIn, inputMode, outputs, noArcArrays, NO_OUTPUT).Run(limit, verify);
        }
    }

    private sealed class AnonymousVisitTerms : VisitTerms<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>
    {
        internal Random rand;
        public PairOutputs<long, long>.Pair<long, long> GetOutput(IntsRef input, int ord)
        {
            if (ord == 0)
            {
                rand = new Random(17);
            }

            return outputs.NewPair((long)(ord), (long)(Tests.Util.TestUtil.NextInt(rand, 1, 5000)));
        }

        private readonly object dirOut;
        private readonly object wordsFileIn;
        private readonly object inputMode;
        private readonly object outputs;
        private readonly object noArcArrays;
        private readonly PairOutputs<long, long> outputs;
        public AnonymousVisitTerms(object dirOut, object wordsFileIn, object inputMode, object outputs, object noArcArrays, PairOutputs<long, long> outputs) : base(dirOut, wordsFileIn, inputMode, outputs, noArcArrays)
        {
            this.dirOut = dirOut;
            this.wordsFileIn = wordsFileIn;
            this.inputMode = inputMode;
            this.outputs = outputs;
            this.noArcArrays = noArcArrays;
            this.outputs = outputs;
        }
    }

    private sealed class AnonymousVisitTerms1 : VisitTerms
    {
        public AnonymousVisitTerms1(FileSystemInfo dirOut, FileSystemInfo wordsFileIn, int inputMode, Outputs<Int64> outputs, bool noArcArrays) : base(dirOut, wordsFileIn, inputMode, outputs, noArcArrays)
        {
        }

        protected override Int64 GetOutput(IntsRef input, int ord)
        {
            return (long)(ord);
        }
    }

    private sealed class AnonymousVisitTerms2 : VisitTerms
    {
        internal Random rand;

        public AnonymousVisitTerms2(FileSystemInfo dirOut, FileSystemInfo wordsFileIn, int inputMode, Outputs<Int64> outputs, bool noArcArrays) : base(dirOut, wordsFileIn, inputMode, outputs, noArcArrays)
        {
        }

        protected override Int64 GetOutput(IntsRef input, int ord)
        {
            if (ord == 0)
            {
                rand = new Random(17);
            }

            return (long)(Tests.Util.TestUtil.NextInt(rand, 1, 5000));
        }
    }

    private sealed class AnonymousVisitTerms3 : VisitTerms
    {
        protected override object GetOutput(IntsRef input, int ord)
        {
            return NO_OUTPUT;
        }

        private readonly object dirOut;
        private readonly object wordsFileIn;
        private readonly object inputMode;
        private readonly object outputs;
        private readonly object noArcArrays;
        private readonly object NO_OUTPUT;
        public AnonymousVisitTerms3(object dirOut, object wordsFileIn, object inputMode, object outputs, object noArcArrays, object NO_OUTPUT) : base(dirOut, wordsFileIn, inputMode, outputs, noArcArrays)
        {
            this.dirOut = dirOut;
            this.wordsFileIn = wordsFileIn;
            this.inputMode = inputMode;
            this.outputs = outputs;
            this.noArcArrays = noArcArrays;
            this.NO_OUTPUT = NO_OUTPUT;
        }
    }

    public virtual void TestSingleString()
    {
        Outputs<object> outputs = NoOutputs.GetSingleton();
        FSTCompiler<object> fstCompiler = new FSTCompiler<object>.Builder<object>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("foobar"), new IntsRefBuilder()), outputs.GetNoOutput());
        BytesRefFSTEnum<object> fstEnum = new BytesRefFSTEnum<object>(FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader()));
        AssertNull(fstEnum.SeekFloor(NewBytesRef("foo")));
        AssertNull(fstEnum.SeekCeil(NewBytesRef("foobaz")));
    }

    public virtual void TestDuplicateFSAString()
    {
        string str = "foobar";
        Outputs<object> outputs = NoOutputs.GetSingleton();
        FSTCompiler<object> fstCompiler = new FSTCompiler<object>.Builder<object>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder ints = new IntsRefBuilder();
        for (int i = 0; i < 10; i++)
        {
            fstCompiler.Add(Util.ToIntsRef(NewBytesRef(str), ints), outputs.GetNoOutput());
        }

        FST<object> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        // count the input paths
        int count = 0;
        BytesRefFSTEnum<object> fstEnum = new BytesRefFSTEnum<object>(fst);
        while (fstEnum.Next() != null)
        {
            count++;
        }

        AssertEquals(1, count);
        AssertNotNull(Util.Get(fst, NewBytesRef(str)));
        AssertNull(Util.Get(fst, NewBytesRef("foobaz")));
    }

    public virtual void TestSimple()
    {
        // Get outputs -- passing true means FST will share
        // (delta code) the outputs.  This should result in
        // smaller FST if the outputs grow monotonically.  But
        // if numbers are "random", false should give smaller
        // final size:
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        // Build an FST mapping BytesRef -> Long
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        BytesRef a = NewBytesRef("a");
        BytesRef b = NewBytesRef("b");
        BytesRef c = NewBytesRef("c");
        fstCompiler.Add(Util.ToIntsRef(a, new IntsRefBuilder()), 17L);
        fstCompiler.Add(Util.ToIntsRef(b, new IntsRefBuilder()), 42L);
        fstCompiler.Add(Util.ToIntsRef(c, new IntsRefBuilder()), 13824324872317238L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        AssertEquals(13824324872317238L, (long)(Util.Get(fst, c)));
        AssertEquals(42, (long)(Util.Get(fst, b)));
        AssertEquals(17, (long)(Util.Get(fst, a)));
        BytesRefFSTEnum<Int64> fstEnum = new BytesRefFSTEnum<Int64>(fst);
        BytesRefFSTEnum<Int64>.InputOutput<Int64> seekResult;
        seekResult = fstEnum.SeekFloor(a);
        AssertNotNull(seekResult);
        AssertEquals(17, (long)(seekResult.output));
        // goes to a
        seekResult = fstEnum.SeekFloor(NewBytesRef("aa"));
        AssertNotNull(seekResult);
        AssertEquals(17, (long)(seekResult.output));
        // goes to b
        seekResult = fstEnum.SeekCeil(NewBytesRef("aa"));
        AssertNotNull(seekResult);
        AssertEquals(b, seekResult.input);
        AssertEquals(42, (long)(seekResult.output));
    }

    public virtual void TestPrimaryKeys()
    {
        Lucene.Store.Directory dir = NewDirectory();
        for (int cycle = 0; cycle < 2; cycle++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: cycle=" + cycle);
            }

            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(IndexWriterConfig.OpenMode.CREATE));
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
            doc.Add(idField);
            int NUM_IDS = AtLeast(200);
            // final int NUM_IDS = (int) (377 * (1.0+random.nextDouble()));
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: NUM_IDS=" + NUM_IDS);
            }

            HashSet<string> allIDs = new HashSet<string>();
            for (int id = 0; id < NUM_IDS; id++)
            {
                string idString;
                if (cycle == 0)
                {
                    // PKs are assigned sequentially
                    idString = String.Format(Locale.ROOT, "{0:D7}", id);
                }
                else
                {
                    while (true)
                    {
                        string subs = Convert.ToString(Random().NextLong());
                        if (!allIDs.Contains(subs))
                        {
                            idString = subs;
                            break;
                        }
                    }
                }

                allIDs.Add(idString);
                idField.SetStringValue(idString);
                w.AddDocument(doc);
            }

            // w.forceMerge(1);
            // turn writer into reader:
            IndexReader r = w.GetReader();
            IndexSearcher s = NewSearcher(r);
            w.Dispose();
            IList<string> allIDsList = new List<string>(allIDs);
            IList<string> sortedAllIDsList = new List<string>(allIDsList);
            Collections.Sort(sortedAllIDsList);
            // Sprinkle in some non-existent PKs:
            HashSet<string> outOfBounds = new HashSet<string>();
            for (int idx = 0; idx < NUM_IDS / 10; idx++)
            {
                string idString;
                if (cycle == 0)
                {
                    idString = String.Format(Locale.ROOT, "{0:D7}", (NUM_IDS + idx));
                }
                else
                {
                    do
                    {
                        idString = Convert.ToString(Random().NextLong());
                    }
                    while (allIDs.Contains(idString));
                }

                outOfBounds.Add(idString);
                allIDsList.Add(idString);
            }

            // Verify w/ TermQuery
            for (int iter = 0; iter < 2 * NUM_IDS; iter++)
            {
                string id = allIDsList[Random().NextInt(allIDsList.Count)];
                bool exists = !outOfBounds.Contains(id);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: TermQuery " + (exists ? "" : "non-exist ") + " id=" + id);
                }

                AssertEquals((exists ? "" : "non-exist ") + "id=" + id, exists ? 1 : 0, s.Count(new TermQuery(new Term("id", id))));
            }

            // Verify w/ MultiTermsEnum
            Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "id").GetEnumerator();
            for (int iter = 0; iter < 2 * NUM_IDS; iter++)
            {
                string id;
                string nextID;
                bool exists;
                if (Random().NextBoolean())
                {
                    id = allIDsList[Random().NextInt(allIDsList.Count)];
                    exists = !outOfBounds.Contains(id);
                    nextID = null;
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: exactOnly " + (exists ? "" : "non-exist ") + "id=" + id);
                    }
                }
                else
                {
                    // Pick ID between two IDs:
                    exists = false;
                    int idv = Random().NextInt(NUM_IDS - 1);
                    if (cycle == 0)
                    {
                        id = String.Format(Locale.ROOT, "{0:D7}a", idv);
                        nextID = String.Format(Locale.ROOT, "{0:D7}", idv + 1);
                    }
                    else
                    {
                        id = sortedAllIDsList[idv] + "a";
                        nextID = sortedAllIDsList[idv + 1];
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: not exactOnly id=" + id + " nextID=" + nextID);
                    }
                }

                TermsEnum.SeekStatus status;
                if (nextID == null)
                {
                    if (termsEnum.SeekExact(NewBytesRef(id)))
                    {
                        status = TermsEnum.SeekStatus.FOUND;
                    }
                    else
                    {
                        status = TermsEnum.SeekStatus.NOT_FOUND;
                    }
                }
                else
                {
                    status = termsEnum.SeekCeil(NewBytesRef(id));
                }

                if (nextID != null)
                {
                    AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, status);
                    AssertEquals("expected=" + nextID + " actual=" + termsEnum.Term().Utf8ToString(), NewBytesRef(nextID), termsEnum.Term());
                }
                else if (!exists)
                {
                    AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, status);
                }
                else
                {
                    AssertEquals(TermsEnum.SeekStatus.FOUND, status);
                }
            }

            r.Dispose();
        }

        dir.Dispose();
    }

    public virtual void TestRandomTermLookup()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(IndexWriterConfig.OpenMode.CREATE));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewStringField("field", "", Field.Store.NO);
        doc.Add(f);
        int NUM_TERMS = (int)((1000 * RANDOM_MULTIPLIER * (1 + Random().NextDouble())));
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: NUM_TERMS=" + NUM_TERMS);
        }

        HashSet<string> allTerms = new HashSet<string>();
        while (allTerms.Count < NUM_TERMS)
        {
            allTerms.Add(FSTTester<object>.SimpleRandomString(Random()));
        }

        foreach (string term in allTerms)
        {
            f.SetStringValue(term);
            w.AddDocument(doc);
        }

        // turn writer into reader:
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: get reader");
        }

        IndexReader r = w.GetReader();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: got reader=" + r);
        }

        IndexSearcher s = NewSearcher(r);
        w.Dispose();
        IList<string> allTermsList = new List<string>(allTerms);
        Collections.Shuffle(allTermsList, Random());
        // verify exact lookup
        foreach (string term in allTermsList)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: term=" + term);
            }

            AssertEquals("term=" + term, 1, s.Count(new TermQuery(new Term("field", term))));
        }

        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test state expansion (array format) on close-to-root states. Creates synthetic input that has
    /// one expanded state on each level.
    /// </summary>
    /// <remarks>@see<a href="https://issues.apache.org/jira/browse/LUCENE-2933">LUCENE-2933</a></remarks>
    public virtual void TestExpandedCloseToRoot()
    {
        // Sanity check.
        AssertTrue(FSTCompiler<object>.FIXED_LENGTH_ARC_SHALLOW_NUM_ARCS < FSTCompiler<object>.FIXED_LENGTH_ARC_DEEP_NUM_ARCS);
        AssertTrue(FSTCompiler<object>.FIXED_LENGTH_ARC_SHALLOW_DEPTH >= 0);
        SyntheticData s = new SyntheticData();
        List<string> @out = new List<string>();
        StringBuilder b = new StringBuilder();
        s.Generate(@out, b, 'a', 'i', 10);
        string[] input = @out.ToArray<String[]>();
        DummyArrays.Sort(input);
        FST<object> fst = s.Compile(input);
        FST<object>.Arc<object> arc = fst.GetFirstArc(new FST<object>.Arc<object>());
        s.VerifyStateAndBelow(fst, arc, 1);
    }

    internal class SyntheticData
    {
        internal virtual FST<object> Compile(string[] lines)
        {
            NoOutputs outputs = NoOutputs.GetSingleton();
            object nothing = outputs.GetNoOutput();
            FSTCompiler<object> fstCompiler = new FSTCompiler<object>.Builder<object>(FST.INPUT_TYPE.BYTE1, outputs).Build();
            int line = 0;
            BytesRefBuilder term = new BytesRefBuilder();
            IntsRefBuilder scratchIntsRef = new IntsRefBuilder();
            while (line < lines.Length)
            {
                string w = lines[line++];
                if (w == null)
                {
                    break;
                }

                term.CopyChars(CharBuffer.Wrap(w));
                fstCompiler.Add(Util.ToIntsRef(term.Get(), scratchIntsRef), nothing);
            }

            return FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        }

        internal virtual void Generate(List<string> @out, StringBuilder b, char from, char to, int depth)
        {
            if (depth == 0 || from == to)
            {
                string seq = b.ToString() + "_" + @out.Count + "_end";
                @out.Add(seq);
            }
            else
            {
                for (char c = from; c <= to; c++)
                {
                    b.Append(c);
                    Generate(@out, b, from, c == to ? to : from, depth - 1);
                    b.Length = b.Length - 1;
                }
            }
        }

        public virtual int VerifyStateAndBelow(FST<object> fst, FST<object>.Arc<object> arc, int depth)
        {
            if (FST<object>.TargetHasArcs(arc))
            {
                int childCount = 0;
                FST.BytesReader fstReader = fst.GetBytesReader();
                for (arc = fst.ReadFirstTargetArc(arc, arc, fstReader);; arc = fst.ReadNextArc(arc, fstReader), childCount++)
                {
                    bool expanded = fst.IsExpandedTarget(arc, fstReader);
                    int children = VerifyStateAndBelow(fst, new FST<object>.Arc<object>().CopyFrom(arc), depth + 1);
                    AssertEquals((depth <= FSTCompiler<object>.FIXED_LENGTH_ARC_SHALLOW_DEPTH && children >= FSTCompiler<object>.FIXED_LENGTH_ARC_SHALLOW_NUM_ARCS) || children >= FSTCompiler<object>.FIXED_LENGTH_ARC_DEEP_NUM_ARCS, expanded);
                    if (arc.IsLast())
                        break;
                }

                return childCount;
            }

            return 0;
        }
    }

    [SkippableFact("not sure it's possible to get a final state output anymore w/o pruning?")]
    public virtual void TestFinalOutputOnEndState()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE4, outputs).Build();
        fstCompiler.Add(Util.ToUTF32(CharBuffer.Wrap("slat"), new IntsRefBuilder()), 10L);
        fstCompiler.Add(Util.ToUTF32(CharBuffer.Wrap("st"), new IntsRefBuilder()), 17L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        // Writer w = new OutputStreamWriter(new FileOutputStream("/x/tmp3/out.dot"));
        System.IO.StringWriter w = new System.IO.StringWriter();
        Util.ToDot(fst, w, false, false);
        w.Dispose();
        DummySystem.@out.Println(w.ToString());
        AssertTrue(w.ToString().Contains("label=\"t/[7]\""));
    }

    public virtual void TestInternalFinalState()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("stat"), new IntsRefBuilder()), outputs.GetNoOutput());
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("station"), new IntsRefBuilder()), outputs.GetNoOutput());
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        System.IO.StringWriter w = new System.IO.StringWriter();
        // Writer w = new OutputStreamWriter(new FileOutputStream("/x/tmp/out.dot"));
        Util.ToDot(fst, w, false, false);
        w.Dispose();
        // System.out.println(w.toString());
        // check for accept state at label t
        AssertTrue(w.ToString().Contains("[label=\"t\" style=\"bold\""));
        // check for accept state at label n
        AssertTrue(w.ToString().Contains("[label=\"n\" style=\"bold\""));
    }

    // https://github.com/apache/lucene/issues/12697
    // Make sure the FST can be saved and loaded with different DataOutput for metadata
    public virtual void TestSaveDifferentMetaOut()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        // first build the FST from scratch
        IntsRefBuilder scratch = new IntsRefBuilder();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aab"), scratch), 22L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aac"), scratch), 7L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("ax"), scratch), 17L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        // save the FST to DataOutput, here it would not matter whether we are saving to different
        // DataOutput for meta or not
        System.IO.MemoryStream outOS = new System.IO.MemoryStream();
        OutputStreamDataOutput @out = new OutputStreamDataOutput(outOS);
        fst.Save(@out, @out);
        // load the FST, which will force it to use FSTStore instead of BytesStore
        ByteArrayDataInput @in = new ByteArrayDataInput(outOS.ToArray());
        FST<Int64> loadedFST = new FST<Int64>(FST.ReadMetadata(@in, outputs), @in);
        // now save the FST again, this time to different DataOutput for meta
        System.IO.MemoryStream metadataOS = new System.IO.MemoryStream();
        OutputStreamDataOutput metaOut = new OutputStreamDataOutput(metadataOS);
        System.IO.MemoryStream dataOS = new System.IO.MemoryStream();
        OutputStreamDataOutput dataOut = new OutputStreamDataOutput(dataOS);
        loadedFST.Save(metaOut, dataOut);
        // finally load it again
        ByteArrayDataInput metaIn = new ByteArrayDataInput(metadataOS.ToByteArray());
        ByteArrayDataInput dataIn = new ByteArrayDataInput(dataOS.ToByteArray());
        loadedFST = new FST<long>(FST<long>.ReadMetadata(metaIn, outputs), dataIn);
        AssertEquals(22L, Util.Get(loadedFST, Util.ToIntsRef(NewBytesRef("aab"), scratch)));
        AssertEquals(7L, Util.Get(loadedFST, Util.ToIntsRef(NewBytesRef("aac"), scratch)));
        AssertEquals(17L, Util.Get(loadedFST, Util.ToIntsRef(NewBytesRef("ax"), scratch)));
    }

    // Make sure raw FST can differentiate between final vs
    // non-final end nodes
    public virtual void TestNonFinalStopNode()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        long nothing = outputs.GetNoOutput();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        FSTCompiler<Int64>.UnCompiledNode<Int64> rootNode = new FSTCompiler<Int64>.UnCompiledNode<Int64>(fstCompiler, 0);
        // Add final stop node
        {
            FSTCompiler<Int64>.UnCompiledNode<Int64> node = new FSTCompiler<Int64>.UnCompiledNode<Int64>(fstCompiler, 0);
            node.isFinal = true;
            rootNode.AddArc('a', node);
            FSTCompiler<Int64>.CompiledNode frozen = new FSTCompiler<Int64>.CompiledNode();
            frozen.node = fstCompiler.AddNode(node);
            rootNode.arcs[0].nextFinalOutput = 17L;
            rootNode.arcs[0].isFinal = true;
            rootNode.arcs[0].output = nothing;
            rootNode.arcs[0].target = frozen;
        }

        // Add non-final stop node
        {
            FSTCompiler<Int64>.UnCompiledNode<Int64> node = new FSTCompiler<Int64>.UnCompiledNode<Int64>(fstCompiler, 0);
            rootNode.AddArc('b', node);
            FSTCompiler<Int64>.CompiledNode frozen = new FSTCompiler<Int64>.CompiledNode();
            frozen.node = fstCompiler.AddNode(node);
            rootNode.arcs[1].nextFinalOutput = nothing;
            rootNode.arcs[1].output = 42L;
            rootNode.arcs[1].target = frozen;
        }

        fstCompiler.Finish(fstCompiler.AddNode(rootNode));
        FST<Int64> fst = new FST<Int64>(fstCompiler.fst.metadata, fstCompiler.GetFSTReader());
        System.IO.StringWriter w = new System.IO.StringWriter();
        // Writer w = new OutputStreamWriter(new FileOutputStream("/x/tmp3/out.dot"));
        Util.ToDot(fst, w, false, false);
        w.Dispose();
        CheckStopNodes(fst, outputs);
        // Make sure it still works after save/load:
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateOutput("fst", IOContext.DEFAULT);
        fst.Save(@out, @out);
        @out.Dispose();
        IndexInput @in = dir.OpenInput("fst", IOContext.DEFAULT);
        FST<Int64> fst2 = new FST<Int64>(FST.ReadMetadata(@in, outputs), @in);
        CheckStopNodes(fst2, outputs);
        @in.Dispose();
        dir.Dispose();
    }

    private void CheckStopNodes(FST<Int64> fst, PositiveIntOutputs outputs)
    {
        Int64 nothing = outputs.GetNoOutput();
        FST.Arc<Int64> startArc = fst.GetFirstArc(new FST.Arc<Int64>());
        AssertEquals(nothing, startArc.output);
        AssertEquals(nothing, startArc.NextFinalOutput());
        FST.Arc<Int64> arc = fst.ReadFirstTargetArc(startArc, new FST.Arc<Int64>(), fst.GetBytesReader());
        AssertEquals('a', arc.Label());
        AssertEquals(17, arc.NextFinalOutput());
        AssertTrue(arc.IsFinal());
        arc = fst.ReadNextArc(arc, fst.GetBytesReader());
        AssertEquals('b', arc.Label());
        AssertFalse(arc.IsFinal());
        AssertEquals(42, arc.output);
    }

    internal static readonly IComparer<Int64> minLongComparator = Comparator.NaturalOrder<Int64>();
    public virtual void TestShortestPaths()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aab"), scratch), 22L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aac"), scratch), 7L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("ax"), scratch), 17L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        Util.TopResults<Int64> res = Util.ShortestPaths(fst, fst.GetFirstArc(new FST.Arc<Int64>()), outputs.GetNoOutput(), minLongComparator, 3, true);
        AssertTrue(res.isComplete);
        AssertEquals(3, res.topN.Count);
        AssertEquals(Util.ToIntsRef(NewBytesRef("aac"), scratch), res.topN[0].input);
        AssertEquals(7L, res.topN[0].output);
        AssertEquals(Util.ToIntsRef(NewBytesRef("ax"), scratch), res.topN[1].input);
        AssertEquals(17L, res.topN[1].output);
        AssertEquals(Util.ToIntsRef(NewBytesRef("aab"), scratch), res.topN[2].input);
        AssertEquals(22L, res.topN[2].output);
    }

    public virtual void TestRejectNoLimits()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aab"), scratch), 22L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aac"), scratch), 7L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("adcd"), scratch), 17L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("adcde"), scratch), 17L);
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("ax"), scratch), 17L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        AtomicInt32 rejectCount = new AtomicInt32();
        Util.TopNSearcher<Int64> searcher = new AnonymousTopNSearcher(fst, 2, 6, minLongComparator, rejectCount);
        searcher.AddStartPaths(fst.GetFirstArc(new FST.Arc<Int64>()), outputs.GetNoOutput(), true, new IntsRefBuilder());
        Util.TopResults<Int64> res = searcher.Search();
        AssertEquals(rejectCount.Get(), 4);
        // rejected(4) + topN(2) <= maxQueueSize(6)
        AssertTrue(res.isComplete);
        AssertEquals(1, res.topN.Count);
        AssertEquals(Util.ToIntsRef(NewBytesRef("aac"), scratch), res.topN[0].input);
        AssertEquals(7L, res.topN[0].output);
        rejectCount.Set(0);
        searcher = new AnonymousTopNSearcher1(fst, 2, 5, minLongComparator, rejectCount);
        searcher.AddStartPaths(fst.GetFirstArc(new FST.Arc<Int64>()), outputs.GetNoOutput(), true, new IntsRefBuilder());
        res = searcher.Search();
        AssertEquals(rejectCount.Get(), 4);
        // rejected(4) + topN(2) > maxQueueSize(5)
        AssertFalse(res.isComplete);
    }

    private sealed class AnonymousTopNSearcher : Util.TopNSearcher<Int64>
    {
        protected override bool AcceptResult(IntsRef input, Int64 output)
        {
            bool accept = output.IntValue() == 7;
            if (!accept)
            {
                rejectCount.IncrementAndGet();
            }

            return accept;
        }

        private readonly AtomicInt32 rejectCount;
        public AnonymousTopNSearcher(FST<Int64> fst, int arg1, int arg2, IComparer<Int64> minLongComparator, AtomicInt32 rejectCount) : base(fst, arg1, arg2, minLongComparator)
        {
            this.rejectCount = rejectCount;
        }
    }

    private sealed class AnonymousTopNSearcher1 : Util.TopNSearcher<Int64>
    {
        protected override bool AcceptResult(IntsRef input, Int64 output)
        {
            bool accept = output.IntValue() == 7;
            if (!accept)
            {
                rejectCount.IncrementAndGet();
            }

            return accept;
        }

        private readonly AtomicInt32 rejectCount;
        public AnonymousTopNSearcher1(FST<Int64> fst, int arg1, int arg2, IComparer<Int64> minLongComparator, AtomicInt32 rejectCount) : base(fst, arg1, arg2, minLongComparator)
        {
            this.rejectCount = rejectCount;
        }
    }

    // compares just the weight side of the pair
    internal static readonly IComparer<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> minPairWeightComparator = Comparator.Comparing<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(((left) => left.output1));
    /// <summary>
    /// like testShortestPaths, but uses pairoutputs so we have both a weight and an output
    /// </summary>
    public virtual void TestShortestPathsWFST()
    {
        PairOutputs<Int64, Int64> outputs = new PairOutputs<Int64, Int64>(PositiveIntOutputs.GetSingleton(), PositiveIntOutputs.GetSingleton());
        FSTCompiler<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> fstCompiler = new FSTCompiler<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.Builder<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aab"), scratch), outputs.NewPair(22L, 57L));
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("aac"), scratch), outputs.NewPair(7L, 36L));
        fstCompiler.Add(Util.ToIntsRef(NewBytesRef("ax"), scratch), outputs.NewPair(17L, 85L));
        FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        Util.TopResults<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> res = Util.ShortestPaths(fst, fst.GetFirstArc(new FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.Arc<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>()), outputs.GetNoOutput(), minPairWeightComparator, 3, true);
        AssertTrue(res.isComplete);
        AssertEquals(3, res.topN.Count);
        AssertEquals(Util.ToIntsRef(NewBytesRef("aac"), scratch), res.topN[0].input);
        // weight
        AssertEquals(7L, res.topN[0].output.output1);
        // output
        AssertEquals(36L, res.topN[0].Output().output2.LongValue());
        AssertEquals(Util.ToIntsRef(NewBytesRef("ax"), scratch), res.topN[1].Input());
        // weight
        AssertEquals(17L, res.topN[1].output.output1);
        // output
        AssertEquals(85L, res.topN[1].output.output2);
        AssertEquals(Util.ToIntsRef(NewBytesRef("aab"), scratch), res.topN[2].input);
        // weight
        AssertEquals(22L, res.topN[2].output.output1);
        // output
        AssertEquals(57L, res.topN[2].output.output2);
    }

    public virtual void TestShortestPathsRandom()
    {
        Random random = Random();
        int numWords = AtLeast(1000);
        TreeMap<string, long> slowCompleter = new TreeMap();
        TreeSet<string> allPrefixes = new TreeSet();
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        for (int i = 0; i < numWords; i++)
        {
            string s;
            do
            {
                s = Tests.Util.TestUtil.RandomSimpleString(random);
            }
            while (slowCompleter.ContainsKey(s));
            for (int j = 1; j < s.Length(); j++)
            {
                allPrefixes.Add(s.Substring(0, j));
            }

            // weights 1..100
            int weight = TestUtil.NextInt(random, 1, 100);
            slowCompleter.Put(s, (long)(weight));
        }

        foreach (KeyValuePair<string, long> e in slowCompleter.EntrySet())
        {
            // System.out.println("add: " + e);
            fstCompiler.Add(Util.ToIntsRef(NewBytesRef(e.GetKey()), scratch), e.GetValue());
        }

        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        FST.BytesReader reader = fst.GetBytesReader();
        // System.out.println("testing: " + allPrefixes.size() + " prefixes");
        foreach (string prefix in allPrefixes)
        {
            long prefixOutput = 0;
            FST.Arc<Int64> arc = fst.GetFirstArc(new FST.Arc<Int64>());
            for (int idx = 0; idx < prefix.Length; idx++)
            {
                if (fst.FindTargetArc(prefix.CharAt(idx), arc, arc, reader) == null)
                {
                    Fail();
                }

                prefixOutput += arc.output;
            }

            int topN = Tests.Util.TestUtil.NextInt(random, 1, 10);
            Util.TopResults<Int64> r = Util.ShortestPaths(fst, arc, fst.outputs.GetNoOutput(), minLongComparator, topN, true);
            AssertTrue(r.isComplete);
            // 2. go thru whole treemap (slowCompleter) and check it's actually the best suggestion
            IList<Result<long>> matches = new List();
            // TODO: could be faster... but it's slowCompleter for a reason
            foreach (KeyValuePair<string, long> e in slowCompleter.EntrySet())
            {
                if (e.GetKey().StartsWith(prefix))
                {
                    // System.out.println("  consider " + e.getKey());
                    matches.Add(new Result<Int64>(Util.ToIntsRef(NewBytesRef(e.GetKey().Substring(prefix.Length)), new IntsRefBuilder()), e.GetValue() - prefixOutput));
                }
            }

            AssertTrue(matches.Count > 0);
            matches.Sort(new TieBreakByInputComparator<Int64>(minLongComparator));
            if (matches.Count > topN)
            {
                matches.SubList(topN, matches.Count).Clear();
            }

            AssertEquals(matches.Count, r.topN.Count);
            for (int hit = 0; hit < r.topN.Count; hit++)
            {
                // System.out.println("  check hit " + hit);
                AssertEquals(matches[hit].input, r.topN[hit].input);
                AssertEquals(matches[hit].output, r.topN[hit].output);
            }
        }
    }

    private record TieBreakByInputComparator<T>(IComparer<T> comparator) : IComparer<Result<T>>
    {
        public virtual int Compare(Result<T> a, Result<T> b)
        {
            int cmp = comparator.Compare(a.output, b.output);
            if (cmp == 0)
            {
                return a.input.CompareTo(b.input);
            }
            else
            {
                return cmp;
            }
        }
    }

    // used by slowcompletor
    internal class TwoLongs
    {
        internal long a;
        internal long b;
        internal TwoLongs(long a, long b)
        {
            this.a = a;
            this.b = b;
        }
    }

    /// <summary>
    /// like testShortestPathsRandom, but uses pairoutputs so we have both a weight and an output
    /// </summary>
    public virtual void TestShortestPathsWFSTRandom()
    {
        int numWords = AtLeast(1000);
        TreeMap<string, TwoLongs> slowCompleter = new TreeMap();
        TreeSet<string> allPrefixes = new TreeSet();
        PairOutputs<long, long> outputs = new PairOutputs(PositiveIntOutputs.GetSingleton(), PositiveIntOutputs.GetSingleton());
        FSTCompiler<Pair<long, long>> fstCompiler = new FSTCompiler.Builder(FST<long>.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        Random random = Random();
        for (int i = 0; i < numWords; i++)
        {
            string s;
            do
            {
                s = Tests.Util.TestUtil.RandomSimpleString(random);
            }
            while (slowCompleter.ContainsKey(s));
            for (int j = 1; j < s.Length(); j++)
            {
                allPrefixes.Add(s.Substring(0, j));
            }

            // weights 1..100
            int weight = Tests.Util.TestUtil.NextInt(random, 1, 100);
            // outputs 0..500
            int output = TestUtil.NextInt(random, 0, 500);
            slowCompleter.Put(s, new TwoLongs(weight, output));
        }

        foreach (KeyValuePair<string, TwoLongs> e in slowCompleter.EntrySet())
        {
            // System.out.println("add: " + e);
            long weight = e.GetValue().a;
            long output = e.GetValue().b;
            fstCompiler.Add(Util.ToIntsRef(NewBytesRef(e.GetKey()), scratch), outputs.NewPair(weight, output));
        }

        FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        FST.BytesReader reader = fst.GetBytesReader();
        // System.out.println("testing: " + allPrefixes.size() + " prefixes");
        foreach (string prefix in allPrefixes)
        {
            PairOutputs<Int64, Int64>.Pair<Int64, Int64> prefixOutput = outputs.GetNoOutput();
            FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.Arc<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> arc = fst.GetFirstArc(new FST<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>.Arc<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>());
            for (int idx = 0; idx < prefix.Length; idx++)
            {
                if (fst.FindTargetArc(prefix.CharAt(idx), arc, arc, reader) == null)
                {
                    Fail();
                }

                prefixOutput = outputs.Add(prefixOutput, arc.output);
            }

            int topN = Tests.Util.TestUtil.NextInt(random, 1, 10);
            Util.TopResults<PairOutputs<Int64, Int64>.Pair<Int64, Int64>> r = Util.ShortestPaths(fst, arc, fst.outputs.GetNoOutput(), minPairWeightComparator, topN, true);
            AssertTrue(r.isComplete);
            // 2. go thru whole treemap (slowCompleter) and check it's actually the best suggestion
            IList<Result<Pair<long, long>>> matches = new List();
            // TODO: could be faster... but it's slowCompleter for a reason
            foreach (KeyValuePair<string, TwoLongs> e in slowCompleter.EntrySet())
            {
                if (e.GetKey().StartsWith(prefix))
                {
                    // System.out.println("  consider " + e.getKey());
                    matches.Add(new Result<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(Util.ToIntsRef(NewBytesRef(e.GetKey().Substring(prefix.Length)), new IntsRefBuilder()), outputs.NewPair(e.GetValue().a - prefixOutput.output1, e.GetValue().b - prefixOutput.output2)));
                }
            }

            AssertTrue(matches.Count > 0);
            matches.Sort(new TieBreakByInputComparator<PairOutputs<Int64, Int64>.Pair<Int64, Int64>>(minPairWeightComparator));
            if (matches.Count > topN)
            {
                matches.SubList(topN, matches.Count).Clear();
            }

            AssertEquals(matches.Count, r.topN.Count);
            for (int hit = 0; hit < r.topN.Count; hit++)
            {
                // System.out.println("  check hit " + hit);
                AssertEquals(matches[hit].input, r.topN[hit].input);
                AssertEquals(matches[hit].output, r.topN[hit].output);
            }
        }
    }

    public virtual void TestLargeOutputsOnArrayArcs()
    {
        ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
        FSTCompiler<BytesRef> fstCompiler = new FSTCompiler.Builder<BytesRef>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        byte[] bytes = new byte[300];
        IntsRefBuilder input = new IntsRefBuilder();
        input.Append(0);
        BytesRef output = new BytesRef(bytes);
        for (int arc = 0; arc < 6; arc++)
        {
            input.SetIntAt(0, arc);
            output.bytes[0] = (byte)(arc);
            fstCompiler.Add(input.Get(), NewBytesRef(BytesRef.DeepCopyOf(output)));
        }

        FST<BytesRef> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        for (int arc = 0; arc < 6; arc++)
        {
            input.SetIntAt(0, arc);
            BytesRef result = Util.Get(fst, input.Get());
            AssertNotNull(result);
            AssertEquals(300, result.length);
            AssertEquals(result.bytes[result.offset], arc);
            for (int byteIDX = 1; byteIDX < result.length; byteIDX++)
            {
                AssertEquals(0, result.bytes[result.offset + byteIDX]);
            }
        }
    }

    public virtual void TestIllegallyModifyRootArc()
    {
        AssumeTrue("test relies on assertions", TEST_ASSERTS_ENABLED);
        HashSet<BytesRef> terms = new HashSet();
        for (int i = 0; i < 100; i++)
        {
            string prefix = Convert.ToString((char)(('a' + i)));
            terms.Add(NewBytesRef(prefix));
            if (prefix.Equals("m") == false)
            {
                for (int j = 0; j < 20; j++)
                {
                    // Make a big enough FST that the root cache will be created:
                    string suffix = Tests.Util.TestUtil.RandomRealisticUnicodeString(Random(), 10, 20);
                    terms.Add(NewBytesRef(prefix + suffix));
                }
            }
        }

        IList<BytesRef> termsList = new List<BytesRef>(terms);
        Collections.Sort(termsList);
        ByteSequenceOutputs outputs = ByteSequenceOutputs.GetSingleton();
        FSTCompiler<BytesRef> fstCompiler = new FSTCompiler.Builder<BytesRef>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder input = new IntsRefBuilder();
        foreach (BytesRef term in termsList)
        {
            Util.ToIntsRef(term, input);
            fstCompiler.Add(input.Get(), term);
        }

        FST<BytesRef> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        FST.Arc<BytesRef> arc = new FST.Arc<BytesRef>();
        fst.GetFirstArc(arc);
        FST.BytesReader reader = fst.GetBytesReader();
        arc = fst.FindTargetArc('m', arc, arc, reader);
        AssertNotNull(arc);
        AssertEquals(NewBytesRef("m"), arc.output);
        // NOTE: illegal:
        arc.output.length = 0;
        fst.GetFirstArc(arc);
        try
        {
            fst.FindTargetArc((int)('m'), arc, arc, reader);
        }
        catch (InvalidOperationException _)
        {
        }
    }

    public virtual void TestSimpleDepth()
    {
        PositiveIntOutputs outputs = PositiveIntOutputs.GetSingleton();
        FSTCompiler<Int64> fstCompiler = new FSTCompiler.Builder<Int64>(FST.INPUT_TYPE.BYTE1, outputs).Build();
        BytesRef ab = NewBytesRef("ab");
        BytesRef ac = NewBytesRef("ac");
        BytesRef bd = NewBytesRef("bd");
        fstCompiler.Add(Util.ToIntsRef(ab, new IntsRefBuilder()), 3L);
        fstCompiler.Add(Util.ToIntsRef(ac, new IntsRefBuilder()), 5L);
        fstCompiler.Add(Util.ToIntsRef(bd, new IntsRefBuilder()), 7L);
        FST<Int64> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        AssertEquals(3, (long)(Util.Get(fst, ab)));
        AssertEquals(5, (long)(Util.Get(fst, ac)));
        AssertEquals(7, (long)(Util.Get(fst, bd)));
    }
}