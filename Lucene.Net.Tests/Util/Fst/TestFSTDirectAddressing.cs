using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestFSTDirectAddressing : LuceneTestCase
{
    public virtual void TestDenseWithGap()
    {
        IList<string> words = DummyArrays.AsList("ah", "bi", "cj", "dk", "fl", "gm");
        IList<BytesRef> entries = new List<BytesRef>();
        foreach (string word in words)
        {
            entries.Add(new BytesRef(word.GetBytes(Encoding.ASCII)));
        }

        BytesRefFSTEnum<object> fstEnum = new BytesRefFSTEnum<object>(BuildFST(entries));
        foreach (BytesRef entry in entries)
        {
            AssertNotNull(entry.Utf8ToString() + " not found", fstEnum.SeekExact(entry));
        }
    }

    public virtual void TestDeDupTails()
    {
        IList<BytesRef> entries = new List<BytesRef>();
        for (int i = 0; i < 1000000; i += 4)
        {
            byte[] b = new byte[3];
            int val = i;
            for (int j = b.Length - 1; j >= 0; --j)
            {
                b[j] = (byte)((val & 0xff));
                val >>= 8;
            }

            entries.Add(new BytesRef(b));
        }

        long size = BuildFST(entries).NumBytes();
        // Size is 1648 when we use only list-encoding. We were previously failing to ever de-dup
        // direct addressing, which led this case to blow up.
        // This test will fail if there is more than 1% size increase with direct addressing.
        AssertTrue("FST size = " + size + " B", size <= 1648 * 1.01D);
    }

    [Nightly]
    public virtual void TestWorstCaseForDirectAddressing()
    {
        // This test will fail if there is more than 1% memory increase with direct addressing in this
        // worst case.
        double MEMORY_INCREASE_LIMIT_PERCENT = 1D;
        int NUM_WORDS = 1000000;
        // Generate words with specially crafted bytes.
        HashSet<BytesRef> wordSet = new HashSet<BytesRef>();
        for (int i = 0; i < NUM_WORDS; ++i)
        {
            byte[] b = new byte[5];
            Random().NextBytes(b);
            for (int j = 0; j < b.Length; ++j)
            {
                // Make this byte a multiple of 4.
                b[j] &= 0xfc;
            }

            wordSet.Add(new BytesRef(b));
        }

        IList<BytesRef> wordList = new List<BytesRef>(wordSet);
        Collections.Sort(wordList);
        // Disable direct addressing and measure the FST size.
        FSTCompiler<object> fstCompiler = CreateFSTCompiler(-1F);
        FST<object> fst = BuildFST(wordList, fstCompiler);
        long ramBytesUsedNoDirectAddressing = fst.RamBytesUsed();
        // Enable direct addressing and measure the FST size.
        fstCompiler = CreateFSTCompiler(FSTCompiler<object>.DIRECT_ADDRESSING_MAX_OVERSIZING_FACTOR);
        fst = BuildFST(wordList, fstCompiler);
        long ramBytesUsed = fst.RamBytesUsed();
        // Compute the size increase in percents.
        double directAddressingMemoryIncreasePercent = ((double)(ramBytesUsed) / ramBytesUsedNoDirectAddressing - 1) * 100;
        //    printStats(builder, ramBytesUsed, directAddressingMemoryIncreasePercent);
        // Verify the FST size does not exceed the limit.
        AssertTrue("FST size exceeds limit, size = " + ramBytesUsed + ", increase = " + directAddressingMemoryIncreasePercent + " %" + ", limit = " + MEMORY_INCREASE_LIMIT_PERCENT + " %", directAddressingMemoryIncreasePercent < MEMORY_INCREASE_LIMIT_PERCENT);
    }

    private static void PrintStats(FSTCompiler<object> fstCompiler, long ramBytesUsed, double directAddressingMemoryIncreasePercent)
    {
        DummySystem.@out.Println("directAddressingMaxOversizingFactor = " + fstCompiler.GetDirectAddressingMaxOversizingFactor());
        DummySystem.@out.Println("ramBytesUsed = " + String.Format(Locale.ENGLISH, "%.2f MB", ramBytesUsed / 1024D / 1024D) + String.Format(Locale.ENGLISH, " (%.2f %% increase with direct addressing)", directAddressingMemoryIncreasePercent));
        DummySystem.@out.Println("num nodes = " + fstCompiler.nodeCount);
        long fixedLengthArcNodeCount = fstCompiler.directAddressingNodeCount + fstCompiler.binarySearchNodeCount + fstCompiler.continuousNodeCount;
        DummySystem.@out.Println("num fixed-length-arc nodes = " + fixedLengthArcNodeCount + String.Format(Locale.ENGLISH, " (%.2f %% of all nodes)", ((double)(fixedLengthArcNodeCount) / fstCompiler.nodeCount * 100)));
        DummySystem.@out.Println("num binary-search nodes = " + (fstCompiler.binarySearchNodeCount) + String.Format(Locale.ENGLISH, " (%.2f %% of fixed-length-arc nodes)", ((double)((fstCompiler.binarySearchNodeCount)) / fixedLengthArcNodeCount * 100)));
        DummySystem.@out.Println("num direct-addressing nodes = " + (fstCompiler.directAddressingNodeCount) + String.Format(Locale.ENGLISH, " (%.2f %% of fixed-length-arc nodes)", ((double)((fstCompiler.directAddressingNodeCount)) / fixedLengthArcNodeCount * 100)));
        DummySystem.@out.Println("num continuous-arcs nodes = " + (fstCompiler.continuousNodeCount) + String.Format(Locale.ENGLISH, " (%.2f %% of fixed-length-arc nodes)", ((double)((fstCompiler.continuousNodeCount)) / fixedLengthArcNodeCount * 100)));
    }

    private static FSTCompiler<object> CreateFSTCompiler(float directAddressingMaxOversizingFactor)
    {
        return new FSTCompiler<object>.Builder<object>(FST<object>.INPUT_TYPE.BYTE1, NoOutputs.GetSingleton()).DirectAddressingMaxOversizingFactor(directAddressingMaxOversizingFactor).Build();
    }

    private FST<object> BuildFST(IList<BytesRef> entries)
    {
        return BuildFST(entries, CreateFSTCompiler(FSTCompiler<object>.DIRECT_ADDRESSING_MAX_OVERSIZING_FACTOR));
    }

    private static FST<object> BuildFST(IList<BytesRef> entries, FSTCompiler<object> fstCompiler)
    {
        BytesRef last = null;
        foreach (BytesRef entry in entries)
        {
            if (entry.Equals(last) == false)
            {
                fstCompiler.Add(Util.ToIntsRef(entry, new IntsRefBuilder()), NoOutputs.GetSingleton().GetNoOutput());
            }

            last = entry;
        }

        return FST<object>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
    }

    public static void Entry(params string[] args)
    {
        if (args.Length < 2)
        {
            throw new ArgumentException("Missing argument");
        }

        switch (args[0])
        {
            case "-countFSTArcs":
                CountFSTArcs(args[1]);
                break;
            case "-measureFSTOversizing":
                MeasureFSTOversizing(args[1]);
                break;
            case "-recompileAndWalk":
                RecompileAndWalk(args[1]);
                break;
            default:
                throw new ArgumentException("Invalid argument " + args[0]);
                break;
        }
    }

    private static void CountFSTArcs(string fstFilePath)
    {
        byte[] buf = Files.ReadAllBytes(new DirectoryInfo(fstFilePath));
        Lucene.Store.DataInput @in = new ByteArrayDataInput(buf);
        FST<BytesRef> fst = new FST<BytesRef>(FST<BytesRef>.ReadMetadata(@in, ByteSequenceOutputs.GetSingleton()), @in);
        BytesRefFSTEnum<BytesRef> fstEnum = new BytesRefFSTEnum<BytesRef>(fst);
        int binarySearchArcCount = 0, directAddressingArcCount = 0, listArcCount = 0, continuousArcCount = 0;
        while (fstEnum.Next() != null)
        {
            if (fstEnum.arcs[fstEnum.upto].BytesPerArc() == 0)
            {
                listArcCount++;
            }
            else if (fstEnum.arcs[fstEnum.upto].NodeFlags() == FST<BytesRef>.ARCS_FOR_DIRECT_ADDRESSING)
            {
                directAddressingArcCount++;
            }
            else if (fstEnum.arcs[fstEnum.upto].NodeFlags() == FST<BytesRef>.ARCS_FOR_CONTINUOUS)
            {
                continuousArcCount++;
            }
            else
            {
                binarySearchArcCount++;
            }
        }

        DummySystem.@out.Println("continuous arcs = " + continuousArcCount + ", direct addressing arcs = " + directAddressingArcCount + ", binary search arcs = " + binarySearchArcCount + " list arcs = " + listArcCount);
    }

    private static void MeasureFSTOversizing(string wordsFilePath)
    {
        int MAX_NUM_WORDS = 1000000;
        // Read real english words.
        IList<BytesRef> wordList = new List<BytesRef>();
        using (System.IO.StreamReader reader = Files.NewBufferedReader(new DirectoryInfo(wordsFilePath)))
        {
            while (wordList.Count < MAX_NUM_WORDS)
            {
                string word = reader.ReadLine();
                if (word == null)
                {
                    break;
                }

                wordList.Add(new BytesRef(word));
            }
        }

        Collections.Sort(wordList);
        // Disable direct addressing and measure the FST size.
        FSTCompiler<object> fstCompiler = CreateFSTCompiler(-1F);
        FST<object> fst = BuildFST(wordList, fstCompiler);
        long ramBytesUsedNoDirectAddressing = fst.RamBytesUsed();
        // Enable direct addressing and measure the FST size.
        fstCompiler = CreateFSTCompiler(FSTCompiler<object>.DIRECT_ADDRESSING_MAX_OVERSIZING_FACTOR);
        fst = BuildFST(wordList, fstCompiler);
        long ramBytesUsed = fst.RamBytesUsed();
        // Compute the size increase in percents.
        double directAddressingMemoryIncreasePercent = ((double)(ramBytesUsed) / ramBytesUsedNoDirectAddressing - 1) * 100;
        PrintStats(fstCompiler, ramBytesUsed, directAddressingMemoryIncreasePercent);
    }

    private static void RecompileAndWalk(string fstFilePath)
    {
        using (InputStreamDataInput @in = new InputStreamDataInput(NewInputStream(new DirectoryInfo(fstFilePath))))
        {
            System.@out.Println("Reading FST");
            long startTimeMs = DummySystem.NanoTime();
            FST<CharsRef> originalFst = new FST<CharsRef>(FST<CharsRef>.ReadMetadata(@in, CharSequenceOutputs.GetSingleton()), @in);
            long endTimeMs = DummySystem.NanoTime();
            System.@out.Println("time = " + TimeUnit.NANOSECONDS.ToMillis(endTimeMs - startTimeMs) + " ms");
            foreach (float oversizingFactor in List.Of(0F, 0F, 0F, 1F, 1F, 1F))
            {
                System.@out.Println("\nFST construction (oversizingFactor=" + oversizingFactor + ")");
                startTimeMs = DummySystem.NanoTime();
                FST<CharsRef> fst = Recompile(originalFst, oversizingFactor);
                endTimeMs = DummySystem.NanoTime();
                System.@out.Println("time = " + TimeUnit.NANOSECONDS.ToMillis(endTimeMs - startTimeMs) + " ms");
                System.@out.Println("FST RAM = " + fst.RamBytesUsed() + " B");
                System.@out.Println("FST enum");
                startTimeMs = DummySystem.NanoTime();
                Walk(fst);
                endTimeMs = DummySystem.NanoTime();
                System.@out.Println("time = " + TimeUnit.NANOSECONDS.ToMillis(endTimeMs - startTimeMs) + " ms");
            }
        }
    }

    private static System.IO.Stream NewInputStream(System.IO.DirectoryInfo path)
    {
        System.IO.Stream @in = Files.NewInputStream(path);
        string fileName = path.GetFileName().ToString();
        if (fileName.EndsWith("gz") || fileName.EndsWith("zip"))
        {
            @in = new GZIPInputStream(@in);
        }

        return @in;
    }

    private static FST<CharsRef> Recompile(FST<CharsRef> fst, float oversizingFactor)
    {
        FSTCompiler<CharsRef> fstCompiler = new FSTCompiler<CharsRef>.Builder<CharsRef>(FST<CharsRef>.INPUT_TYPE.BYTE4, CharSequenceOutputs.GetSingleton()).DirectAddressingMaxOversizingFactor(oversizingFactor).Build();
        IntsRefFSTEnum<CharsRef> fstEnum = new IntsRefFSTEnum<CharsRef>(fst);
        IntsRefFSTEnum<CharsRef>.InputOutput<CharsRef> inputOutput;
        while ((inputOutput = fstEnum.Next()) != null)
        {
            fstCompiler.Add(inputOutput.input, CharsRef.DeepCopyOf(inputOutput.output));
        }

        return FST<CharsRef>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
    }

    private static int Walk(FST<CharsRef> read)
    {
        IntsRefFSTEnum<CharsRef> fstEnum = new IntsRefFSTEnum<CharsRef>(read);
        IntsRefFSTEnum<CharsRef>.InputOutput<CharsRef> inputOutput;
        int terms = 0;
        while ((inputOutput = fstEnum.Next()) != null)
        {
            terms += inputOutput.input.length;
            terms += inputOutput.output.length;
        }

        return terms;
    }
}