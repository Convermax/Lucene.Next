namespace Lucene.Store;

/// <summary>
/// A <see cref="RateLimiter">rate limiting</see> <see cref="IndexOutput"/>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class RateLimitedIndexOutput : FilterIndexOutput
{
    private readonly RateLimiter rateLimiter;
    /// <summary>
    /// How many bytes we've written since we last called rateLimiter.pause.
    /// </summary>
    private long bytesSinceLastPause;
    /// <summary>
    /// Cached here to not always have to call RateLimiter#getMinPauseCheckBytes() which does volatile
    /// read.
    /// </summary>
    private long currentMinPauseCheckBytes;
    public RateLimitedIndexOutput(RateLimiter rateLimiter, IndexOutput @out) : base("RateLimitedIndexOutput(" + @out + ")", @out.GetName(), @out)
    {
        this.rateLimiter = rateLimiter;
        this.currentMinPauseCheckBytes = rateLimiter.GetMinPauseCheckBytes();
    }

    public override void WriteByte(byte b)
    {
        bytesSinceLastPause++;
        CheckRate();
        @out.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        bytesSinceLastPause += length;
        CheckRate();
        // The bytes array slice is written without pauses.
        // This can cause instant write rate to breach rate limit if there have
        // been no writes for enough time to keep the average write rate within limit.
        // See https://issues.apache.org/jira/browse/LUCENE-10448
        @out.WriteBytes(b, offset, length);
    }

    public override void WriteInt(int i)
    {
        bytesSinceLastPause += sizeof(int);
        CheckRate();
        @out.WriteInt(i);
    }

    public override void WriteShort(short i)
    {
        bytesSinceLastPause += sizeof(short);
        CheckRate();
        @out.WriteShort(i);
    }

    public override void WriteLong(long i)
    {
        bytesSinceLastPause += sizeof(long);
        CheckRate();
        @out.WriteLong(i);
    }

    private void CheckRate()
    {
        if (bytesSinceLastPause > currentMinPauseCheckBytes)
        {
            rateLimiter.Pause(bytesSinceLastPause);
            bytesSinceLastPause = 0;
            currentMinPauseCheckBytes = rateLimiter.GetMinPauseCheckBytes();
        }
    }
}
