namespace Lucene.Tests.MockFile;

public class FilterSeekableByteChannel : SeekableByteChannel
{
    /// <summary>
    /// The underlying {@code SeekableByteChannel} instance.
    /// </summary>
    protected readonly SeekableByteChannel @delegate;
    /// <summary>
    /// Construct a {@code FilterSeekableByteChannel} based on the specified base channel.
    ///
    /// <p>Note that base channel is closed if this channel is closed.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterSeekableByteChannel(SeekableByteChannel @delegate)
    {
        this.@delegate = @delegate;
    }

    public override bool IsOpen => @delegate.IsOpen;

    public override void Dispose()
    {
        @delegate.Dispose();
    }

    public override int Read(ByteBuffer dst)
    {
        return @delegate.Read(dst);
    }

    public override int Write(ByteBuffer src)
    {
        return @delegate.Write(src);
    }

    public override long Position => @delegate.Position;

    public override SeekableByteChannel SetPosition(long newPosition)
    {
        @delegate.SetPosition(newPosition);
        return this;
    }

    public override long Count => @delegate.Count;

    public override SeekableByteChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }
}
