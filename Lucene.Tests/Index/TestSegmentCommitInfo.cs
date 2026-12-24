using J2N;
using J2N.Threading.Atomic;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestSegmentCommitInfo : LuceneTestCase
{
    private static SegmentCommitInfo NewTestSegmentCommitInfo(Lucene.Store.Directory dir, string fileName, int byteLength)
    {
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
        {
            @out.WriteBytes(new byte[byteLength], 0, byteLength);
        }

        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Set.Of(fileName));
        return new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
    }

    public virtual void TestSizeInBytesCachesAndRecomputesAfterInvalidation()
    {
        AtomicInt32 fileLengthCalls = new AtomicInt32();
        using (Lucene.Store.Directory rawDir = NewDirectory())
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory(fileLengthCalls, rawDir))
        {
            SegmentCommitInfo sci = NewTestSegmentCommitInfo(dir, "_0.dat", 42);

            AssertEquals(42L, sci.SizeInBytes());
            AssertEquals(1, fileLengthCalls.Get());

            // Cached value should be returned without re-reading file length.
            AssertEquals(42L, sci.SizeInBytes());
            AssertEquals(1, fileLengthCalls.Get());

            // Advancing generation invalidates the cache so the next call recomputes.
            sci.AdvanceDocValuesGen();
            AssertEquals(42L, sci.SizeInBytes());
            AssertEquals(2, fileLengthCalls.Get());
        }
    }

    private sealed class AnonymousFilterDirectory(AtomicInt32 fileLengthCalls, Lucene.Store.Directory rawDir) : FilterDirectory(rawDir)
    {
        public override long FileLength(string name)
        {
            fileLengthCalls.IncrementAndGet();
            return base.FileLength(name);
        }
    }

    public virtual void TestSizeInBytesNeverReturnsSentinelOnConcurrentInvalidation()
    {
        long expectedSize = 42L;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            SegmentCommitInfo sci = NewTestSegmentCommitInfo(dir, "_0.dat", (int)expectedSize);
            AssertEquals(expectedSize, sci.SizeInBytes());

            CountDownLatch startLatch = new CountDownLatch(1);
            AtomicBoolean stop = new AtomicBoolean(false);
            ThreadWrapper invalidator = new ThreadWrapper(() =>
            {
                try
                {
                    startLatch.Await();
                }
                catch (System.Threading.ThreadInterruptedException _)
                {
                    Thread.CurrentThread.Interrupt();
                    return;
                }
                while (stop.Get() == false)
                {
                    sci.AdvanceDocValuesGen();
                }
            }, "sci-invalidator");
            invalidator.Start();

            try
            {
                startLatch.CountDown();
                for (int i = 0; i < 50_000; i++)
                {
                    long size = sci.SizeInBytes();
                    AssertEquals("sizeInBytes() must never return the -1 cache sentinel", expectedSize, size);
                }
            }
            finally
            {
                stop.Set(true);
                invalidator.Join();
            }
        }
    }
}
