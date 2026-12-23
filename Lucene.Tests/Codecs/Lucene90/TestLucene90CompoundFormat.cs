using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

    public virtual void TestMergesReadThroughAMappingOfTheirOwn()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si);
            try
            {
                AssertEquals(1, dir.opens.Count);
                string first = "_123.0";
                string second = "_123.1";
                using (IndexInput search = cfs.OpenInput(first, IOContext.DEFAULT))
                {
                    AssertEquals("searches read the mapping opened with the reader", 1, dir.opens.Count);

                    IndexInput merge = cfs.OpenInput(first, IOContext.Merge());
                    IndexInput otherMerge = cfs.OpenInput(second, IOContext.Merge());
                    AssertEquals("merges share one mapping of their own", 2, dir.opens.Count);
                    AssertEquals("opened without advice, like the search mapping", IOContext.DEFAULT, dir.opens[1]);
                    using (IndexInput expected = @base.OpenInput(first, IOContext.DEFAULT))
                    {
                        AssertSameStreams(first, expected, merge);
                    }

                    using (IndexInput expected = @base.OpenInput(first, IOContext.DEFAULT))
                    {
                        AssertSameStreams(first, expected, search);
                    }

                    using (IndexInput expected = @base.OpenInput(second, IOContext.DEFAULT))
                    {
                        AssertSameStreams(second, expected, otherMerge);
                    }

                    merge.Dispose();
                    otherMerge.Dispose();
                    AssertEquals("the merge mapping stays open with the reader", 0, dir.closes);
                }
            }
            finally
            {
                cfs.Dispose();
            }

            AssertEquals("closing the reader closes both mappings", 2, dir.closes);
        }
    }

    public virtual void TestMergesFallBackToTheReaderMappingWhenTheFileIsGone()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            {
                dir.gone = true;
                string file = "_123.0";
                using (IndexInput merge = cfs.OpenInput(file, IOContext.Merge()))
                using (IndexInput expected = @base.OpenInput(file, IOContext.DEFAULT))
                {
                    AssertSameStreams(file, expected, merge);
                }

                AssertEquals(1, dir.opens.Count);
            }

            AssertEquals(1, dir.closes);
        }
    }

    /// <summary>
    /// Searches share the mapping opened with the reader; a merge reads one of its own.
    /// </summary>
    public virtual void TestAMergeDoesNotReadTheMappingSearchesRead()
    {
        using (MMapDirectory dir = new MMapDirectory(CreateTempDir("cfsMerge")))
        {
            dir.SetReadAdvice(MMapDirectory.ADVISE_BY_CONTEXT);
            Lucene.Index.SegmentInfo si = WriteCompound(dir);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            using (IndexInput search = cfs.OpenInput("_123.0", IOContext.DEFAULT))
            using (IndexInput randomSearch = cfs.OpenInput("_123.0", IOContext.DEFAULT.WithHints(DataAccessHint.RANDOM)))
            using (IndexInput merge = cfs.OpenInput("_123.0", IOContext.Merge().WithHints(DataAccessHint.SEQUENTIAL)))
            {
                AssertEquals(Address(search), Address(randomSearch));
                AssertNotEquals(Address(search), Address(merge));
                using (IndexInput expected = dir.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, merge);
                }
            }
        }
    }

    private static long Address(IndexInput @in)
    {
        return ((MemorySegmentAccessInput)@in).SegmentSliceOrNull(0, 1).Address();
    }

    public virtual void TestNoMergeMappingOnceClosed()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si);
            cfs.Dispose();
            ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => cfs.OpenInput("_123.0", IOContext.Merge()));
            AssertEquals(1, dir.opens.Count);
            AssertEquals(1, dir.closes);
        }
    }

    public virtual void TestAFailedMergeOpenKeepsNothingOpen()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
            {
                dir.failNextOpen = true;
                ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => cfs.OpenInput("_123.0", IOContext.Merge()));
                AssertEquals(1, dir.opens.Count);
                using (IndexInput merge = cfs.OpenInput("_123.0", IOContext.Merge()))
                using (IndexInput expected = @base.OpenInput("_123.0", IOContext.DEFAULT))
                {
                    AssertSameStreams("_123.0", expected, merge);
                }

                AssertEquals("the next merge maps the file", 2, dir.opens.Count);
            }

            AssertEquals(2, dir.closes);
        }
    }

    public virtual void TestConcurrentMergeOpensMapOnce()
    {
        using (Lucene.Store.Directory @base = NewDirectory())
        {
            Lucene.Index.SegmentInfo si = WriteCompound(@base);
            DataOpens dir = new DataOpens(@base);
            using (Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si))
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
                            using (IndexInput @in = cfs.OpenInput(file, IOContext.Merge()))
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
            }

            AssertEquals(2, dir.closes);
        }
    }

    private static Lucene.Index.SegmentInfo WriteCompound(Lucene.Store.Directory dir)
    {
        Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        IList<string> files = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            string name = "_123." + i;
            CreateRandomFile(dir, name, Random().NextInt(1, 4096), si.GetId());
            files.Add(name);
        }

        si.SetFiles(files);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        return si;
    }

    /// <summary>
    /// Records the contexts the compound data file is opened with, and counts closes.
    /// </summary>
    private class DataOpens : FilterDirectory
    {
        internal readonly IList<IOContext> opens = Collections.SynchronizedList(new List<IOContext>());
        internal volatile int closes;
        internal volatile bool gone;
        internal volatile bool failNextOpen;

        internal DataOpens(Lucene.Store.Directory @in) : base(@in)
        {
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
        }
    }
}