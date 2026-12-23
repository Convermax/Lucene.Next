using Lucene.Store;
using Lucene.Tests.Util;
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
using J2N.Collections.Generic.Extensions;

namespace Lucene.Tests.Util.Fst;
public class FSTTester<T>: DummyAssert
     where T : class
{
    public readonly Random random;
    public readonly IList<InputOutput<T>> pairs;
    public readonly int inputMode;
    public readonly Outputs<T> outputs;
    public readonly Lucene.Store.Directory dir;
    public long nodeCount;
    public long arcCount;
    public FSTTester(Random random, Lucene.Store.Directory dir, int inputMode, IList<InputOutput<T>> pairs, Outputs<T> outputs)
    {
        this.random = random;
        this.dir = dir;
        this.inputMode = inputMode;
        this.pairs = pairs;
        this.outputs = outputs;
    }

    internal static string InputToString(int inputMode, IntsRef term)
    {
        return InputToString(inputMode, term, true);
    }

    internal static string InputToString(int inputMode, IntsRef term, bool isValidUnicode)
    {
        if (!isValidUnicode)
        {
            return term.ToString();
        }
        else if (inputMode == 0)
        {
            // utf8
            return ToBytesRef(term).Utf8ToString() + " " + term;
        }
        else
        {
            // utf32
            return UnicodeUtil.NewString(term.ints, term.offset, term.length) + " " + term;
        }
    }

    private static BytesRef ToBytesRef(IntsRef ir)
    {
        BytesRef br = new BytesRef(ir.length);
        for (int i = 0; i < ir.length; i++)
        {
            int x = ir.ints[ir.offset + i];
            if (Asserts.Enabled && !(x >= 0 && x <= 255))
                throw new InvalidOperationException("x>=0&&x<=255");
            br.bytes[i] = (byte)(x);
        }

        br.length = ir.length;
        return br;
    }

    /// <summary>
    /// [LUCENE-9600] This was made public because a misc module test depends on it. It is not
    /// recommended for generic usecase; consider {@link
    /// com.carrotsearch.randomizedtesting.generators.RandomStrings} to generate random strings.
    /// </summary>
    public static string GetRandomString(Random random)
    {
        string term;
        if (random.NextBoolean())
        {
            term = TestUtil.RandomRealisticUnicodeString(random);
        }
        else
        {
            // we want to mix in limited-alphabet symbols so
            // we get more sharing of the nodes given how few
            // terms we are testing...
            term = SimpleRandomString(random);
        }

        return term;
    }

    public static string SimpleRandomString(Random r)
    {
        int end = r.NextInt(10);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        char[] buffer = new char[end];
        for (int i = 0; i < end; i++)
        {
            buffer[i] = (char)(TestUtil.NextInt(r, 97, 102));
        }

        return new string (buffer, 0, end);
    }

    public static IntsRef ToIntsRef(string s, int inputMode)
    {
        return ToIntsRef(s, inputMode, new IntsRefBuilder());
    }

    public static IntsRef ToIntsRef(string s, int inputMode, IntsRefBuilder ir)
    {
        if (inputMode == 0)
        {
            // utf8
            return ToIntsRef(new BytesRef(s), ir);
        }
        else
        {
            // utf32
            return ToIntsRefUTF32(s, ir);
        }
    }

    internal static IntsRef ToIntsRefUTF32(string s, IntsRefBuilder ir)
    {
        int charLength = s.Length;
        int charIdx = 0;
        int intIdx = 0;
        ir.Clear();
        while (charIdx < charLength)
        {
            ir.Grow(intIdx + 1);
            int utf32 = s.CodePointAt(charIdx);
            ir.Append(utf32);
            charIdx += Character.CharCount(utf32);
            intIdx++;
        }

        return ir.Get();
    }

    internal static IntsRef ToIntsRef(BytesRef br, IntsRefBuilder ir)
    {
        ir.GrowNoCopy(br.length);
        ir.Clear();
        for (int i = 0; i < br.length; i++)
        {
            ir.Append(br.bytes[br.offset + i] & 0xFF);
        }

        return ir.Get();
    }

    /// <summary>
    /// Holds one input/output pair.
    /// </summary>
    public record InputOutput<T>(IntsRef input, T output) : IComparable<InputOutput<T>>
    {
        public virtual int CompareTo(InputOutput<T> other)
        {
            return input.CompareTo(other.input);
        }
    }

    // runs the term, returning the output, or null if term
    // isn't accepted.  if prefixLength is non-null it must be
    // length 1 int array; prefixLength[0] is set to the length
    // of the term prefix that matches
    private T Run(FST<T> fst, IntsRef term, int[] prefixLength)
    {
        if (Asserts.Enabled && !(prefixLength == null || prefixLength.Length == 1))
            throw new InvalidOperationException("prefixLength==null||prefixLength.length==1");
        FST.Arc<T> arc = fst.GetFirstArc(new FST.Arc<T>());
        T output = fst.outputs.GetNoOutput();
        FST.BytesReader fstReader = fst.GetBytesReader();
        for (int i = 0; i <= term.length; i++)
        {
            int label;
            if (i == term.length)
            {
                label = FST.END_LABEL;
            }
            else
            {
                label = term.ints[term.offset + i];
            }

            // System.out.println("   loop i=" + i + " label=" + label + " output=" +
            // fst.outputs.outputToString(output) + " curArc: target=" + arc.target + " isFinal?=" +
            // arc.isFinal());
            if (fst.FindTargetArc(label, arc, arc, fstReader) == null)
            {
                // System.out.println("    not found");
                if (prefixLength != null)
                {
                    prefixLength[0] = i;
                    return output;
                }
                else
                {
                    return default;
                }
            }

            output = fst.outputs.Add(output, arc.Output());
        }

        if (prefixLength != null)
        {
            prefixLength[0] = term.length;
        }

        return output;
    }

    private T RandomAcceptedWord(FST<T> fst, IntsRefBuilder @in)
    {
        FST.Arc<T> arc = fst.GetFirstArc(new FST.Arc<T>());
        IList<FST.Arc<T>> arcs = new List<FST.Arc<T>>();
        @in.Clear();
        T output = fst.outputs.GetNoOutput();
        FST.BytesReader fstReader = fst.GetBytesReader();
        while (true)
        {
            // read all arcs:
            fst.ReadFirstTargetArc(arc, arc, fstReader);
            arcs.Add(new FST.Arc<T>().CopyFrom(arc));
            while (!arc.IsLast())
            {
                fst.ReadNextArc(arc, fstReader);
                arcs.Add(new FST.Arc<T>().CopyFrom(arc));
            }

            // pick one
            arc = arcs[random.NextInt(arcs.Count)];
            arcs.Clear();
            // accumulate output
            output = fst.outputs.Add(output, arc.Output());
            // append label
            if (arc.Label() == FST.END_LABEL)
            {
                break;
            }

            @in.Append(arc.Label());
        }

        return output;
    }

    public virtual FST<T> DoTest()
    {
        FSTCompiler<T>.Builder<T> fstCompilerBuilder = new FSTCompiler<T>.Builder<T>(inputMode == 0 ? FST.INPUT_TYPE.BYTE1 : FST.INPUT_TYPE.BYTE4, outputs);
        Lucene.Store.IndexOutput indexOutput = null;
        bool useOffHeap = random.NextBoolean();
        if (useOffHeap)
        {
            indexOutput = dir.CreateOutput("fstOffHeap.bin", IOContext.DEFAULT);
            fstCompilerBuilder.DataOutput(indexOutput);
        }

        FSTCompiler<T> fstCompiler = fstCompilerBuilder.Build();
        foreach (InputOutput<T> pair in pairs)
        {
            if (pair.output is System.Collections.IList longValues)
            {
                foreach (object value in longValues)
                {
                    fstCompiler.Add(pair.input, (T)value);
                }
            }
            else
            {
                fstCompiler.Add(pair.input, pair.output);
            }
        }

        FST<T> fst = null;
        FST.FSTMetadata<T> fstMetadata = fstCompiler.Compile();
        if (useOffHeap)
        {
            indexOutput.Dispose();
            if (fstMetadata == null)
            {
                dir.DeleteFile("fstOffHeap.bin");
            }
            else
            {
                try
                {
                    using (IndexInput @in = dir.OpenInput("fstOffHeap.bin", IOContext.DEFAULT))
                    {
                        fst = new FST<T>(fstMetadata, @in);
                    }
                }
                finally
                {
                    dir.DeleteFile("fstOffHeap.bin");
                }
            }
        }
        else if (fstMetadata != null)
        {
            fst = FST.FromFSTReader(fstMetadata, fstCompiler.GetFSTReader());
            if (random.NextBoolean())
            {
                Lucene.Store.IOContext context = LuceneTestCase.NewIOContext(random);
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput("fst.bin", context))
                {
                    fst.Save(@out, @out);
                }

                try
                {
                    using (IndexInput @in = dir.OpenInput("fst.bin", context))
                    {
                        fst = new FST<T>(FST<T>.ReadMetadata(@in, outputs), @in);
                    }
                }
                finally
                {
                    dir.DeleteFile("fst.bin");
                }
            }
        }

        if (LuceneTestCase.VERBOSE && pairs.Count <= 20 && fst != null)
        {
            DummySystem.@out.Println("Printing FST as dot file to stdout:");
            //Writer w = new System.IO.StreamWriter(DummySystem.@out, Encoding.Default);
            TextWriter w = DummySystem.@out;

            Lucene.Util.Fst.Util.ToDot(fst, w, false, false);
            w.Flush();
            DummySystem.@out.Println("END dot file");
        }

        if (LuceneTestCase.VERBOSE)
        {
            if (fst == null)
            {
                DummySystem.@out.Println("  fst has 0 nodes (fully pruned)");
            }
            else
            {
                DummySystem.@out.Println("  fst has " + fstCompiler.GetNodeCount() + " nodes and " + fstCompiler.GetArcCount() + " arcs");
            }
        }

        VerifyUnPruned(inputMode, fst);
        nodeCount = fstCompiler.GetNodeCount();
        arcCount = fstCompiler.GetArcCount();
        return fst;
    }

    protected virtual bool OutputsEqual(T a, T b)
    {
        if (a is System.Collections.IList la && b is System.Collections.IList lb)
        {
            if (la.Count != lb.Count)
                return false;
            for (int i = 0; i < la.Count; i++)
            {
                if (!object.Equals(la[i], lb[i]))
                    return false;
            }
            return true;
        }
        return a.Equals(b);
    }

    // FST is complete
    private void VerifyUnPruned(int inputMode, FST<T> fst)
    {
        if (pairs.Count == 0)
        {
            AssertNull(fst);
            return;
        }

        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: now verify " + pairs.Count + " terms");
            foreach (InputOutput<T> pair in pairs)
            {
                AssertNotNull(pair);
                AssertNotNull(pair.input);
                AssertNotNull(pair.output);
                DummySystem.@out.Println("  " + InputToString(inputMode, pair.input) + ": " + outputs.OutputToString(pair.output));
            }
        }

        AssertNotNull(fst);
        // visit valid pairs in order -- make sure all words
        // are accepted, and FSTEnum's next() steps through
        // them correctly
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: check valid terms/next()");
        }

        {
            IntsRefFSTEnum<T> reffstEnum = new IntsRefFSTEnum<T>(fst);
            foreach (InputOutput<T> pair in pairs)
            {
                IntsRef term = pair.input;
                if (LuceneTestCase.VERBOSE)
                {
                    DummySystem.@out.Println("TEST: check term=" + InputToString(inputMode, term) + " output=" + fst.outputs.OutputToString(pair.output));
                }

                T output = Run(fst, term, null);
                AssertNotNull("term " + InputToString(inputMode, term) + " is not accepted", output);
                AssertTrue(OutputsEqual(pair.output, output));
                // verify enum's next
                IntsRefFSTEnum<T>.InputOutput<T> t = reffstEnum.Next();
                AssertNotNull(t);
                AssertEquals("expected input=" + InputToString(inputMode, term) + " but fstEnum returned " + InputToString(inputMode, t.input), term, t.input);
                AssertTrue(OutputsEqual(pair.output, t.output));
            }

            AssertNull(reffstEnum.Next());
        }

        Dictionary<IntsRef, T> termsMap = new Dictionary<IntsRef, T>();
        foreach (InputOutput<T> pair in pairs)
        {
            termsMap[pair.input] = pair.output;
        }

        // find random matching word and make sure it's valid
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: verify random accepted terms");
        }

        IntsRefBuilder scratch = new IntsRefBuilder();
        int num = LuceneTestCase.AtLeast(random, 500);
        for (int iter = 0; iter < num; iter++)
        {
            T output = RandomAcceptedWord(fst, scratch);
            AssertTrue("accepted word " + InputToString(inputMode, scratch.Get()) + " is not valid", termsMap.ContainsKey(scratch.Get()));
            AssertTrue(OutputsEqual(termsMap[scratch.Get()], output));
        }

        // test IntsRefFSTEnum.seek:
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: verify seek");
        }

        IntsRefFSTEnum<T> fstEnum = new IntsRefFSTEnum<T>(fst);
        num = LuceneTestCase.AtLeast(random, 100);
        for (int iter = 0; iter < num; iter++)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("  iter=" + iter);
            }

            if (random.NextBoolean())
            {
                // seek to term that doesn't exist:
                while (true)
                {
                    IntsRef term = ToIntsRef(GetRandomString(random), inputMode);
                    int pos = pairs.BinarySearch(new InputOutput<T>(term, default));
                    if (pos < 0)
                    {
                        pos = -(pos + 1);
                        // ok doesn't exist
                        // System.out.println("  seek " + inputToString(inputMode, term));
                        IntsRefFSTEnum<T>.InputOutput<T> seekResult;
                        if (random.NextInt(3) == 0)
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("  do non-exist seekExact term=" + InputToString(inputMode, term));
                            }

                            seekResult = fstEnum.SeekExact(term);
                            pos = -1;
                        }
                        else if (random.NextBoolean())
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("  do non-exist seekFloor term=" + InputToString(inputMode, term));
                            }

                            seekResult = fstEnum.SeekFloor(term);
                            pos--;
                        }
                        else
                        {
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("  do non-exist seekCeil term=" + InputToString(inputMode, term));
                            }

                            seekResult = fstEnum.SeekCeil(term);
                        }

                        if (pos != -1 && pos < pairs.Count)
                        {
                            // System.out.println("    got " + inputToString(inputMode,seekResult.input) + "
                            // output=" + fst.outputs.outputToString(seekResult.output));
                            AssertNotNull("got null but expected term=" + InputToString(inputMode, pairs[pos].input), seekResult);
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("    got " + InputToString(inputMode, seekResult.input));
                            }

                            AssertEquals("expected " + InputToString(inputMode, pairs[pos].input) + " but got " + InputToString(inputMode, seekResult.input), pairs[pos].input, seekResult.input);
                            AssertTrue(OutputsEqual(pairs[pos].output, seekResult.output));
                        }
                        else
                        {
                            // seek()ed before start or beyond end
                            // System.out.println("seek=" + seekTerm);
                            AssertNull("expected null but got " + (seekResult == null ? "null" : InputToString(inputMode, seekResult.input)), seekResult);
                            if (LuceneTestCase.VERBOSE)
                            {
                                DummySystem.@out.Println("    got null");
                            }
                        }

                        break;
                    }
                }
            }
            else
            {
                // seek to term that does exist:
                InputOutput<T> pair = pairs[random.NextInt(pairs.Count)];
                IntsRefFSTEnum<T>.InputOutput<T> seekResult;
                if (random.NextInt(3) == 2)
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("  do exists seekExact term=" + InputToString(inputMode, pair.input));
                    }

                    seekResult = fstEnum.SeekExact(pair.input);
                }
                else if (random.NextBoolean())
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("  do exists seekFloor " + InputToString(inputMode, pair.input));
                    }

                    seekResult = fstEnum.SeekFloor(pair.input);
                }
                else
                {
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("  do exists seekCeil " + InputToString(inputMode, pair.input));
                    }

                    seekResult = fstEnum.SeekCeil(pair.input);
                }

                AssertNotNull(seekResult);
                AssertEquals("got " + InputToString(inputMode, seekResult.input) + " but expected " + InputToString(inputMode, pair.input), pair.input, seekResult.input);
                AssertTrue(OutputsEqual(pair.output, seekResult.output));
            }
        }

        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TEST: mixed next/seek");
        }

        // test mixed next/seek
        num = LuceneTestCase.AtLeast(random, 100);
        for (int iter = 0; iter < num; iter++)
        {
            if (LuceneTestCase.VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter " + iter);
            }

            // reset:
            fstEnum = new IntsRefFSTEnum<T>(fst);
            int upto = -1;
            while (true)
            {
                bool isDone = false;
                if (upto == pairs.Count - 1 || random.NextBoolean())
                {
                    // next
                    upto++;
                    if (LuceneTestCase.VERBOSE)
                    {
                        DummySystem.@out.Println("  do next");
                    }

                    isDone = fstEnum.Next() == null;
                }
                else if (upto != -1 && upto < 0.75 * pairs.Count && random.NextBoolean())
                {
                    int attempt = 0;
                    for (; attempt < 10; attempt++)
                    {
                        IntsRef term = ToIntsRef(GetRandomString(random), inputMode);
                        if (!termsMap.ContainsKey(term) && term.CompareTo(pairs[upto].input) > 0)
                        {
                            int pos = pairs.BinarySearch(new InputOutput<T>(term, default));
                            if (Asserts.Enabled && !(pos < 0))
                                throw new InvalidOperationException("pos<0");
                            upto = -(pos + 1);
                            if (random.NextBoolean())
                            {
                                upto--;
                                AssertTrue(upto != -1);
                                if (LuceneTestCase.VERBOSE)
                                {
                                    DummySystem.@out.Println("  do non-exist seekFloor(" + InputToString(inputMode, term) + ")");
                                }

                                isDone = fstEnum.SeekFloor(term) == null;
                            }
                            else
                            {
                                if (LuceneTestCase.VERBOSE)
                                {
                                    DummySystem.@out.Println("  do non-exist seekCeil(" + InputToString(inputMode, term) + ")");
                                }

                                isDone = fstEnum.SeekCeil(term) == null;
                            }

                            break;
                        }
                    }

                    if (attempt == 10)
                    {
                        continue;
                    }
                }
                else
                {
                    int inc = random.NextInt(pairs.Count - upto - 1);
                    upto += inc;
                    if (upto == -1)
                    {
                        upto = 0;
                    }

                    if (random.NextBoolean())
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("  do seekCeil(" + InputToString(inputMode, pairs[upto].input) + ")");
                        }

                        isDone = fstEnum.SeekCeil(pairs[upto].input) == null;
                    }
                    else
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            DummySystem.@out.Println("  do seekFloor(" + InputToString(inputMode, pairs[upto].input) + ")");
                        }

                        isDone = fstEnum.SeekFloor(pairs[upto].input) == null;
                    }
                }

                if (LuceneTestCase.VERBOSE)
                {
                    if (!isDone)
                    {
                        DummySystem.@out.Println("    got " + InputToString(inputMode, fstEnum.Current().input));
                    }
                    else
                    {
                        DummySystem.@out.Println("    got null");
                    }
                }

                if (upto == pairs.Count)
                {
                    AssertTrue(isDone);
                    break;
                }
                else
                {
                    AssertFalse(isDone);
                    AssertEquals(pairs[upto].input, fstEnum.Current().input);
                    AssertTrue(OutputsEqual(pairs[upto].output, fstEnum.Current().output)); /*
            if (upto < pairs.size()-1) {
            int tryCount = 0;
            while(tryCount < 10) {
            final IntsRef t = toIntsRef(getRandomString(), inputMode);
            if (pairs.get(upto).input.compareTo(t) < 0) {
            final boolean expected = t.compareTo(pairs.get(upto+1).input) < 0;
            if (LuceneTestCase.VERBOSE) {
            System.out.println("TEST: call beforeNext(" + inputToString(inputMode, t) + "); current=" + inputToString(inputMode, pairs.get(upto).input) + " next=" + inputToString(inputMode, pairs.get(upto+1).input) + " expected=" + expected);
            }
            assertEquals(expected, fstEnum.beforeNext(t));
            break;
            }
            tryCount++;
            }
            }
          */
                }
            }
        }
    }
}