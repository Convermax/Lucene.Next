using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Codecs.Lucene90;
public class TestLucene90CompoundFormat : BaseCompoundFormatTestCase
{
    private readonly Codec codec = TestUtil.GetDefaultCodec();
    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestFileLengthOrdering()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Setup the test segment
        string segment = "_123";
        // internal buffer size used by the stream
        int chunk = 1024;
        Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, segment);
        byte[] segId = si.GetId();
        IList<string> orderedFiles = new List<string>();
        int randomFileSize = Random().NextInt(0, chunk);
        for (int i = 0; i < 10; i++)
        {
            string filename = segment + "." + i;
            CreateRandomFile(dir, filename, randomFileSize, segId);
            // increase the next files size by a random amount
            randomFileSize += Random().NextInt(1, 100);
            orderedFiles.Add(filename);
        }

        IList<string> shuffledFiles = new List<string>(orderedFiles);
        Collections.Shuffle(shuffledFiles, Random());
        si.SetFiles(shuffledFiles);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        // entries file should contain files ordered by their size
        string entriesFileName = IndexFileNames.SegmentFileName(si.name, "", Lucene90CompoundFormat.ENTRIES_EXTENSION);
        using (Lucene.Store.ChecksumIndexInput entriesStream = dir.OpenChecksumInput(entriesFileName))
        {
            Exception priorE = null;
            try
            {
                CodecUtil.CheckIndexHeader(entriesStream, Lucene90CompoundFormat.ENTRY_CODEC, Lucene90CompoundFormat.VERSION_START, Lucene90CompoundFormat.VERSION_CURRENT, si.GetId(), "");
                int numEntries = entriesStream.ReadVInt();
                long lastOffset = 0;
                long lastLength = 0;
                for (int i = 0; i < numEntries; i++)
                {
                    string id = entriesStream.ReadString();
                    AssertEquals(orderedFiles[i], segment + id);
                    long offset = entriesStream.ReadLong();
                    AssertTrue(offset > lastOffset);
                    lastOffset = offset;
                    long length = entriesStream.ReadLong();
                    AssertTrue(length >= lastLength);
                    lastLength = length;
                }
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(entriesStream, priorE);
            }
        }

        dir.Dispose();
    }

    /// <summary>
    /// Random and sequential reads of an inner file use mappings of their own, in either order.
    /// </summary>
    public virtual void TestRandomAndSequentialReadsUseTheirOwnMapping()
    {
        IOContext normal = IOContext.DEFAULT;
        foreach (IList<IOContext> order in ListUtils.Of(ListUtils.Of(RANDOM, normal, SEQUENTIAL), ListUtils.Of(SEQUENTIAL, normal, RANDOM), ListUtils.Of(normal, RANDOM, SEQUENTIAL)))
        {
            using (Lucene.Store.Directory @base = NewDirectory())
            {
                Lucene.Index.SegmentInfo si = WriteCompound(@base);
                DataOpens dir = new DataOpens(@base);
                int mappings = order.GetFirst() == normal ? 1 : 2;
                using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
                {
                    foreach (string file in ListUtils.Of("_123.0", "_123.1"))
                    {
                        IList<IndexInput> inputs = new List<IndexInput>();
                        for (int i = 0; i < 2; i++)
                        {
                            foreach (IOContext context in order)
                            {
                                inputs.Add(cfs.OpenInput(file, context));
                            }
                        }

                        foreach (IndexInput input in inputs)
                        {
                            using (IndexInput expected = @base.OpenInput(file, IOContext.DEFAULT))
                            {
                                AssertSameStreams(file, expected, input);
                            }
                        }

                        IOUtils.Dispose(inputs);
                    }

                    AssertEquals(order.ToString(), Collections.NCopies(mappings, normal), dir.opens);
                    HashSet<IOContext> advised = mappings == 1 ? Set.Of(normal) : Set.Of(RANDOM, SEQUENTIAL);
                    AssertEquals("each copy keeps the advice of its first slice", advised, dir.advised);
                    AssertEquals(0, dir.closes);
                }

                AssertEquals("closed with the reader", mappings, dir.closes);
            }
        }
    }

    /// <summary>
    /// No second mapping when inputs serve every context.
    /// </summary>
    public virtual void TestNoSecondMappingWhenNotNeeded()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base, false);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput search = cfs.OpenInput("_123.0", RANDOM))
            using (IndexInput sequential = cfs.OpenInput("_123.0", SEQUENTIAL))
            {
                AssertEquals(1, dir.opens.Count);
                using (IndexInput expected = @base.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, sequential);
                }
                using (IndexInput expected = @base.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, search);
                }
            }
            AssertEquals(1, dir.closes);
        }
    }

    public virtual void TestFallBackToTheReaderMappingWhenTheFileIsGone()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            {
                string file = "_123.0";
                using (IndexInput search = cfs.OpenInput(file, RANDOM))
                {
                    dir.gone = true;
                    using (IndexInput sequential = cfs.OpenInput(file, SEQUENTIAL))
                    using (IndexInput expected = @base.OpenInput(file, IOContext.DEFAULT))
                    {
                        AssertSameStreams(file, expected, sequential);
                    }

                    using (IndexInput expected = @base.OpenInput(file, IOContext.DEFAULT))
                    {
                        AssertSameStreams(file, expected, search);
                    }
                }

                AssertEquals(1, dir.opens.Count);
            }

            AssertEquals(1, dir.closes);
        }
    }

    /// <summary>
    /// On MMapDirectory, random and sequential reads of an inner file use different mappings.
    /// </summary>
    public virtual void TestEachAdviceReadsItsOwnMapping()
    {
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("cfsAdvice")))
        {
            dir.SetReadAdvice(MMapDirectory.ADVISE_BY_CONTEXT);
            // larger than a page, so that inner files get advised
            Lucene.Index.SegmentInfo si = WriteCompound(dir, 1 << 17);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput search = cfs.OpenInput("_123.0", RANDOM))
            using (IndexInput otherSearch = cfs.OpenInput("_123.0", RANDOM))
            using (IndexInput sequential = cfs.OpenInput("_123.0", SEQUENTIAL))
            {
                AssertEquals(Address(search), Address(otherSearch));
                AssertEquals(MMapDirectory.SupportsMadvise(), Address(search) != Address(sequential));
                using (IndexInput expected = dir.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, sequential);
                }
            }
        }
    }

    private static long Address(IndexInput @in)
    {
        return ((MemorySegmentAccessInput)@in).SegmentSliceOrNull(0, 1).Address();
    }

    public virtual void TestNoOpenOnceClosed()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si);
            cfs.Dispose();
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => cfs.OpenInput("_123.0", SEQUENTIAL));
            AssertEquals(1, dir.opens.Count);
            AssertEquals(1, dir.closes);
        }
    }

    public virtual void TestAFailedOpenKeepsNothingOpen()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput search = cfs.OpenInput("_123.0", RANDOM))
            {
                dir.failNextOpen = true;
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => cfs.OpenInput("_123.0", SEQUENTIAL));
                AssertEquals(1, dir.opens.Count);
                using (IndexInput sequential = cfs.OpenInput("_123.0", SEQUENTIAL))
                using (IndexInput expected = @base.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, sequential);
                }

                AssertEquals("the next open maps the file", 2, dir.opens.Count);
                using (IndexInput expected = @base.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, search);
                }
            }

            AssertEquals(2, dir.closes);
        }
    }

    public virtual void TestConcurrentOpensMapOnce()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput first = cfs.OpenInput("_123.0", RANDOM))
            using (IndexInput second = cfs.OpenInput("_123.1", RANDOM))
            {
                int threadCount = 2 + Random().NextInt(4);
                CountDownLatch start = new CountDownLatch(1);
                IList<ThreadWrapper> threads = new List<ThreadWrapper>();
                IList<Exception> failures = Collections.SynchronizedList(new List<Exception>());
                for (int t = 0; t < threadCount; t++)
                {
                    string file = "_123." + (t % 2);
                    ThreadWrapper thread = new ThreadWrapper(() =>
                    {
                        try
                        {
                            start.Await();
                            using (IndexInput @in = cfs.OpenInput(file, SEQUENTIAL))
                            {
                                @in.Seek(@in.Length());
                            }
                        }
                        catch (Exception e)
                        {
                            failures.Add(e);
                        }
                    });
                    thread.Start();
                    threads.Add(thread);
                }

                start.CountDown();
                foreach (ThreadWrapper thread in threads)
                {
                    thread.Join();
                }

                AssertEquals(ListUtils.Of(), failures);
                AssertEquals(2, dir.opens.Count);
                foreach (IndexInput search in ListUtils.Of(first, second))
                {
                    search.Seek(search.Length());
                }
            }

            AssertEquals(2, dir.closes);
        }
    }

    private static readonly IOContext RANDOM = IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM);
    private static readonly IOContext SEQUENTIAL = IOContext.DEFAULT.WithHints(DataAccessHint.SEQUENTIAL);

    private static Lucene.Index.SegmentInfo WriteCompound(Lucene.Store.Directory dir)
    {
        return WriteCompound(dir, Random().NextInt(1, 4096));
    }

    private static Lucene.Index.SegmentInfo WriteCompound(Lucene.Store.Directory dir, int length)
    {
        Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        IList<string> files = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            string name = "_123." + i;
            CreateRandomFile(dir, name, length, si.GetId());
            files.Add(name);
        }

        si.SetFiles(files);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        return si;
    }

    /// <summary>
    /// Records the contexts the compound data file is opened with and counts closes. Its slices are
    /// efficient for a context like memory-mapped inputs using {@link
    /// MMapDirectory#ADVISE_BY_CONTEXT}, or for every context.
    /// </summary>
    private class DataOpens : FilterDirectory
    {
        internal readonly IList<IOContext> opens = Collections.SynchronizedList(new List<IOContext>());
        internal readonly bool advises;
        internal volatile int closes;
        internal readonly ISet<IOContext> advised = Collections.SynchronizedSet(new HashSet<IOContext>());
        internal volatile bool gone;
        internal volatile bool failNextOpen;

        internal DataOpens(Lucene.Store.Directory @in) : this(@in, true)
        {
        }

        internal DataOpens(Lucene.Store.Directory @in, bool advises) : base(@in)
        {
            this.advises = advises;
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (name.EndsWith("." + Lucene90CompoundFormat.DATA_EXTENSION) == false)
            {
                return base.OpenInput(name, context);
            }

            if (gone && opens.IsEmpty() == false)
            {
                throw new FileNotFoundException(name);
            }

            if (failNextOpen)
            {
                failNextOpen = false;
                throw new System.IO.IOException("simulated failure opening " + name);
            }

            opens.Add(context);
            return new AnonymousFilterIndexInput(this, name, base.OpenInput(name, context));
        }

        private sealed class AnonymousFilterIndexInput(DataOpens pclass, string name, IndexInput @in) : FilterIndexInput(name, @in)
        {
            public override void Dispose()
            {
                lock (pclass)
                {
                    pclass.closes++;
                }

                base.Dispose();
            }

            public override IndexInput Clone()
            {
                return @in.Clone();
            }

            public override IndexInput Slice(string description, long offset, long length)
            {
                return @in.Slice(description, offset, length);
            }

            public override IndexInput Slice(string description, long offset, long length, IOContext context)
            {
                pclass.advised.Add(context);
                return new Advised(@in.Slice(description, offset, length, context), context, pclass.advises);
            }
        }
    }

    private sealed class Advised : FilterIndexInput
    {
        private readonly IOContext context;
        private readonly bool advises;

        internal Advised(IndexInput @in, IOContext context, bool advises) : base("Advised(" + @in + ")", @in)
        {
            this.context = context;
            this.advises = advises;
        }

        public override bool IsEfficientFor(IOContext other)
        {
            if (advises == false)
            {
                return true;
            }

            ReadAdvice advice = MMapDirectory.ADVISE_BY_CONTEXT.Apply("", context).OrElseThrow();
            ReadAdvice otherAdvice = MMapDirectory.ADVISE_BY_CONTEXT.Apply("", other).OrElseThrow();
            return advice == ReadAdvice.NORMAL || otherAdvice == ReadAdvice.NORMAL || advice == otherAdvice;
        }

        public override IndexInput Clone()
        {
            return new Advised(@in.Clone(), context, advises);
        }

        public override IndexInput Slice(string description, long offset, long length)
        {
            return new Advised(@in.Slice(description, offset, length), context, advises);
        }
    }

    /// <summary>
    /// Closing an input of an inner file does not close the other inputs of that file.
    /// </summary>
    public virtual void TestClosingAnInputKeepsTheOthers()
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir(), FSLockFactory.GetDefault(), 1 << 10))
        {
            Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
            CreateSequenceFile(dir, "_123.d1", (byte)0, 10_000, si.GetId(), "suffix");
            si.SetFiles(ListUtils.Of("_123.d1"));
            si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput expected = dir.OpenInput("_123.d1", IOContext.DEFAULT))
            {
                IOContext context = IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM);
                cfs.OpenInput("_123.d1", context).Dispose();
                using (IndexInput actual = cfs.OpenInput("_123.d1", context))
                {
                    AssertSameStreams("_123.d1", expected, actual);
                }
            }
        }
    }
}