using static Lucene.Misc.Util.Fst.UpToTwoPositiveIntOutputs;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Fst;
using Lucene.Util;
using Lucene.Util.Fst;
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

namespace Lucene.Misc.Util.Fst;
public class TestFSTsMisc : LuceneTestCase
{
    private MockDirectoryWrapper dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewMockDirectory();
    }

    public override void TearDown()
    {
        // can be null if we force simpletext (funky, some kind of bug in test runner maybe)
        if (dir != null)
            dir.Dispose();
        base.TearDown();
    }

    public virtual void TestRandomWords()
    {
        TestRandomWords(1000, LuceneTestCase.AtLeast(Random(), 2)); // testRandomWords(100, 1);
    }

    private void TestRandomWords(int maxNumWords, int numIter)
    {
        Random random = new Random(Random().NextLong());
        for (int iter = 0; iter < numIter; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter " + iter);
            }

            for (int inputMode = 0; inputMode < 2; inputMode++)
            {
                int numWords = random.NextInt(maxNumWords + 1);
                HashSet<IntsRef> termsSet = new HashSet();
                while (termsSet.Count < numWords)
                {
                    string term = FSTTester.GetRandomString(random);
                    termsSet.Add(FSTTester.ToIntsRef(term, inputMode));
                }

                DoTest(inputMode, termsSet.ToArray(new IntsRef[termsSet.Count]));
            }
        }
    }

    private void DoTest(int inputMode, IntsRef[] terms)
    {
        DummyArrays.Sort(terms);
        // Up to two positive ints, shared, generally but not
        // monotonically increasing
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: now test UpToTwoPositiveIntOutputs");
            }

            UpToTwoPositiveIntOutputs outputs = UpToTwoPositiveIntOutputs.GetSingleton(true);
            IList<FSTTester.InputOutput<object>> pairs = new List(terms.Length);
            long lastOutput = 0;
            for (int idx = 0; idx < terms.Length; idx++)
            {
                // Sometimes go backwards
                long value = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                while (value < 0)
                {
                    value = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                }

                object output;
                if (Random().NextInt(5) == 3)
                {
                    long value2 = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                    while (value2 < 0)
                    {
                        value2 = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                    }

                    IList<long> values = new List();
                    values.Add(value);
                    values.Add(value2);
                    output = values;
                }
                else
                {
                    output = outputs[value];
                }

                pairs.Add(new FSTTester.InputOutput(terms[idx], output));
            }

            new AnonymousFSTTester(Random(), dir, inputMode, pairs, outputs).DoTest();
        }

        // ListOfOutputs(PositiveIntOutputs), generally but not
        // monotonically increasing
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: now test OneOrMoreOutputs");
            }

            PositiveIntOutputs _outputs = PositiveIntOutputs.GetSingleton();
            ListOfOutputs<long> outputs = new ListOfOutputs(_outputs);
            IList<FSTTester.InputOutput<object>> pairs = new List(terms.Length);
            long lastOutput = 0;
            for (int idx = 0; idx < terms.Length; idx++)
            {
                int outputCount = TestUtil.NextInt(Random(), 1, 7);
                IList<long> values = new List();
                for (int i = 0; i < outputCount; i++)
                {
                    // Sometimes go backwards
                    long value = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                    while (value < 0)
                    {
                        value = lastOutput + TestUtil.NextInt(Random(), -100, 1000);
                    }

                    values.Add(value);
                    lastOutput = value;
                }

                object output;
                if (values.Count == 1)
                {
                    output = values[0];
                }
                else
                {
                    output = values;
                }

                pairs.Add(new FSTTester.InputOutput(terms[idx], output));
            }

            new FSTTester(Random(), dir, inputMode, pairs, outputs).DoTest();
        }
    }

    private sealed class AnonymousFSTTester : FSTTester<object>
    {
        protected override bool OutputsEqual(object output1, object output2)
        {
            if (output1 is TwoLongs && output2 is IList)
            {
                TwoLongs twoLongs1 = (TwoLongs)(output1);
                return DummyArrays.AsList(new long[] { twoLongs1.First(), twoLongs1.Second() }).Equals(output2);
            }
            else if (output2 is TwoLongs && output1 is IList)
            {
                TwoLongs twoLongs2 = (TwoLongs)(output2);
                return DummyArrays.AsList(new long[] { twoLongs2.First(), twoLongs2.Second() }).Equals(output1);
            }

            return output1.Equals(output2);
        }
    }

    public virtual void TestListOfOutputs()
    {
        PositiveIntOutputs _outputs = PositiveIntOutputs.GetSingleton();
        ListOfOutputs<long> outputs = new ListOfOutputs(_outputs);
        FSTCompiler<object> fstCompiler = new FSTCompiler.Builder(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        // Add the same input more than once and the outputs
        // are merged:
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 1L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 3L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 0L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("b"), scratch), 17L);
        FST<object> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        object output = Util.Get(fst, new BytesRef("a"));
        AssertNotNull(output);
        IList<long> outputList = outputs.AsList(output);
        AssertEquals(3, outputList.Count);
        AssertEquals(1L, outputList[0].LongValue());
        AssertEquals(3L, outputList[1].LongValue());
        AssertEquals(0L, outputList[2].LongValue());
        output = Util.Get(fst, new BytesRef("b"));
        AssertNotNull(output);
        outputList = outputs.AsList(output);
        AssertEquals(1, outputList.Count);
        AssertEquals(17L, outputList[0].LongValue());
    }

    public virtual void TestListOfOutputsEmptyString()
    {
        PositiveIntOutputs _outputs = PositiveIntOutputs.GetSingleton();
        ListOfOutputs<long> outputs = new ListOfOutputs(_outputs);
        FSTCompiler<object> fstCompiler = new FSTCompiler.Builder(FST.INPUT_TYPE.BYTE1, outputs).Build();
        IntsRefBuilder scratch = new IntsRefBuilder();
        fstCompiler.Add(scratch.Get(), 0L);
        fstCompiler.Add(scratch.Get(), 1L);
        fstCompiler.Add(scratch.Get(), 17L);
        fstCompiler.Add(scratch.Get(), 1L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 1L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 3L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("a"), scratch), 0L);
        fstCompiler.Add(Util.ToIntsRef(new BytesRef("b"), scratch), 0L);
        FST<object> fst = FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
        object output = Util.Get(fst, new BytesRef(""));
        AssertNotNull(output);
        IList<long> outputList = outputs.AsList(output);
        AssertEquals(4, outputList.Count);
        AssertEquals(0L, outputList[0].LongValue());
        AssertEquals(1L, outputList[1].LongValue());
        AssertEquals(17L, outputList[2].LongValue());
        AssertEquals(1L, outputList[3].LongValue());
        output = Util.Get(fst, new BytesRef("a"));
        AssertNotNull(output);
        outputList = outputs.AsList(output);
        AssertEquals(3, outputList.Count);
        AssertEquals(1L, outputList[0].LongValue());
        AssertEquals(3L, outputList[1].LongValue());
        AssertEquals(0L, outputList[2].LongValue());
        output = Util.Get(fst, new BytesRef("b"));
        AssertNotNull(output);
        outputList = outputs.AsList(output);
        AssertEquals(1, outputList.Count);
        AssertEquals(0L, outputList[0].LongValue());
    }
}