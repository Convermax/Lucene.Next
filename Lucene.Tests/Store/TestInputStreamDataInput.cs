using Lucene.Tests.Util;

namespace Lucene.Store;

public class TestInputStreamDataInput : LuceneTestCase
{
    private static byte[] RANDOM_DATA;
    private InputStreamDataInput @in;
    public TestInputStreamDataInput()
    {
        RANDOM_DATA = new byte[AtLeast(100)];
        Random().NextBytes(RANDOM_DATA);
        @in = new NoReadInputStreamDataInput(new System.IO.MemoryStream(RANDOM_DATA));
    }

    public override void Dispose()
    {
        RANDOM_DATA = null;
        base.Dispose();
        @in.Dispose();
        @in = null;
    }

    public virtual void TestSkipBytes()
    {
        Random random = Random();
        // not using the wrapped (NoReadInputStreamDataInput) here since we want to actually read and
        // verify
        InputStreamDataInput @in = new InputStreamDataInput(new System.IO.MemoryStream(RANDOM_DATA));
        int maxSkipTo = RANDOM_DATA.Length - 1;
        // skip chunks of bytes until exhausted
        for (int curr = 0; curr < maxSkipTo;)
        {
            int skipTo = TestUtil.NextInt(random, curr, maxSkipTo);
            int step = skipTo - curr;
            @in.SkipBytes(step);
            AssertEquals(RANDOM_DATA[skipTo], @in.ReadByte());
            // +1 for read byte
            curr = skipTo + 1;
        }

        @in.Dispose();
    }

    public virtual void TestNoReadWhenSkipping()
    {
        Random random = Random();
        int maxSkipTo = RANDOM_DATA.Length - 1;
        // skip chunks of bytes until exhausted
        for (int curr = 0; curr < maxSkipTo;)
        {
            int step = TestUtil.NextInt(random, 0, maxSkipTo - curr);
            @in.SkipBytes(step);
            curr += step;
        }
    }

    public virtual void TestFullSkip()
    {
        @in.SkipBytes(RANDOM_DATA.Length);
    }

    public virtual void TestSkipOffEnd()
    {
        ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => @in.SkipBytes(RANDOM_DATA.Length + 1)));
    }

    /// <summary>
    /// Throws if trying to read bytes to ensure skipBytes doesn't invoke read
    /// </summary>
    private sealed class NoReadInputStreamDataInput : InputStreamDataInput
    {
        public NoReadInputStreamDataInput(System.IO.Stream @is) : base(@is)
        {
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            throw new NotSupportedException();
        }

        public override byte ReadByte()
        {
            throw new NotSupportedException();
        }
    }
}
