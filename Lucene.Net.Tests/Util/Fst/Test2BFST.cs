using Lucene.Store;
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

namespace Lucene.Util.Fst;
[SkippableFact("Requires tons of heap to run (30 GB hits OOME but 35 GB passes after ~4.5 hours)")]
[SuppressSysoutChecks(bugUrl: "test prints helpful progress reports with time")]
[TimeoutSuite(millis: 100 * TimeUnits.HOUR)]
public class Test2BFST : LuceneTestCase
{
    private static readonly long LIMIT = 3L * 1024 * 1024 * 1024;
    public virtual void Test()
    {
        int[] ints = new int[7];
        IntsRef input = new IntsRef(ints, 0, ints.Length);
        int seed = Random().NextInt();
        Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("2BFST"));
        for (int iter = 0; iter < 1; iter++)
        {
            // Build FST w/ NoOutputs and stop when nodeCount > 2.2B
            {
                DummySystem.@out.Println("\nTEST: ~2.2B nodes; output=NO_OUTPUTS");
                Outputs<object> outputs = NoOutputs.GetSingleton();
                object NO_OUTPUT = outputs.GetNoOutput();
                FSTCompiler<object> fstCompiler = new FSTCompiler<object>.Builder<object>(FST<object>.INPUT_TYPE.BYTE1, outputs).Build();
                int count = 0;
                Random r = new Random(seed);
                int[] ints2 = new int[200];
                IntsRef input2 = new IntsRef(ints2, 0, ints2.Length);
                long startTime = DummySystem.NanoTime();
                while (true)
                {
                    // System.out.println("add: " + input + " -> " + output);
                    for (int i = 10; i < ints2.Length; i++)
                    {
                        ints2[i] = r.NextInt(256);
                    }

                    fstCompiler.Add(input2, NO_OUTPUT);
                    count++;
                    if (count % 100000 == 0)
                    {
                        System.@out.Println(count + ": " + fstCompiler.FstRamBytesUsed() + " RAM bytes used; " + fstCompiler.FstSizeInBytes() + " FST bytes; " + fstCompiler.GetNodeCount() + " nodes; took " + (long)(((DummySystem.NanoTime() - startTime) / 1E9)) + " seconds");
                    }

                    if (fstCompiler.GetNodeCount() > int.MaxValue + 100L * 1024 * 1024)
                    {
                        break;
                    }

                    NextInput(r, ints2);
                }

                FST<object> fst = FST<object>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                for (int verify = 0; verify < 2; verify++)
                {
                    DummySystem.@out.Println("\nTEST: now verify [fst size=" + fst.NumBytes() + "; nodeCount=" + fstCompiler.GetNodeCount() + "; arcCount=" + fstCompiler.GetArcCount() + "]");
                    DummyArrays.Fill(ints2, 0);
                    r = new Random(seed);
                    startTime = DummySystem.NanoTime();
                    for (int i = 0; i < count; i++)
                    {
                        if (i % 1000000 == 0)
                        {
                            System.@out.Println(i + "...: took " + (long)(((DummySystem.NanoTime() - startTime) / 1E9)) + " seconds");
                        }

                        for (int j = 10; j < ints2.Length; j++)
                        {
                            ints2[j] = r.NextInt(256);
                        }

                        AssertEquals(NO_OUTPUT, Util.Get(fst, input2));
                        NextInput(r, ints2);
                    }

                    DummySystem.@out.Println("\nTEST: enum all input/outputs");
                    IntsRefFSTEnum<object> fstEnum = new IntsRefFSTEnum<object>(fst);
                    DummyArrays.Fill(ints2, 0);
                    r = new Random(seed);
                    int upto = 0;
                    while (true)
                    {
                        IntsRefFSTEnum<object>.InputOutput<object> pair = fstEnum.Next();
                        if (pair == null)
                        {
                            break;
                        }

                        for (int j = 10; j < ints2.Length; j++)
                        {
                            ints2[j] = r.NextInt(256);
                        }

                        AssertEquals(input2, pair.input);
                        AssertEquals(NO_OUTPUT, pair.output);
                        upto++;
                        NextInput(r, ints2);
                    }

                    AssertEquals(count, upto);
                    if (verify == 0)
                    {
                        DummySystem.@out.Println("\nTEST: save/load FST and re-verify");
                        Lucene.Store.IndexOutput @out = dir.CreateOutput("fst", IOContext.DEFAULT);
                        fst.Save(@out, @out);
                        @out.Dispose();
                        IndexInput @in = dir.OpenInput("fst", IOContext.DEFAULT);
                        fst = new FST<object>(FST<object>.ReadMetadata(@in, outputs), @in);
                        @in.Dispose();
                    }
                    else
                    {
                        dir.DeleteFile("fst");
                    }
                }
            }

            // Build FST w/ ByteSequenceOutputs and stop when FST
            // size = 3GB
            {
                DummySystem.@out.Println("\nTEST: 3 GB size; outputs=bytes");
                Outputs<BytesRef> outputs = ByteSequenceOutputs.GetSingleton();
                FSTCompiler<BytesRef> fstCompiler = new FSTCompiler<BytesRef>.Builder<BytesRef>(FST<BytesRef>.INPUT_TYPE.BYTE1, outputs).Build();
                byte[] outputBytes = new byte[20];
                BytesRef output = new BytesRef(outputBytes);
                DummyArrays.Fill(ints, 0);
                int count = 0;
                Random r = new Random(seed);
                while (true)
                {
                    r.NextBytes(outputBytes);
                    // System.out.println("add: " + input + " -> " + output);
                    fstCompiler.Add(input, BytesRef.DeepCopyOf(output));
                    count++;
                    if (count % 10000 == 0)
                    {
                        long size = fstCompiler.FstSizeInBytes();
                        if (count % 1000000 == 0)
                        {
                            DummySystem.@out.Println(count + "...: " + size + " bytes");
                        }

                        if (size > LIMIT)
                        {
                            break;
                        }
                    }

                    NextInput(r, ints);
                }

                FST<BytesRef> fst = FST<BytesRef>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                for (int verify = 0; verify < 2; verify++)
                {
                    DummySystem.@out.Println("\nTEST: now verify [fst size=" + fst.NumBytes() + "; nodeCount=" + fstCompiler.GetNodeCount() + "; arcCount=" + fstCompiler.GetArcCount() + "]");
                    r = new Random(seed);
                    DummyArrays.Fill(ints, 0);
                    long startTime = DummySystem.NanoTime();
                    for (int i = 0; i < count; i++)
                    {
                        if (i % 1000000 == 0)
                        {
                            System.@out.Println(i + "...: took " + (long)(((DummySystem.NanoTime() - startTime) / 1E9)) + " seconds");
                        }

                        r.NextBytes(outputBytes);
                        AssertEquals(output, Util.Get(fst, input));
                        NextInput(r, ints);
                    }

                    DummySystem.@out.Println("\nTEST: enum all input/outputs");
                    IntsRefFSTEnum<BytesRef> fstEnum = new IntsRefFSTEnum<BytesRef>(fst);
                    DummyArrays.Fill(ints, 0);
                    r = new Random(seed);
                    int upto = 0;
                    while (true)
                    {
                        IntsRefFSTEnum<BytesRef>.InputOutput<BytesRef> pair = fstEnum.Next();
                        if (pair == null)
                        {
                            break;
                        }

                        AssertEquals(input, pair.input);
                        r.NextBytes(outputBytes);
                        AssertEquals(output, pair.output);
                        upto++;
                        NextInput(r, ints);
                    }

                    AssertEquals(count, upto);
                    if (verify == 0)
                    {
                        DummySystem.@out.Println("\nTEST: save/load FST and re-verify");
                        Lucene.Store.IndexOutput @out = dir.CreateOutput("fst", IOContext.DEFAULT);
                        fst.Save(@out, @out);
                        @out.Dispose();
                        IndexInput @in = dir.OpenInput("fst", IOContext.DEFAULT);
                        fst = new FST<BytesRef>(FST<BytesRef>.ReadMetadata(@in, outputs), @in);
                        @in.Dispose();
                    }
                    else
                    {
                        dir.DeleteFile("fst");
                    }
                }
            }

            // Build FST w/ PositiveIntOutputs and stop when FST
            // size = 3GB
            {
                DummySystem.@out.Println("\nTEST: 3 GB size; outputs=long");
                Outputs<long> outputs = PositiveIntOutputs.GetSingleton();
                FSTCompiler<long> fstCompiler = new FSTCompiler<long>.Builder<long>(FST<long>.INPUT_TYPE.BYTE1, outputs).Build();
                long output = 1;
                DummyArrays.Fill(ints, 0);
                int count = 0;
                Random r = new Random(seed);
                while (true)
                {
                    // System.out.println("add: " + input + " -> " + output);
                    fstCompiler.Add(input, output);
                    output += 1 + r.NextInt(10);
                    count++;
                    if (count % 10000 == 0)
                    {
                        long size = fstCompiler.FstSizeInBytes();
                        if (count % 1000000 == 0)
                        {
                            DummySystem.@out.Println(count + "...: " + size + " bytes");
                        }

                        if (size > LIMIT)
                        {
                            break;
                        }
                    }

                    NextInput(r, ints);
                }

                FST<long> fst = FST<BytesRef>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
                for (int verify = 0; verify < 2; verify++)
                {
                    DummySystem.@out.Println("\nTEST: now verify [fst size=" + fst.NumBytes() + "; nodeCount=" + fstCompiler.GetNodeCount() + "; arcCount=" + fstCompiler.GetArcCount() + "]");
                    DummyArrays.Fill(ints, 0);
                    output = 1;
                    r = new Random(seed);
                    long startTime = DummySystem.NanoTime();
                    for (int i = 0; i < count; i++)
                    {
                        if (i % 1000000 == 0)
                        {
                            System.@out.Println(i + "...: took " + (long)(((DummySystem.NanoTime() - startTime) / 1E9)) + " seconds");
                        }

                        AssertEquals(output, Util.Get(fst, input));
                        output += 1 + r.NextInt(10);
                        NextInput(r, ints);
                    }

                    DummySystem.@out.Println("\nTEST: enum all input/outputs");
                    IntsRefFSTEnum<long> fstEnum = new IntsRefFSTEnum<long>(fst);
                    DummyArrays.Fill(ints, 0);
                    r = new Random(seed);
                    int upto = 0;
                    output = 1;
                    while (true)
                    {
                        IntsRefFSTEnum<long>.InputOutput<long> pair = fstEnum.Next();
                        if (pair == null)
                        {
                            break;
                        }

                        AssertEquals(input, pair.input);
                        AssertEquals(output, pair.output);
                        output += 1 + r.NextInt(10);
                        upto++;
                        NextInput(r, ints);
                    }

                    AssertEquals(count, upto);
                    if (verify == 0)
                    {
                        DummySystem.@out.Println("\nTEST: save/load FST and re-verify");
                        Lucene.Store.IndexOutput @out = dir.CreateOutput("fst", IOContext.DEFAULT);
                        fst.Save(@out, @out);
                        @out.Dispose();
                        IndexInput @in = dir.OpenInput("fst", IOContext.DEFAULT);
                        fst = new FST<long>(FST<long>.ReadMetadata(@in, outputs), @in);
                        @in.Dispose();
                    }
                    else
                    {
                        dir.DeleteFile("fst");
                    }
                }
            }
        }

        dir.Dispose();
    }

    private void NextInput(Random r, int[] ints)
    {
        int downTo = 6;
        while (downTo >= 0)
        {
            // Must add random amounts (and not just 1) because
            // otherwise FST outsmarts us and remains tiny:
            ints[downTo] += 1 + r.NextInt(10);
            if (ints[downTo] < 256)
            {
                break;
            }
            else
            {
                ints[downTo] = 0;
                downTo--;
            }
        }
    }
}