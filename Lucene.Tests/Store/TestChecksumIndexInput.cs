using J2N;
using Lucene.Tests.Util;

namespace Lucene.Store;

public class TestChecksumIndexInput : LuceneTestCase
{
    public virtual void TestSkipBytes()
    {
        int numTestBytes = TestUtil.NextInt(Random(), 100, 1000);
        byte[] testBytes = new byte[numTestBytes];
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput os = dir.CreateOutput("foo", NewIOContext(Random()));
        os.WriteBytes(testBytes, numTestBytes);
        os.Dispose();
        IndexInput @is = dir.OpenInput("foo", NewIOContext(Random()));
        InterceptingChecksumIndexInput checksumIndexInput = new InterceptingChecksumIndexInput(@is, numTestBytes);
        // skip random chunks of bytes until everything has been skipped
        for (int skipped = 0; skipped < numTestBytes;)
        {
            int remaining = numTestBytes - skipped;
            // when remaining gets small enough, just skip the rest
            int step = remaining < 10 ? remaining : Random().NextInt(remaining);
            checksumIndexInput.SkipBytes(step);
            skipped += step;
        }

        // ensure all skipped bytes are still "read" in so the checksum can be updated properly
        AssertArrayEquals(testBytes, checksumIndexInput.readBytes);
        @is.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Captures read bytes into a separate buffer for confirming that all #skipByte invocations
    /// delegate to #readBytes.
    /// </summary>
    private sealed class InterceptingChecksumIndexInput : BufferedChecksumIndexInput
    {
        internal readonly byte[] readBytes;
        private int off = 0;
        public InterceptingChecksumIndexInput(IndexInput main, int len) : base(main)
        {
            readBytes = new byte[len];
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            base.ReadBytes(b, offset, len);
            Array.Copy(b, offset, readBytes, off, len);
            off += len;
        }
    }
}
