using Lucene.Store;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// Test utility - slow directory
/// </summary>
// TODO: move to test-framework and sometimes use in tests?
public class SlowDirectory : FilterDirectory
{
    private static readonly int IoSleepThreshold = 50;

    internal Random random;
    private int sleepMillis;

    public virtual void SetSleepMillis(int sleepMillis)
    {
        this.sleepMillis = sleepMillis;
    }

    public SlowDirectory(int sleepMillis, Random random) : base(new ByteBuffersDirectory())
    {
        this.sleepMillis = sleepMillis;
        this.random = random;
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        if (sleepMillis != -1)
        {
            return new SlowIndexOutput(this, base.CreateOutput(name, context));
        }

        return base.CreateOutput(name, context);
    }

    public override IndexInput OpenInput(string name, IOContext context)
    {
        if (sleepMillis != -1)
        {
            return new SlowIndexInput(this, base.OpenInput(name, context));
        }

        return base.OpenInput(name, context);
    }

    [SuppressForbidden(reason: "Thread sleep")]
    internal virtual void DoSleep(Random random, int length)
    {
        int sTime = length < 10 ? sleepMillis : (int)(sleepMillis * Math.Log(length));
        if (random != null)
        {
            sTime = random.NextInt(sTime);
        }

        try
        {
            Thread.Sleep(sTime);
        }
        catch (System.Threading.ThreadInterruptedException e)
        {
            throw new Lucene.Util.ThreadInterruptedException(e);
        }
    }

    /// <summary>
    /// Make a private random.
    /// </summary>
    internal virtual Random ForkRandom()
    {
        if (random == null)
        {
            return null;
        }

        return new Random(random.NextLong());
    }

    /// <summary>
    /// Delegate class to wrap an IndexInput and delay reading bytes by some specified time.
    /// </summary>
    private class SlowIndexInput : FilterIndexInput
    {
        private readonly SlowDirectory pclass;
        private int numRead = 0;
        private Random rand;

        public SlowIndexInput(SlowDirectory pclass, IndexInput ii) : base("SlowIndexInput(" + ii + ")", ii)
        {
            this.pclass = pclass;
            this.rand = pclass.ForkRandom();
        }

        public override byte ReadByte()
        {
            if (numRead >= IoSleepThreshold)
            {
                pclass.DoSleep(rand, 0);
                numRead = 0;
            }

            ++numRead;
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            if (numRead >= IoSleepThreshold)
            {
                pclass.DoSleep(rand, len);
                numRead = 0;
            }

            numRead += len;
            @in.ReadBytes(b, offset, len);
        }

        public override bool Equals(object o)
        {
            return @in.Equals(o);
        }

        public override int GetHashCode()
        {
            return @in.GetHashCode();
        }
    }

    /// <summary>
    /// Delegate class to wrap an IndexOutput and delay writing bytes by some specified time.
    /// </summary>
    private class SlowIndexOutput : FilterIndexOutput
    {
        private readonly SlowDirectory pclass;
        private int numWrote;
        private readonly Random rand;

        public SlowIndexOutput(SlowDirectory pclass, IndexOutput @out) : base("SlowIndexOutput(" + @out + ")", @out.Name, @out)
        {
            this.pclass = pclass;
            this.rand = pclass.ForkRandom();
        }

        public override void WriteByte(byte b)
        {
            if (numWrote >= IoSleepThreshold)
            {
                pclass.DoSleep(rand, 0);
                numWrote = 0;
            }

            ++numWrote;
            @out.WriteByte(b);
        }

        public override void WriteBytes(byte[] b, int offset, int length)
        {
            if (numWrote >= IoSleepThreshold)
            {
                pclass.DoSleep(rand, length);
                numWrote = 0;
            }

            numWrote += length;
            @out.WriteBytes(b, offset, length);
        }
    }
}
